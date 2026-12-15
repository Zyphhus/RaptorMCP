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

  const args={position:[100,0,0],storeys:3,style:'mixed'};
  const plan=await run('building_plan',args);
  assert(plan.clear&&plan.furniture===18);
  assert.deepEqual(await run('building_plan',plan.specification),plan);
  const request={...args,token:plan.token};
  await assert.rejects(run('building_build',{...request,storeys:2}),/changed/);
  await assert.rejects(run('building_plan',{...args,storeys:6}));
  const result=await run('building_build',request);
  assert.equal(result.blocks.length,plan.expectedBlocks);
  assert(result.check.clear && result.check.treads===32);
  assert(!(await run('building_plan',args)).clear);
  await assert.rejects(run('building_build',request),/Occupied/);
  console.log('PASS multi-storey preview, mixed furnishing, stair support and overlap guard');
  await run('block_create',{position:[104.5,2.5,-.2],size:[.7,1,.5]});
  assert(!(await run('building_verify',args)).clear);
  console.log('PASS obstruction on stair flight');
  const position=[150,0,0];
  const zone={position,style:'lounge'};
  assert(!(await run('furnish_plan',zone)).clear);
  await run('block_create',{position:[150,-.5,0],size:[9,1,9]});
  const interior=await run('furnish_plan',zone);
  assert(interior.clear);
  const furnished=await run('furnish_build',{...zone,token:interior.token});
  assert.equal(furnished.furniture,6);
  assert(!(await run('furnish_plan',zone)).clear);
  console.log('PASS unsupported and occupied zone guards and automatic lounge');
}finally{m.close()}
