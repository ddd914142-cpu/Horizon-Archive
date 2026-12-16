// Import a synthetic settings file and check that native window behavior changes immediately.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,execFileSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=process.env.HORIZON_ARCHIVE_TEST_EXE||path.join(root,'bin/Release/net10.0-windows/HorizonArchive.exe'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-import-tray-')),sleep=ms=>new Promise(r=>setTimeout(r,ms));
const input=path.join(tmp,'import.json');fs.writeFileSync(input,JSON.stringify({Format:'HorizonArchiveSettings',Version:1,Settings:{SchemaVersion:1,Language:'ru',CloseAction:'tray',MinimizeToTray:false}}));
fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,Language:'ru',CloseAction:'exit',MinimizeToTray:false}));
async function until(fn,message){for(let i=0;i<100;i++){try{if(await fn())return}catch{}await sleep(250)}throw Error(message)}
async function main(){let app,ws;try{
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 const env={...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`};
 app=spawn(exe,[],{env,stdio:'ignore'});let target;
 await until(async()=>{if(app.exitCode!==null)throw Error('Application exited');try{const pages=await(await fetch(`http://127.0.0.1:${port}/json`)).json();target=pages.find(x=>x.type==='page'&&x.webSocketDebuggerUrl&&x.url.includes('horizon-archive.localhost'));return !!target}catch{return false}},'WebView unavailable');
 ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let id=0;const waiting=new Map();
 ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const w=waiting.get(m.id);waiting.delete(m.id);m.error?w.reject(Error(m.error.message)):w.resolve(m.result)}};
 const evaluate=expression=>new Promise((resolve,reject)=>{const n=++id;waiting.set(n,{resolve:r=>r.exceptionDetails?reject(Error(JSON.stringify(r.exceptionDetails))):resolve(r.result.value),reject});ws.send(JSON.stringify({id:n,method:'Runtime.evaluate',params:{expression,returnByValue:true}}))});
 const state=action=>JSON.parse(execFileSync('python',[path.join(__dirname,'window-control.py'),String(app.pid),action],{encoding:'utf8',timeout:5000,windowsHide:true}));
 const button=text=>execFileSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'invoke-backup-dialog.ps1'),'-TargetPid',String(app.pid),'-ButtonText',text],{encoding:'utf8',timeout:7000,stdio:['ignore','pipe','pipe'],windowsHide:true});
 await until(()=>evaluate("document.readyState==='complete' && typeof render==='function' && document.querySelector('#background-select')?.options.length>=2"),'UI unavailable');
 await evaluate("document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=data]').click();document.querySelector('#settings-import-file').click()");
 await until(()=>{try{execFileSync('python',[path.join(__dirname,'inspect-backup-dialog.py'),String(app.pid),input,'submit'],{encoding:'utf8',timeout:10000,stdio:['ignore','pipe','pipe'],windowsHide:true});return true}catch{return false}},'Settings file dialog unavailable');
 await until(()=>{try{button('Продолжить');return true}catch{return false}},'Settings confirmation unavailable');
 await until(()=>JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8')).CloseAction==='tray','Imported tray setting not saved');
 await until(()=>evaluate("document.querySelector('#tray-close-action')?.value==='tray'"),'Imported UI not refreshed');
 state('close');await until(()=>!state('state').visible,'Imported close-to-tray did not apply immediately');
 const second=spawn(exe,[],{env,stdio:'ignore'});await until(()=>second.exitCode!==null,'Second instance did not exit');await until(()=>state('state').visible,'Could not restore hidden window');
 await evaluate("document.querySelector('#settings-open').click();(()=>{let s=document.querySelector('#tray-close-action');s.value='exit';s.dispatchEvent(new Event('change',{bubbles:true}))})()");
 await until(()=>JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8')).CloseAction==='exit','Normal close was not saved');state('close');await until(()=>app.exitCode!==null,'Application did not close');
 console.log('Isolated WPF: imported close-to-tray applied immediately, restored and exited normally.');
 }finally{ws?.close();if(app&&app.exitCode===null){app.kill();await Promise.race([new Promise(r=>app.once('exit',r)),sleep(5000)])}console.log('Test application closed; isolated profile:',tmp)}
}
main().catch(error=>{console.error(error);process.exitCode=1});
