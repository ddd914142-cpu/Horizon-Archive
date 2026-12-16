// Hold an isolated catalog request open to exercise the native close confirmation.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,spawnSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=path.join(root,'bin/Release/net10.0-windows/HorizonArchive.exe'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-close-busy-')),sleep=ms=>new Promise(r=>setTimeout(r,ms));
async function until(fn,message){for(let i=0;i<100;i++){if(await fn())return;await sleep(200)}throw Error(message)}
async function main(){
 let app,ws,proxy,socket;
 try{
  fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,Language:'ru',AutoBackupEnabled:false,AutoUpdateCatalog:'off'}));
  proxy=net.createServer(client=>{client.once('data',()=>{socket=client})});await new Promise((resolve,reject)=>{proxy.once('error',reject);proxy.listen(0,'127.0.0.1',resolve)});
  const cdpPort=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
  const proxyUrl=`http://127.0.0.1:${proxy.address().port}`;
  app=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,HTTPS_PROXY:proxyUrl,HTTP_PROXY:proxyUrl,ALL_PROXY:proxyUrl,NO_PROXY:'localhost,127.0.0.1',WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${cdpPort} --remote-allow-origins=*`},stdio:'ignore'});
  let target;await until(async()=>{if(app.exitCode!==null)throw Error('Application exited early');try{const pages=await(await fetch(`http://127.0.0.1:${cdpPort}/json`)).json();target=pages.find(x=>x.type==='page'&&x.webSocketDebuggerUrl&&x.url.includes('horizon-archive.localhost'));return !!target}catch{return false}},'WebView unavailable');
  ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let id=0;const waiting=new Map();
  ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const w=waiting.get(m.id);waiting.delete(m.id);m.error?w.reject(Error(m.error.message)):w.resolve(m.result)}};
  const evaluate=expression=>new Promise((resolve,reject)=>{const n=++id;waiting.set(n,{resolve:r=>r.exceptionDetails?reject(Error(JSON.stringify(r.exceptionDetails))):resolve(r.result.value),reject});ws.send(JSON.stringify({id:n,method:'Runtime.evaluate',params:{expression,returnByValue:true}}))});
  await until(()=>evaluate("document.querySelector('#background-select')?.options.length>=2"),'UI unavailable');await evaluate("document.querySelector('#update-catalog').click()");await until(()=>!!socket,'Catalog request did not reach test proxy');
  function invoke(label){const r=spawnSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'invoke-backup-dialog.ps1'),String(app.pid),label],{encoding:'utf8',timeout:12000,windowsHide:true});if(r.status!==0)throw Error('Could not invoke '+label+': '+r.stderr)}
  invoke('Закрыть');invoke('Отмена');await sleep(400);if(app.exitCode!==null)throw Error('Cancel closed application');
  invoke('Закрыть');invoke('Продолжить');await sleep(400);if(app.exitCode!==null)throw Error('Application exited before operation ended');
  socket.end('HTTP/1.1 502 Bad Gateway\r\nContent-Length: 0\r\nConnection: close\r\n\r\n');
  await until(()=>app.exitCode!==null,'Application did not close after operation');
  if(fs.existsSync(path.join(tmp,'catalog.json')))throw Error('Failed request wrote catalog');
  console.log('Isolated WPF: cancel keeps app open; confirmed close waits for catalog operation and then exits.');
 }finally{ws?.close();socket?.destroy();if(app&&app.exitCode===null){app.kill();await Promise.race([new Promise(r=>app.once('exit',r)),sleep(5000)])}if(proxy)await new Promise(r=>proxy.close(r));console.log('Test application and local proxy closed; isolated profile:',tmp)}
}
main().catch(error=>{console.error(error);process.exitCode=1});
