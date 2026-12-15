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
  const read=()=>run('block_geometry',{target});
  const topo=()=>run('block_topology',{target});
  const first=await read(), face=first.faces[0].face;
  const edge=first.faces[0].vertices.slice(0,2);
  await assert.rejects(run('hole_fill',{target,edge}));
  await assert.rejects(run('edge_normals',{target,edge,mode:'invalid'}));
  for(const mode of ['soft','hard','default']){
    const r=await run('edge_normals',{target,edge,mode});
    assert.equal(r.faceCount,6);
  }
  console.log('PASS normals modes and closed boundary guard');
  const hidden=await run('face_hide',{target,face});
  assert.deepEqual(hidden.hidden,[face]);
  await assert.rejects(run('face_open',{target,face}),/Unhide/);
  assert.deepEqual((await run('face_unhide_all',{target})).hidden,[]);
  console.log('PASS hidden-face flags and edit protection');
  const moving=first.faces.find(f=>f.face!==face && edge.every(i=>f.vertices.includes(i)));
  await run('face_uv',{target,face:moving.face,offset:[1,2]});
  await run('uv_weld',{target,face,edge});
  const result=await read();
  for(const i of edge){
    const uv=id=>{const f=result.faces.find(x=>x.face===id);return f.uv[f.vertices.indexOf(i)];};
    const p=uv(face),q=uv(moving.face);
    assert(Math.hypot(p[0]-q[0],p[1]-q[1])<1e-5);
  }
  console.log('PASS UV weld matches both seam endpoints');
  const open=async()=>{
    const f=(await read()).faces[0];
    await run('face_open',{target,face:f.face});
    assert.equal((await topo()).boundaryEdges,4);
    return f.vertices;
  };
  const hole=await open();
  await run('hole_fill',{target,edge:hole.slice(0,2)});
  assert.equal((await topo()).boundaryEdges,0);
  console.log('PASS face opening and boundary fill');
  const rim=await open();
  await run('edge_bridge',{target,edge:rim.slice(0,2),vertices:rim.slice(2,4)});
  assert.equal((await topo()).boundaryEdges,0);
  console.log('PASS bridge between open edges');
  const current=await read();
  await run('edge_collapse',{target,edge:current.faces[0].vertices.slice(0,2),revision:current.revision});
  const end=await topo();
  assert.equal(end.vertices,7);
  assert.equal(end.boundaryEdges,0);
  assert.equal(end.badFaces,0);
  await run('model_rebuild',{target:model});
  console.log('PASS connected vertex merge and rebuild');
}finally{m.close();}
