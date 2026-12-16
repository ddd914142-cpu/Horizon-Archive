// Native import of a malformed ZIP must not replace isolated user data.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,execFileSync}=require('node:child_process');
const exe=process.env.HORIZON_ARCHIVE_TEST_EXE;if(!exe)throw Error('Set HORIZON_ARCHIVE_TEST_EXE');
const tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-invalid-backup-')),input=path.join(tmp,'invalid.habackup'),state=path.join(tmp,'state.json'),settings=path.join(tmp,'settings.json'),sleep=ms=>new Promise(r=>setTimeout(r,ms));
fs.writeFileSync(input,Buffer.from([0x50,0x4b,0x03,0x04,0,1,2,3]));
fs.writeFileSync(state,JSON.stringify({Version:2,SavedAt:'2026-01-01T00:00:00Z',Owned:['fixture'],Garage:[],Overrides:{fixture:true}}));
const language=process.env.HORIZON_ARCHIVE_TEST_LANGUAGE||'ru';
fs.writeFileSync(settings,JSON.stringify({SchemaVersion:1,Language:language,AutoBackupEnabled:false,AutoUpdateCatalog:'off'}));
const beforeState=fs.readFileSync(state),beforeSettings=fs.readFileSync(settings);
async function until(fn,message){for(let i=0;i<100;i++){try{if(await fn())return}catch{}await sleep(250)}throw Error(message)}
(async()=>{let app,ws;try{
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 app=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let page;
 await until(async()=>{if(app.exitCode!==null)throw Error('Application exited');const all=await(await fetch(`http://127.0.0.1:${port}/json`)).json();page=all.find(p=>p.type==='page'&&p.webSocketDebuggerUrl&&p.url.includes('horizon-archive.localhost'));return !!page},'WebView unavailable');
 ws=new WebSocket(page.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let n=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const x=waiting.get(m.id);waiting.delete(m.id);m.error?x.reject(Error(m.error.message)):x.resolve(m.result)}};
 const evaluate=expression=>new Promise((resolve,reject)=>{const i=++n;waiting.set(i,{resolve:r=>r.exceptionDetails?reject(Error(JSON.stringify(r.exceptionDetails))):resolve(r.result.value),reject});ws.send(JSON.stringify({id:i,method:'Runtime.evaluate',params:{expression,returnByValue:true}}))});
 await until(()=>evaluate("document.readyState==='complete' && typeof render==='function' && !!document.querySelector('#backup-import')"),'UI unavailable');
 await evaluate("document.querySelector('#backup-import').click()");
 await until(()=>{try{execFileSync('python',[path.join(__dirname,'inspect-backup-dialog.py'),String(app.pid),input,'submit'],{timeout:10000,stdio:'ignore',windowsHide:true});return true}catch{return false}},'Open dialog unavailable');
 const expected=process.env.HORIZON_ARCHIVE_EXPECT_BACKUP_MESSAGE||'Ошибка операции с резервной копией';
 let handle;await until(()=>{try{handle=execFileSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'inspect-native-message.ps1'),'-TargetPid',String(app.pid),'-Expected',expected],{timeout:7000,encoding:'utf8',windowsHide:true}).trim();return /^\d+$/.test(handle)}catch{return false}},'Expected error message unavailable');
 execFileSync('python',['-c',`import sys;from pathlib import Path;sys.path.insert(0,sys.argv[1]);from wpf_media_smoke import capture;capture(int(sys.argv[2]),Path(sys.argv[3]))`,__dirname,handle,path.join(tmp,'error-dialog.png')],{timeout:10000,stdio:'ignore',windowsHide:true});
 await until(()=>{try{execFileSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'invoke-backup-dialog.ps1'),'-TargetPid',String(app.pid),'-ButtonText',language==='en'?'OK':'Понятно'],{timeout:7000,stdio:'ignore',windowsHide:true});return true}catch{return false}},'Error acknowledgement unavailable');
 await until(()=>evaluate("!document.querySelector('#backup-import').disabled"),'Import remained disabled');
 if(!fs.readFileSync(state).equals(beforeState)||!fs.readFileSync(settings).equals(beforeSettings))throw Error('Invalid import changed user data');
 if(fs.readdirSync(tmp).some(name=>name.startsWith('restore-stage-')))throw Error('Restore stage left behind');
 console.log('Malformed backup rejected with expected message; isolated state and settings unchanged; UI recovered:',tmp);
 }finally{ws?.close();if(app&&app.exitCode===null){app.kill();await Promise.race([new Promise(r=>app.once('exit',r)),sleep(5000)])}}})().catch(e=>{console.error(e);process.exitCode=1});
