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

  const {target,model}=await run('block_create',{position:[100,2,0],size:[2,2,2]});
  const geo=()=>run('block_geometry',{target});
  const g=await geo();
  const edge=g.faces[0].vertices.slice(0,2);
  const [start,end]=edge.map(v=>g.vertices.find(h=>h.vertex===v).position);
  const mid=start.map((x,i)=>(x+end[i])/2);
  const args={target,edge,segments:6,height:.5,revision:g.revision};
  for(const bad of [{segments:1},{segments:25},{height:1.1},{height:0},{direction:[0,0,0]},
    {direction:mid.map(x=>-x)},{edge:g.faces[0].vertices.filter((v,i)=>i%2===0)}])
    await assert.rejects(run('edge_arch',{...args,...bad}));
  assert.deepEqual(await geo(),g);
  const r=await run('edge_arch',args);
  assert.equal(r.vertexCount,13);assert.equal(r.faceCount,6);
  await assert.rejects(run('edge_arch',args));
  const after=await geo();
  const dist=(a,b)=>Math.hypot(...a.map((x,i)=>x-b[i]));
  for(const v of g.vertices)assert(dist(v.position,after.vertices.find(h=>h.vertex===v.vertex).position)<.001);
  assert(after.vertices.some(h=>Math.abs(dist(h.position,mid)-.5)<.001));
  const topology=await run('block_topology',{target});
  assert.equal(topology.badFaces+topology.boundaryEdges+topology.nonManifoldEdges,0);
  await run('model_rebuild',{target:model});
  console.log('PASS circular arch, endpoints, manifold rebuild and degenerate input rejection');
}finally{m.close()}
