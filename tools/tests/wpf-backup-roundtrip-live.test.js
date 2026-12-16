// Full UI roundtrip with isolated synthetic app data and process-scoped native dialog controls.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,execFileSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=process.env.HORIZON_ARCHIVE_TEST_EXE||path.join(root,'bin/Release/net10.0-windows/HorizonArchive.exe'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-backup-roundtrip-'));
const archive=path.join(tmp,'fixture.habackup'),statePath=path.join(tmp,'state.json'),sleep=ms=>new Promise(r=>setTimeout(r,ms));
fs.writeFileSync(statePath,JSON.stringify({Version:2,SavedAt:'2026-01-01T00:00:00Z',Owned:['fixture'],Garage:[],Overrides:{fixture:true}}));
fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,Language:'ru',RememberFilters:true}));
async function until(fn,message){for(let i=0;i<100;i++){try{if(await fn())return}catch{}await sleep(250)}throw Error(message)}
function nativeFile(pid,file=archive){return execFileSync('python',[path.join(__dirname,'inspect-backup-dialog.py'),String(pid),file,'submit'],{encoding:'utf8',timeout:10000,stdio:['ignore','pipe','pipe']})}
function button(pid,text){return execFileSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'invoke-backup-dialog.ps1'),'-TargetPid',String(pid),'-ButtonText',text],{encoding:'utf8',timeout:7000,stdio:['ignore','pipe','pipe']})}
async function clickButton(pid,text){await until(()=>{try{button(pid,text);return true}catch{return false}},'Button not available: '+text)}
async function run(action){
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 const proc=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let ws;
 try{
  let target;for(let i=0;i<120;i++){if(proc.exitCode!==null)throw Error('Application exited '+proc.exitCode);try{const pages=await(await fetch(`http://127.0.0.1:${port}/json`)).json();target=pages.find(x=>x.type==='page'&&x.webSocketDebuggerUrl&&x.url.includes('horizon-archive.localhost'));if(target)break}catch{}await sleep(250)}if(!target)throw Error('WebView target unavailable');
  ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let id=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const w=waiting.get(m.id);waiting.delete(m.id);m.error?w.reject(Error(m.error.message)):w.resolve(m.result)}};
  const send=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;waiting.set(n,{resolve,reject});ws.send(JSON.stringify({id:n,method,params}))});
  const evaluate=async expression=>{const r=await send('Runtime.evaluate',{expression,returnByValue:true});if(r.exceptionDetails)throw Error(JSON.stringify(r.exceptionDetails));return r.result.value};
  await until(()=>evaluate("document.readyState==='complete' && typeof render==='function' && !!document.querySelector('#backup-export')"),'Application not ready');await action({proc,evaluate,send});
 }finally{ws?.close();if(proc.exitCode===null){proc.kill();await Promise.race([new Promise(r=>proc.once('exit',r)),sleep(5000)])}}
}
(async()=>{try{
 if(process.env.HORIZON_ARCHIVE_DIALOG_PREFLIGHT){
  const open=process.env.HORIZON_ARCHIVE_DIALOG_PREFLIGHT==='open';
  if(open){if(!process.env.HORIZON_ARCHIVE_TEST_BACKUP)throw Error('Set HORIZON_ARCHIVE_TEST_BACKUP for open preflight');fs.copyFileSync(process.env.HORIZON_ARCHIVE_TEST_BACKUP,archive)}
  await run(async({proc,evaluate})=>{await evaluate(`document.querySelector('#backup-${open?'import':'export'}').click()`);let output,lastError;for(let attempt=0;attempt<2;attempt++){try{output=execFileSync('python',[path.join(__dirname,'inspect-backup-dialog.py'),String(proc.pid),archive,'prepare'],{encoding:'utf8',timeout:10000,stdio:['ignore','pipe','pipe']});break}catch(e){lastError=e;await sleep(1000)}}if(!output)throw lastError;console.log(output);if(!open&&fs.existsSync(archive))throw Error('Preflight unexpectedly created an archive')});
  console.log('Preflight only; no file submission. Screenshot:',path.join(tmp,'dialog-preflight.png'));return;
 }
 await run(async({proc,evaluate})=>{
  await evaluate("(()=>{let s=document.querySelector('#search');s.value='mazda';s.dispatchEvent(new Event('input',{bubbles:true}));localStorage.setItem('ha-scroll-preferences-v1',JSON.stringify({catalog:10,garage:20,catalogTable:500,catalogTableX:40,garageTable:300,garageTableX:30}))})()");
  await evaluate("document.querySelector('#backup-export').click()");await until(()=>{try{nativeFile(proc.pid);return true}catch{return false}},'Save dialog not ready');
  await until(()=>fs.existsSync(archive),'Archive was not created');await clickButton(proc.pid,'Понятно');
 });
 const backup=fs.readFileSync(archive);if(backup.subarray(0,2).toString()!=='PK')throw Error('Not a ZIP backup');
 const state=JSON.parse(fs.readFileSync(statePath,'utf8'));state.Overrides={changed:true};state.Owned=['changed'];fs.writeFileSync(statePath,JSON.stringify(state));
 await run(async({proc,evaluate})=>{
  await evaluate("(()=>{let s=document.querySelector('#search');s.value='different';s.dispatchEvent(new Event('input',{bubbles:true}))})()");
  await evaluate("document.querySelector('#backup-import').click()");await until(()=>{try{nativeFile(proc.pid);return true}catch{return false}},'Open dialog not ready');
  await clickButton(proc.pid,'Продолжить');await clickButton(proc.pid,'Понятно');
  await until(()=>proc.exitCode!==null,'Application did not close after restore');
 });
 const restored=JSON.parse(fs.readFileSync(statePath,'utf8'));if(!restored.Overrides.fixture||restored.Overrides.changed)throw Error('Garage marks not restored');
 const legacy=path.join(tmp,'legacy.json');fs.writeFileSync(legacy,JSON.stringify({Format:'HorizonArchiveBackup',Version:1,State:{Version:2,SavedAt:'2026-01-01T00:00:00Z',Owned:['legacy'],Garage:[],Overrides:{legacy:true}}}));
 await run(async({proc,evaluate})=>{
  await until(()=>evaluate("document.querySelector('#search').value==='mazda'"),'UI preferences were not restored');
  const scroll=await evaluate("JSON.parse(localStorage.getItem('ha-scroll-preferences-v1'))");if(scroll?.catalogTable!==500||scroll?.catalogTableX!==40||scroll?.garageTable!==300||scroll?.garageTableX!==30)throw Error('Table scroll preferences were not restored');
  await evaluate("document.querySelector('#backup-import').click()");await until(()=>{try{nativeFile(proc.pid,legacy);return true}catch{return false}},'Legacy file dialog not ready');
  await clickButton(proc.pid,'Продолжить');await clickButton(proc.pid,'Понятно');
  await until(()=>JSON.parse(fs.readFileSync(statePath,'utf8')).Overrides.legacy===true,'Legacy garage was not imported');
 });
 console.log('Full backup export/import and legacy JSON native dialog roundtrip passed:',tmp);
 }finally{console.log('Test processes closed; isolated test profile retained:',tmp)}
})().catch(error=>{console.error(error);process.exitCode=1});
