// Run after play.mjs in the same disposable Play Mode fixture.
import assert from 'node:assert/strict';
import {client} from './client.mjs';
const [project,scene]=process.argv.slice(2);
assert(project&&scene);
const m=await client();
async function run(name,args={}){
  const write=!m.tools.find(t=>t.name===name).annotations.readOnlyHint;
  const data=await m.call(name,{project,...(write?{scene}:{}),args});
  assert.equal(data.context.scene,scene);
  assert(data.context.playing);
  return data.result;
}
const sequence=[{seconds:30,keys:[]}];
let started=false;
try{
  assert.equal((await run('play_player')).path,'/QA Walker');
  for(const stop of ['play_input_stop','play_stop','play_cancel']){
    await run('play_test',{sequence});
    started=true;
    await run(stop);
    const report=await run('play_report');
    assert.equal(report.recording,false);
    const check=await run('play_check',{minDistance:0});
    assert(!check.passed && check.failures.includes('incomplete'));
    assert.equal((await run('play_input_status')).running,stop==='play_stop');
    await run('play_cancel');
    started=false;
    console.log('PASS interrupted combined test',stop,report.reason);
  }
  await run('play_record',{seconds:30});
  started=true;
  await new Promise(resolve=>setTimeout(resolve,300));
  await run('play_stop');
  assert((await run('play_check',{minDistance:0})).passed);
  started=false;
  console.log('PASS standalone stop still permits measurement');
}finally{
  if(started)await run('play_cancel').catch(()=>{});
  m.close();
}
