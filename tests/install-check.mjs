// Never touch a real project or the user's Codex configuration.
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import assert from 'node:assert/strict';
import {spawnSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';
const root=fileURLToPath(new URL('../',import.meta.url));
const temp=fs.mkdtempSync(path.join(os.tmpdir(),'RaptorInstall-'));
const project=path.join(temp,'Unity [QA] test');
const pkg=path.join(project,'Packages','com.jayden.raptor-mcp');
function add(f,content) {
  fs.mkdirSync(path.dirname(f),{recursive:true});
  fs.writeFileSync(f,content);
}
function run(...args) {
  const r=spawnSync('pwsh.exe',['-NoProfile','-NonInteractive','-File',path.join(root,'install.ps1'),'-Project',project,...args],
    {windowsHide:true,timeout:30000,encoding:'utf8',env:{...process.env,CODEX_HOME:path.join(temp,'profile')}});
  if(r.error)throw r.error;
  return r;
}
function ok(...args){const r=run(...args);assert.equal(r.status,0,r.stderr);}
function refuse(pattern){const r=run();assert.notEqual(r.status,0);assert.match(r.stderr,pattern);}
try {
  add(path.join(project,'Packages/manifest.json'),'{}');
  add(path.join(project,'ProjectSettings/ProjectVersion.txt'),'m_EditorVersion: 6000.7.0f1');
  refuse(/Raptor.Editor.asmdef/);
  add(path.join(project,'Assets/RAPTOR/Editor/Raptor.Editor.asmdef'),'{}');
  ok('-WhatIf');assert(!fs.existsSync(pkg));
  console.log('PASS missing prerequisite and no-change preview');
  ok();
  for(const f of fs.readdirSync(path.join(root,'package'),{recursive:true})){
    const source=path.join(root,'package',f);
    if(fs.statSync(source).isFile())assert.deepEqual(fs.readFileSync(path.join(pkg,f)),fs.readFileSync(source));
  }
  assert(!fs.readdirSync(project).some(s=>s.startsWith('.raptor-install-')));
  console.log('PASS byte-identical install in a path with spaces and brackets');
  const bridge=path.join(pkg,'Editor/Core/Bridge.cs');
  const original=fs.readFileSync(bridge);
  fs.appendFileSync(bridge,'\n// Local change');
  ok();assert(fs.readFileSync(bridge,'utf8').endsWith('// Local change'));
  console.log('PASS repeat install preserves local changes');
  fs.writeFileSync(bridge,'');
  refuse(/Bridge.cs/);assert.equal(fs.statSync(bridge).size,0);
  fs.unlinkSync(bridge);
  refuse(/Bridge.cs/);assert(!fs.existsSync(bridge));
  fs.writeFileSync(bridge,original);
  const manifest=path.join(pkg,'package.json');
  add(manifest,JSON.stringify({name:'com.jayden.raptor-mcp',version:'0.0.1'}));
  refuse(/Different package/);
  fs.unlinkSync(manifest);
  refuse(/package.json/);
  console.log('PASS refuses incomplete, empty and mismatched installs');
}finally{
  if(path.dirname(temp)===path.resolve(os.tmpdir()) && path.basename(temp).startsWith('RaptorInstall-'))
    fs.rmSync(temp,{recursive:true,force:true});
}
