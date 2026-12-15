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
  const create={position:[20,1,3],rotation:[0,40,0],size:[2,3,2]};
  if(process.argv[4])create.material=process.argv[4];
  const {target,model}=await run('block_create',create);
  const read=target=>run('block_geometry',{target});
  const source=await read(target);
  const f=source.faces[0];
  const args={target,face:f.face,revision:source.revision};
  await assert.rejects(run('face_extract',{...args,revision:source.revision+1}));
  await assert.rejects(run('face_extract',{...args,name:'bad/name'}));
  const check=async r=>{
    assert.equal(r.model,model);
    assert.notEqual(r.target,target);
    const patch=await read(r.target);
    assert.equal(patch.faces.length,1);
    const face=patch.faces[0];
    assert.deepEqual(face.center,f.center);
    assert.deepEqual(face.normal,f.normal);
    assert.equal(face.material,f.material);
    const byPos=(mesh,face)=>face.vertices.map((id,i)=>JSON.stringify([mesh.vertices.find(v=>v.vertex===id).position,face.uv[i]])).sort();
    assert.deepEqual(byPos(patch,face),byPos(source,f));
    assert.equal((await run('block_topology',{target:r.target})).boundaryEdges,4);
    await run('block_transform',{target:r.target,delta:[0,5,0]});
  };
  const cloned=await run('face_extract',args);
  assert.equal(cloned.detached,false);
  await check(cloned);
  assert.deepEqual(await read(target),source);
  console.log('PASS face copy, UV and material retention and independent transform');
  const detached=await run('face_extract',{...args,detach:true});
  assert(detached.detached);
  await check(detached);
  assert.equal((await read(target)).faces.length,5);
  assert.equal((await run('block_topology',{target})).boundaryEdges,4);
  await run('model_rebuild',{target:model});
  console.log('PASS detached sibling and opened original');
}finally{m.close();}
