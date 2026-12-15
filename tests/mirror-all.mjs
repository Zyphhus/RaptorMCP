import assert from 'node:assert/strict';
import {client} from './client.mjs';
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
  const {target,model}=await run('block_create',{position:[12,1,0],size:[2,2,2]});
  const read=target=>run('block_geometry',{target});
  const initial=await read(target);
  const {face,normal,center}=initial.faces[0];
  const close=(a,b)=>a.length===b.length && a.every((x,i)=>Math.abs(x-b[i])<.0001);
  const start=[0,0,0],last=normal.map((x,i)=>2*x+(i===normal.findIndex(v=>Math.abs(v)<.1) ? 0.3 : 0));
  const points=[start,normal,last];
  await assert.rejects(run('face_path_extrude',{target,face,points:[normal,start]}));
  await assert.rejects(run('face_path_extrude',{target,face,points:[start,normal,start]}));
  assert.deepEqual(await read(target),initial);
  const path=await run('face_path_extrude',{target,face,points,revision:initial.revision});
  assert.equal(path.faceCount,14);
  assert.equal(path.vertexCount,16);
  const result=await read(target);
  const cap=result.faces.find(f=>f.face===path.face);
  assert(close(cap.center,center.map((x,i)=>x+last[i])));
  assert.equal((await run('block_topology',{target})).boundaryEdges,0);
  console.log('PASS multi-step extrusion, cap location and rejected reversals');
  const mirror={target,point:[10,0,0],normal:[1,0,0],name:'Reflection'};
  await assert.rejects(run('block_mirror',{...mirror,normal:start}));
  await assert.rejects(run('block_mirror',{...mirror,revision:initial.revision}));
  const copy=await run('block_mirror',mirror);
  assert.equal(copy.model,model);
  assert.notEqual(copy.target,target);
  assert(close(copy.position,[8,1,0]));
  assert.deepEqual(await read(target),result);
  const reflected=await read(copy.target);
  const flip=([x,y,z])=>[-x,y,z];
  for(const v of result.vertices)
    assert(close(reflected.vertices.find(c=>c.vertex===v.vertex).position,flip(v.position)));
  for(const f of result.faces){
    const twin=reflected.faces.find(c=>c.face===f.face);
    assert(close(twin.normal,flip(f.normal)));
    f.vertices.forEach((id,i)=>assert(close(f.uv[i],twin.uv[twin.vertices.indexOf(id)])));
  }
  assert.equal((await run('block_topology',{target:copy.target})).boundaryEdges,0);
  await run('model_rebuild',{target:model});
  console.log('PASS reflected sibling, normals, UVs, original preservation and rebuild');
}finally{m.close();}

