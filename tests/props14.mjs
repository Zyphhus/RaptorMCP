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

 const path=process.argv[4];assert(path,'Supply a static 1m test cube prefab path');
 const position=[100,0,50];
 const spec={path,position,count:4,width:8,length:10};
 const plan=()=>run('props_plan',spec);
 assert(!(await plan()).clear);
 await run('block_create',{position:[100,-.5,50],size:[9,1,11]});
 const first=await plan();
 assert(first.clear,JSON.stringify(first));
 assert.deepEqual(first,await run('props_plan',first.specification));
 assert(first.items.every(i=>Math.abs(i.foot[0]-position[0])>first.size[0]*.5+.7));
 const build=(token)=>run('props_build',{...spec,token});
 const [x,y,z]=first.items[0].foot;
 await run('block_create',{position:[x,.5,z],size:[1,1,1]});
 await assert.rejects(build(first.token));
 const second=await plan();
 assert(second.clear && second.occupied>0 && second.token!==first.token,JSON.stringify(second));
 console.log('PASS floor support, reserved aisle and occupied slot fallback');
 const before=await run('level_inspect');
 const token=second.token;
 await assert.rejects(run('batch',{steps:[
   {tool:'props_build',args:{...spec,token}},
   {tool:'block_transform',args:{target:'missing',delta:[1,0,0]}}
 ]}),/Step 1/);
 assert.deepEqual(await run('level_inspect'),before);
 const built=await build(token);
 assert.equal(built.instances.length,4);
 assert(built.aisle);
 await assert.rejects(build(token));
 console.log('PASS linked placement, rollback and stale placement refusal');
 await run('block_create',{position:[100,1,50],size:[1,2,1]});
 assert(!(await plan()).aisle);
 console.log('PASS obstructed central route refusal');
}finally{m.close()}
