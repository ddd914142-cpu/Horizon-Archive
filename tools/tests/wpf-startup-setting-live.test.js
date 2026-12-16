// One isolated WPF launch checks startup setting persistence and rollback.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,spawnSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=path.join(root,'bin/verify-startup-tab/HorizonArchive.exe'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-settings-restart-')),sleep=ms=>new Promise(r=>setTimeout(r,ms));
fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,Language:'ru',Theme:'daylight',AutoBackupEnabled:false,AutoUpdateCatalog:'off'}));
async function until(fn,message){for(let i=0;i<100;i++){try{if(await fn())return}catch{}await sleep(200)}throw Error(message)}
async function launch(phase){let app,ws;try{
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 app=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let page;
 await until(async()=>{if(app.exitCode!==null)throw Error('Application exited');const all=await(await fetch(`http://127.0.0.1:${port}/json`)).json();page=all.find(p=>p.type==='page'&&p.webSocketDebuggerUrl&&p.url.includes('horizon-archive.localhost'));return !!page},'WebView unavailable');
 ws=new WebSocket(page.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let n=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const x=waiting.get(m.id);waiting.delete(m.id);m.error?x.reject(Error(m.error.message)):x.resolve(m.result)}};
 const evaluate=expression=>new Promise((resolve,reject)=>{const i=++n;waiting.set(i,{resolve:r=>r.exceptionDetails?reject(Error(JSON.stringify(r.exceptionDetails))):resolve(r.result.value),reject});ws.send(JSON.stringify({id:i,method:'Runtime.evaluate',params:{expression,returnByValue:true}}))});
 await until(()=>evaluate("!!document.querySelector('#settings-group-garage') && !!document.querySelector('#table-view th[data-column=year]')"),'UI unavailable');
 const send=(method,params)=>new Promise((resolve,reject)=>{const i=++n;waiting.set(i,{resolve,reject});ws.send(JSON.stringify({id:i,method,params}))});
 const settingsFile=path.join(tmp,'settings.json'),good=fs.readFileSync(settingsFile,'utf8');fs.writeFileSync(settingsFile,'{broken');
 await evaluate("document.querySelector('#settings-open').click();(()=>{const s=document.querySelector('#settings-startup');s.value='garage';s.dispatchEvent(new Event('change',{bubbles:true}))})()");
 await until(()=>evaluate("!document.querySelector('#settings-startup').disabled && document.querySelector('#settings-startup').value==='catalog' && !document.querySelector('#settings-error').hidden"),'Startup setting did not roll back');
 if(fs.readFileSync(settingsFile,'utf8')!=='{broken')throw Error('Failed operation overwrote invalid settings');fs.writeFileSync(settingsFile,good);
 await evaluate("setTab('garage',false);(()=>{const s=document.querySelector('#settings-startup');s.value='last';s.dispatchEvent(new Event('change',{bubbles:true}))})()");
 await until(()=>evaluate("!document.querySelector('#settings-startup').disabled && document.querySelector('#settings-startup').value==='last'"),'Startup save not acknowledged');
 const stored=JSON.parse(fs.readFileSync(settingsFile,'utf8'));if(stored.StartupTab!=='last'||stored.LastTab!=='garage')throw Error('Startup selection and last tab were not saved together');
 const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,'startup.png'),Buffer.from(shot.data,'base64'));console.log('Screenshot:',path.join(tmp,'startup.png'));await evaluate("document.querySelector('[data-settings-close]').click()");
 const close=spawnSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'invoke-backup-dialog.ps1'),String(app.pid),'Закрыть'],{encoding:'utf8',timeout:12000,windowsHide:true});if(close.status!==0)throw Error('Close button failed: '+close.stderr);
 await until(()=>app.exitCode!==null,'Application did not close');if(app.exitCode!==0)throw Error('Unexpected application exit '+app.exitCode);
 }finally{ws?.close();if(app&&app.exitCode===null){app.kill();await Promise.race([new Promise(r=>app.once('exit',r)),sleep(5000)])}}}
(async()=>{await launch(1);console.log('Native startup setting rollback and atomic last-tab save passed; isolated profile:',tmp)})().catch(e=>{console.error(e);process.exitCode=1});
