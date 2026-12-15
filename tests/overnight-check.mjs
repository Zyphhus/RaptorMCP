// One fresh MCP client per phase, always targeting the disposable QA project.
import {client} from './client.mjs';
import fs from 'node:fs';
import path from 'node:path';
import assert from 'node:assert/strict';
const [project,sceneKey,phase]=process.argv.slice(2);
assert.equal(sceneKey,'Assets/QA.unity');
assert(/^RaptorMcpQAOvernight-\d+$/.test(path.basename(project)));
assert.equal(fs.readFileSync(path.join(project,'.raptor-overnight'),'utf8').trim(),'disposable-qa-only');
const scene='Assets/QA.unity';
const m=await client();
const call=async(name,args={})=>{
 const t=m.tools.find(t=>t.name===name);
 const data=await m.call(name,{project,args,...(t.annotations.readOnlyHint?{}:{scene})});
 assert.equal(data.context.scene,scene);
 assert(!data.context.playing);
 return data.result;
};
try{
 const {context}=await m.call('catalog',{project});
 assert.equal(context.scene,scene);assert(!context.playing);
 const first=async()=> (await call('level_inspect',{kind:'block',limit:1})).items[0];
 if(phase==='spawn'){
   await call('spawn_set',{position:[0,1,0],snapToGround:true});
 }else if(phase==='undo'){
   const {id:target,position}=await first();
   await call('block_transform',{target,delta:[0,.25,0]});
   const changed=(await first()).position;
   assert(Math.abs(changed[1]-position[1]-.25)<1e-5);
   for(const action of ['undo','redo','undo']){
     await call('suite_history',{action,confirm:true});
     assert.deepEqual((await first()).position,action==='undo'?position:changed);
   }
 }else if(phase==='verify'){
   const specs=Array.from({length:8},(_,i)=>({style:['branching','compact','linear'][i%3],seed:42+i,rooms:20,loops:2,ceiling:true,position:[400+650*(i%4),0,400+650*Math.floor(i/4)]}));
   const results=(await call('query_batch',{steps:[...specs.map(args=>({tool:'layout_verify',args})),{tool:'level_inspect',args:{kind:'block',limit:1}},{tool:'level_cost',args:{limit:1}}]})).map(x=>x.result);
   assert(results.slice(0,8).every(r=>r.clear&&r.reachableRooms===20));
   assert.equal(results[8].total,1914);
   assert.equal(results[9].triangles,23112);
 }else throw Error('Unknown phase');
 const valid=await call('level_validate');
 assert.equal(valid.issueCount,0,JSON.stringify(valid.issues.slice(0,4)));
 assert.equal(valid.activeMarkers,1);
 console.log('PASS',phase,'validation clean');
}finally{m.close()}
