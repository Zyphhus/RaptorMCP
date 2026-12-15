import {writeFileSync} from 'node:fs';
import {client} from './client.mjs';
import assert from 'node:assert/strict';
const [project,scene]=process.argv.slice(2);
assert(project&&scene?.startsWith('unsaved-'));
const m=await client();
async function run(name,args={}){
  const edit=!m.tools.find(t=>t.name===name).annotations.readOnlyHint;
  const data=await m.call(name,{project,...(edit?{scene}:{}),args});
  assert.equal(data.context.scene,scene);
  return data.result;
}
const edit=(tool,args)=>({tool,args});
const batch=steps=>run('batch',{steps});
async function test(label,f){
  try{await f(); console.log('PASS',label);}
  catch(e){console.error('FAIL',label,e.message.slice(0,450));process.exitCode=1;}
}
try{
  assert.equal((await run('level_inspect')).total,0);
  const query=async steps=>(await run('query_batch',{steps})).map(x=>x.result);
  const [blue,red]=process.argv.slice(4);
  assert(blue&&red&&blue!==red,'Supply two distinct material asset paths');
  const [a,b]=(await batch([edit('block_create',{position:[10,1,0],size:[2,2,2],material:blue}),
    edit('block_create',{target:'$0.model',position:[12,1,0],size:[2,2,2],material:red})])).map(x=>x.result);
  const {target,model}=a;
  const surface=t=>edit('surface_preview',{target:t,category:'floor'});
  const geo=t=>edit('block_geometry',{target:t});
  const [asset,palette,p,q,before]=await query([edit('material_inspect',{material:blue}),
    edit('material_palette',{target:model}),surface(target),surface(b.target),geo(target)]);
  await test('material inspection and bindings',()=>{
    assert.equal(asset.path,blue);assert(asset.shader);
    assert.equal(palette.faces,12);assert.equal(palette.missingFaces,0);
    assert.deepEqual(palette.items.map(x=>x.path).sort(),[blue,red].sort());
  });
  await test('floor paint and stale guards',async()=>{
    assert.equal(p.count,1);assert(p.faces[0].normal[1]>.99);
    const paint={target,category:'floor',revision:p.revision,expectedFaces:p.count,selection:p.selection,material:red};
    await assert.rejects(run('surface_paint',{...paint,selection:'bad'}),/selection/i);
    assert.equal((await run('surface_paint',paint)).changed,1);
    await assert.rejects(run('surface_paint',paint));
    const after=await run('block_geometry',{target});
    const others=x=>x.faces.filter(f=>f.face!==p.faces[0].face);
    assert.deepEqual(others(after),others(before));
  });
  await test('two-block UV seam and density',async()=>{
    const f=p.faces[0].face,h=q.faces[0].face;
    const args={target,faces:[f],tileSize:2,offset:[.25,.5],axis:'y'};
    const [left,right]=await query([geo(target),geo(b.target)]);
    await batch([edit('uv_project',{...args,revision:left.revision}),
      edit('uv_project',{...args,target:b.target,faces:[h],revision:right.revision})]);
    const [l,r,uv]=await query([geo(target),geo(b.target),edit('uv_inspect',{target,faces:[f],resolution:1024})]);
    console.log('density',JSON.stringify(uv.items[0]).slice(0,260));
    assert(Math.abs(uv.items[0].texelsPerMeter-512)<.1);
    const coords=(m,id)=>m.faces.find(x=>x.face===id).uv;
    const same=coords(l,f).filter(([u,v])=>coords(r,h).some(([x,y])=>Math.hypot(x-u,y-v)<.0001));
    assert.equal(same.length,2);
    assert.deepEqual(l.faces.filter(x=>x.face!==f),left.faces.filter(x=>x.face!==f));
    await assert.rejects(run('uv_project',{...args,revision:left.revision}));
    await assert.rejects(run('uv_project',{...args,axis:'x'}),/collapse/);
    await assert.rejects(run('uv_project',{...args,faces:[f,f]}));
  });
  await test('simultaneous palette swap',async()=>{
    const args={target:model,mappings:[{source:blue,material:red},{source:red,material:blue}]};
    const plan=await run('material_plan',args);
    assert.equal(plan.faces,12);assert.equal(plan.blocks,2);
    await assert.rejects(run('material_apply',{...args,token:'bad'}),/plan changed/i);
    await run('material_apply',{...args,token:plan.token});
    const after=await run('material_palette',{target:model});
    console.log('swapped',after.items.map(x=>[x.path,x.faces]));
    assert.equal(after.items.find(x=>x.path===blue).faces,7);
    assert.equal(after.items.find(x=>x.path===red).faces,5);
    await assert.rejects(run('material_apply',{...args,token:plan.token}));
  });
  await run('level_validate');
}finally{m.close();}
