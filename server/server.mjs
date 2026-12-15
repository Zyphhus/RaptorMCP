#!/usr/bin/env node
// Local stdio MCP. Unity CLI and the bundled recovery utility use argument arrays.
import {recovery} from './recovery.mjs';
import { readFileSync } from 'node:fs';
import { createInterface } from 'node:readline';
import {parameters,validate} from './schema.mjs';
import { instances,invoke } from './unity.mjs';
const catalog=JSON.parse(readFileSync(new URL('./tools.json',import.meta.url),'utf8').replace(/^\uFEFF/,''));
const registry = new Map([
  {name:'project_backup',offline:true,description:'With Unity closed, archive Assets, Packages and ProjectSettings in a new sibling ZIP. Requires full project path, args.name and explicit confirm=true. Excludes external dependencies.'},
  {name:'project_recover',offline:true,description:'Restore an explicitly trusted named project backup into a fresh sibling directory. Requires original project path, args.name and confirm=true. Never overwrites or opens the original.'},
  {name:'projects',description:'List running main Unity editors and their full project paths.'},
  {name:'catalog',description:'Inspect this editor’s active scene key, project, mode and live RAPTOR command catalog. Call before edits.'},
  ...catalog
].map(t=>[t.name,t]));

function describe(t) {
  const write=!!(t.edit||t.ui||t.offline);
  const properties={};
  if(t.name!=='projects') properties.project={type:'string',description:'Full Unity project path. Required for changes or multiple editors.'};
  if(write&&!t.offline) properties.scene={type:'string',description:'Exact active scene key from catalog.'};
  if(t.name!=='projects' && t.name!=='catalog')
    properties.args=parameters(t.name);
  const required=t.offline?['project']:write?['project','scene']:[];
  if(properties.args?.required.length||properties.args?.oneOf)required.push('args');
  return { name:t.name,description:t.description,
    inputSchema:{type:'object',properties,additionalProperties:false,required},
    annotations:{readOnlyHint:!write,destructiveHint:!!t.edit||["maintenance_run","hotspot_tile_build","history_repeat","play_route","suite_grid_step","hotspot_create","suite_action", "suite_history", "model_export", "scene_snapshot", "scene_recover", "model_save_as", "light_bake_start", "light_bake_cancel"].includes(t.name),openWorldHint:false} };
}
function fail(code,message){ throw Object.assign(new Error(message),{code}); }
async function route(method,p={}) {
  if(!p||typeof p!=='object'||Array.isArray(p))fail(-32602,'Invalid params');
  switch(method) {
    case 'initialize': return {
      protocolVersion:['2024-11-05','2025-03-26','2025-06-18','2025-11-25'].includes(p.protocolVersion)?p.protocolVersion:'2025-06-18',
      serverInfo:{name:'raptor',version:'1.4.0'},capabilities:{tools:{}},
      instructions:'Use catalog, then level_inspect. Wrap operation fields in args. Pass exact project and scene for edits. Use model_rebuild after block edits and check level_validate. Do not auto-save scenes.'};
    case 'ping': return {};
    case 'tools/list': return {tools:[...registry.values()].map(describe)};
    case 'tools/call': {
      const t=registry.get(p.name);
      if(!t) fail(-32602,'Unknown RAPTOR tool');
      const input=p.arguments===undefined?{}:p.arguments;
      const schema=describe(t).inputSchema;
      if(!input || typeof input!=='object'||Array.isArray(input)||Object.keys(input).some(k=>!Object.hasOwn(schema.properties,k)))
        fail(-32602,'Invalid tool fields. Put parameters inside args.');
      for(const key of ['project','scene']) if(input[key]!==undefined && (typeof input[key]!=='string'||!input[key].trim()))fail(-32602,'Invalid '+key);
      if(input.args!==undefined && (!input.args || typeof input.args!=='object'||Array.isArray(input.args)))fail(-32602,'args must be an object');
      try {
        if((t.edit||t.ui)&&(!input.project||!input.scene))throw Error('Pass project and scene from catalog for this change.');
        if(schema.properties.args)validate(schema.properties.args,input.args??{});
        if(t.offline)return {content:[{type:'text',text:JSON.stringify(await recovery(t.name,input))}]};
        if(t.name==='batch'||t.name==='query_batch')for(const step of input.args.steps){
          const entry=registry.get(step.tool);
          const valid=t.name==='batch'?entry?.edit&&!['batch','blueprint_create'].includes(step.tool):
            entry&&!entry.offline&&!entry.edit&&!entry.ui&&!['catalog','projects','query_batch','level_preview','level_views','level_review'].includes(step.tool);
          if(!valid)throw Error('Invalid '+t.name+' step '+step.tool);
          validate(parameters(step.tool),step.args??{},step.tool);
        }
        const data=t.name==='projects' ? await instances() : await invoke(t,input);
        if(['level_views','level_preview','level_review'].includes(t.name) && data.result?.pngBase64) {
          const {pngBase64,...info}=data.result;
          return {content:[{type:'text',text:JSON.stringify({context:data.context,result:info})},
            {type:'image',mimeType:'image/png',data:pngBase64}]};
        }
        return {content:[{type:'text',text:JSON.stringify(data)}]};
      } catch(e) {return {isError:true,content:[{type:'text',text:e.message}]};}
    }
    default: fail(-32601,'Method not found');
  }
}
const send = data=>process.stdout.write(JSON.stringify({jsonrpc:'2.0',...data})+'\n');
const lines=createInterface({input:process.stdin,crlfDelay:Infinity});
// Serialize requests so edits cannot race each other or their verification.
for await (const line of lines) {
  let id=null;
  try {
    const req=JSON.parse(line);
    if(req?.jsonrpc!=='2.0'||typeof req.method!=='string') fail(-32600,'Invalid request');
    if(!Object.hasOwn(req,'id')) continue;
    if(typeof req.id!=='string'&&!Number.isSafeInteger(req.id))fail(-32600,'Invalid request id');
    id=req.id;
    const result=await route(req.method,req.params);
    send({id,result});
  } catch(e) {send({id,error:{code:e instanceof SyntaxError?-32700:e.code??-32603,message:e.message}});}
}



