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
  const [{result:{target}},{result:{logicId}}]=await batch([
    edit('block_create',{position:[30,0,0],size:[2,2,2]}),
    edit('logic_owner_create',{name:'Stress'}),
    edit('logic_node_add',{logicId:'$1.logicId',kind:'flow.wait'}),
    edit('logic_timer_add',{logicId:'$1.logicId',name:'Round',length:5})
  ]);
  const query=async steps=>(await run('query_batch',{steps})).map(x=>x.result);
  const [mesh,g]=await query([edit('block_geometry',{target}),edit('logic_inspect',{logicId})]);
  const face=mesh.faces.find(f=>f.center[1]>.99).face;
  const node=g.nodes.items[0].id;
  await test('rollback mixed graph and mesh',async()=>{
    await assert.rejects(batch([
      edit('logic_node_move',{logicId,node,dx:50,dy:0}),
      edit('block_edit',{target,face,delta:[0,.15,0]}),
      edit('logic_node_move',{logicId,node:'absent',dx:40,dy:0})]),/node/i);
    const [after,graph]=await query([edit('block_geometry',{target}),edit('logic_inspect',{logicId})]);
    assert.deepEqual(graph,g);assert.deepEqual(after.vertices,mesh.vertices);
  });
  await test('valid move and stale revision',async()=>{
    const initial=(await run('block_geometry',{target})).revision;
    await batch([edit('logic_node_move',{logicId,node,dx:50,dy:0}),
      edit('block_edit',{target,revision:initial,face,delta:[0,.1,0]})]);
    await assert.rejects(run('block_edit',{target,revision:initial,face,delta:[0,.1,0]}),/changed/i);
  });
  await test('diagonal inversion',()=>assert.rejects(run('block_edit',{target,face,delta:[.2,-3,.2]})));
  await test('no-op node',()=>assert.rejects(run('logic_node_move',{logicId,node,dx:.1,dy:0})));
  await test('nonrepeating radial',async()=>{
    const ring=await run('block_radial',{target,pivot:[25,0,0],count:6,yawStep:-60});assert.equal(ring.items.length,6);
  });
  await test('read-only batch and filters',async()=>{
    await assert.rejects(query([edit('block_create',{})]));
    await assert.rejects(run('logic_inspect',{target,logicId}));
    await assert.rejects(run('level_route',{from:[0,0,0],to:[90,0,0],spacing:.1,margin:20}),/4096/);
  });
  await test('cross-scene target',()=>assert.rejects(run('object_bounds',{target:'/Player Reference'}),/active-scene target/));
  await run('level_validate');
}finally{m.close();}


