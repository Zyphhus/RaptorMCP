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
async function test(label,f){
  try{await f(); console.log('PASS',label);}
  catch(e){console.error('FAIL',label,e.message.slice(0,450));process.exitCode=1;}
}
try{
  assert.equal((await run('level_inspect')).total,0);


  const projectInfo=await run('suite_project');
  assert(projectInfo.installRoot && projectInfo.folders.length>0 && projectInfo.player.eyeHeight>0);
  const api=await run('suite_api',{kind:'method',search:'IRaptorBakeBackend.Start',limit:1});
  assert.equal(api.items.length,1);
  assert(api.items[0].file.includes('IRaptorBakeBackend'));
  assert.equal((await run('suite_api',{search:'IRaptorBakeBackend.Start',offset:1})).items.length,0);
  await assert.rejects(run('suite_api',{limit:101}));
  const render=await run('suite_api',{search:'RaptorSurfaceCache.Active'});
  assert(render.items[0].file.startsWith(projectInfo.installRoot+'/RaptorRender/'));
  const shortcuts=await run('suite_shortcuts',{search:'Mesh',limit:2});
  assert(shortcuts.total>2 && shortcuts.items.length===2);
  assert(shortcuts.items.every(row=>row.id.includes('Mesh') && typeof row.binding==='string'));
  assert.notEqual((await run('suite_shortcuts',{search:'Mesh',offset:1,limit:1})).items[0].id,shortcuts.items[0].id);
  console.log('PASS shortcut search and installed source paths');
  console.log('PASS project and native API search');
  const entities=await run('entity_inventory');
  assert(entities.total>=0 && entities.bodyOptions.length);
  await assert.rejects(run('entity_inventory',{limit:101}));
  console.log('PASS entity providers and pagination');
  const backend=await run('light_backends');
  assert(backend.lights.length && typeof backend.unityBakeRunning==='boolean');
  for(const name of ['light_bake_start','light_bake_cancel']){
    await assert.rejects(run(name,{confirm:false}),/confirm/);
    await assert.rejects(run(name,{confirm:true}),/saved scene/);
    await assert.rejects(run('batch',{steps:[{tool:name,args:{confirm:true}}]}),/Invalid batch/);
  }
  console.log('PASS provider status, confirmation, batch and scene guards');
  for(const [cutsX,cutsY,expected] of [[1,1,9],[2,0,8],[0,2,8]]){
    const {target}=await run('block_create',{position:[expected*10,1,cutsX*5]});
    const g=await run('block_geometry',{target});
    const args={target,face:g.faces[0].face,revision:g.revision,cutsX,cutsY};
    await assert.rejects(run('face_grid_cut',{...args,cutsX:0,cutsY:0}));
    await assert.rejects(run('face_grid_cut',{...args,cutsX:17}));
    const result=await run('face_grid_cut',args);
    assert.equal(result.faceCount,expected);
    await assert.rejects(run('face_grid_cut',args),/changed/);
    await run('model_rebuild',{target});
    assert.equal((await run('block_geometry',{target})).faces.length,expected);
    console.log('PASS face grid',cutsX,cutsY);
  }
}finally{m.close()}
