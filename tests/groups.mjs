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
  const steps=[0,1,2,3].map(i=>({tool:'block_create',args:{
    name:'Member'+i,position:[10+i*4,2,1],rotation:[0,30*i,0],...(i===1||i===2?{target:'$0.model'}:{})
  }}));
  const [a,b,c,d]=(await run('batch',{steps})).map(x=>x.result);
  const pair={name:'Pair',members:[b.target,a.target]};
  const bounds=async()=> (await run('query_batch',{steps:[a,b,c].map(({target})=>({tool:'object_bounds',args:{target}}))})).map(x=>x.result);
  const baseline=await bounds();
  const checkBounds=async()=>{
    const now=await bounds();
    baseline.forEach((obj,i)=>{
      for(const key of ['min','max'])obj[key].forEach((v,j)=>assert(Math.abs(v-now[i][key][j])<.0001));
    });
  };
  await assert.rejects(run('group_create',{...pair,name:'a/b'}));
  await assert.rejects(run('group_create',{...pair,members:[a.target,a.target]}));
  await assert.rejects(run('group_create',{...pair,members:[a.target,d.target]}));
  await assert.rejects(run('group_ungroup',{target:a.target}));
  const first=await run('group_create',pair);
  assert.equal(first.model,a.model);
  assert.equal(first.parent,a.model);
  assert.equal(first.name,pair.name);
  assert.deepEqual(first.members,[a.target,b.target]);
  assert.deepEqual(await run('group_inspect',{target:first.target}),first);
  await checkBounds();
  console.log('PASS grouping, guards, original order and rotated world bounds');
  await assert.rejects(run('group_create',{name:'Invalid',members:[first.target,a.target]}));
  const outer=await run('group_create',{name:'Outer',members:[c.target,first.target]});
  assert.deepEqual(outer.members,[first.target,c.target]);
  await checkBounds();
  const promoted=await run('group_ungroup',{target:outer.target});
  assert.deepEqual(promoted.members,outer.members);
  await assert.rejects(run('group_inspect',{target:outer.target}));
  assert.deepEqual(await run('group_inspect',{target:first.target}),first);
  await run('group_ungroup',{target:first.target});
  await checkBounds();
  console.log('PASS nested group promotion and world transforms');
  const before=await run('level_inspect');
  await assert.rejects(run('batch',{steps:[
    {tool:'group_create',args:pair},
    {tool:'group_ungroup',args:{target:c.target}}
  ]}),/Step 1/);
  assert.deepEqual(await run('level_inspect'),before);
  await checkBounds();
  console.log('PASS group transaction rollback');
}finally{m.close();}
