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

  const {target}=await run('block_create',{position:[100,1,0],rotation:[0,90,0],size:[2,1,1]});
  const ref=await run('block_create',{position:[105,2,1]});
  await run('block_transform',{target,scale:[2,1,3]});
  const mesh=()=>run('block_geometry',{target});
  const before=await mesh();
  const close=(a,b)=>{assert.equal(a.length,b.length);a.forEach((x,i)=>assert(Math.abs(x-b[i])<.001,JSON.stringify({a,b})))};
  const origin=await run('block_origin',{target,revision:before.revision,reference:ref.target});
  close(origin.position,[105,2,1]);
  await assert.rejects(run('block_origin',{target,revision:before.revision,position:[0,0,0]}));
  await assert.rejects(run('block_origin',{target,vertex:0,reference:ref.target}));
  const center=await run('block_origin',{target});
  close(center.position,[100,1,0]);
  const after=await mesh();
  before.vertices.forEach((v,i)=>close(v.position,after.vertices[i].position));
  console.log('PASS pivot target, recentre, stale and ambiguous requests');
  const freeze=await run('block_freeze',{target,revision:after.revision});
  close(freeze.scale,[1,1,1]);close(freeze.rotation,[0,0,0]);
  const frozen=await mesh();
  before.vertices.forEach(({position:[x,y,z]},i)=>close([3*z,y,-2*x],frozen.vertices[i].position));
  before.faces.forEach(({uv},i)=>close(uv.flat(),frozen.faces[i].uv.flat()));
  assert.equal((await run('block_freeze',{target})).changed,false);
  const v=frozen.vertices[0];
  const corner=await run('block_origin',{target,vertex:v.vertex});
  close(corner.position,v.position.map((x,i)=>x+freeze.position[i]));
  const final=await mesh();
  close(final.vertices[0].position,[0,0,0]);
  console.log('PASS freeze, world positions, UVs and vertex pivot');
}finally{m.close()}
