// Isolated WebView2 integration: cache clearing must preserve user data.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=process.env.HORIZON_ARCHIVE_TEST_EXE||path.join(root,'bin/Release/net10.0-windows/HorizonArchive.exe');
const tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-cache-live-')),sleep=ms=>new Promise(r=>setTimeout(r,ms));
const file=path.join(tmp,'settings.json');
fs.writeFileSync(file,JSON.stringify({SchemaVersion:1,Language:'ru',ZoomFactor:1,AutoBackupEnabled:false,AutoUpdateCatalog:'off'}));
const sentinel=path.join(tmp,'unrelated-game-file');fs.writeFileSync(sentinel,'do not touch');
fs.mkdirSync(path.join(tmp,'locales'));fs.mkdirSync(path.join(tmp,'background-assets'));
const resources={
 'state.json':JSON.stringify({Version:2,SavedAt:'2026-01-01T00:00:00Z',Owned:['fixture'],Overrides:{fixture:true},Garage:[]}),
 'custom-themes.json':JSON.stringify({Version:1,Themes:[]}),
 'backgrounds.json':JSON.stringify({Version:1,Items:[]}),
 'locales/fr.json':JSON.stringify({'settings.title':'Fixture'}),
 'background-assets/fixture.png':Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/lOUAAAAASUVORK5CYII=','base64')
};
for(const [name,content] of Object.entries(resources))fs.writeFileSync(path.join(tmp,name),content);
async function until(predicate,message){for(let i=0;i<100;i++){if(await predicate())return;await sleep(200)}throw Error(message)}
async function main(){
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 const proc=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let ws;
 try{
  let target;await until(async()=>{if(proc.exitCode!==null)throw Error('Application exited '+proc.exitCode);try{const pages=await(await fetch(`http://127.0.0.1:${port}/json`)).json();target=pages.find(x=>x.type==='page'&&x.webSocketDebuggerUrl&&x.url.includes('horizon-archive.localhost'));return !!target}catch{return false}},'WebView target unavailable');
  ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let id=0;const waiting=new Map();
  ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const w=waiting.get(m.id);waiting.delete(m.id);m.error?w.reject(Error(m.error.message)):w.resolve(m.result)}};
  const send=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;waiting.set(n,{resolve,reject});ws.send(JSON.stringify({id:n,method,params}))});
  const evaluate=async expression=>{const r=await send('Runtime.evaluate',{expression,returnByValue:true});if(r.exceptionDetails)throw Error(JSON.stringify(r.exceptionDetails));return r.result.value};
  await until(()=>evaluate("!!document.querySelector('#cache-clear')"),'Cache controls unavailable');
  await evaluate("document.querySelector('#settings-show-zoom-notice').click()");
  await until(()=>JSON.parse(fs.readFileSync(file,'utf8')).ShowZoomNotice===false,'Zoom notice setting not saved');
  await until(()=>evaluate("!document.querySelector('#settings-show-zoom-notice').checked"),'Zoom notice setting not acknowledged');
  await evaluate('location.reload()');await until(()=>evaluate("document.querySelector('#settings-show-zoom-notice') && !document.querySelector('#settings-show-zoom-notice').checked"),'Zoom notice setting not restored');
  await until(()=>evaluate("!!document.querySelector('#cache-clear')"),'Cache controls unavailable after reload');
  await evaluate("localStorage.setItem('test-cache-preserve','saved');document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=data]').click()");
  await until(()=>evaluate("!document.querySelector('#cache-clear').disabled && !document.querySelector('#cache-size').textContent.includes('Подсчёт')"),'Cache measurement did not finish');
  await evaluate("window.__cacheClearObserved=false;{const original=window.horizonCacheCleared;window.horizonCacheCleared=info=>{window.__cacheClearObserved=true;original(info)}}document.querySelector('#cache-clear').click()");
  await until(()=>evaluate("window.__cacheClearObserved && !document.querySelector('#cache-clear').disabled"),'Cache clear did not finish');
  if(await evaluate("localStorage.getItem('test-cache-preserve')")!=='saved')throw Error('Local storage was cleared');
  if(JSON.parse(fs.readFileSync(file,'utf8')).Language!=='ru'||fs.readFileSync(sentinel,'utf8')!=='do not touch')throw Error('Data files changed');
  for(const [name,content] of Object.entries(resources))if(!fs.readFileSync(path.join(tmp,name)).equals(Buffer.from(content)))throw Error('User resource changed: '+name);
  for(const [width,height] of [[1200,800],[800,650],[650,550]]){
   await send('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor:1,mobile:false});await sleep(300);
   const visible=await evaluate(`(()=>{const nav=document.querySelector('.settings-nav'),last=nav.querySelector('button:last-child');last.scrollIntoView({block:'nearest',inline:'nearest'});const n=nav.getBoundingClientRect(),b=last.getBoundingClientRect();return b.top>=n.top-1&&b.bottom<=n.bottom+1&&b.left>=n.left-1&&b.right<=n.right+1})()`);
   if(!visible)throw Error('Last settings section is clipped at '+width+'x'+height);
   const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,`settings-${width}.png`),Buffer.from(shot.data,'base64'));
  }
  console.log('WPF/WebView2 cache measurement and clear preserved localStorage, settings and unrelated file. Screenshots:',tmp);
 }finally{ws?.close();if(proc.exitCode===null){proc.kill();await Promise.race([new Promise(r=>proc.once('exit',r)),sleep(5000)])}console.log('Isolated test application closed.');}
}
main().catch(error=>{console.error(error);process.exitCode=1});
