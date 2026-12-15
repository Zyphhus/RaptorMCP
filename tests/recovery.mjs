import {client} from './client.mjs';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import assert from 'node:assert/strict';
// Contain the original, sibling archive and restored copy in one unique directory.
const scratch=fs.mkdtempSync(path.join(os.tmpdir(),'RaptorRecovery-'));
const project=path.join(scratch,'Fixture');
let m;
try{
 m=await client();
 for(const f of ['Packages/manifest.json','Assets/fixture.txt','ProjectSettings/ProjectVersion.txt']){
   fs.mkdirSync(path.dirname(path.join(project,f)),{recursive:true});
   fs.writeFileSync(path.join(project,f),'Test file '+f);
 }
 const req={project,args:{name:'Example',confirm:true}};
 await assert.rejects(m.call('project_backup',{project,args:{...req.args,confirm:false}}),/confirm/);
 await assert.rejects(m.call('project_backup',{project,args:{...req.args,name:'../other'}}));
 await assert.rejects(m.call('query_batch',{args:{steps:[{tool:'project_recover',args:req.args}]}}));
 const saved=await m.call('project_backup',req);
 assert(fs.existsSync(saved.backup));
 await assert.rejects(m.call('project_backup',req));
 const restored=await m.call('project_recover',req);
 assert.equal(fs.readFileSync(path.join(restored.destination,'Assets/fixture.txt'),'utf8'),'Test file Assets/fixture.txt');
 await assert.rejects(m.call('project_recover',req));
 console.log('PASS project backup, verified recovery and overwrite guards');
} finally{
 try{m?.close();}finally{
   assert.equal(path.dirname(scratch),path.resolve(os.tmpdir()));
   assert.match(path.basename(scratch),/^RaptorRecovery-[a-zA-Z0-9_-]{6}$/);
   fs.rmSync(scratch,{recursive:true,force:true,maxRetries:3});
 }
}
