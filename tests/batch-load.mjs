import {client} from './client.mjs';
import assert from 'node:assert/strict';
const [project,scene]=process.argv.slice(2);
assert(project && scene?.startsWith('unsaved-'));
const m=await client();
const go=async(name,args)=> (await m.call(name,{project,args,...(name==='batch'?{scene}:{})})).result;
try{
 const inv=()=>go('level_inspect',{limit:500});
 assert.equal((await inv()).total,0);
 const blocks=Array.from({length:32},(_,i)=>({tool:'block_create',args:{position:[3*i,1,0]}}));
 await assert.rejects(go('batch',{steps:[...blocks,blocks[0]]}),/size/i);
 for(let j=0;j<10;j++){
   const steps=blocks.map(({tool,args})=>({tool,args:{position:[args.position[0],1,j*3]}}));
   const created=await go('batch',{steps});
   assert.equal(created.length,32);
   const before=await inv();
   const edits=created.map(({result})=>({tool:'block_transform',args:{target:result.target,delta:[0,2,0]}}));
   const q=created.slice(0,12).map(({result})=>({tool:'block_geometry',args:{target:result.target}}));
   const old=await go('query_batch',{steps:q});
   assert.equal(old.length,12);
   edits[31].args.target='/does-not-exist';
   await assert.rejects(go('batch',{steps:edits}),/target|found|match|object/i);
   assert.deepEqual(await inv(),before);
   const after=await go('query_batch',{steps:q});
   assert.deepEqual(after,old);
 }
 assert((await inv()).total>=320);
 console.log('PASS 320 blocks, ten 32-step failed edits with rollback and 240 geometry reads');
}finally{m.close()}
