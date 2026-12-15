import {client} from './client.mjs';
import assert from 'node:assert/strict';
const [project,scene]=process.argv.slice(2);
assert(project&&scene?.startsWith('unsaved-'));
const m=await client();
async function call(name,args={}){
  const write=!m.tools.find(t=>t.name===name).annotations.readOnlyHint;
  const data=await m.call(name,{project,...(write?{scene}:{}),args});
  assert.equal(data.context.scene,scene);
  return data.result;
}
try{
  assert.equal((await call('level_inspect')).total,0);
  const args={position:[100,0,0],storeys:2,footprint:'U',style:'mixed',basement:true,roofAccess:true};
  const plan=await call('architecture_plan',args);
  assert(plan.clear && plan.furniture===18);
  assert.deepEqual(plan,await call('architecture_plan',plan.specification));
  assert.equal(plan.spawn[1],0);
  const request={...plan.specification,token:plan.token};
  await assert.rejects(call('architecture_build',{...request,basement:false}),/changed/);
  await assert.rejects(call('architecture_plan',{...args,storeys:7}));
  await assert.rejects(call('architecture_plan',{...args,footprint:'X'}));
  await call('block_create',{position:[90,1,0]});
  const built=await call('architecture_build',request);
  assert.equal(built.blocks.length,plan.expectedBlocks);
  assert(built.check.clear && built.check.treads===48 && built.check.wings===2 && built.check.roofAccess && built.check.basement);
  assert(!(await call('architecture_plan',args)).clear);
  console.log('PASS courtyard, basement, two connected wings and accessible roof');
  await call('block_create',{position:[93.9,1,-4.2],size:[1,2,2]});
  const blocked=await call('architecture_verify',args);
  assert(!blocked.clear && blocked.wing);
  console.log('PASS blocked wing doorway detected');
  const single={position:[160,0,0],storeys:1,style:'empty',footprint:'L'};
  const l=await call('architecture_plan',single);
  const b=await call('architecture_build',{...single,token:l.token});
  assert(b.check.clear && b.check.wings===1 && b.check.treads===0 && !b.check.basement && !b.check.roofAccess);
  await call('block_create',{position:[210,-2,0]});
  const test={...single,position:[210,0,0]};
  assert((await call('architecture_plan',test)).clear);
  assert(!(await call('architecture_plan',{...test,basement:true})).clear);
  console.log('PASS single-storey L plan and below-grade collision guard');
}finally{m.close();}
