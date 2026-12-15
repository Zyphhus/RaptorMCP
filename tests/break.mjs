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
  const [{result:box}]=await batch([
    edit('block_create',{position:[1000,0,0],size:[2,2,2]}),
    edit('block_create',{position:[50,-.5,0],size:[10,1,10]}),
    edit('ramp_create',{from:[100,0,-6],to:[100,2,0],width:3})
  ]);
  const {target}=box;
  await test('almost axis aligned path',async()=>{
    const p=await run('level_route',{from:[47,0,0],to:[53,0,.00001]});assert(p.found,p.reason);
  });
  const slope={points:[[100,.5,-4.5],[100,1.5,-1.5]]};
  const [walk,grid,probe]=await query([edit('level_walk',slope),edit('level_grid',{position:[100,1,-3],side:1}),edit('floor_probe',{position:[100,1,-3]})]);
  console.log('ramp',walk.reason,grid.rows,probe.clear);
  await test('18 degree ramp walk',()=>assert(walk.clear));
  await test('18 degree ramp grid',()=>assert.equal(grid.clear,1));
  await test('radial duplicate',()=>assert.rejects(run('block_radial',{target,count:3,pivot:[0,0,0],yawStep:180})));
  await test('out of bounds transform',()=>assert.rejects(run('block_transform',{target,position:[1000001,0,0]})));
  await test('invalid batch rollback',async()=>{
    const before=await run('level_inspect');
    await assert.rejects(batch([edit('block_create',{position:[66,0,0]}),edit('block_transform',{target:'$0.invalid',delta:[1,0,0]})]));
    assert.deepEqual(await run('level_inspect'),before);
  });
}finally{m.close();}
