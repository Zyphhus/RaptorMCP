// Isolated QA project only. Temporarily changes game speed and editor pause state.
import assert from 'node:assert/strict';
import {execFileSync} from 'node:child_process';
import {setTimeout as delay} from 'node:timers/promises';
import path from 'node:path';
import {client} from './client.mjs';

const [project,scene,pid]=process.argv.slice(2);
assert(project && path.isAbsolute(project) && /^RaptorMcpQA[\w-]+$/.test(path.basename(project)));
assert.equal(scene,'Assets/QA.unity');
assert(/^\d+$/.test(pid));
const m=await client();
async function run(name,args={}) {
  const write=!m.tools.find(t=>t.name===name).annotations.readOnlyHint;
  const {context,result}=await m.call(name,{project,...(write?{scene}:{}),args});
  assert.equal(context.scene,scene);
  assert(context.playing);
  return result;
}
const cli=process.env.RAPTOR_UNITY_CLI||'unity.exe';
const guard='using UnityEditor;using UnityEngine;using UnityEngine.SceneManagement;'+
  'if(!EditorApplication.isPlaying || SceneManager.GetActiveScene().path!="Assets/QA.unity" || '+
  'Application.dataPath!='+JSON.stringify(path.resolve(project,'Assets').replaceAll('\\','/'))+
  ')throw new System.Exception("Wrong test project");';
function setClock(code) {
  execFileSync(cli,['command','--pid',pid,'script','eval','--code',guard+code+'return true;','--json'],
    {windowsHide:true,timeout:20000});
}
let started=false;
try {
  assert.equal((await run('play_player')).path,'/QA Walker');
  setClock('if(EditorApplication.isPaused || Time.timeScale!=1f)throw new System.Exception("Start unpaused at normal speed");');
  for(const [label,code,restore] of [
    ['freeze','Time.timeScale=0;','Time.timeScale=1;'],
    ['pause','EditorApplication.isPaused=true;','EditorApplication.isPaused=false;'],
    ['slow motion','Time.timeScale=.5f;','Time.timeScale=1;']
  ]) {
    await run('play_test',{sequence:[{seconds:25,keys:['W']}]});
    started=true;
    try {
      setClock(code);
      await delay(300);
      assert.equal((await run('play_input_status')).running,false);
      const report=await run('play_report');
      assert.equal(report.recording,false);
      assert.match(report.reason,label==='pause'?/paused/:/time scale changed/);
      assert.equal((await run('play_check',{minDistance:0})).passed,false);
      console.log('PASS combined test stopped on',label);
    } finally {
      setClock(restore);
      await run('play_cancel');
      started=false;
      await delay(250);
    }
  }
  await run('play_test',{sequence:[{seconds:.35,keys:[]}],settle:.25});
  started=true;
  await delay(1000);
  assert((await run('play_check',{minDistance:0})).passed);
  started=false;
  console.log('PASS new test after interruptions');
} finally {
  if(started)await run('play_cancel').catch(()=>{});
  m.close();
}
