import path from 'node:path';
import {execFile} from 'node:child_process';
import {promisify} from 'node:util';
import {fileURLToPath} from 'node:url';

const run=promisify(execFile);
export async function recovery(name,{project,args}){
  if(args.confirm!==true)throw Error('Explicit confirm=true required.');
  if(!project||!(/^[A-Za-z]:[\\/]/.test(project))||project.slice(2).includes(':'))throw Error('Supply a local absolute project path.');
  if(!/^[a-zA-Z][a-zA-Z0-9_-]{0,54}$/.test(args.name))throw Error('Use a short alphanumeric name starting with a letter.');
  const root=path.resolve(project);
  if(!path.basename(root))throw Error('Expected a project folder.');
  const base=root+'-backup-'+args.name;
  const backup=base+'.zip', destination=base+'-restored';
  const save=name==='project_backup';
  const flags=save?['-Project',root,'-Backup',backup]:['-Restore',backup,'-Destination',destination];
  const script=fileURLToPath(new URL('../recovery.ps1',import.meta.url));
  try{
    const {stdout}=await run('pwsh.exe',['-NoProfile','-NonInteractive','-File',script,...flags],{windowsHide:true,timeout:1800000});
    return {project:root,backup,...(save?{}:{destination}),message:stdout.trim()};
  }catch(e){throw Error(e.code==='ENOENT'?'Install PowerShell 7 to use project recovery.':(e.stderr||e.message).slice(0,1300));}
}
