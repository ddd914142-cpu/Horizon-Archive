// Two isolated WPF launches check full reset and process restart.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,spawnSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=process.env.HORIZON_ARCHIVE_TEST_EXE||path.join(root,'bin/verify-full-reset/HorizonArchive.exe'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-settings-restart-')),sleep=ms=>new Promise(r=>setTimeout(r,ms));
fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,Language:'ru',Theme:'daylight',StartupTab:'garage',GameDirectory:'C:\\TestGame',GroupGarageModels:true,RememberFilters:true,AutoBackupEnabled:false,AutoUpdateCatalog:'off'}));
const check=spawnSync('powershell',['-NoProfile','-Command',"$k=Get-Item 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Run';if($null -eq $k.GetValue('HorizonArchive')){'absent'}else{'present'}"],{encoding:'utf8',windowsHide:true});
if(check.status!==0||check.stdout.trim()!=='absent')throw Error('Native reset test skipped: startup registration is present or unavailable');
const stateFile=path.join(tmp,'state.json'),themeFile=path.join(tmp,'custom-themes.json'),assets=path.join(tmp,'background-assets');fs.mkdirSync(assets);
const state=JSON.stringify({Version:2,SavedAt:'2026-01-01T00:00:00Z',Owned:[],Overrides:{},Garage:[]});const themes=JSON.stringify({Version:1,Themes:[]});fs.writeFileSync(stateFile,state);fs.writeFileSync(themeFile,themes);fs.writeFileSync(path.join(assets,'sentinel.txt'),'keep');
async function until(fn,message){for(let i=0;i<100;i++){try{if(await fn())return}catch{}await sleep(200)}throw Error(message)}
async function launch(phase){let app,ws;try{
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 app=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let page;
 await until(async()=>{if(app.exitCode!==null)throw Error('Application exited');const all=await(await fetch(`http://127.0.0.1:${port}/json`)).json();page=all.find(p=>p.type==='page'&&p.webSocketDebuggerUrl&&p.url.includes('horizon-archive.localhost'));return !!page},'WebView unavailable');
 ws=new WebSocket(page.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let n=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const x=waiting.get(m.id);waiting.delete(m.id);m.error?x.reject(Error(m.error.message)):x.resolve(m.result)}};
 const evaluate=expression=>new Promise((resolve,reject)=>{const i=++n;waiting.set(i,{resolve:r=>r.exceptionDetails?reject(Error(JSON.stringify(r.exceptionDetails))):resolve(r.result.value),reject});ws.send(JSON.stringify({id:i,method:'Runtime.evaluate',params:{expression,returnByValue:true}}))});
 await until(()=>evaluate("!!document.querySelector('#settings-group-garage') && !!document.querySelector('#table-view th[data-column=year]')"),'UI unavailable');
 const send=(method,params)=>new Promise((resolve,reject)=>{const i=++n;waiting.set(i,{resolve,reject});ws.send(JSON.stringify({id:i,method,params}))});
 if(phase===1){
 const settingsFile=path.join(tmp,'settings.json'),good=fs.readFileSync(settingsFile,'utf8');fs.writeFileSync(settingsFile,'{broken');
 await evaluate("window.confirm=()=>true;document.querySelector('#settings-open').click();document.querySelector('[data-settings-reset=all]').click()");
 await until(()=>evaluate("!document.querySelector('.settings-dialog').inert && !document.querySelector('#settings-error').hidden"),'Failed reset did not unblock interface');
 if(fs.readFileSync(settingsFile,'utf8')!=='{broken')throw Error('Failed reset overwrote settings');fs.writeFileSync(settingsFile,good);
 await evaluate("document.querySelector('[data-settings-reset=all]').click()");
 await until(()=>{try{const x=JSON.parse(fs.readFileSync(settingsFile,'utf8'));return x.Theme==='horizon'&&x.StartupTab==='catalog'&&x.GroupGarageModels===false&&x.GameDirectory==='C:\\TestGame'}catch{return false}},'Full reset settings not saved');
 await until(()=>evaluate("window.HA_INITIAL?.settings?.theme==='horizon' && !document.documentElement.classList.contains('theme-enabled')"),'Reloaded reset UI unavailable');
 if(fs.readFileSync(stateFile,'utf8')!==state||fs.readFileSync(themeFile,'utf8')!==themes||fs.readFileSync(path.join(assets,'sentinel.txt'),'utf8')!=='keep')throw Error('Reset changed user data');
 const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,'reset.png'),Buffer.from(shot.data,'base64'));console.log('Screenshot:',path.join(tmp,'reset.png'));
 }else{
 const persisted=JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8'));
 if(persisted.Theme!=='horizon'||persisted.StartupTab!=='catalog'||persisted.GroupGarageModels!==false||persisted.GameDirectory!=='C:\\TestGame')throw Error('Settings changed after restart');
 if(!(await evaluate("window.HA_INITIAL?.settings?.theme==='horizon' && document.querySelector('#tab-catalog').getAttribute('aria-selected')==='true'")))throw Error('Reset UI not restored after restart');
 if(fs.readFileSync(stateFile,'utf8')!==state||fs.readFileSync(themeFile,'utf8')!==themes||fs.readFileSync(path.join(assets,'sentinel.txt'),'utf8')!=='keep')throw Error('User data changed after restart');
 }
 const close=spawnSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'invoke-backup-dialog.ps1'),String(app.pid),'Закрыть'],{encoding:'utf8',timeout:12000,windowsHide:true});if(close.status!==0)throw Error('Close button failed: '+close.stderr);
 await until(()=>app.exitCode!==null,'Application did not close');if(app.exitCode!==0)throw Error('Unexpected application exit '+app.exitCode);
 }finally{ws?.close();if(app&&app.exitCode===null){app.kill();await Promise.race([new Promise(r=>app.once('exit',r)),sleep(5000)])}}}
(async()=>{await launch(1);if(process.env.HORIZON_ARCHIVE_TEST_RESTART)await launch(2);console.log('Native full reset failure, success and user-data preservation passed'+(process.env.HORIZON_ARCHIVE_TEST_RESTART?' with restart':'')+'; isolated profile:',tmp)})().catch(e=>{console.error(e);process.exitCode=1});
