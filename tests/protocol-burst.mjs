import {fileURLToPath} from 'node:url';
import {spawn} from 'node:child_process';
import {createInterface} from 'node:readline';
import assert from 'node:assert/strict';
const c=spawn(process.execPath,[fileURLToPath(new URL('../server/server.mjs',import.meta.url))],{windowsHide:true});
const r=createInterface({input:c.stdout});
let n=0;
const finished=new Promise(resolve=>c.on('close',resolve));
r.on('line',s=>{
 const reply=JSON.parse(s);
 assert.equal(reply.id,n);
 if(n%2)assert.equal(reply.result.isError,true);else assert.deepEqual(reply.result,{});
 n++;
});
for(let i=0;i<4000;i++){
 const q=i%2?{method:'tools/call',params:{name:'block_create',arguments:{}}}:{method:'ping'};
 c.stdin.write(JSON.stringify({id:i,jsonrpc:'2.0',...q})+'\n');
}
c.stdin.end();
assert.equal(await finished,0);
assert.equal(n,4000);
console.log('PASS 4000 pipelined responses, 2000 pings and 2000 incomplete edits rejected in order');
