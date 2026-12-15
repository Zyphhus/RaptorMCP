// Dedicated disposable QA project. Leaves the generated level in memory.
import {client} from './client.mjs';
import assert from 'node:assert/strict';
import path from 'node:path';
const [project,scene,count='8']=process.argv.slice(2);
assert(project && path.isAbsolute(project) && /^RaptorMcpQA/.test(path.basename(project)));
assert.equal(scene,'Assets/QA.unity');
assert(Number.isInteger(+count)&&+count>=1&&+count<=12);
const m=await client();
async function run(name,args={}) {
  const tool=m.tools.find(t=>t.name===name);
  const data=await m.call(name,{project,...(tool.annotations.readOnlyHint?{}:{scene}),args});
  assert.equal(data.context.scene,scene);
  assert(!data.context.playing);
  return data.result;
}
try{
 const {context}=await m.call('catalog',{project});
 assert.equal(context.scene,scene);
 assert.equal(context.playing,false);
 assert.equal(context.toolCount,240);
 assert.equal((await run('level_inspect',{kind:'block'})).total,0,'Start with a block-free scene');
 const step=(tool,args)=>({tool,args});
 const specs=Array.from({length:+count},(_,i)=>({style:['branching','compact','linear'][i%3],seed:42+i,rooms:20,loops:2,ceiling:true,position:[400+650*(i%4),0,400+650*Math.floor(i/4)]}));
 const plans=await run('query_batch',{steps:specs.map(a=>step('layout_plan',a))});
 let total=0;
 for(const [i,a] of specs.entries()){
   const plan=plans[i].result;
   assert(plan.clear);
   const t=Date.now();
   const built=await run('layout_build',{...a,token:plan.token});
   assert.equal(built.blocks.length,plan.expectedBlocks);
   total+=built.blocks.length;
   const data=await run('query_batch',{steps:[step('layout_verify',a),step('layout_route',a),step('level_inspect',{kind:'block',limit:1})]});
   const [verify,route,inventory]=data.map(x=>x.result);
   assert(verify.clear && verify.reachableRooms===20);
   assert.equal(route.endRoom,plan.goal);
   assert.equal(inventory.total,total);
   console.log('PASS district',i+1,a.style,'rooms',verify.reachableRooms,'blocks',total,'ms',Date.now()-t);
 }
 const ids=new Set();
 for(let offset=0;offset<total;offset+=500){
  const page=await run('level_inspect',{kind:'block',limit:500,offset});
  assert.equal(page.total,total);
  assert.equal(page.items.length,Math.min(500,total-offset));
  for(const item of page.items)ids.add(item.id);
 }
 assert.equal(ids.size,total);
 console.log('PASS unique inventory',total);
 const cost=await run('level_cost',{limit:5});
 console.log('COST',cost.renderers,cost.triangles,cost.findingCount);
 const valid=await run('level_validate');
 console.log('VALIDATION',valid.issueCount,JSON.stringify(valid.issues.slice(0,3)));
 assert(valid.issues.every(i=>i.code==='no_active_reference'));
}finally{m.close()}
