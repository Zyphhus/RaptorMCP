import {client} from './client.mjs';
import assert from 'node:assert/strict';
const [project,scene]=process.argv.slice(2);
assert(project&&scene?.startsWith('unsaved-'));
const m=await client();
async function run(name,args={}){
  const write=!m.tools.find(t=>t.name===name).annotations.readOnlyHint;
  const data=await m.call(name,{project,...(write?{scene}:{}),args});
  assert.equal(data.context.scene,scene);
  return data.result;
}
try{
  assert.equal((await run('level_inspect')).total,0);
  const {target,model}=await run('block_create',{position:[40,2,0],size:[4,4,4]});
  const read=()=>run('block_geometry',{target});
  const initial=await read();
  const top=g=>g.faces.filter(f=>f.normal[1]>.999);
  await run('face_grid_cut',{target,face:top(initial)[0].face,cutsX:3,cutsY:3});
  const before=await read();
  const cells=top(before);
  assert.equal(cells.length,16);
  const centre=before.vertices.find(v=>v.position[1]>0&&Math.hypot(v.position[0],v.position[2])<.001);
  assert(centre);
  const request={target,face:cells[0].face,vertex:centre.vertex,revision:before.revision,radius:1.25,amplitude:.25};
  const preview=await run('face_displace_preview',request);
  assert(!preview.applied && preview.moved===5 && preview.quads===16,JSON.stringify(preview));
  await assert.rejects(run('face_displace',{...request,amplitude:1}));
  await assert.rejects(run('face_displace',{...request,radius:0}));
  await assert.rejects(run('face_displace',{...request,vertex:before.vertices.find(v=>Math.abs(v.position[0])>1.9).vertex}));
  assert.deepEqual(await read(),before);
  console.log('PASS displacement preview, perimeter lock and invalid inputs');
  const result=await run('face_displace',request);
  assert(result.applied);
  assert.deepEqual(result.offsets,preview.offsets);
  const after=await read();
  for(const v of after.vertices){
    const original=before.vertices.find(w=>w.vertex===v.vertex).position;
    const d=result.offsets.find(x=>x.vertex===v.vertex)?.distance??0;
    assert(Math.abs(v.position[1]-original[1]-d)<.0001);
  }
  await assert.rejects(run('face_displace',request),/changed/i);
  await run('model_rebuild',{target:model});
  const topology=await run('block_topology',{target});
  assert.equal(topology.badFaces,0);
  console.log('PASS falloff displacements, stale revisions and model rebuild');
}finally{m.close();}
