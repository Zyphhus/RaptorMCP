// Windows-only unattended QA. No Codex, network calls or writes to other projects.
import {review} from './overnight-report.mjs';
import {spawn,execFileSync} from 'node:child_process';
import {setTimeout as wait} from 'node:timers/promises';
import fs from 'node:fs';
import path from 'node:path';
import assert from 'node:assert/strict';
import {fileURLToPath} from 'node:url';
const [project,out,editor,pidArg,hoursArg='6']=process.argv.slice(2);
const here=path.dirname(fileURLToPath(import.meta.url));
const scene='Assets/QA.unity', hours=Number(hoursArg);
assert(hours>0 && hours<=8 && path.isAbsolute(out) && path.isAbsolute(project));
assert(/^RaptorMcpQAOvernight-\d+$/.test(path.basename(project)));
assert.equal(fs.readFileSync(path.join(project,'.raptor-overnight'),'utf8').trim(),'disposable-qa-only');
assert(fs.existsSync(path.join(project,'Assets/Editor/QA09.cs')));
assert(fs.existsSync(editor)&&path.basename(editor).toLowerCase()==='unity.exe');
let pid=Number(pidArg);assert(Number.isInteger(pid)&&pid>0);
const file=name=>path.join(out,name);
const started=Date.now(),end=started+hours*3600000;
const state={status:'running',runner:process.pid,project,started:new Date(started),deadline:new Date(end),
 cycle:0,completedCycles:0,completedPhases:0,failedPhases:0,restarts:0,phase:'startup'};
fs.writeFileSync(file('run.json'),JSON.stringify(state,null,2),{flag:'wx'});
function status(){
 Object.assign(state,{updated:new Date(),editor:pid});
 fs.writeFileSync(file('status.tmp'),JSON.stringify(state,null,2));
 fs.renameSync(file('status.tmp'),file('status.json'));
}
function log(event,info={}){
 fs.appendFileSync(file('events.jsonl'),JSON.stringify({at:new Date(),cycle:state.cycle,pid,phase:state.phase,event,...info})+'\n');
 status();
}
const stopping=()=>Date.now()>=end||fs.existsSync(file('STOP'));
const alive=()=>{try{process.kill(pid,0);return true}catch{return false}};
const cli=args=>JSON.parse(execFileSync(process.env.RAPTOR_UNITY_CLI||'unity.exe',[...args,'--json'],{windowsHide:true,timeout:80000,maxBuffer:12*1024*1024,encoding:'utf8'}));
const canonical=s=>path.resolve(s).toLowerCase();
function ownsEditor(){
 const e=cli(['status']).data.instances.find(i=>String(i.pid)===String(pid));
 assert(e && canonical(e.projectPath)===canonical(project),'Editor identity changed');
}
const guard='using UnityEditor;using UnityEngine;using UnityEngine.SceneManagement;using UnityEditor.SceneManagement;var s=SceneManager.GetActiveScene();'+
 'if(Application.dataPath!='+JSON.stringify(path.join(project,'Assets').replaceAll('\\','/'))+
 '||!Application.isBatchMode||s.path!="Assets/QA.unity"||SceneManager.sceneCount!=1)throw new System.Exception("Wrong QA editor");';
function evaluate(code){
 ownsEditor();
 return cli(['command','--pid',String(pid),'script','eval','--code',guard+code+'return true;']);
}
const cat=()=>{
 const c=cli(['command','--pid',String(pid),'raptor','catalog']).context;
 assert.equal(canonical(c.project),canonical(project));assert.equal(c.scene,scene);
 assert.equal(c.toolCount,240);return c;
};
async function ready(playing,timeout){
 const until=Date.now()+timeout;
 let error;
 while(Date.now()<until){
   if(!alive())throw Error('Editor exited');
   try{if(cat().playing===playing)return;}catch(e){error=e;}
   await wait(2500);
 }
 throw error||Error('Timed out waiting for Play Mode transition');
}
async function exitPlay(){
 if(cat().playing){
   evaluate('Time.timeScale=1;EditorApplication.isPaused=false;EditorApplication.delayCall+=()=>EditorApplication.ExitPlaymode();');
   await wait(5000);await ready(false,90000);
 }
}
function sample(){
 try{
  const mb=Number(execFileSync('powershell.exe',['-NoProfile','-NonInteractive','-Command','[math]::Round((Get-Process -Id '+pid+').PrivateMemorySize64/1MB)'],{timeout:15000,windowsHide:true,encoding:'utf8'}));
  if(mb>0){state.privateMiB=mb;state.peakMiB=Math.max(mb,state.peakMiB||0);log('memory',{privateMiB:mb});}
 }catch(e){log('memory unavailable',{error:e.message.slice(0,200)});}
}
async function test(label,script,args,seconds=240){
 if(stopping())throw Error('stop requested');
 state.phase=label;
 const name=String(state.cycle).padStart(3,'0')+'-'+label+'.log';
 const begin=Date.now(),fd=fs.openSync(file(name),'a');
 try{
   log('start',{name,script,args});
   const result=await new Promise((resolve,reject)=>{
     const child=spawn(process.execPath,[path.join(here,script+'.mjs'),...args],{windowsHide:true,stdio:['ignore',fd,fd],timeout:seconds*1000});
     child.on('error',reject);
     child.on('close',(code,signal)=>resolve({code,signal}));
   });
   if(result.code!==0)throw Error(name+' failed '+JSON.stringify(result));
   state.completedPhases++;log('pass',{name,ms:Date.now()-begin});
 }finally{fs.closeSync(fd)}
}
async function restart(){
 if(state.restarts>=2)throw Error('Restart limit reached');
 assert(!alive());
 const open=cli(['status']).data.instances;
 assert(!open.some(e=>canonical(e.projectPath)===canonical(project)),'QA project already open');
 const logFile=file('editor-'+(++state.restarts+1)+'.log');
 const child=spawn(editor,['-batchmode','-job-worker-count','2','-projectPath',project,'-executeMethod','QA09.Setup','-logFile',logFile],{stdio:'ignore',windowsHide:true});
 await new Promise((ok,no)=>{child.once('spawn',ok);child.once('error',no)});
 pid=child.pid;child.unref();log('restart',{logFile});
 await wait(12000);await ready(false,240000);
}
const base=[project,scene];
let rebuild=true,consecutive=0;
log('started');sample();
const heartbeat=setInterval(()=>{try{sample();status()}catch(e){console.error(e.message)}},60000);
try{
 while(!stopping()){
   state.cycle++;
   try{
     state.phase='preflight';log('cycle');
     if(!alive()){await restart();rebuild=true;}
     ownsEditor();await ready(false,240000);
     if(state.privateMiB>8192)throw Error('Editor exceeded 8 GiB private memory');
     if(rebuild||(state.cycle-1)%4===0){
       state.phase='fresh fixture';
       evaluate('if(EditorApplication.isPlaying)throw new System.Exception();QA09.Setup();');
       await test('map','large-map',[...base,'8'],540);
       await test('marker','overnight-check',[...base,'spawn']);
       state.phase='save';
       evaluate('if(s.rootCount<10||!EditorSceneManager.SaveScene(s))throw new System.Exception("QA save failed");');
       rebuild=false;
     }
     state.phase='reload';log('reopen');
     evaluate('if(EditorApplication.isPlaying)throw new System.Exception();EditorSceneManager.OpenScene("Assets/QA.unity",OpenSceneMode.Single);');
     await test('reconnect','overnight-check',[...base,'verify']);
     await test('undo','overnight-check',[...base,'undo']);
     await test('edits','editor-soak',[...base,'6'],420);
     if(stopping())break;
     state.phase='play';log('enter');
     evaluate('EditorSceneManager.OpenScene("Assets/QA.unity",OpenSceneMode.Single);Application.targetFrameRate=60;EditorApplication.delayCall+=()=>EditorApplication.EnterPlaymode();');
     await wait(7000);await ready(true,90000);
     try{
       evaluate('Application.targetFrameRate=60;');
       await test('movement','autoplay14',base,240);
     }finally{await exitPlay()}
     await test('recovery','recovery',[],180);
     await test('protocol','protocol-burst',[],90);
     await test('after-play','overnight-check',[...base,'verify']);
     state.phase='console';
     const ground=cli(['command','--pid',String(pid),'console','status']).groundTruth;
     log('console',ground);
     if(ground.compilationFailed||ground.consoleErrors)throw Error('Unity console errors');
     state.completedCycles++;consecutive=0;log('cycle passed');
   }catch(e){
     if(stopping()&&e.message==='stop requested')break;
     state.failedPhases++;state.lastFailure=String(e.message).slice(0,800);
     log('failure',{error:String(e.stack).slice(0,5000)});
     rebuild=true;
     if(++consecutive>=3||state.privateMiB>8192)throw Error('Stopped after repeated failures or high memory');
     if(alive())try{await exitPlay()}catch{}
     if(!stopping())await wait(15000);
   }
 }
 state.status=fs.existsSync(file('STOP'))?'stopped':state.failedPhases?'finished with failures':'finished';
}catch(e){state.status='halted';log('halted',{error:e.message});process.exitCode=1;}
finally{
 clearInterval(heartbeat);
 state.phase='shutdown';
 try{
   if(alive()){
     ownsEditor();await exitPlay();
     evaluate('if(EditorApplication.isPlaying)throw new System.Exception();');
     cli(['command','--pid',String(pid),'editor','quit','--discard']);
     const until=Date.now()+60000;
     while(alive()&&Date.now()<until)await wait(500);
     if(alive())throw Error('Editor still running after 60 seconds. Shutdown log may be incomplete.');
   }
 }catch(e){log('cleanup warning',{error:e.message});}
 state.stopReason=state.status==='halted'?'halted':fs.existsSync(file('STOP'))?'stop file':'deadline';
 try{
   state.review=await review(out);
   if(state.review.warnings.length && state.status==='finished')state.status='finished with warnings';
 }catch(e){state.reviewError=e.message;if(state.status==='finished')state.status='finished with warnings';}
 state.phase='done';log('end');
 fs.writeFileSync(file('summary.json'),JSON.stringify(state,null,2));
}
