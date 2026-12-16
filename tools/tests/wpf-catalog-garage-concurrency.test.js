// Real profile is only read to make a checked temporary copy; the application imports that copy.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,spawnSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=path.join(root,'bin/Release/net10.0-windows/HorizonArchive.exe'),tmp=fs.realpathSync.native(fs.mkdtempSync(path.join(os.tmpdir(),'ha-watch-garage-'))),fixture=path.join(tmp,'profile-copy'),statePath=path.join(tmp,'state.json'),sleep=ms=>new Promise(r=>setTimeout(r,ms));
async function until(fn,message){for(let i=0;i<240;i++){try{if(await fn())return}catch{}await sleep(250)}throw Error(message)}
(async()=>{
 let app,ws,proxy;try{
  const copy=spawnSync('dotnet',['run','--no-build','--project',path.join(root,'tools/GarageProbe'),'--','--watch-fixture',fixture],{cwd:root,env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp},encoding:'utf8',timeout:30000,windowsHide:true});
  if(copy.status!==0)throw Error('Could not create isolated fixture: '+copy.stderr);
  fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,ProfilePath:fixture,AutoRefreshGarageOnStartup:true,AutoUpdateCatalog:'startup'}));
  let requests=0,stateAtRequest=false;
  proxy=net.createServer(socket=>{socket.once('data',()=>{requests++;stateAtRequest=fs.existsSync(statePath)&&JSON.parse(fs.readFileSync(statePath,'utf8')).Garage.length>0;socket.end('HTTP/1.1 502 Bad Gateway\r\nContent-Length: 0\r\nConnection: close\r\n\r\n')})});
  await new Promise((resolve,reject)=>{proxy.once('error',reject);proxy.listen(0,'127.0.0.1',resolve)});const proxyPort=proxy.address().port;
  const cdpPort=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
  const proxyUrl=`http://127.0.0.1:${proxyPort}`;
  app=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,HTTPS_PROXY:proxyUrl,HTTP_PROXY:proxyUrl,ALL_PROXY:proxyUrl,NO_PROXY:'',WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${cdpPort} --remote-allow-origins=*`},stdio:'ignore'});
  let target;await until(async()=>{if(app.exitCode!==null)throw Error('Application exited');try{const pages=await(await fetch(`http://127.0.0.1:${cdpPort}/json`)).json();target=pages.find(x=>x.type==='page'&&x.webSocketDebuggerUrl&&x.url.includes('horizon-archive.localhost'));return !!target}catch{return false}},'WebView unavailable');
  ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let id=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const w=waiting.get(m.id);waiting.delete(m.id);m.error?w.reject(Error(m.error.message)):w.resolve(m.result)}};
  const evaluate=expression=>new Promise((resolve,reject)=>{const n=++id;waiting.set(n,{resolve:r=>r.exceptionDetails?reject(Error(JSON.stringify(r.exceptionDetails))):resolve(r.result.value),reject});ws.send(JSON.stringify({id:n,method:'Runtime.evaluate',params:{expression,returnByValue:true}}))});
  await until(()=>requests>0,'Automatic catalogue request missing');
  await until(async()=>String(await evaluate("document.querySelector('#update-status').textContent")).includes('Каталог не изменён'),'Catalogue failure not reported');
  const state=JSON.parse(fs.readFileSync(statePath,'utf8'));if(!stateAtRequest||!state.Garage?.length||requests!==1)throw Error('Catalogue and garage did not serialize correctly');
  if(fs.existsSync(path.join(tmp,'catalog.json')))throw Error('Failed catalogue update wrote a catalogue');
  console.log('Isolated profile imported before catalog request; network failure preserved garage; instances:',state.Garage.length);
 }finally{
  ws?.close();if(app&&app.exitCode===null){app.kill();await Promise.race([new Promise(r=>app.once('exit',r)),sleep(5000)])}if(proxy)await new Promise(r=>proxy.close(r));
  for(const name of ['profile-copy','state.json','settings.json']){const file=path.join(tmp,name);if(fs.existsSync(file))fs.unlinkSync(file)}
  console.log('Closed test app/proxy and removed isolated profile/state; WebView profile retained:',tmp);
 }
})().catch(error=>{console.error(error);process.exitCode=1});
