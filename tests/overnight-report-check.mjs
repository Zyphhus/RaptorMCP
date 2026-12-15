import {review} from './overnight-report.mjs';
import {mkdtemp,writeFile,rm} from 'node:fs/promises';
import os from 'node:os';
import path from 'node:path';
import assert from 'node:assert/strict';

const dir=await mkdtemp(path.join(os.tmpdir(),'RaptorJournal-'));
try{
  const events=[
    {cycle:1,event:'cycle'},
    {cycle:1,event:'failure',phase:'marker',error:'Unknown phase\nstack'},
    {cycle:2,event:'cycle'},
    {cycle:2,event:'pass',phase:'marker'},
    {cycle:2,event:'cycle passed'},
    {cycle:3,event:'cycle'},
    {cycle:3,event:'pass',phase:'movement'},
    {cycle:3,event:'end'}
  ];
  await writeFile(path.join(dir,'events.jsonl'),events.map(e=>JSON.stringify(e)).join('\n'));
  const file=path.join(dir,'editor-1.log');
  await writeFile(file,'Clean shutdown\n');
  const result=await review(dir);
  assert.deepEqual([result.cyclesStarted,result.passed,result.failed,result.partial],[3,1,1,1]);
  assert.deepEqual(result.partialCycles,[3]);
  assert.equal(result.failures[0].error,'Unknown phase');
  assert.deepEqual(result.warnings,[]);
  await writeFile(file,'Cleanup mono\r\nLeak Detected : Persistent allocates 1 individual allocations.\r\n[d3d12] Unreleased non-evictable resource (size 256 B)');
  assert.equal((await review(dir)).warnings.length,2);
  console.log('PASS failed, completed and partial cycles, clean exit and shutdown diagnostics');
}finally{await rm(dir,{recursive:true,force:true});}
