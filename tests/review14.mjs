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

 const box=(position,size)=>run('entity_box',{position,size});
 await box([60,-.5,0],[20,1,16]);
 await box([60,2,0],[.4,4,2]);
 await box([60,2,0],[.4,4,2]);
 const path=[[55,0,0],[65,0,0],[65,0,3]];
 const d=await run('level_connections',{points:path});
 assert(d.connected&&d.detours===1);
 assert(!(await run('level_connections',{points:path,margin:0})).connected);
 const doorway={from:[59,0,0],to:[61,0,0],width:4};
 const cross=await run('passage_check',doorway);
 assert(!cross.centerClear && cross.passable);
 assert(!(await run('passage_check',{...doorway,width:1})).passable);
 console.log('PASS detour, blocked shortcut and lateral clearance');
 await run('light_create',{type:'point',position:[65,2,0]});
 const cost=await run('level_cost',{triangleBudget:10,shadowBudget:0});
 assert(cost.triangles>=36 && cost.overTriangleBudget && cost.realtimeOrMixedLights>0);
 assert(cost.findings.some(f=>f.issue==='same mesh and transform'));
 console.log('PASS cost budget and duplicate mesh locations');
 const review=await m.request('tools/call',{name:'level_review',arguments:{project,args:{width:640,height:480}}});
 assert(!review.isError,review.content[0].text);
 const info=JSON.parse(review.content[0].text).result;
 assert.equal(info.panels.length,4);
 assert(info.panels.every(p=>p.meanLuma>=0&&p.contrast>=0));
 assert.equal(info.cost.triangles,cost.triangles);
 assert.equal(review.content[1].mimeType,'image/png');
 assert.equal(Buffer.from(review.content[1].data,'base64').readUInt32BE(16),640);
 await assert.rejects(run('query_batch',{steps:[{tool:'level_review'}]}));
 console.log('PASS multi-view review with pixel measurements');
} finally{m.close()}
