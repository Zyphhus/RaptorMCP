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

 const id='Q'+Date.now();
 const actions=await run('suite_actions');
 assert(actions.total>100);
 await assert.rejects(run('suite_action',{id:'Anything',confirm:true}));
 await assert.rejects(run('suite_history',{action:'redo',confirm:false}));
 console.log('PASS native action inventory and confirmation guards');
 const floor=await run('entity_box',{position:[70,-.5,0],size:[12,1,12]});
 const {target}=await run('entity_box',{position:[70,3,0]});
 assert.equal((await run('skip_light_volume',{target,enabled:true})).enabled,true);
 assert.equal((await run('skip_light_volume',{target,enabled:false})).enabled,false);
 const change=body=>run('entity_body',{target,body});
 await assert.rejects(change('Dummy'));
 assert.equal((await change('Dynamic')).body,'Dynamic');
 assert.equal((await change('Physics')).body,'Physics');
 console.log('PASS entity bodies and light volume marker');
 const preview=await run('entity_simulate',{target,steps:80});
 console.log('sim',preview);
 assert(preview.predicted[1]<1 && Math.abs(preview.position[1]-3)<.01);
 const settle=await run('entity_settle',{target});
 assert(Math.abs(settle.position[1]-.5)<.15);
 console.log('PASS physics simulation, revert and settling');
 const box=await run('block_create',{position:[30,1,0],material:'Assets/Materials/Blue.mat'});
 const args={target:box.model,confirm:true,name:id};
 const check=await run('model_export_check',{target:box.model});
 assert(check.CanExport,JSON.stringify(check));
 for(const tool of ['model_export','model_save_as']){
   await assert.rejects(run(tool,{...args,confirm:false}));
   const saved=await run(tool,args);
   assert(saved.guid.length===32);
   await assert.rejects(run(tool,args),/occupied/);
   if(saved.editable){
     assert((await run('suite_catalog',{search:id})).paths.includes(saved.path));
     const loaded=await run('suite_model_load',{path:saved.path});
     assert(loaded.model.id && loaded.model.id!==box.model);
     const rebuilt=await run('model_rebuild',{target:loaded.model.id});
     assert(rebuilt.vertices>0);
   }
   else assert(saved.meshAssets>0);
   console.log('PASS',tool);
 }
 const snap=await run('scene_snapshot',{name:id,confirm:true});
 assert.equal(snap.active,scene);
 const recovered=await run('scene_recover',{name:id,confirm:true});
 assert(snap.guid && recovered.guid && snap.guid!==recovered.guid);
 await assert.rejects(run('scene_recover',{name:id,confirm:true}),/occupied/);
 console.log('PASS snapshot and restore to fresh scene');
}finally{m.close()}
