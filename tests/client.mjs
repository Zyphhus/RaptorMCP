import { spawn } from 'node:child_process';
import { createInterface } from 'node:readline';
import { fileURLToPath } from 'node:url';
import assert from 'node:assert/strict';

export async function client() {
  const server=spawn(process.execPath,[fileURLToPath(new URL('../server/server.mjs',import.meta.url))],
    {windowsHide:true,stdio:['pipe','pipe','inherit']});
  const lines=createInterface({input:server.stdout})[Symbol.asyncIterator]();
  let next=0;
  async function request(method,params={}) {
    const id=++next;
    server.stdin.write(JSON.stringify({jsonrpc:'2.0',id,method,params})+'\n');
    const answer=JSON.parse((await lines.next()).value);
    assert.equal(answer.id,id);
    if(answer.error) throw new Error(answer.error.message);
    return answer.result;
  }
  const init=await request('initialize',{protocolVersion:'2025-06-18',capabilities:{},clientInfo:{name:'raptor-tests',version:'1'}});
  assert.equal(init.serverInfo.name,'raptor');
  server.stdin.write(JSON.stringify({jsonrpc:'2.0',method:'notifications/initialized'})+'\n');
  const {tools}=await request('tools/list');
  return {tools,request,close(){server.stdin.end();},async call(name,input={}){
    const result=await request('tools/call',{name,arguments:input});
    const text=result.content[0].text;
    if(result.isError) throw new Error(text);
    return JSON.parse(text);
  }};
}
