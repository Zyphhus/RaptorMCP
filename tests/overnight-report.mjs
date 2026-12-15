import {createReadStream} from 'node:fs';
import {createInterface} from 'node:readline';
import {readdir} from 'node:fs/promises';
import path from 'node:path';
import {fileURLToPath} from 'node:url';

async function* lines(file) {
  yield* createInterface({input:createReadStream(file,{encoding:'utf8'}),crlfDelay:Infinity});
}

// Read the journal independently of the running counters. A deadline can cut
// a cycle short even when every phase that started passed.
export async function review(directory){
  const cycles=new Map(), failures=[],phases={},warnings=[];
  let lastAction=null;
  for await(const line of lines(path.join(directory,'events.jsonl'))){
    if(!line.trim())continue;
    const e=JSON.parse(line);
    if(e.event==='cycle')cycles.set(e.cycle,'partial');
    if(e.event==='cycle passed')cycles.set(e.cycle,'passed');
    if(e.event==='failure'){
      cycles.set(e.cycle,'failed');
      failures.push({cycle:e.cycle,phase:e.phase,error:e.error.split('\n')[0]});
    }
    if(e.event==='pass')phases[e.phase]=(phases[e.phase]??0)+1;
    if(e.event==='pass'||e.event==='start')lastAction={cycle:e.cycle,phase:e.phase,event:e.event};
    if(e.event==='cleanup warning')warnings.push(e.error.split('\n')[0]);
  }
  const files=(await readdir(directory)).filter(f=>/^editor-\d+\.log$/i.test(f));
  if(!files.length)warnings.push('No editor logs available for shutdown verification.');
  for(const f of files){
    let n=0;
    for await(const line of lines(path.join(directory,f))){
      n++;
      if(/^(Leak Detected\s*:|There are unreleased allocations|\[d3d\d+\] Unreleased|Fatal error|Crash!!!)/i.test(line))
        warnings.push(f+':'+n+' '+line.slice(0,220));
    }
  }
  const count=k=>[...cycles.values()].filter(v=>v===k).length;
  return {cyclesStarted:cycles.size,passed:count('passed'),failed:count('failed'),partial:count('partial'),
    partialCycles:[...cycles].filter(([,v])=>v==='partial').map(([k])=>k),
    lastAction,phases,failures,warnings};
}
if(process.argv[1]&&path.resolve(process.argv[1])===fileURLToPath(import.meta.url)){
  console.log(JSON.stringify(await review(process.argv[2]),null,2));
}
