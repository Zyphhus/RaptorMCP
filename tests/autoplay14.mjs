// Run last in the QA09 disposable Play scene. Sends real virtual keyboard input.
import assert from 'node:assert/strict';
import {client} from './client.mjs';
const [project,scene]=process.argv.slice(2);
assert(project&&scene==='Assets/QA.unity');
const m=await client();
async function run(name,args={}){
  const write=!m.tools.find(t=>t.name===name).annotations.readOnlyHint;
  const data=await m.call(name,{project,...(write?{scene}:{}),args});
  assert.equal(data.context.scene,scene);assert(data.context.playing);
  return data.result;
}
let started=false;
async function follow(args){
  await run('play_route',args);
  started=true;
  const end=Date.now()+25000;
  while(Date.now()<end){
    await new Promise(r=>setTimeout(r,250));
    const s=await run('play_route_status');
    if(!s.running){started=false;console.log('Route',JSON.stringify(s));return s;}
  }
  throw Error('Timeout');
}
try{
  assert.equal((await run('play_player')).path,'/QA Walker');
  const points=[[-2,0,3],[-2,0,-1],[2,0,-1],[2,0,2]];
  await assert.rejects(run('play_route',{points,jumpAt:4}));
  const route=await follow({points,jumpAt:2,seconds:12});
  assert(route.passed && route.reached===4 && route.jumps>=1 && route.landings>=1);
  assert((await run('play_check',{grounded:true,minJumps:1,minLandings:1})).passed);
  console.log('PASS controller feedback, corners, jump and landing');
  const blocked=await follow({points:[[2,0,3],[2,0,7]],seconds:10,autoJump:true});
  assert(!blocked.passed && blocked.reason==='stuck' && blocked.jumpAttempts===1);
  assert(blocked.position[2]<4.6);
  assert(!(await run('play_check',{minDistance:0})).passed);
  assert(!(await run('play_input_status')).running);
  console.log('PASS wall, recovery jump, stuck detection and input release');
  await run('play_route',{points:[[2,0,7],[2,0,8]],seconds:30,stuckSeconds:5,autoJump:true});
  started=true;
  await run('play_cancel');
  started=false;
  const cancelled=await run('play_route_status');
  assert(!cancelled.running && !cancelled.passed && cancelled.reason==='cancelled');
  console.log('PASS route cancellation');
}finally{
  if(started)await run('play_cancel').catch(()=>{});
  m.close();
}

