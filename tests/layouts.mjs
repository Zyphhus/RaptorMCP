import {writeFileSync} from 'node:fs';
import {client} from './client.mjs';
import assert from 'node:assert/strict';
const [project,scene]=process.argv.slice(2);
assert(project&&scene?.startsWith('unsaved-'));
const m=await client();
async function run(name,args={}){
  const edit=!m.tools.find(t=>t.name===name).annotations.readOnlyHint;
  const data=await m.call(name,{project,...(edit?{scene}:{}),args});
  assert.equal(data.context.scene,scene);
  return data.result;
}
const edit=(tool,args)=>({tool,args});
const batch=steps=>run('batch',{steps});
async function test(label,f){
  try{await f(); console.log('PASS',label);}
  catch(e){console.error('FAIL',label,e.message.slice(0,450));process.exitCode=1;}
}
try{
  assert.equal((await run('level_inspect')).total,0);
  const query=async steps=>(await run('query_batch',{steps})).map(x=>x.result);
  const [prefix,floorMaterial,wallMaterial]=process.argv.slice(4);
  const configs=['branching','compact','linear'].map((style,i)=>({
    style,seed:42,rooms:i===2?4:9,loops:2,ceiling:i===2,position:[100+200*i,0,0]}));
  const plans=await query([...configs,configs[0]].map(a=>edit('layout_plan',a)));
  assert.deepEqual(plans[0],plans.pop());
  assert.deepEqual(plans[0],await run('layout_plan',plans[0].specification));
  console.log('PASS repeatable plan');
  await assert.rejects(run('layout_build',{...configs[0],seed:17,token:plans[0].token}),/changed/);
  assert.equal((await run('level_inspect')).total,0);
  const reports=[];
  for(const [i,a] of configs.entries()){
    const plan=plans[i];
    assert.equal(plan.clear,true);
    const build={...a,token:plan.token,...(floorMaterial?{floorMaterial}:{}),...(wallMaterial?{wallMaterial}:{})};
    const result=await run('layout_build',build);
    const target=result.model;
    assert.equal(result.blocks.length,plan.expectedBlocks);
    const [check,route,occupied]=await query(['layout_verify','layout_route','layout_plan'].map(k=>edit(k,a)));
    assert(check.clear);assert.equal(check.reachableRooms,a.rooms);
    assert.equal(route.rooms[0],0);assert.equal(route.endRoom,plan.goal);assert.equal(occupied.clear,false);
    assert.equal((await run('level_walk',{points:route.points})).clear,true);
    console.log('PASS',a.style,JSON.stringify({blocks:result.blocks.length,check,route:route.rooms}));
    reports.push({plan,route,check});
    if(prefix)writeFileSync(prefix+'.json',JSON.stringify(reports,null,2));
    if(i===0){
      await assert.rejects(run('layout_build',build),/intersect/);
      if(prefix){
        const r=await m.request('tools/call',{name:'level_preview',arguments:{project,args:{target,width:1024,height:768,view:'iso'}}});
        assert(!r.isError,r.content[0].text);writeFileSync(prefix+'.png',Buffer.from(r.content[1].data,'base64'));
      }
      const [left,right]=plan.links[0].map(j=>plan.rooms[j].center);
      const position=left.map((x,j)=>(x+right[j])/2);position[1]+=1;
      await run('block_create',{position,size:[3,2,3]});
      const blocked=await run('layout_verify',a);
      assert(!blocked.clear&&blocked.failures.some(f=>f.link===0));
      console.log('PASS detects deliberately blocked passage');
    }
  }
  const empty=await run('level_validate');console.log('Before spawn',JSON.stringify(empty.issues));assert.deepEqual(empty.issues.map(x=>x.code),['no_active_reference']);
  const spawn=await run('spawn_set',{...plans[0].spawn,snapToGround:true});
  assert.equal(spawn.count,1);assert(spawn.markers[0].ground);
  const v=await run('level_validate');console.log('After spawn',JSON.stringify(v));assert.equal(v.issueCount,0);
} finally {m.close();}

