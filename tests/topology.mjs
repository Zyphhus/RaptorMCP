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
  const {target,model}=await run('block_create',{position:[100,2,0]});
  const read=()=>run('block_topology',{target});
  const box=await read();
  assert.deepEqual([box.vertices,box.faces,box.edges,box.quads,box.eulerCharacteristic],[8,6,12,6,2]);
  assert.equal(box.badFaces,0);
  assert.deepEqual(box.suspect,[]);
  const plane=await run('primitive_create',{shape:'quad',position:[110,2,0]});
  const open=await run('block_topology',{target:plane.target});
  assert.equal(open.boundaryEdges,4);
  assert.equal(open.suspect.length,4);
  console.log('PASS closed box and open quad topology');
  const {face,vertices}= (await run('block_geometry',{target})).faces[0];
  const edge=[vertices[0],vertices[2]];
  await assert.rejects(run('edge_dissolve',{target,edge:vertices.slice(0,2)}));
  await assert.rejects(run('edge_dissolve',{target,edge}));
  assert.deepEqual(await read(),box);
  await run('face_split',{target,face,vertices:edge});
  const split=await read();
  assert.equal(split.triangles,2);
  assert.equal(split.edges,13);
  await assert.rejects(run('edge_dissolve',{target,edge,revision:box.revision}),/changed/);
  await assert.rejects(run('block_topology',{target,revision:box.revision}),/changed/);
  const merged=await run('edge_dissolve',{target,edge,revision:split.revision});
  assert.equal(merged.faceCount,6);
  assert.deepEqual(await read(),{...box,revision:merged.revision});
  await run('model_rebuild',{target:model});
  console.log('PASS split and dissolve diagonal with topology and revision guards');
}finally{m.close()}
