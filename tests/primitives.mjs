// Use only an empty, disposable unsaved scene. Optional third argument is a material asset path.
import {client} from './client.mjs';
import assert from 'node:assert/strict';
const [project,scene,material]=process.argv.slice(2);
assert(project&&scene?.startsWith('unsaved-'));
const m=await client();
async function run(name,args={}){
  const edit=!m.tools.find(t=>t.name===name).annotations.readOnlyHint;
  const data=await m.call(name,{project,...(edit?{scene}:{}),args});
  assert.equal(data.context.scene,scene);
  return data.result;
}
try{
  assert.equal((await run('level_inspect')).total,0);
  const make=args=>({tool:'primitive_create',args:{material,...args}});
  const shapes=[
    {shape:'cylinder',sides:12,size:[2,3,2]},
    {shape:'sphere'},
    {shape:'cone',sides:3},
    {shape:'quad',size:[2,0,3],rotation:[90,0,0]}
  ];
  const steps=shapes.map((args,i)=>make({...args,position:[100+4*i,2,0],...(i?{target:'$0.model'}:{})}));
  const blocks=(await run('batch',{steps})).map(s=>s.result);
  const model=blocks[0].model;
  const expected=[14,64,4,1];
  assert.deepEqual(blocks.map(b=>b.faceCount),expected);
  for(const [i,b] of blocks.entries()){
    assert.equal(b.model,model);
    const geometry=await run('block_geometry',{target:b.target});
    assert.equal(geometry.faceCount,expected[i]);
    assert(geometry.vertices.every(v=>v.position.every(Number.isFinite)));
    if(i===3){
      assert.equal(geometry.vertexCount,4);
      assert(geometry.vertices.every(v=>Math.abs(v.position[1])<1e-5));
    }
  }
  const built=await run('model_rebuild',{target:model});
  assert(built.vertices>0);
  if(material)assert((await run('material_palette',{target:model})).items.some(x=>x.path===material));
  console.log('PASS native cylinder, sphere, cone and single-sided quad');
  const before=await run('level_inspect');
  for(const bad of [{shape:'cylinder',sides:2},{shape:'sphere',sides:33},{shape:'cone',sides:65},
                    {shape:'quad',sides:4},{shape:'quad',size:[1,1,0]},{shape:'quad',size:[0,0,1]}]){
    await assert.rejects(run('primitive_create',bad));
  }
  await assert.rejects(run('batch',{steps:[make({shape:'cone',target:model}),make({shape:'sphere',sides:33})]}));
  assert.deepEqual(await run('level_inspect'),before);
  console.log('PASS side limits, quad dimensions and rollback');
}finally{m.close();}
