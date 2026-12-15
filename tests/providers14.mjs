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

 const state=await run('render_preview_state');
 assert.equal(typeof state.installed,'boolean');
 if(state.installed){
   assert.equal(typeof state.enabled,'boolean');
   assert(Array.isArray(state.rows)&&state.rows.length>0);
   assert(state.rows.every(r=>typeof r.enabled==='boolean'));
 }
 console.log('PASS render preview inspection');
 const material=process.argv[4];
 assert(material,'Use a dedicated test material with a small PNG texture.');
 const name='TileSource'+material.split('/').at(-1).split('.')[0];
 const entries=(await run('hotspot_catalog',{search:name})).items;
 const {guid}=entries.find(e=>e.path==='Assets/RaptorSheets/'+name+'.asset')??
   await run('hotspot_create',{name,material,rows:2,columns:2,confirm:true});
 const args={name:'TileQA'+Date.now(),guid,patch:0};
 const plan=await run('hotspot_tile_plan',args);
 assert.equal(plan.nx,2);
 assert.equal(plan.ny,2);
 const request={...args,token:plan.token,confirm:true};
 await assert.rejects(run('hotspot_tile_build',{...request,confirm:false}));
 await assert.rejects(run('hotspot_tile_build',{...request,patch:2}));
 await assert.rejects(run('batch',{steps:[{tool:'hotspot_tile_build',args:request}]}));
 const built=await run('hotspot_tile_build',request);
 assert.equal(built.made,1);
 assert.notEqual(built.guid,guid);
 for(const key of ['texture','companion','material'])assert(built[key].startsWith(plan.folder+'/'));
 assert.equal((await run('hotspot_catalog',{guid})).total,4);
 await assert.rejects(run('hotspot_tile_build',request));
 console.log('PASS isolated native tiling and confirmation, stale token and overwrite guards');
}finally{m.close()}
