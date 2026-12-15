// Only for a dedicated QA copy. Run alone, with Assets/QA.unity active in Edit Mode.
import {client} from './client.mjs';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
const [project,scene]=process.argv.slice(2);
assert(project && path.isAbsolute(project) && /^RaptorMcpQA/.test(path.basename(project)));
assert.equal(scene,'Assets/QA.unity');
const dir=path.join(project,'UserSettings','RaptorMcpHistory');
const journal=path.join(dir,'events.jsonl');
const backup=journal+'.before-interruption-test';
const m=await client();
const call=async(name,args={})=>(await m.call(name,{project,args,...(name==='history_capture'?{scene}:{})})).result;
const created=[];
try {
  const {context}=await m.call('catalog',{project});
  assert.equal(context.scene,scene);
  assert.equal(context.playing,false);
  assert.equal(fs.realpathSync(context.project),fs.realpathSync(project));
  assert(!fs.existsSync(backup),'Previous test interrupted. Inspect backup first.');
  fs.mkdirSync(dir,{recursive:true});
  assert.equal(fs.realpathSync(dir),path.join(fs.realpathSync(project),'UserSettings','RaptorMcpHistory'));
  const hadJournal=fs.existsSync(journal);
  if(hadJournal)fs.renameSync(journal,backup);
  try{
    const capture=async name=>{
      const {id}=await call('history_capture',{name});
      assert.match(id,/^[0-9a-f]{32}$/);
      created.push(path.join(dir,id+'.json'));
      return id;
    };
    const id=await capture('Before interruption');
    const event=fs.readFileSync(journal,'utf8').trim();
    fs.appendFileSync(journal,'{"id":"partial');
    assert.equal((await call('history_list',{limit:1})).skipped,1);
    assert.equal((await call('history_compare',{id})).total,0);
    const later=await capture('After interruption');
    const page=await call('history_list',{limit:2});
    assert.equal(page.skipped,1);
    assert.deepEqual(page.items.map(i=>i.id),[later,id]);
    assert.equal((await call('history_compare',{id:later})).total,0);
    console.log('PASS truncated event, fresh append and comparisons');
    fs.writeFileSync(journal,(event+'\n').repeat(20000));
    const big=await call('history_list',{limit:3,offset:19998});
    assert.equal(big.total,20000);
    assert.equal(big.items.length,2);
    assert.equal((await call('history_list',{limit:100,offset:2147483647})).items.length,0);
    console.log('PASS 20000 events and large offsets');
  }finally{
    if(fs.existsSync(journal))fs.unlinkSync(journal);
    if(hadJournal)fs.renameSync(backup,journal);
    for(const f of created)if(fs.existsSync(f))fs.unlinkSync(f);
  }
}finally{m.close()}
