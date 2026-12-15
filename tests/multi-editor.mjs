// Read-only project selection checks. Requires two QA projects with different block counts.
import {client} from './client.mjs';
import assert from 'node:assert/strict';
import path from 'node:path';
const projects=process.argv.slice(2);
assert.equal(projects.length,2);
assert(projects.every(p=>path.isAbsolute(p)&&/^RaptorMcpQA/.test(path.basename(p))));
const m=await client();
try{
 const open=await m.call('projects',{});
 assert(projects.every(p=>open.some(i=>i.project===p)));
 await assert.rejects(m.call('catalog',{}),/exactly one open project/);
 console.log('PASS ambiguous project rejected');
 const totals=new Map();
 for(const p of projects){
   const {context}=await m.call('catalog',{project:p});
   assert.equal(context.project,p);assert.equal(context.scene,'Assets/QA.unity');
   const inv=await m.call('level_inspect',{project:p,args:{kind:'block',limit:1}});
   totals.set(p,inv.result.total);
 }
 assert.notEqual(totals.get(projects[0]),totals.get(projects[1]));
 for(let i=0;i<6;i++){
   const p=projects[i%2];
   const inv=await m.call('level_inspect',{project:p.replaceAll('\\','/'),args:{kind:'block',limit:1}});
   assert.equal(inv.context.project,p);
   assert.equal(inv.result.total,totals.get(p));
 }
 console.log('PASS alternating reads with identical scene paths and distinct projects');
}finally{m.close()}
