import assert from 'node:assert/strict';
import {client} from './client.mjs';

const [project,scene]=process.argv.slice(2);
assert(project && scene?.startsWith('unsaved-'));
const m=await client();
async function call(name,args={}){
  const edit=!m.tools.find(t=>t.name===name).annotations.readOnlyHint;
  const data=await m.call(name,{project,...(edit?{scene}:{}),args});
  assert.equal(data.context.scene,scene);
  return data.result;
}
try{
  assert.equal((await call('level_inspect')).total,0);
  const {logicId}=await call('logic_owner_create',{name:'Graph fixture'});
  const run=(name,args={})=>call(name,{logicId,...args});
  const add=async kind=>(await run('logic_node_add',{kind})).id;
  const fromNode=await add('event.levelStart'),toNode=await add('flow.wait');
  const wire=(await run('logic_connect',{fromNode,fromPin:'out',toNode,toPin:'in'})).id;
  const read=()=>run('logic_wire_inspect',{wire});
  await run('logic_wire_edit',{wire,delay:.25});
  await run('logic_wire_edit',{wire,timesToFire:3});
  assert.equal((await read()).delay,.25);
  assert.equal((await read()).timesToFire,3);
  await assert.rejects(run('logic_wire_edit',{wire,timesToFire:0}));
  assert.equal((await read()).timesToFire,3);
  console.log('PASS execution wire timing and invalid fire limit');
  const knot=(action,args={})=>run('logic_wire_knot',{wire,action,index:0,...args});
  await knot('add',{x:100,y:100});
  const initial=(await read()).knots;
  assert.equal(initial.length,1);
  await knot('move',{x:300,y:120});
  assert.notDeepEqual((await read()).knots,initial);
  await assert.rejects(knot('remove',{index:3}));
  await knot('remove');
  assert.deepEqual((await read()).knots,[]);
  console.log('PASS wire knot insert, move and removal');
  const node=await add('flow.sequence');
  await run('logic_node_arity',{node,arity:4});
  await assert.rejects(run('logic_node_arity',{node:toNode,arity:4}));
  const graph=await run('logic_inspect');
  assert.equal(graph.nodes.items.find(n=>n.id===node).arity,4);
  console.log('PASS repeated slot count and fixed-node rejection');
  const remove=(kind,record)=>run('logic_record_remove',{kind,record});
  await assert.rejects(remove('node',fromNode));
  await run('logic_disconnect',{wire});
  await remove('node',fromNode);
  for(const [kind,args] of [['comment',{text:'QA'}],['timer',{name:'Clock',length:2}],['variable',{name:'Temp',type:'Number'}]]){
    const {id}=await run('logic_'+kind+'_add',args);
    await assert.rejects(remove('node',id));
    await remove(kind,id);
    await assert.rejects(remove(kind,id));
  }
  console.log('PASS record removal with ID, type and connection guards');
}finally{m.close();}
