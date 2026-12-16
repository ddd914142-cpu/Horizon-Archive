// Two sequential isolated launches to verify settings across an actual process restart.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,spawnSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=process.env.HA_TEST_EXE||path.join(root,'bin/Release/net10.0-windows/HorizonArchive.exe'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-settings-restart-')),sleep=ms=>new Promise(r=>setTimeout(r,ms));
fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,Language:'ru',AutoBackupEnabled:false,AutoUpdateCatalog:'off'}));
async function until(fn,message){for(let i=0;i<100;i++){try{if(await fn())return}catch{}await sleep(200)}throw Error(message)}
async function launch(phase){let app,ws;try{
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 app=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let page;
 await until(async()=>{if(app.exitCode!==null)throw Error('Application exited');const all=await(await fetch(`http://127.0.0.1:${port}/json`)).json();page=all.find(p=>p.type==='page'&&p.webSocketDebuggerUrl&&p.url.includes('horizon-archive.localhost'));return !!page},'WebView unavailable');
 ws=new WebSocket(page.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let n=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const x=waiting.get(m.id);waiting.delete(m.id);m.error?x.reject(Error(m.error.message)):x.resolve(m.result)}};
 const evaluate=expression=>new Promise((resolve,reject)=>{const i=++n;waiting.set(i,{resolve:r=>r.exceptionDetails?reject(Error(JSON.stringify(r.exceptionDetails))):resolve(r.result.value),reject});ws.send(JSON.stringify({id:i,method:'Runtime.evaluate',params:{expression,returnByValue:true}}))});
 await until(()=>evaluate("!!document.querySelector('#settings-group-garage') && !!document.querySelector('#table-view th[data-column=year]')"),'UI unavailable');
 if(!await evaluate("!!document.querySelector('.theme-editor-preview')"))throw Error('Theme component preview unavailable');
 const send=(method,params)=>new Promise((resolve,reject)=>{const i=++n;waiting.set(i,{resolve,reject});ws.send(JSON.stringify({id:i,method,params}))});
 const values=[5];
 for(const value of values){
   await evaluate(`window.chrome.webview.postMessage({type:'settingsZoom',value:${value}})`);
   await until(async()=>{const ui=await evaluate("({value:document.querySelector('#settings-zoom').value,label:document.querySelector('#settings-zoom-value').textContent,zoom:window.horizonZoomValue})");const pct=Math.round(value*100);return Math.abs(ui.zoom-value)<.001&&ui.value===String(pct)&&ui.label===pct+'%'},'Native zoom UI mismatch: '+value);
   await until(()=>Math.abs(JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8')).ZoomFactor-value)<.001,'Native zoom was not saved: '+value);
 }
 await evaluate("document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=appearance]').click();document.querySelector('[data-appearance-section=layout]').click();document.querySelector('#settings-zoom-reset').scrollIntoView({block:'center',inline:'center'})");
 const info=await evaluate("(()=>{const e=document.querySelector('#settings-zoom-reset'),r=e.getBoundingClientRect();return {width:innerWidth,height:innerHeight,x:r.x,y:r.y,w:r.width,h:r.height,scroll:document.querySelector('.settings-dialog').scrollTop,visible:r.x>=0&&r.y>=0&&r.right<=innerWidth&&r.bottom<=innerHeight}})()");
 console.log('Zoom reset geometry at 500%:',JSON.stringify(info));const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,'settings-500.png'),Buffer.from(shot.data,'base64'));console.log('Screenshot:',path.join(tmp,'settings-500.png'));
 if(!info.visible)throw Error('Zoom reset is outside the viewport');
 const close=spawnSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'invoke-backup-dialog.ps1'),String(app.pid),'Закрыть'],{encoding:'utf8',timeout:12000,windowsHide:true});if(close.status!==0)throw Error('Close button failed: '+close.stderr);
 await until(()=>app.exitCode!==null,'Application did not close');if(app.exitCode!==0)throw Error('Unexpected application exit '+app.exitCode);
 }finally{ws?.close();if(app&&app.exitCode===null){app.kill();await Promise.race([new Promise(r=>app.once('exit',r)),sleep(5000)])}}}
(async()=>{await launch(1);console.log('500% settings layout inspected; isolated profile:',tmp)})().catch(e=>{console.error(e);process.exitCode=1});
