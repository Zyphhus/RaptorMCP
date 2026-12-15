// Run only in an empty disposable scene. Opens the RAPTOR window and changes selection.
import {client} from './client.mjs';
import assert from 'node:assert/strict';
const [project,scene,path]=process.argv.slice(2);
assert(project && scene?.startsWith('unsaved-') && path?.endsWith('.prefab'));
const m=await client();
async function go(name,args={}){
  const write=!m.tools.find(t=>t.name===name).annotations.readOnlyHint;
  const data=await m.call(name,{project,...(write?{scene}:{}),args});
  assert.equal(data.context.scene,scene);
  return data.result;
}
try{
  assert.equal((await go('level_inspect')).total,0);
  const {target}=await go('block_create',{position:[30,1,0]});
  const a=await go('light_create',{position:[30,2,2],name:'QAChild'});
  const c=await go('light_create',{position:[33,2,2],name:'QAParent'});
  const move={target:a.light.id,parent:c.light.id};
  assert((await go('suite_reparent',move)).moved);
  await assert.rejects(go('suite_reparent',{target:c.light.id,parent:a.light.id}));
  assert((await go('suite_reparent',{...move,parent:null})).moved);
  assert((await go('suite_model_load',{path})).model.id);
  assert((await go('suite_open')).open);
  assert.equal((await go('suite_select',{target})).id,target);
  const view=await go('suite_view',{pivot:[30,1,0],size:12});
  assert.deepEqual(view.pivot,[30,1,0]);
  assert.equal(view.size,12);
  assert((await go('suite_frame',{target})).framed);
  console.log('PASS hierarchy, model load, window, selection, view and framing');
}finally{m.close();}
