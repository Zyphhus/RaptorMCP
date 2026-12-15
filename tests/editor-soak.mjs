// Run only on a disposable saved QA map from large-map.mjs. Makes in-memory edits.
import {client} from './client.mjs';
import assert from 'node:assert/strict';
import path from 'node:path';
const [project,scene,repeats='10']=process.argv.slice(2);
assert(project && path.isAbsolute(project) && /^RaptorMcpQA/.test(path.basename(project)));
assert.equal(scene,'Assets/QA.unity');
assert(Number.isInteger(+repeats)&&+repeats>=1&&+repeats<=100);
const m=await client();
const start=Date.now();
async function run(name,args={}) {
  const write=!m.tools.find(t=>t.name===name).annotations.readOnlyHint;
  const data=await m.call(name,{project,args,...(write?{scene}:{})});
  assert.equal(data.context.scene,scene);
  assert(!data.context.playing);
  return data.result;
}
const step=(tool,args)=>({tool,args});
const query=async steps=>(await run('query_batch',{steps})).map(x=>x.result);
try{
 const {context}=await m.call('catalog',{project});
 assert.equal(context.scene,scene);assert(!context.playing);
 const filter={kind:'block',limit:1};
 const base=await run('level_inspect',filter);
 assert(base.total>100);
 const target=base.items[0].id;
 const position=base.items[0].position;
 let previous=position,maxDrift=0;
 const check=[step('level_inspect',filter),step('block_geometry',{target}),step('level_cost',{limit:1}),step('level_validate',{})];
 const [,geometry,cost,valid]=await query(check);
 const move=delta=>step('block_transform',{target,delta:[0,delta,0]});
 for(let i=0;i<+repeats;i++){
   const t=Date.now();
   await assert.rejects(run('batch',{steps:[move(.25),step('block_transform',{target:'/MissingFixtureBlock',delta:[0,1,0]})]}),/target|found|match|object/i);
   const [rolled]=await query([check[0]]);
   assert.deepEqual(rolled.items[0].position,previous);
   const changes=await run('batch',{steps:[move(.25),move(-.25)]});
   assert(Math.abs(changes[0].result.position[1]-position[1]-.25)<.001);
   const [inv,g,stats,issues]=await query(check);
   assert.equal(inv.total,base.total);
   assert.equal(inv.items[0].id,target);
   previous=inv.items[0].position;
   maxDrift=Math.max(maxDrift,...previous.map((v,i)=>Math.abs(v-position[i])));
   assert(maxDrift<=1e-6,"Net movement exceeded one micrometre");
   assert.deepEqual(g.vertices,geometry.vertices);
   assert.equal(stats.triangles,cost.triangles);
   assert.equal(issues.issueCount,valid.issueCount);
   console.log('PASS round',i+1,'blocks',inv.total,'triangles',stats.triangles,'ms',Date.now()-t,'elapsed',Date.now()-start,'maxDrift',maxDrift);
 }
}finally{m.close()}
