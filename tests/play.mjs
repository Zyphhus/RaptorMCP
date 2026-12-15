// Run only in a dedicated Play Mode test scene matching README.md.
// Sends a use tap, movement and jump input to the running game.
import assert from 'node:assert/strict';
import {client} from './client.mjs';
import {writeFileSync} from 'node:fs';
const [project,scene,output]=process.argv.slice(2);
assert(project&&scene,'Supply the test project and exact running scene key.');
const m=await client();
async function run(name,args={}){
  const write=!m.tools.find(t=>t.name===name).annotations.readOnlyHint;
  const data=await m.call(name,{project,...(write?{scene}:{}),args});
  assert.equal(data.context.scene,scene);assert(data.context.playing);
  return data.result;
}
const keys=(seconds,...keys)=>({seconds,keys});
let started=false;
try{
  const {context}=await m.call('catalog',{project});
  assert(context.playing&&context.scene===scene);
  const player=await run('play_player');
  assert.equal(player.path,'/QA Walker');assert(player.grounded);
  const initial=await run('play_logic');
  assert(initial.localReady);
  assert(initial.objects.items.some(x=>x.name==='Mover Switch'&&x.isOn===false));
  await assert.rejects(run('block_create',{position:[0,0,0]}),/Edit Mode/);
  await assert.rejects(run('play_input',{sequence:[keys(.2,'Unknown')]}),/Unsupported/);
  assert((await run('play_use')).used);
  const sequence=[keys(.34,'D'),keys(.25,'W'),keys(.16,'W','Space'),keys(1.4,'W'),keys(.25)];
  await run('play_test',{sequence});started=true;
  await new Promise(r=>setTimeout(r,3200));
  const report=await run('play_report');
  const status=await run('play_input_status');
  const result=await run('play_check',{minDistance:5,maxDistance:8,minJumps:1,minLandings:1,minRise:1.25,maxDrop:.1,grounded:true});
  const logic=await run('play_logic');
  if(output)writeFileSync(output,JSON.stringify({player,sequence,report,status,result,logic},null,2));
  console.log('Observed',result.observed,'blocked seconds',report.blockedSeconds);
  assert.equal(status.reason,'completed');assert(result.passed);
  assert(report.blockedSeconds>.15);assert(report.position[2]<4.6);
  assert(logic.objects.items.some(x=>x.isOn===true));
  assert(logic.objects.items.some(x=>x.occupied===true));
  assert(logic.objects.items.some(x=>x.moving===false&&Math.abs(x.position[0]-8)<.01));
  assert(logic.objects.items.some(x=>x.moving===false&&Math.abs(x.position[1]-2.25)<.01));
  assert.equal((await run('play_check',{minJumps:99})).passed,false);
  console.log('PASS actual movement, wall, switch, door, trigger and lift');
  assert((await run('play_record',{seconds:30})).recording);
  assert((await run('play_input',{sequence:[keys(25)]})).running);
  assert.equal((await run('play_input_stop')).running,false);
  assert.equal((await run('play_stop')).reason,'stopped');
  await run('play_test',{sequence:[keys(25)]});
  await run('play_cancel');
  assert.equal((await run('play_report')).reason,'cancelled');
  assert.equal((await run('play_input_status')).running,false);
  console.log('PASS manual stop and combined cancellation');
  started=false;
}finally{
  if(started)await run('play_cancel').catch(()=>{});
  m.close();
}
