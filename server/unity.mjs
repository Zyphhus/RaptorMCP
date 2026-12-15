import { execFile } from 'node:child_process';
import { promisify } from 'node:util';
import path from 'node:path';

const run = promisify(execFile);
const cli = process.env.RAPTOR_UNITY_CLI || (process.platform === 'win32'
  ? path.join(process.env.LOCALAPPDATA, 'Unity', 'bin', 'unity.exe') : 'unity');

async function unity(args) {
  let stdout;
  try {
    ({stdout} = await run(cli, [...args,'--json'], {windowsHide:true,timeout:65000,maxBuffer:8*1024*1024}));
  } catch(e) {
    const msg = e.killed ? 'Unity CLI timed out. Check the scene before retrying a write.' :
      e.stderr?.trim() || e.stdout?.trim() || e.message;
    throw new Error(msg.slice(0,2000));
  }
  try { return JSON.parse(stdout); }
  catch { throw new Error('No valid JSON from Unity. Check package compilation and editor state.'); }
}
function canonical(s) {
  const value = path.resolve(s);
  return process.platform==='win32' ? value.toLowerCase() : value;
}
export async function instances() {
  const status = await unity(['status']);
  return (status.data?.instances ?? []).filter(x=>x.role==='main' || !x.role)
    .map(({projectPath,version,port,pid,state})=>({project:projectPath,version,port,pid,state}));
}
export async function invoke(tool, {project,scene,args={}}) {
  const live=await instances();
  const matches=project ? live.filter(item=>canonical(item.project)===canonical(project)) : live;
  if(matches.length!==1) throw new Error('Select exactly one open project using project. Available: '+JSON.stringify(live));
  const {pid}=matches[0];
  const command=['command','--pid',String(pid),'raptor'];
  if(tool.name==='catalog') return unity([...command,'catalog']);
  const write=tool.edit||tool.ui;
  if(write && (!project || !scene)) throw new Error('Pass project and scene from catalog for this change.');
  const json=JSON.stringify(args);
  if(json.length>24000) throw new Error('Payload too large. Split it into smaller calls.');
  return unity([...command,write?'edit':'query','--tool',tool.name,...(write?['--scene',scene]:[]),'--payload',json]);
}

