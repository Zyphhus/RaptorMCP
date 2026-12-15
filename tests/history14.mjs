import {client} from './client.mjs';
import assert from 'node:assert/strict';
const [project,scene]=process.argv.slice(2);
assert(project && scene?.startsWith('unsaved-'));
const m=await client();
async function run(name,args={}){
  const edit=!m.tools.find(t=>t.name===name).annotations.readOnlyHint;
  const data=await m.call(name,{project,...(edit?{scene}:{}),args});
  assert.equal(data.context.scene,scene);
  return data.result;
}
try{
  assert.equal((await run('level_inspect')).total,0);

 const {target}=await run('block_create',{position:[20,1,0]});
 const copy=await run('block_duplicate',{target,delta:[3,0,0]});
 const {id}=await run('history_capture',{name:'before moves'});
 assert.equal((await run('history_compare',{id})).total,0);
 const move=await run('block_transform',{target,delta:[0,2,0]});
 assert.equal((await run('history_list')).repeat,'block_transform');
 const repeat={target:copy.target,action:'block_transform',confirm:true};
 await assert.rejects(run('history_repeat',{...repeat,action:'block_duplicate'}));
 assert.equal((await run('history_repeat',repeat)).position[1],move.position[1]);
 const changes=await run('history_compare',{id});
 assert(changes.total>=2);
 await assert.rejects(run('history_compare',{id:'../other'}));
 console.log('PASS capture, comparison, guarded repeat');
}finally{m.close()}
