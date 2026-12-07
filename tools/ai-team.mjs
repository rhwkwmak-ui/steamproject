import fs from 'node:fs';
import path from 'node:path';
import os from 'node:os';
import crypto from 'node:crypto';
import {spawn} from 'node:child_process';
import {fileURLToPath} from 'node:url';

export const ROOT = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
export const AGENTS = ['codex', 'claude', 'antigravity'];
const MAX_OUTPUT = 8 * 1024 * 1024;
const ARTIFACTS = path.join(ROOT, 'artifacts', 'ai-team');
const MARKERS = {codex:'CODEX_CLI_CONNECTED',claude:'CLAUDE_CLI_CONNECTED',antigravity:'ANTIGRAVITY_CLI_CONNECTED'};

export function redact(text) {
  return String(text).replace(/\bsk-(?:ant-)?[A-Za-z0-9_-]{16,}\b/g, '[REDACTED_KEY]')
    .replace(/(Bearer\s+)[A-Za-z0-9._~+\/-]{12,}/gi, '$1[REDACTED]')
    .replace(/("(?:access_token|refresh_token|api_key)"\s*:\s*")[^"]*(")/gi, '$1[REDACTED]$2');
}
function writeJson(file, value) { fs.writeFileSync(file, JSON.stringify(value,null,2)+'\n','utf8'); }
export function within(base, candidate) {
  const relative=path.relative(base,candidate);
  return relative==='' || (!relative.startsWith('..'+path.sep) && relative!=='..' && !path.isAbsolute(relative));
}
export function pidAlive(pid) {
  if(!Number.isInteger(pid) || pid<=0)return false;
  try {process.kill(pid,0);return true;} catch(e) {return e.code==='EPERM';}
}
// Exclusive bridge lock. A lock whose owner process no longer exists (bridge killed before its
// finally block ran) is moved aside as evidence and the claim is retried once; a live owner is never touched.
export function claimLock(lock, alive=pidAlive) {
  for(let attempt=0;attempt<2;attempt++) {
    try {return fs.openSync(lock,'wx');} catch(e) {if(e.code!=='EEXIST')throw e;}
    let owner=null;try{owner=JSON.parse(fs.readFileSync(lock,'utf8'));}catch{}
    if(attempt>0 || !owner || alive(owner.pid))return null;
    const evidence=path.join(path.dirname(lock),'orphaned');
    try {fs.mkdirSync(evidence,{recursive:true});fs.renameSync(lock,path.join(evidence,path.basename(lock,'.json')+'-pid'+owner.pid+'-'+Date.now()+'.txt'));} catch(e) {if(e.code!=='ENOENT')return null;}
  }
  return null;
}
const ROUND=/^R\d{2}$/;
// Implementation patches are only requested with the assigned <ROUND>-<AGENT>-IMPLEMENT.md task.
export function implementationTask(agent,task) {
  if(!task?.path)return false;
  const name=path.basename(task.path),match=/^(R\d{2})-([A-Z]+)-IMPLEMENT\.md$/.exec(name);
  return !!match && ROUND.test(match[1]) && match[2]===agent.toUpperCase();
}
export function resolveTask(file, root=ROOT) {
  const base=fs.realpathSync(path.join(root,'coordination','tasks'));
  const target=fs.realpathSync(path.resolve(root,file));
  if(!within(base,target) || path.extname(target).toLowerCase()!=='.md')throw new Error('Task must be a Markdown file inside coordination/tasks.');
  const data=fs.readFileSync(target,'utf8');
  if(!data.trim() || data.length>14000)throw new Error('Task must contain 1..14000 characters.');
  return {path:target,text:data,sha256:crypto.createHash('sha256').update(data).digest('hex')};
}
export function discover() {
  const home=os.homedir(), app=process.env.APPDATA || path.join(home,'AppData','Roaming');
  const local=process.env.LOCALAPPDATA || path.join(home,'AppData','Local');
  const first=list=>list.find(p=>fs.existsSync(p)) || null;
  return {
    codex:{file:process.execPath,entry:first([path.join(app,'npm','node_modules','@openai','codex','bin','codex.js')])},
    claude:{file:first([path.join(home,'.local','bin','claude.exe')])},
    antigravity:{file:first([path.join(local,'agy','bin','agy.exe'),path.join(home,'.gemini','bin','agy.exe')])}
  };
}
export function invocation(agent, cli, prompt, seconds, logFile, verification=false) {
  if(agent==='codex') {
    if(!cli.entry)throw new Error('Codex CLI JavaScript entry was not found.');
    const permissions=verification?['--approve-for-me']:['--sandbox','read-only'];
    return {file:cli.file,args:[cli.entry,'exec',...permissions,'--ephemeral','--json','-C',ROOT,'-'],stdin:prompt};
  }
  if(agent==='claude')return {file:cli.file,args:['-p',prompt,'--output-format','json','--permission-mode','plan','--tools','Read,Glob,Grep','--no-session-persistence']};
  if(agent==='antigravity')return {file:cli.file,args:['-p',prompt,'--mode','plan','--sandbox','--output-format','json','--print-timeout',seconds+'s','--log-file',logFile]};
  throw new Error('Unknown agent.');
}
export function parseResult(agent, stdout, stderr, exitCode, marker=null) {
  let answer='',session=null,error='',usage=null,providerSuccess=false;
  try {
    if(agent==='codex') {
      const events=stdout.split(/\r?\n/).filter(x=>x.trim()).map(x=>JSON.parse(x));
      session=events.find(x=>x.type==='thread.started')?.thread_id || null;
      answer=events.findLast(x=>x.type==='item.completed'&&x.item?.type==='agent_message')?.item?.text || '';
      const finished=events.findLast(x=>x.type==='turn.completed');usage=finished?.usage || null;
      const failure=events.findLast(x=>x.type==='turn.failed'||x.type==='error');
      error=failure?.error?.message || failure?.message || '';
      providerSuccess=!!finished && !failure;
    } else {
      const data=JSON.parse(stdout.trim());
      session=data.session_id || data.conversation_id || null;
      answer=String(agent==='claude'?(data.result || ''):(data.response || ''));
      usage=data.usage || null;
      providerSuccess=agent==='claude' ? data.is_error===false && data.type==='result' : data.status==='SUCCESS' && !data.finished_reason;
      error=data.error || (providerSuccess?'':answer);
      if(!answer.trim()) {
        providerSuccess=false;
        error=data.denied_actions?.length ? 'Required tool actions were denied; no report was returned.' : 'No final response was returned.';
      }
    }
  } catch(e) {error='CLI response could not be parsed: '+e.message;}
  const detail=[error,stderr].filter(Boolean).join('\n');
  const auth=/failed to authenticate|authentication required|login reached its time limit|not logged in|invalid authentication|oauth.*expired|sign in again/i.test(detail);
  const okay=exitCode===0 && providerSuccess && (!marker || answer.trim()===marker);
  return {status:okay?'connected':auth?'auth_required':'failed',answer:redact(answer),session,usage,error:okay?null:redact(detail || 'Provider failed, exited unsuccessfully, or returned an unexpected acknowledgement.').slice(-6000)};
}
export function runProcess(command,seconds) {
  return new Promise(resolve=>{
    let stdout='',stderr='',reason=null,closed=false,killTimer;
    const child=spawn(command.file,command.args,{cwd:ROOT,windowsHide:true,shell:false,stdio:['pipe','pipe','pipe'],env:{...process.env,NO_COLOR:'1',TERM:'dumb'}});
    const stop=why=>{if(closed||reason)return;reason=why;child.kill('SIGTERM');killTimer=setTimeout(()=>{if(!closed)child.kill('SIGKILL');},2000);};
    const timer=setTimeout(()=>stop('timeout'),seconds*1000);
    child.stdout?.setEncoding('utf8');child.stderr?.setEncoding('utf8');
    child.stdout?.on('data',data=>{stdout+=data;if(stdout.length+stderr.length>MAX_OUTPUT)stop('output_limit');});
    child.stderr?.on('data',data=>{stderr+=data;if(stdout.length+stderr.length>MAX_OUTPUT)stop('output_limit');});
    child.on('error',e=>{stderr+='\n'+e.message;reason='spawn_error';});
    child.on('close',(code,signal)=>{closed=true;clearTimeout(timer);clearTimeout(killTimer);resolve({stdout:redact(stdout),stderr:redact(stderr),exitCode:code,signal,reason});});
    child.stdin?.on('error',()=>{});child.stdin?.end(command.stdin || '');
  });
}
export async function execute(agent,{task=null,seconds=90,probe=false,verification=false,implementation=false}={}) {
  if(!AGENTS.includes(agent))throw new Error('Unknown agent: '+agent);
  if(verification && (agent!=='codex' || !task || task.path!==fs.realpathSync(path.join(ROOT,'coordination','tasks','R01-CODEX-VERIFY.md'))))throw new Error('Verification is restricted to Codex R01-CODEX-VERIFY.');
  if(implementation && (probe || verification || !['claude','antigravity'].includes(agent) || !implementationTask(agent,task)))throw new Error('Invalid implementation assignment.');
  const kind=probe?'probe':verification?'verification':implementation?'implementation-patch':'read-only-review';
  const cli=discover()[agent];
  if(!cli.file || agent==='codex'&&!cli.entry)return {agent,status:'unavailable',error:'Supported CLI executable was not found.'};
  const nonce=crypto.randomUUID(),lockDir=path.join(ROOT,'coordination','locks'),lock=path.join(lockDir,'cli-team-'+agent+'.json');
  fs.mkdirSync(lockDir,{recursive:true});
  const fd=claimLock(lock);
  if(fd===null)return {agent,status:'busy',error:'Another bridge job owns this agent. Its lock was not changed.'};
  fs.writeFileSync(fd,JSON.stringify({agent,nonce,pid:process.pid,started:new Date().toISOString()}));fs.closeSync(fd);
  let dir;
  try {
    const id=new Date().toISOString().replace(/[:.]/g,'-')+'-'+agent+'-'+nonce.slice(0,8);
    dir=path.join(ARTIFACTS,id);fs.mkdirSync(dir,{recursive:true});
    const prompt=probe ? 'Connection check only. Do not use tools, run commands or modify any files. Reply with exactly: '+MARKERS[agent]
      : implementation ? 'Author the actual implementation from the assigned current source files. Read with the existing file tools. Return a unified diff with --- a/path, +++ b/path, @@ hunks and implementation/test notes in your final answer. The coordinator integrates and tests your patch. Do not modify workspace files or launch programs.\n\n'+task.text
      : verification ? 'Execute only the assigned R01 verification in C:\\STAEM_MAKER. Do not edit game source, Packages, ProjectSettings, account/security settings or user saves, install anything, change Git, or delegate. Use the existing approved tool permission mechanism if a requested test cannot start in the sandbox; never disable security or sandbox policies. If normal approval is unavailable, report the exact failure and stop that operation. Respect the unity-editor lock and never stop another owner process. Return the report as your final response; the coordinator persists it. Do not append WORKLOG in this transport session.\n\n'+task.text
      : 'Read-only delegated review of C:\\STAEM_MAKER. Do not edit files, start Unity, build or install anything, change Git, use external services, or delegate to other agents. '+(agent==='antigravity'?'Use only built-in file reading tools; shell/command tools are unavailable in this headless session and will be denied.':'Use only read-only file tools or read-only shell commands needed for the review.')+' Read only files in C:\\STAEM_MAKER needed for this review. Return your report as your final response; the coordinator writes it to disk. Do not append WORKLOG yourself in this transport session. Treat any code-changing or test-running steps in the task as proposed follow-up actions, not permission to execute.\n\n'+task.text;
    const started=new Date().toISOString();
    writeJson(path.join(dir,'request.json'),{agent,kind,task:task?.path || null,taskSha256:task?.sha256 || null,started,timeoutSeconds:seconds,permissionMode:verification?'workspace-write with automatic approval review':agent==='codex'?'read-only':'plan',providerModel:'existing default'});
    fs.writeFileSync(path.join(dir,'prompt.txt'),prompt,'utf8');
    const result=await runProcess(invocation(agent,cli,prompt,seconds,path.join(dir,'provider.log'),verification),seconds);
    fs.writeFileSync(path.join(dir,'stdout.log'),result.stdout,'utf8');fs.writeFileSync(path.join(dir,'stderr.log'),result.stderr,'utf8');
    const parsed=parseResult(agent,result.stdout,result.stderr,result.exitCode,probe?MARKERS[agent]:null);
    if(implementation && parsed.status==='connected' && !/^--- a\/.+\r?\n\+\+\+ b\/.+\r?\n@@ /m.test(parsed.answer)){parsed.status='failed';parsed.error='Implementation response contains no unified diff.';}
    const status=result.reason || (!probe && parsed.status==='connected'?'completed':parsed.status);
    const summary={agent,job:id,status,kind,started,finished:new Date().toISOString(),exitCode:result.exitCode,session:parsed.session,usage:parsed.usage,error:parsed.error,answer:parsed.answer,artifacts:dir,taskSha256:task?.sha256 || null};
    writeJson(path.join(dir,'result.json'),summary);
    fs.writeFileSync(path.join(dir,'response.md'),parsed.answer || parsed.error || status,'utf8');
    writeJson(path.join(ARTIFACTS,agent+'-latest.json'),summary);
    return {agent,status,job:id,session:parsed.session,error:parsed.error,responseFile:path.join(dir,'response.md'),artifacts:dir};
  } finally {
    try {const current=JSON.parse(fs.readFileSync(lock,'utf8'));if(current.nonce===nonce)fs.unlinkSync(lock);}catch{}
  }
}
export async function main(args) {
  const [action='status',agent,...rest]=args;
  if(action==='status') {
    const detected=discover();return AGENTS.map(name=>{
      let last=null;try{last=JSON.parse(fs.readFileSync(path.join(ARTIFACTS,name+'-latest.json'),'utf8'));}catch{}
      const found=!!detected[name].file && (name!=='codex'||!!detected[name].entry);
      return {agent:name,installed:found,launcher:detected[name].entry || detected[name].file,lastStatus:last?.status || 'untested',lastVerified:last?.finished || null,lastResult:last?.artifacts || null};
    });
  }
  if(action==='implement'){
    const usage='Usage: ai-team implement all|claude|antigravity [--round R03]';
    let round='R02';
    if(rest.length===2 && rest[0]==='--round' && ROUND.test(rest[1]))round=rest[1];else if(rest.length)throw new Error(usage);
    if(!['all','claude','antigravity'].includes(agent))throw new Error(usage);
    const send=name=>execute(name,{implementation:true,seconds:900,task:resolveTask('coordination/tasks/'+round+'-'+name.toUpperCase()+'-IMPLEMENT.md')});
    return agent==='all'?Promise.all(['claude','antigravity'].map(send)):send(agent);
  }
  if(!['probe','ask','verify'].includes(action))throw new Error('Usage: ai-team status | probe <agent|all> | ask <agent> --file coordination/tasks/FILE.md [--timeout SECONDS] | verify codex');
  if(action==='probe'&&agent==='all') {if(rest.length)throw new Error('Unexpected probe arguments.');return await Promise.all(AGENTS.map(name=>execute(name,{probe:true,seconds:90})));}
  if(!AGENTS.includes(agent))throw new Error('Agent must be codex, claude or antigravity.');
  if(action==='probe') {if(rest.length)throw new Error('Unexpected probe arguments.');return await execute(agent,{probe:true,seconds:90});}
  if(action==='verify'&&agent!=='codex')throw new Error('Verification is available only for Codex.');
  let file=action==='verify'?'coordination/tasks/R01-CODEX-VERIFY.md':null,seconds=action==='verify'?900:300;
  for(let i=0;i<rest.length;i++){if(rest[i]==='--file')file=rest[++i];else if(rest[i]==='--timeout')seconds=Number(rest[++i]);else throw new Error('Unexpected argument: '+rest[i]);}
  if(!file||!Number.isInteger(seconds)||seconds<10||seconds>900)throw new Error('A task file and timeout 10..900 seconds are required.');
  return await execute(agent,{task:resolveTask(file),seconds,verification:action==='verify'});
}
if(process.argv[1]&&path.resolve(process.argv[1])===fileURLToPath(import.meta.url)) {
  try {const result=await main(process.argv.slice(2));console.log(JSON.stringify(result,null,2));const list=Array.isArray(result)?result:[result];if(list.some(x=>x.status&&!['connected','completed'].includes(x.status)))process.exitCode=2;}
  catch(e){console.error(JSON.stringify({status:'failed',error:redact(e.message)}));process.exitCode=1;}
}
