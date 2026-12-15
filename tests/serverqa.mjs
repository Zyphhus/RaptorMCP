import assert from 'node:assert/strict';
import {execFileSync} from 'node:child_process';
import {fileURLToPath} from 'node:url';
import {client} from './client.mjs';
import {parameters,validate} from '../server/schema.mjs';

// Deliberately unreachable CLI. No test can call a running project.
process.env.RAPTOR_UNITY_CLI=new URL('./no-unity-here.invalid',import.meta.url).href;
const m=await client();
let failed=0;
async function test(label,check){
  try{await check();console.log('PASS',label);}
  catch(e){failed++;console.error('FAIL',label,e.message.slice(0,175));}
}
const check=(name,args)=>validate(parameters(name),args);
const ctx={project:'fake',scene:'fixture'};
try{
  await test('required arguments advertised',()=>{
    for(const {name,inputSchema:s} of m.tools){
      if(s.properties.args?.required.length || name==='logic_inspect')
        assert(s.required.includes('args'),name);
    }
  });
  await test('invalid RPC params',()=>assert.rejects(m.request('tools/call',null),/Invalid params/));
  await test('null arguments',()=>assert.rejects(m.request('tools/call',{name:'projects',arguments:null}),/Invalid tool fields/));
  await test('missing edit context',()=>assert.rejects(m.call('block_create',{}),/project and scene/));
  await test('empty project must not default',()=>assert.rejects(m.call('level_inspect',{project:' '}),/Invalid project/));
  await test('nested numeric overflow',()=>assert.throws(()=>check('block_create',JSON.parse('{"position":[1e999,0,0]}')),/finite/));
  await test('unsafe integer',()=>assert.throws(()=>check('level_inspect',{offset:1e19}),/integer/));
  await test('Unity numeric conversion bounds',async()=>{
    for(const n of [-2147483648,2147483647])check('layout_plan',{position:[0,0,0],seed:n});
    for(const offset of [-2147483649,2147483648])assert.throws(()=>check('level_inspect',{offset}),/integer range/);
    for(const n of [-1e100,1e100])await assert.rejects(m.call('batch',{...ctx,args:{steps:[
      {tool:'block_create',args:{position:[0,n,0]}}
    ]}}),/float range/);
  });
  await test('malformed IDs cannot start tools, stream recovers',()=>{
    const invalid=[null,true,{},[],0.25,1e20];
    const input=invalid.map(id=>JSON.stringify({jsonrpc:'2.0',id,method:'tools/call',params:{name:'projects'}}));
    input.push('{', JSON.stringify({jsonrpc:'2.0',id:'ok',method:'ping'}));
    const out=execFileSync(process.execPath,[fileURLToPath(new URL('../server/server.mjs',import.meta.url))],
      {windowsHide:true,input:input.join('\n')+'\n',encoding:'utf8'}).trim().split('\n').map(s=>JSON.parse(s));
    assert.deepEqual(out.map(r=>[r.id,r.error?.code]),[...invalid.map(()=>[null,-32600]),[null,-32700],['ok',undefined]]);
    assert.deepEqual(out.at(-1).result,{});
  });
  await test('Logic requires one owner',()=>{
    assert.throws(()=>check('logic_inspect',{}),/target.*logicId/);
    assert.throws(()=>check('logic_node_add',{target:'x',logicId:'y',kind:'wait'}),/target.*logicId/);
    check('logic_inspect',{target:'x'});check('logic_inspect',{logicId:'y'});
    check('logic_validate',{});check('blueprint_instances',{});
  });
  await test('nested step preflight',async()=>{
    await assert.rejects(m.call('batch',{...ctx,args:{steps:[{tool:'logic_node_add',args:{kind:'flow.wait'}}]}}),/target.*logicId/);
    await assert.rejects(m.call('query_batch',{args:{steps:[{tool:'block_create'}]}}),/Invalid query_batch/);
    await assert.rejects(m.call('batch',{...ctx,args:{steps:[{tool:'block_create',args:{typo:true}}]}}),/Unknown field/);
  });
  await test('valid vectors and nullable parent',()=>{
    check('suite_reparent',{target:'x',parent:null});
    check('face_uv',{target:'x',face:0,rotation:15,offset:[1,2],scale:[1,1]});
    check('block_create',{steps:4,position:[-2,0,2]});
  });
  await test('protocol remains responsive',()=>m.request('ping',{}));
}finally{m.close();}
if(failed)process.exitCode=1;
