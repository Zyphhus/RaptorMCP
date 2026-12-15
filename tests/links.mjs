import assert from 'node:assert/strict';
import {client} from './client.mjs';
const [project,scene]=process.argv.slice(2);
assert(project&&scene?.startsWith('unsaved-'));
const m=await client();
async function run(name,args={}){
  const edit=!m.tools.find(t=>t.name===name).annotations.readOnlyHint;
  const data=await m.call(name,{project,...(edit?{scene}:{}),args});
  assert.equal(data.context.scene,scene);
  return data.result;
}
try{
  assert.equal((await run('level_inspect')).total,0);
  const {target,model}=await run('block_create',{position:[100,1,0]});
  const links=id=>run('block_links',{target:id});
  const unique=id=>run('block_make_unique',{target:id});
  const before=await links(target);
  assert.equal(before.count,0);
  await assert.rejects(unique(target));
  await assert.rejects(run('block_linked_copy',{target,revision:before.revision+1}));
  await assert.rejects(run('block_linked_copy',{target,delta:[0,0,0]}));
  await assert.rejects(run('batch',{steps:[
    {tool:'block_linked_copy',args:{target,delta:[2,0,0]}},
    {tool:'block_linked_copy',args:{target,delta:[0,0,0]}}
  ]}));
  assert.deepEqual(await links(target),before);
  console.log('PASS link revision, placement and batch rollback');
  const copy=await run('block_linked_copy',{target,name:'North',delta:[0,0,3]});
  assert(copy.linked && copy.count===2 && copy.root===model && copy.group);
  assert.equal((await links(target)).group,copy.group);
  assert.deepEqual(copy.members.find(x=>x.target===copy.target).position,[100,1,3]);
  const third=await run('block_linked_copy',{target:copy.target,position:[95,1,3]});
  assert.equal(third.count,3);
  assert.equal(third.group,copy.group);
  assert.deepEqual((await run('block_geometry',{target:third.target})).vertices,(await run('block_geometry',{target})).vertices);
  await assert.rejects(run('block_transform',{target,delta:[1,0,0]}),/unique/i);
  console.log('PASS native linked copies, model ownership and edit guard');
  assert.deepEqual((await unique(copy.target)).released,[copy.target]);
  assert.equal((await links(target)).count,2);
  const pair=await links(target);
  await assert.rejects(run('batch',{steps:[
    {tool:'block_make_unique',args:{target}},
    {tool:'block_make_unique',args:{target}}
  ]}));
  assert.deepEqual(await links(target),pair);
  await run('block_transform',{target:copy.target,delta:[0,1,0]});
  assert.deepEqual((await unique(target)).released.sort(),[target,third.target].sort());
  for(const id of [target,copy.target,third.target]) assert.equal((await links(id)).count,0);
  console.log('PASS independent movement and final pair release');
}finally{m.close();}
