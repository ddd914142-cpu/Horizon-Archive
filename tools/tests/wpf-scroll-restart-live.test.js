// Native restart test with an isolated profile; no game save is used.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,spawnSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=process.env.HORIZON_ARCHIVE_TEST_EXE||path.join(root,'bin/Release/net10.0-windows/HorizonArchive.exe'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-scroll-restart-')),sleep=ms=>new Promise(r=>setTimeout(r,ms));
fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,RememberScroll:true,RememberWindow:true,Language:'ru'}));
const name='1968 Abarth 595 esseesse',garage=Array.from({length:80},(_,i)=>({InstanceId:i+1,CarId:100,Class:'D',Pi:100,RawPi:.1,Name:name,CatalogName:name,Make:'Abarth',Year:1968,IsFavorite:false,Upgrades:[],PurchasedParts:[]}));
fs.writeFileSync(path.join(tmp,'state.json'),JSON.stringify({Version:2,SavedAt:'2026-01-01T00:00:00Z',Owned:[name],Overrides:{},Garage:garage}));
async function until(fn,message){let last;for(let i=0;i<120;i++){try{if(await fn())return}catch(e){last=e}await sleep(250)}throw Error(message+(last?': '+last.message:''))}
async function run(restart){let app,ws;try{
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 const launchExe=!restart&&process.env.HORIZON_ARCHIVE_TEST_PREVIOUS_EXE||exe;
 app=spawn(launchExe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let page;
 await until(async()=>{if(app.exitCode!==null)throw Error('Application exited');const all=await(await fetch(`http://127.0.0.1:${port}/json`)).json();page=all.find(p=>p.type==='page'&&p.webSocketDebuggerUrl&&p.url.includes('horizon-archive.localhost'));return !!page},'WebView unavailable');
 ws=new WebSocket(page.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let n=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data),x=waiting.get(m.id);if(x){waiting.delete(m.id);m.error?x.reject(Error(m.error.message)):x.resolve(m.result)}};
 const evaluate=expression=>new Promise((resolve,reject)=>{const i=++n;waiting.set(i,{resolve:r=>r.exceptionDetails?reject(Error(JSON.stringify(r.exceptionDetails))):resolve(r.result.value),reject});ws.send(JSON.stringify({id:i,method:'Runtime.evaluate',params:{expression,returnByValue:true}}))});
 await until(()=>evaluate("document.querySelectorAll('#rows tr').length>500"),'Catalogue unavailable');
 if(!restart){
   const resized=spawnSync('python',[path.join(__dirname,'window-control.py'),String(app.pid),'resize','900','700'],{encoding:'utf8',timeout:7000,windowsHide:true});if(resized.status!==0)throw Error(resized.stderr);await sleep(500);
   const result=await evaluate("(()=>{let s=document.querySelector('#table-view .scroll');s.scrollTop=500;s.scrollLeft=50;return {top:s.scrollTop,left:s.scrollLeft}})()");if(result.top<450||result.left<40)throw Error('Cannot set scroll: '+JSON.stringify(result));await sleep(500);
   await evaluate("document.querySelector('#tab-garage').click()");await until(()=>evaluate("document.querySelectorAll('#garage-rows tr').length===80"),'Garage fixture unavailable');await sleep(300);
   const garagePosition=await evaluate("(()=>{let s=document.querySelector('#garage-table-view .scroll');s.scrollTop=700;s.scrollLeft=60;return {top:s.scrollTop,left:s.scrollLeft}})()");if(garagePosition.top<650||garagePosition.left<40)throw Error('Cannot set garage scroll: '+JSON.stringify(garagePosition));await sleep(500);
 }else{
   await sleep(600);const result=await evaluate("(()=>{let s=document.querySelector('#table-view .scroll');return {top:s.scrollTop,left:s.scrollLeft,maxX:s.scrollWidth-s.clientWidth,maxY:s.scrollHeight-s.clientHeight,width:innerWidth,stored:JSON.parse(localStorage.getItem('ha-scroll-preferences-v1'))}})()");
   if(Math.abs(result.top-Math.min(result.stored.catalogTable,result.maxY))>2||Math.abs(result.left-Math.min(result.stored.catalogTableX,result.maxX))>2)throw Error('Scroll not restored: '+JSON.stringify(result));console.log('Native restart restored table scroll:',JSON.stringify(result));
   await evaluate("document.querySelector('#tab-garage').click()");await until(()=>evaluate("document.querySelectorAll('#garage-rows tr').length===80"),'Garage fixture unavailable after restart');await sleep(600);
   const restoredGarage=await evaluate("(()=>{let s=document.querySelector('#garage-table-view .scroll');return {top:s.scrollTop,left:s.scrollLeft,maxX:s.scrollWidth-s.clientWidth,maxY:s.scrollHeight-s.clientHeight,stored:JSON.parse(localStorage.getItem('ha-scroll-preferences-v1'))}})()");
   if(Math.abs(restoredGarage.top-Math.min(restoredGarage.stored.garageTable,restoredGarage.maxY))>2||Math.abs(restoredGarage.left-Math.min(restoredGarage.stored.garageTableX,restoredGarage.maxX))>2||restoredGarage.stored.garageTable<650||restoredGarage.stored.garageTableX<40)throw Error('Garage scroll not restored: '+JSON.stringify(restoredGarage));console.log('Native restart restored independent garage scroll:',JSON.stringify(restoredGarage));
 }
 const close=spawnSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'invoke-backup-dialog.ps1'),String(app.pid),'Закрыть'],{encoding:'utf8',timeout:12000,windowsHide:true});if(close.status!==0)throw Error('Close failed: '+close.stderr);await until(()=>app.exitCode!==null,'Application did not close');if(app.exitCode!==0)throw Error('Unexpected exit '+app.exitCode);
}finally{ws?.close();if(app&&app.exitCode===null){app.kill();await Promise.race([new Promise(r=>app.once('exit',r)),sleep(5000)])}}}
(async()=>{await run(false);await run(true);console.log('Isolated profile:',tmp)})().catch(e=>{console.error(e);process.exitCode=1});
