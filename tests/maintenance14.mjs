import {client} from './client.mjs';
import assert from 'node:assert/strict';
const [project,scene]=process.argv.slice(2);
assert(project && scene==='Assets/QA.unity' && project.includes('RaptorMcpQA'));
const m=await client();
async function run(name,args={}){
  const edit=!m.tools.find(t=>t.name===name).annotations.readOnlyHint;
  const data=await m.call(name,{project,...(edit?{scene}:{}),args});
  assert.equal(data.context.scene,scene);
  return data.result;
}
try{
 const plan=await run('maintenance_plan');
 assert(plan.token && Array.isArray(plan.tiles) && !plan.sync.length);
 const sync={action:'sync',acknowledge:'sync',confirm:true,token:plan.token};
 await assert.rejects(run('maintenance_run',{...sync,token:'stale'}));
 await assert.rejects(run('maintenance_run',{...sync,confirm:false}));
 assert.equal((await run('maintenance_run',sync)).dispatched,false);
 console.log('PASS maintenance preview and protected no-op');
}finally{m.close()}
