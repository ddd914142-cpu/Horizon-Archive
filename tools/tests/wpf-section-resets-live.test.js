// Native section reset smoke test: isolated data, one application process.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,spawnSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=process.env.HORIZON_ARCHIVE_TEST_EXE||path.join(root,'bin/Release/net10.0-windows/HorizonArchive.exe'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-section-reset-')),sleep=ms=>new Promise(r=>setTimeout(r,ms));
const check=spawnSync('powershell',['-NoProfile','-Command',"$k=Get-Item 'HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Run';if($null -eq $k.GetValue('HorizonArchive')){'absent'}else{'present'}"],{encoding:'utf8',windowsHide:true});
if(check.status!==0||check.stdout.trim()!=='absent')throw Error('Skipped: startup registration is present or unavailable');
const settings=path.join(tmp,'settings.json'),state=path.join(tmp,'state.json'),themes=path.join(tmp,'custom-themes.json'),assets=path.join(tmp,'background-assets');fs.mkdirSync(assets);
fs.writeFileSync(settings,JSON.stringify({SchemaVersion:1,Language:'ru',Theme:'daylight',ZoomFactor:1.2,StartupTab:'garage',RememberWindow:false,ShowZoomNotice:false,GroupGarageModels:true,RadarShowScale:false,RadarRememberReference:true,RadarFill:'never',GameDirectory:'C:\\TestGame'}));
const stateText=JSON.stringify({Version:2,SavedAt:'2026-01-01T00:00:00Z',Owned:[],Overrides:{},Garage:[]}),themeText=JSON.stringify({Version:1,Themes:[]});fs.writeFileSync(state,stateText);fs.writeFileSync(themes,themeText);fs.writeFileSync(path.join(assets,'sentinel'),'keep');
async function until(fn,message){let last;for(let i=0;i<120;i++){try{if(await fn())return}catch(e){last=e}await sleep(250)}throw Error(message+(last?': '+last.message:''))}
(async()=>{let app,ws,lockProc;try{
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 app=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let page;
 await until(async()=>{if(app.exitCode!==null)throw Error('Application exited');const all=await(await fetch(`http://127.0.0.1:${port}/json`)).json();page=all.find(p=>p.type==='page'&&p.webSocketDebuggerUrl&&p.url.includes('horizon-archive.localhost'));return !!page},'WebView unavailable');
 ws=new WebSocket(page.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let n=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data),x=waiting.get(m.id);if(x){waiting.delete(m.id);m.error?x.reject(Error(m.error.message)):x.resolve(m.result)}};
 const send=(method,params={})=>new Promise((resolve,reject)=>{const i=++n;waiting.set(i,{resolve,reject});ws.send(JSON.stringify({id:i,method,params}))});
 const evaluate=async expression=>{const r=await send('Runtime.evaluate',{expression,returnByValue:true});if(r.exceptionDetails)throw Error(JSON.stringify(r.exceptionDetails));return r.result.value};
 await until(()=>evaluate("!!document.querySelector('[data-settings-reset=general]')"),'UI unavailable');
 async function reset(group,expected){
   const before=fs.readFileSync(settings,'utf8');fs.writeFileSync(settings,'{broken');
   await evaluate(`window.confirm=()=>true;document.querySelector('#settings-open').click();document.querySelector('[data-settings-reset=${group}]').click()`);
   await until(()=>evaluate("!document.querySelector('.settings-dialog').inert && !document.querySelector('#settings-error').hidden"),group+' failure not reported');
   if(fs.readFileSync(settings,'utf8')!=='{broken')throw Error(group+' failure overwrote corrupted test data');fs.writeFileSync(settings,before);
   lockProc=spawn(process.env.HORIZON_ARCHIVE_TEST_DOTNET||'dotnet',['run','--no-build','--project',path.join(root,'tools/GarageProbe'),'--','--hold-settings-test',settings],{cwd:root,stdio:['pipe','pipe','pipe'],windowsHide:true});
   await new Promise((resolve,reject)=>{let output='';const timer=setTimeout(()=>reject(Error('Settings lock timeout')),10000);lockProc.stdout.on('data',data=>{output+=data;if(output.includes('LOCKED')){clearTimeout(timer);resolve()}});lockProc.once('error',reject);lockProc.once('exit',code=>{if(code!==0)reject(Error('Settings lock failed: '+code))})});
   await evaluate(`document.querySelector('#settings-error').hidden=true;document.querySelector('[data-settings-reset=${group}]').click()`);
   await until(()=>evaluate("!document.querySelector('.settings-dialog').inert && !document.querySelector('#settings-error').hidden"),group+' write failure not reported');
   lockProc.stdin.end('\n');await new Promise(resolve=>lockProc.exitCode!==null?resolve():lockProc.once('exit',resolve));lockProc=null;
   if(fs.readFileSync(settings,'utf8')!==before)throw Error(group+' write failure changed settings');
   await evaluate(`document.querySelector('[data-settings-reset=${group}]').click()`);
   await until(()=>{try{return expected(JSON.parse(fs.readFileSync(settings,'utf8')))}catch{return false}},group+' settings not saved');
   await until(()=>evaluate("!!document.querySelector('[data-settings-reset=general]') && !document.querySelector('.settings-dialog').inert"),group+' UI did not reload');
 }
 await reset('general',s=>s.StartupTab==='catalog'&&s.RememberWindow===true&&s.Theme==='daylight'&&s.GroupGarageModels===true);
 await reset('radar',s=>s.RadarShowScale===true&&s.RadarRememberReference===false&&s.RadarFill==='auto'&&s.Theme==='daylight');
 await reset('appearance',s=>s.Theme==='horizon'&&s.ZoomFactor===1&&s.GroupGarageModels===true&&s.GameDirectory==='C:\\TestGame');
 if(fs.readFileSync(state,'utf8')!==stateText||fs.readFileSync(themes,'utf8')!==themeText||fs.readFileSync(path.join(assets,'sentinel'),'utf8')!=='keep')throw Error('User-data fixture changed');
 const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,'reset.png'),Buffer.from(shot.data,'base64'));
 const close=spawnSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'invoke-backup-dialog.ps1'),String(app.pid),'Закрыть'],{encoding:'utf8',timeout:12000,windowsHide:true});if(close.status!==0)throw Error('Close failed: '+close.stderr);
 await until(()=>app.exitCode!==null,'Application did not close');if(app.exitCode!==0)throw Error('Unexpected exit '+app.exitCode);
 console.log('Native section reset errors and success passed; isolated screenshot:',path.join(tmp,'reset.png'));
}finally{if(lockProc&&lockProc.exitCode===null)lockProc.kill();ws?.close();if(app&&app.exitCode===null){app.kill();await Promise.race([new Promise(r=>app.once('exit',r)),sleep(5000)])}}})().catch(e=>{console.error(e);process.exitCode=1});
