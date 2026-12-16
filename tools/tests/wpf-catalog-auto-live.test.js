// Isolated app profile; downloads only the public catalogue and uses no game save.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),crypto=require('node:crypto'),{spawn}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=path.join(root,'bin/Release/net10.0-windows/HorizonArchive.exe'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-catalog-auto-'));
const settingsPath=path.join(tmp,'settings.json'),catalogPath=path.join(tmp,'catalog.json'),sleep=ms=>new Promise(r=>setTimeout(r,ms));
async function until(fn,message){for(let i=0;i<180;i++){try{if(await fn())return}catch{}await sleep(250)}throw Error(message)}
async function run(action,offline=false){
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 const env={...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`};if(offline)Object.assign(env,{HTTP_PROXY:'http://127.0.0.1:9',HTTPS_PROXY:'http://127.0.0.1:9',ALL_PROXY:'http://127.0.0.1:9',NO_PROXY:''});
 const proc=spawn(exe,[],{env,stdio:'ignore'});let ws;
 try{
  let target;for(let i=0;i<120;i++){if(proc.exitCode!==null)throw Error('Application exited '+proc.exitCode);try{const pages=await(await fetch(`http://127.0.0.1:${port}/json`)).json();target=pages.find(x=>x.type==='page'&&x.webSocketDebuggerUrl&&x.url.includes('horizon-archive.localhost'));if(target)break}catch{}await sleep(250)}if(!target)throw Error('WebView target unavailable');
  ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let id=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const w=waiting.get(m.id);waiting.delete(m.id);m.error?w.reject(Error(m.error.message)):w.resolve(m.result)}};
  const send=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;waiting.set(n,{resolve,reject});ws.send(JSON.stringify({id:n,method,params}))});
  const evaluate=async expression=>{const r=await send('Runtime.evaluate',{expression,returnByValue:true});if(r.exceptionDetails)throw Error(JSON.stringify(r.exceptionDetails));return r.result.value};
  await until(()=>evaluate("!!document.querySelector('#settings-catalog-auto')"),'Settings missing');await action({evaluate,send});
 }finally{ws?.close();if(proc.exitCode===null){proc.kill();await Promise.race([new Promise(r=>proc.once('exit',r)),sleep(5000)])}}
}
(async()=>{try{
 await run(async({evaluate,send})=>{
  await sleep(1000);if(fs.existsSync(catalogPath))throw Error('Catalogue updated while disabled');
  await evaluate("document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=data]').click();(()=>{let s=document.querySelector('#settings-catalog-auto');s.value='daily';s.dispatchEvent(new Event('change',{bubbles:true}))})()");
  await until(()=>JSON.parse(fs.readFileSync(settingsPath,'utf8')).AutoUpdateCatalog==='daily','Schedule not persisted');
  const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,'settings.png'),Buffer.from(shot.data,'base64'));
 });
 await run(async({evaluate})=>{await until(()=>fs.existsSync(catalogPath),'Public catalogue did not download');await until(()=>evaluate("!document.querySelector('#update-catalog').disabled"),'Catalogue update did not finish')});
 const first=crypto.createHash('sha256').update(fs.readFileSync(catalogPath)).digest('hex');
 await run(async({evaluate})=>{await sleep(3000);if(crypto.createHash('sha256').update(fs.readFileSync(catalogPath)).digest('hex')!==first)throw Error('Daily schedule ran too soon');await evaluate("(()=>{let s=document.querySelector('#settings-catalog-auto');s.value='startup';s.dispatchEvent(new Event('change',{bubbles:true}))})()");await until(()=>JSON.parse(fs.readFileSync(settingsPath,'utf8')).AutoUpdateCatalog==='startup','Startup schedule not saved')});
 await run(async({evaluate})=>{await until(async()=>String(await evaluate("document.querySelector('#update-status').textContent")).includes('Каталог не изменён'),'Offline failure not reported');if(crypto.createHash('sha256').update(fs.readFileSync(catalogPath)).digest('hex')!==first)throw Error('Failure changed catalogue');await evaluate('location.reload()');await sleep(3000);if(String(await evaluate("document.querySelector('#update-status').textContent")).includes('Каталог не изменён'))throw Error('Page reload retried failed update')},true);
 console.log('Catalogue auto update: off, setting, real download, daily interval and offline preservation passed. Screenshot:',path.join(tmp,'settings.png'));
 }finally{console.log('Test processes closed; isolated test profile retained:',tmp)}
})().catch(error=>{console.error(error);process.exitCode=1});
