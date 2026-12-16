// Isolated WebView2 smoke: restored preferences are applied before consumers and acknowledged.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=process.env.HORIZON_ARCHIVE_TEST_EXE||path.join(root,'bin/Release/net10.0-windows/HorizonArchive.exe');
const tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-backup-ui-')),sleep=ms=>new Promise(r=>setTimeout(r,ms));
const pending=path.join(tmp,'ui-preferences.pending.json');
fs.writeFileSync(pending,JSON.stringify({version:1,filters:{catalog:{search:'fixture-mazda'}},sorting:{catalog:{key:'year',ascending:false}},scroll:{catalog:0},radarReference:['2','7']}));
fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,Language:'ru',RememberFilters:true,RememberSorting:true,RememberScroll:true,RadarRememberReference:true,AutoBackupEnabled:false,AutoUpdateCatalog:'off'}));
const garage=[1,2].map(InstanceId=>({InstanceId,CarId:7,Class:'B',Pi:500,RawPi:.5,Name:'2016 Abarth 695 Biposto',Make:'Abarth',Year:2016,Upgrades:[],PurchasedParts:[],Ratings:{Speed:5,Handling:5,Acceleration:5,Launch:5,Braking:5,Offroad:5}}));
fs.writeFileSync(path.join(tmp,'state.json'),JSON.stringify({Version:2,SavedAt:'2026-01-01T00:00:00Z',Owned:[],Overrides:{},Garage:garage}));
async function main(){
  const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
  const proc=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let ws;
  try{
    let target;
    for(let i=0;i<120;i++){if(proc.exitCode!==null)throw Error('Application exited: '+proc.exitCode);try{const pages=await(await fetch(`http://127.0.0.1:${port}/json`)).json();target=pages.find(x=>x.type==='page'&&x.webSocketDebuggerUrl&&x.url.includes('horizon-archive.localhost'));if(target)break}catch{}await sleep(250)}
    if(!target)throw Error('WebView target unavailable');
    ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let id=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const w=waiting.get(m.id);waiting.delete(m.id);m.error?w.reject(Error(m.error.message)):w.resolve(m.result)}};
    const send=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;waiting.set(n,{resolve,reject});ws.send(JSON.stringify({id:n,method,params}))});
    const evaluate=async expression=>{const r=await send('Runtime.evaluate',{expression,returnByValue:true});if(r.exceptionDetails)throw Error(JSON.stringify(r.exceptionDetails));return r.result.value};
    for(let i=0;i<100;i++){if(!fs.existsSync(pending)&&await evaluate("document.querySelector('#search')?.value==='fixture-mazda'"))break;if(i===99)throw Error('Preferences were not restored or acknowledged');await sleep(200)}
    const saved=await evaluate("({filter:document.querySelector('#search').value,sort:JSON.parse(localStorage.getItem('ha-sort-preferences-v1')).catalog,menu:!!document.querySelector('#backup-export')})");
    if(saved.filter!=='fixture-mazda'||saved.sort.key!=='year'||saved.sort.ascending!==false||!saved.menu)throw Error('Unexpected restored UI state');
    const reference=await evaluate("(()=>{setTab('garage');compareIds.add('1');compareIds.add('2');updateCompareButton();document.querySelector('#compare-open').click();return document.querySelector('#reference-car').value})()");
    if(reference!=='1')throw Error('Reference was not restored before radar initialization');
    await evaluate("document.querySelector('#compare-close').click()");
    await evaluate("document.querySelector('#data-menu-button')?.click() || document.querySelector('#data-menu-trigger')?.click()");
    const screenshot=await send('Page.captureScreenshot',{format:'png'});const image=path.join(tmp,'backup-ui.png');fs.writeFileSync(image,Buffer.from(screenshot.data,'base64'));
    console.log('Isolated WebView startup restored and acknowledged preferences. Screenshot:',image);
  }finally{
    ws?.close();if(proc.exitCode===null){proc.kill();await Promise.race([new Promise(r=>proc.once('exit',r)),sleep(5000)])}
    for(const name of ['settings.json','ui-preferences.pending.json']){const file=path.join(tmp,name);if(fs.existsSync(file))fs.unlinkSync(file)}
    console.log('Test application closed; isolated WebView profile and screenshot remain:',tmp);
  }
}
main().catch(error=>{console.error(error);process.exitCode=1});
