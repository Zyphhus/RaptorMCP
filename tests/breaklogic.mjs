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
  const {logicId}=await run('logic_owner_create',{name:'QA'});
  const comment=await run('logic_comment_add',{logicId,text:'original',x:0,y:0});
  await test('reject absent node',()=>assert.rejects(run('logic_node_move',{logicId,node:'missing',dx:50,dy:1})));
  await test('reject comment as node',()=>assert.rejects(run('logic_node_move',{logicId,node:comment.id,dx:50,dy:0})));
  await test('reject zero width',()=>assert.rejects(run('logic_comment_add',{logicId,text:'invisible',width:.00001})));
  await test('verify unchanged comment',async()=>{const c=(await run('logic_inspect',{logicId})).comments;
    assert.equal(c.total,1);assert.equal(c.items[0].x,0);});
  const {target}=await run('block_create',{position:[0,0,0],size:[2,2,2]});
  const mesh=await run('block_geometry',{target});
  const face=mesh.faces.find(f=>f.center[1]>.99).face;
  await test('reject inverted block',()=>assert.rejects(run('block_edit',{target,face,delta:[0,-3,0]})));
  await test('original geometry',async()=>assert.deepEqual(await run('block_geometry',{target}),mesh));
}finally{m.close();}
