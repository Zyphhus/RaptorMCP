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
  const [wall,stairs,box]=(await batch([
    edit('curved_wall',{position:[200,0,0],radius:4,thickness:.3,height:3,sweep:90,segments:8}),
    edit('spiral_stairs',{position:[220,0,0],radius:3,width:1.5,height:3,sweep:270,steps:18}),
    edit('block_create',{position:[240,0,0],size:[2,2,2]})])).map(x=>x.result);
  await test('arc wall and stairs collisions',async()=>{
    assert.equal(wall.blocks.length,8);assert.equal(stairs.blocks.length,18);
    const [ray,first,last]=await query([edit('level_trace',{from:[200,1,0],to:[203,1,4]}),
      edit('floor_probe',{position:[220.39158,.2,2.9743]}),edit('floor_probe',{position:[217.0257,3,-.39158]})]);
    assert.equal(ray.clear,false);assert(Math.abs(first.point[1]-1/6)<.01);assert(Math.abs(last.point[1]-3)<.01);
  });
  await test('four views',async()=>{
    const target=stairs.model;
    const views=await m.request('tools/call',{name:'level_views',arguments:{project,args:{target,width:960,height:720}}});
    assert(!views.isError,views.content[0].text);
    const sheet=JSON.parse(views.content[0].text).result;
    assert.deepEqual(sheet.panels.map(p=>p.view),['iso','top','front','side']);
    assert.deepEqual(sheet.panels.map(p=>[p.left,p.top]),[[0,0],[480,0],[0,360],[480,360]]);
    const png=Buffer.from(views.content[1].data,'base64');
    assert.equal(png.readUInt32BE(16),960);assert.equal(png.readUInt32BE(20),720);
    if(process.argv[4])writeFileSync(process.argv[4],png);
    await assert.rejects(run('level_views',{width:251}));
  });
  await test('checkpoint compare restore and preservation',async()=>{
    const {target,model}=box;
    const {checkpoint}=await run('checkpoint_create',{target});
    const [list,mesh]=await query([edit('checkpoint_list',{}),edit('block_geometry',{target})]);
    assert(list.some(x=>x.checkpoint===checkpoint));
    const face=mesh.faces.find(x=>x.center[1]>.99).face;
    const edits=await batch([edit('block_edit',{target,face,delta:[0,.25,0]}),
      edit('block_transform',{target,delta:[0,2,0]}),
      edit('block_create',{target:model,position:[243,0,0]})]);
    const added=edits[2].result.target;
    const state={target,checkpoint};
    const diff=await run('checkpoint_diff',state);
    assert.deepEqual(diff.changed,[target]);assert.deepEqual(diff.added,[added]);
    await assert.rejects(run('checkpoint_restore',{target:stairs.model,checkpoint}),/Unknown checkpoint/);
    assert.equal((await run('checkpoint_restore',state)).restored,1);
    const [after,restored,bounds]=await query([edit('checkpoint_diff',state),edit('block_geometry',{target}),edit('object_bounds',{target})]);
    assert.deepEqual(after.changed,[]);assert.deepEqual(after.added,[added]);
    assert.deepEqual(restored.vertices,mesh.vertices);assert.deepEqual(bounds.center,[240,0,0]);
  });
  await run('level_validate');
}finally{m.close();}
