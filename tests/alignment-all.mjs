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

  const {target}=await run('block_create',{position:[100,1,0]});
  const {target:reference}=await run('block_create',{position:[110,2,0],rotation:[0,90,0]});
  const g=await run('block_geometry',{target:reference});
  const face=g.faces[0].face;
  const plane=await run('face_plane',{target:reference,face});
  const close=(a,b)=>{assert.equal(a.length,b.length);a.forEach((x,i)=>assert(Math.abs(x-b[i])<.001,JSON.stringify({a,b})))};
  close([plane.normal.reduce((sum,v,i)=>sum+v*plane.direction[i],0)],[0]);
  const place=await run('block_align_plane',{target,...plane});
  close(place.position,plane.point);
  await assert.rejects(run('block_align_plane',{target,...plane,direction:plane.normal}));
  const copy=await run('block_rotate_to',{target,reference});
  close(copy.position,plane.point);
  close(copy.rotation,[0,90,0]);
  console.log('PASS face workplane, plane alignment and world orientation');
  await run('block_transform',{target,position:[100,1,0],rotation:[0,0,0]});
  const edge=g.faces[0].vertices.slice(0,2);
  const vertices=g.faces[0].vertices.slice(1,3);
  const args={target,edge,reference,vertices};
  await assert.rejects(run('edge_snap',{...args,referenceRevision:g.revision+1}));
  await assert.rejects(run('edge_snap',{...args,reference:target}));
  await run('edge_snap',args);
  for(let i=0;i<2;i++){
    const preview=await run('block_snap_preview',{target,reference,vertex:edge[i],referenceVertex:vertices[i]});
    close(preview.delta,[0,0,0]);
  }
  await run('block_transform',{target,scale:[2,2,2]});
  await assert.rejects(run('edge_snap',args),/length/);
  console.log('PASS edge alignment, both endpoints verified, length and revision guards');
}finally{m.close()}
