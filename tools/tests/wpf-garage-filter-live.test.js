// One isolated WPF launch verifies filters for an unmatched garage vehicle.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,spawnSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=process.env.HORIZON_ARCHIVE_TEST_EXE||path.join(root,'bin/preview-0.1.124-dev-win-x64/HorizonArchive.exe'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-settings-restart-')),sleep=ms=>new Promise(r=>setTimeout(r,ms));
fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,Language:'ru',Theme:'daylight',AutoBackupEnabled:false,AutoUpdateCatalog:'off'}));
const garage=[{InstanceId:1,CarId:99,Class:'X',Pi:999,RawPi:.9,Name:'2554 UNSC Warthog',CatalogName:null,Make:'UNSC',Year:2554,IsFavorite:false,Upgrades:[],PurchasedParts:[]}];
fs.writeFileSync(path.join(tmp,'state.json'),JSON.stringify({Version:2,SavedAt:'2026-01-01T00:00:00Z',Owned:[],Overrides:{},Garage:garage}));
async function until(fn,message){for(let i=0;i<100;i++){try{if(await fn())return}catch{}await sleep(200)}throw Error(message)}
async function launch(phase){let app,ws;try{
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 app=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let page;
 await until(async()=>{if(app.exitCode!==null)throw Error('Application exited');const all=await(await fetch(`http://127.0.0.1:${port}/json`)).json();page=all.find(p=>p.type==='page'&&p.webSocketDebuggerUrl&&p.url.includes('horizon-archive.localhost'));return !!page},'WebView unavailable');
 ws=new WebSocket(page.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let n=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const x=waiting.get(m.id);waiting.delete(m.id);m.error?x.reject(Error(m.error.message)):x.resolve(m.result)}};
 const evaluate=expression=>new Promise((resolve,reject)=>{const i=++n;waiting.set(i,{resolve:r=>r.exceptionDetails?reject(Error(JSON.stringify(r.exceptionDetails))):resolve(r.result.value),reject});ws.send(JSON.stringify({id:i,method:'Runtime.evaluate',params:{expression,returnByValue:true}}))});
 await until(()=>evaluate("!!document.querySelector('#settings-group-garage') && !!document.querySelector('#table-view th[data-column=year]')"),'UI unavailable');
 const send=(method,params)=>new Promise((resolve,reject)=>{const i=++n;waiting.set(i,{resolve,reject});ws.send(JSON.stringify({id:i,method,params}))});
 await until(()=>evaluate("window.HA_INITIAL.profile.instances.length===1"),'Garage fixture unavailable');
 const result=await evaluate(`(()=>{setTab('garage');const make=document.querySelector('#garage-make-filter'),year=document.querySelector('#garage-year-from');if(![...make.options].some(o=>o.value==='UNSC')||![...year.options].some(o=>o.value==='2554'))throw Error('Missing garage options');make.value='UNSC';year.value='2554';render();return {rows:visible(true).length,model:document.querySelector('#garage-rows').textContent}})()`);
 if(result.rows!==1||!result.model.includes('Warthog'))throw Error('Filtered car missing');
 const pi=await evaluate(`(()=>{const table=document.querySelector('#garage-rows .pi')?.title;renderCards(visible(true),'garage-cards');const card=document.querySelector('#garage-cards .card-facts span:last-child')?.title;renderRows(visible(false),'rows');const catalog=document.querySelector('#rows .pi')?.title;return {table,card,catalog}})()`);
 if(pi.table!=='PI рассчитан приблизительно'||pi.card!==pi.table||pi.catalog)throw Error('Unexpected PI approximation labels: '+JSON.stringify(pi));
 const englishPi=await evaluate(`(()=>{HorizonI18n.setLanguage('en');renderRows(visible(true),'garage-rows');renderCards(visible(true),'garage-cards');const table=document.querySelector('#garage-rows .pi')?.title,card=document.querySelector('#garage-cards .card-facts span:last-child')?.title;HorizonI18n.setLanguage('ru');render();return {table,card}})()`);
 if(englishPi.table!=='PI is approximate'||englishPi.card!==englishPi.table)throw Error('English PI labels incorrect: '+JSON.stringify(englishPi));
 const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,'garage.png'),Buffer.from(shot.data,'base64'));console.log('Screenshot:',path.join(tmp,'garage.png'));
 const close=spawnSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'invoke-backup-dialog.ps1'),String(app.pid),'Закрыть'],{encoding:'utf8',timeout:12000,windowsHide:true});if(close.status!==0)throw Error('Close button failed: '+close.stderr);
 await until(()=>app.exitCode!==null,'Application did not close');if(app.exitCode!==0)throw Error('Unexpected application exit '+app.exitCode);
 }finally{ws?.close();if(app&&app.exitCode===null){app.kill();await Promise.race([new Promise(r=>app.once('exit',r)),sleep(5000)])}}}
(async()=>{await launch(1);console.log('Native unmatched garage make/year filter passed; isolated profile:',tmp)})().catch(e=>{console.error(e);process.exitCode=1});
