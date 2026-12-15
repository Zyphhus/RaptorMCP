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

  const grid=await run('suite_grid');
  assert(grid.effective>0 && grid.presets.length);
  const material=process.argv[4];
  assert(material,'Use a dedicated scratch material.');
  const name='QASheet'+material.split('/').at(-1).split('.')[0];
  const args={confirm:true,name,material,rows:2,columns:2};
  await assert.rejects(run('hotspot_create',{...args,confirm:false}));
  const entries=(await run('hotspot_catalog',{search:name})).items;
  const {guid}=entries[0]??await run('hotspot_create',args);
  await assert.rejects(run('hotspot_create',args));
  const sheet=await run('hotspot_catalog',{guid});
  assert.equal(sheet.total,4);
  const {target}=await run('block_create',{position:[20,3,10]});
  const read=()=>run('block_geometry',{target});
  const before=await read();
  const faces=before.faces.slice(0,2).map(f=>f.face);
  await run('hotspot_fit',{target,faces,patch:1,guid});
  const after=await read();
  for(const f of after.faces.filter(f=>faces.includes(f.face))){
    for(const [u,v] of f.uv)assert(u>=.4999&&u<=1.0001&&v>=-.0001&&v<=.5001);
  }
  await assert.rejects(run('hotspot_fit',{target,faces,patch:4,guid}));
  console.log('PASS grid and multi-face sheet UVs');
}finally{m.close()}
