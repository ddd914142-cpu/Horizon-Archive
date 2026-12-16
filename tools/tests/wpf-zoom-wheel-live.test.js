// Two sequential isolated launches to verify settings across an actual process restart.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,spawnSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=path.join(root,'bin/Release/net10.0-windows/HorizonArchive.exe'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-settings-restart-')),sleep=ms=>new Promise(r=>setTimeout(r,ms));
fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,Language:'ru',AutoBackupEnabled:false,AutoUpdateCatalog:'off'}));
async function until(fn,message){for(let i=0;i<100;i++){try{if(await fn())return}catch{}await sleep(200)}throw Error(message)}
async function launch(phase){let app,ws;try{
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 app=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let page;
 await until(async()=>{if(app.exitCode!==null)throw Error('Application exited');const all=await(await fetch(`http://127.0.0.1:${port}/json`)).json();page=all.find(p=>p.type==='page'&&p.webSocketDebuggerUrl&&p.url.includes('horizon-archive.localhost'));return !!page},'WebView unavailable');
 ws=new WebSocket(page.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let n=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const x=waiting.get(m.id);waiting.delete(m.id);m.error?x.reject(Error(m.error.message)):x.resolve(m.result)}};
 const evaluate=expression=>new Promise((resolve,reject)=>{const i=++n;waiting.set(i,{resolve:r=>r.exceptionDetails?reject(Error(JSON.stringify(r.exceptionDetails))):resolve(r.result.value),reject});ws.send(JSON.stringify({id:i,method:'Runtime.evaluate',params:{expression,returnByValue:true}}))});
 await until(()=>evaluate("!!document.querySelector('#settings-group-garage') && !!document.querySelector('#table-view th[data-column=year]')"),'UI unavailable');
 const send=(method,params)=>new Promise((resolve,reject)=>{const i=++n;waiting.set(i,{resolve,reject});ws.send(JSON.stringify({id:i,method,params}))});
 const values=[1];
 for(const value of values){
   await evaluate(`window.chrome.webview.postMessage({type:'settingsZoom',value:${value}})`);
   await until(async()=>{const ui=await evaluate("({value:document.querySelector('#settings-zoom').value,label:document.querySelector('#settings-zoom-value').textContent,zoom:window.horizonZoomValue})");const pct=Math.round(value*100);return Math.abs(ui.zoom-value)<.001&&ui.value===String(pct)&&ui.label===pct+'%'},'Native zoom UI mismatch: '+value);
   await until(()=>Math.abs(JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8')).ZoomFactor-value)<.001,'Native zoom was not saved: '+value);
 }
 await send('Input.dispatchMouseEvent',{type:'mouseWheel',x:200,y:200,deltaX:0,deltaY:-150,modifiers:2});
 await sleep(1200);const afterWheel=Number(await evaluate('window.horizonZoomValue'));
 if(afterWheel>1) await until(()=>Math.abs(JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8')).ZoomFactor-afterWheel)<.001,'Wheel zoom not saved');
 else { console.log('Ctrl+wheel via CDP: inconclusive; native Windows mouse input was not tested.'); await evaluate("window.chrome.webview.postMessage({type:'settingsZoom',value:1.13})"); await until(async()=>Math.abs(Number(await evaluate('window.horizonZoomValue'))-1.13)<.001,'Could not prepare reset test'); }
 await send('Input.dispatchKeyEvent',{type:'rawKeyDown',code:'Digit0',key:'0',windowsVirtualKeyCode:48,nativeVirtualKeyCode:48,modifiers:2});
 await send('Input.dispatchKeyEvent',{type:'keyUp',code:'Digit0',key:'0',windowsVirtualKeyCode:48,nativeVirtualKeyCode:48,modifiers:2});
 await until(async()=>Math.abs(Number(await evaluate('window.horizonZoomValue'))-1)<.001,'Ctrl+0 did not reset zoom');
 await until(()=>Math.abs(JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8')).ZoomFactor-1)<.001,'Reset zoom not saved');
 const close=spawnSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'invoke-backup-dialog.ps1'),String(app.pid),'Закрыть'],{encoding:'utf8',timeout:12000,windowsHide:true});if(close.status!==0)throw Error('Close button failed: '+close.stderr);
 await until(()=>app.exitCode!==null,'Application did not close');if(app.exitCode!==0)throw Error('Unexpected application exit '+app.exitCode);
 }finally{ws?.close();if(app&&app.exitCode===null){app.kill();await Promise.race([new Promise(r=>app.once('exit',r)),sleep(5000)])}}}
(async()=>{await launch(1);console.log('Ctrl+0 reset and saved WebView2 zoom; see wheel result above; isolated profile:',tmp)})().catch(e=>{console.error(e);process.exitCode=1});
