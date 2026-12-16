// Exercise the real tray and second-instance activation using an isolated profile.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,execFileSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=path.join(root,'bin/Release/net10.0-windows/HorizonArchive.exe'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-tray-live-')),sleep=ms=>new Promise(r=>setTimeout(r,ms));
async function until(fn,message){for(let i=0;i<100;i++){try{if(await fn())return}catch{}await sleep(200)}throw Error(message)}
async function main(){
 let app,ws;try{
  fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,Language:'ru',AutoBackupEnabled:false,AutoUpdateCatalog:'off'}));
  const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
  const env={...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`};
  app=spawn(exe,[],{env,stdio:'ignore'});let target;
  await until(async()=>{if(app.exitCode!==null)throw Error('Application exited');try{const pages=await(await fetch(`http://127.0.0.1:${port}/json`)).json();target=pages.find(x=>x.type==='page'&&x.webSocketDebuggerUrl&&x.url.includes('horizon-archive.localhost'));return !!target}catch{return false}},'WebView unavailable');
  ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let id=0;const waiting=new Map();
  ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const w=waiting.get(m.id);waiting.delete(m.id);m.error?w.reject(Error(m.error.message)):w.resolve(m.result)}};
  const evaluate=expression=>new Promise((resolve,reject)=>{const n=++id;waiting.set(n,{resolve:r=>r.exceptionDetails?reject(Error(JSON.stringify(r.exceptionDetails))):resolve(r.result.value),reject});ws.send(JSON.stringify({id:n,method:'Runtime.evaluate',params:{expression,returnByValue:true}}))});
  const state=action=>JSON.parse(execFileSync('python',[path.join(__dirname,'window-control.py'),String(app.pid),action],{encoding:'utf8',timeout:5000,windowsHide:true}));
  const saved=()=>JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8'));
  async function second(){const p=spawn(exe,[],{env,stdio:'ignore'});await until(()=>p.exitCode!==null,'Second instance did not exit');if(p.exitCode!==0)throw Error('Second instance failed')}
  await until(()=>evaluate("!!document.querySelector('#tray-minimize')"),'Tray settings missing');
  await evaluate("document.querySelector('#settings-open').click();document.querySelector('#tray-minimize').click()");
  await until(()=>saved().MinimizeToTray===true,'Minimize setting not saved');await until(()=>evaluate("!document.querySelector('#tray-close-action').disabled"),'Tray controls busy');
  await evaluate("(()=>{let s=document.querySelector('#tray-close-action');s.value='tray';s.dispatchEvent(new Event('change',{bubbles:true}))})()");
  await until(()=>saved().CloseAction==='tray','Close action not saved');
  await evaluate("HorizonThemes.show(document.documentElement,'midnight')");await sleep(500);
  state('maximize');await until(()=>state('state').maximized,'Window did not maximize');state('minimize');await until(()=>!state('state').visible,'Window did not minimize to tray');
  await second();await until(()=>state('state').visible&&state('state').maximized,'Second launch did not restore maximized window');
  state('close');await until(()=>!state('state').visible,'Close action did not hide window');await second();await until(()=>state('state').visible,'Second launch did not restore hidden window');
  await evaluate("HorizonThemes.apply(document.documentElement,'horizon',{'app.icon':'#ff3366'})");await sleep(500);
  await until(()=>evaluate("!document.querySelector('#tray-close-action').disabled"),'Tray controls unavailable after restore');
  await evaluate("(()=>{let s=document.querySelector('#tray-close-action');s.value='exit';s.dispatchEvent(new Event('change',{bubbles:true}))})()");await until(()=>saved().CloseAction==='exit','Exit action not saved');
  await until(()=>evaluate("!document.querySelector('#tray-minimize').disabled"),'Tray controls busy');await evaluate("document.querySelector('#tray-minimize').click()");await until(()=>saved().MinimizeToTray===false,'Tray disabled setting not saved');
  state('close');await until(()=>app.exitCode!==null,'Window did not exit when configured');
  console.log('WPF tray: minimize, close-to-tray, second-instance restore, maximized state and normal exit passed.');
 }finally{ws?.close();if(app&&app.exitCode===null){app.kill();await Promise.race([new Promise(r=>app.once('exit',r)),sleep(5000)])}console.log('Test application closed; isolated profile:',tmp)}
}
main().catch(error=>{console.error(error);process.exitCode=1});
