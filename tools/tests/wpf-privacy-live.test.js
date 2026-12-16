// Inspect WebView requests during ordinary interactions with synthetic data.
// Native .NET networking and requests before DevTools attaches are not covered.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net');
const {spawn,spawnSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=process.env.HORIZON_ARCHIVE_TEST_EXE;
if(!exe||!fs.existsSync(exe))throw Error('Set HORIZON_ARCHIVE_TEST_EXE to the published executable');
const tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-privacy-')),sleep=ms=>new Promise(r=>setTimeout(r,ms));
const marker='HAPRIVACY_FIXTURE_8164';
fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,Language:'ru',AutoBackupEnabled:false,AutoUpdateCatalog:'off',WatchGarageChanges:false}));
fs.writeFileSync(path.join(tmp,'state.json'),JSON.stringify({Version:2,SavedAt:'2026-01-01T00:00:00Z',Owned:[],Overrides:{},Garage:[{InstanceId:8164,CarId:8164,Class:'B',Pi:500,RawPi:.5,Name:'2016 '+marker,Make:marker,Year:2016,Upgrades:[],PurchasedParts:[]}]}));
async function until(fn,message){for(let i=0;i<120;i++){try{if(await fn())return}catch{}await sleep(250)}throw Error(message)}
(async()=>{let app,ws;try{
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 app=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let page;
 await until(async()=>{if(app.exitCode!==null)throw Error('Application exited');const all=await(await fetch(`http://127.0.0.1:${port}/json`)).json();page=all.find(p=>p.type==='page'&&p.webSocketDebuggerUrl&&p.url.includes('horizon-archive.localhost'));return !!page},'WebView unavailable');
 ws=new WebSocket(page.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});
 let id=0;const waiting=new Map(),requests=[];
 ws.onmessage=e=>{const m=JSON.parse(e.data);if(m.method==='Network.requestWillBeSent')requests.push(m.params.request);const w=waiting.get(m.id);if(w){waiting.delete(m.id);m.error?w.reject(Error(m.error.message)):w.resolve(m.result)}};
 const send=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;waiting.set(n,{resolve,reject});ws.send(JSON.stringify({id:n,method,params}))});
 const evaluate=async expression=>{const r=await send('Runtime.evaluate',{expression,returnByValue:true});if(r.exceptionDetails)throw Error(JSON.stringify(r.exceptionDetails));return r.result.value};
 await send('Network.enable');await evaluate('location.reload()');
 await until(()=>evaluate("typeof profileInstances!=='undefined' && profileInstances.length===1"),'Synthetic garage unavailable after reload');
 await evaluate(`(()=>{setTab('garage');const q=document.querySelector('#garage-search');q.value='${marker}';q.dispatchEvent(new Event('input',{bubbles:true}));renderCards(visible(true),'garage-cards');showCarDetails(profileInstances[0]);})()`);
 await sleep(2500);
 const unexpected=requests.filter(r=>{try{const u=new URL(r.url);return !['data:','blob:'].includes(u.protocol)&&!(u.protocol==='https:'&&(u.hostname==='horizon-archive.localhost'||u.hostname.endsWith('.horizon-archive.localhost')))}catch{return true}});
 if(!requests.length)throw Error('No WebView requests observed; monitoring did not establish coverage');
 if(unexpected.length)throw Error('Unexpected non-local WebView request: '+unexpected.map(r=>new URL(r.url).origin+' '+r.method).join(', '));
 await evaluate("document.querySelector('#car-dialog-close').click()");
 const close=spawnSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'invoke-backup-dialog.ps1'),String(app.pid),'Закрыть'],{encoding:'utf8',timeout:12000,windowsHide:true});
 if(close.status!==0)throw Error('Close button failed: '+close.stderr);
 await until(()=>app.exitCode!==null,'Application did not close');if(app.exitCode!==0)throw Error('Unexpected exit '+app.exitCode);
 console.log('Observed',requests.length,'WebView requests; all used local virtual hosts or local data URLs. Isolated profile:',tmp);
 }finally{ws?.close();if(app&&app.exitCode===null){app.kill();await Promise.race([new Promise(r=>app.once('exit',r)),sleep(5000)])}}
})().catch(error=>{console.error(error);process.exitCode=1});
