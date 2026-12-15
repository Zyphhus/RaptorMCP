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

  const steps=[
    {tool:'block_create',args:{position:[10.25,2.3,-3.25],rotation:[0,90,0]}},
    {tool:'block_create',args:{target:'$0.model',position:[14,1,1]}},
    {tool:'block_snap',args:{target:'$0.target',spacing:.5,axes:'xz'}},
    {tool:'group_create',args:{name:'Snapped',members:['$0.target','$1.target']}}
  ];
  const [a,b,s,g]=(await run('batch',{steps})).map(x=>x.result);
  assert(s.moved && s.position[0]===10.5 && s.position[2]===-3.5);
  assert(Math.abs(s.position[1]-2.3)<.0001);
  assert.deepEqual(g.members,[a.target,b.target]);
  console.log('PASS grouped placeholders, negative grid ties and axis locks');
  const target=a.target;
  const anchor={target,vertex:0,reference:b.target,referenceVertex:1};
  const preview=await run('block_snap_preview',anchor);
  assert(!preview.moved);
  const out=await run('block_snap',anchor);
  assert(out.moved);assert.deepEqual(preview.delta,out.delta);
  const check=await run('block_snap_preview',anchor);
  assert(check.delta.every(x=>Math.abs(x)<.00001));
  assert((await run('block_snap_preview',{target})).spacing>0);
  await assert.rejects(run('block_snap',{...anchor,referenceRevision:-1}));
  await assert.rejects(run('block_snap',{...anchor,spacing:1}));
  await assert.rejects(run('block_snap',{...anchor,reference:target}));
  await assert.rejects(run('block_snap',{target,axes:'xx'}));
  await assert.rejects(run('block_snap',{target,vertex:9999}));
  console.log('PASS rotated vertex matching, preview and stale guards');
  const point=[15,4,2];
  const result=await run('block_snap',{target,point});
  assert.deepEqual(result.position,point);
  const original=await run('block_snap_preview',{target,point});
  await assert.rejects(run('batch',{steps:[
    {tool:'block_snap',args:{target,reference:b.target}},
    {tool:'block_snap',args:{target,axes:'bad'}}
  ]}));
  assert.deepEqual(await run('block_snap_preview',{target,point}),original);
  console.log('PASS point placement and movement rollback');
}finally{m.close()}
