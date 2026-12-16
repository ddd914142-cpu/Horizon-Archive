// Check the actual settings bridge with an isolated user profile.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=process.env.HA_TEST_EXE||path.join(root,'bin/Release/net10.0-windows/HorizonArchive.exe'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-group-live-'));
const sleep=ms=>new Promise(r=>setTimeout(r,ms));
async function until(predicate,message){for(let i=0;i<100;i++){if(await predicate())return;await sleep(200)}throw Error(message)}
async function main(){
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 const proc=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let ws;
 try{
  let target;await until(async()=>{if(proc.exitCode!==null)throw Error('Application exited '+proc.exitCode);try{const pages=await(await fetch(`http://127.0.0.1:${port}/json`)).json();target=pages.find(x=>x.type==='page'&&x.webSocketDebuggerUrl&&x.url.includes('horizon-archive.localhost'));return !!target}catch{return false}},'WebView unavailable');
  ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let id=0;const waiting=new Map();
  ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const w=waiting.get(m.id);waiting.delete(m.id);m.error?w.reject(Error(m.error.message)):w.resolve(m.result)}};
  const send=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;waiting.set(n,{resolve,reject});ws.send(JSON.stringify({id:n,method,params}))});
  const evaluate=async expression=>{const r=await send('Runtime.evaluate',{expression,returnByValue:true});if(r.exceptionDetails)throw Error(JSON.stringify(r.exceptionDetails));return r.result.value};
  await until(()=>evaluate("!!document.querySelector('#settings-group-garage')"),'Grouping control unavailable');
  const startup=await evaluate("window.HA_INITIAL.appInfo.startup");
  if(typeof startup?.available!=='boolean'||typeof startup?.registered!=='boolean')throw Error('Startup status not returned by native host');
  if(await evaluate("document.querySelector('#startup-enabled').checked")!==startup.registered)throw Error('Startup UI does not match read-only native status');
  await evaluate("document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=catalog]').click();document.querySelector('#settings-group-garage').click()");
  const settings=path.join(tmp,'settings.json');await until(()=>fs.existsSync(settings)&&JSON.parse(fs.readFileSync(settings,'utf8')).GroupGarageModels===true,'Grouping not saved');
  await until(()=>evaluate("document.querySelector('#settings-group-garage').checked"),'Grouping UI not acknowledged');
  await evaluate("document.querySelectorAll('#columns-list .table-column-row')[1].querySelector('input').click()");
  await until(()=>JSON.parse(fs.readFileSync(settings,'utf8')).CatalogColumns?.Hidden?.includes('year'),'Column visibility not saved');
  await until(()=>evaluate("document.querySelector('#table-view th[data-column=year]').hidden"),'Column visibility not applied');
  await evaluate("document.querySelector('.table-column-settings').scrollIntoView({block:'start'})");
  const screenshot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,'columns.png'),Buffer.from(screenshot.data,'base64'));
  await evaluate('location.reload()');await until(()=>evaluate("document.querySelector('#settings-group-garage')?.checked===true && document.querySelector('#table-view th[data-column=year]')?.hidden===true"),'Grouping/columns not restored after reload');
  await until(()=>evaluate("document.querySelector('#background-select')?.options.length>=2"),'Background settings did not finish loading');
  await evaluate("document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=appearance]').click();document.querySelector('.background-options').open=true;document.querySelector('#surface-panel-enabled').click()");
  await until(()=>typeof JSON.parse(fs.readFileSync(settings,'utf8')).Background?.PanelOpacity==='number','Surface override not enabled');
  await until(()=>evaluate("!document.querySelector('#surface-panel').disabled"),'Surface control remained disabled');
  await evaluate("(()=>{let r=document.querySelector('#surface-panel');r.value='45';r.dispatchEvent(new Event('input',{bubbles:true}));r.dispatchEvent(new Event('change',{bubbles:true}))})()");
  await until(()=>JSON.parse(fs.readFileSync(settings,'utf8')).Background?.PanelOpacity===.45,'Surface opacity not persisted');
  await evaluate('location.reload()');await until(()=>evaluate("document.querySelector('#surface-panel-enabled')?.checked===true && document.querySelector('#surface-panel')?.value==='45'"),'Surface opacity not restored');
  await evaluate("document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=appearance]').click();document.querySelector('.background-options').open=true;let s=document.querySelector('#surface-preset');s.value='glass';s.dispatchEvent(new Event('change',{bubbles:true}))");
  await until(()=>{const bg=JSON.parse(fs.readFileSync(settings,'utf8')).Background;return bg?.SurfaceBlur===8&&bg?.SurfaceOpacity===.7&&bg?.PanelOpacity===null},'Glass preset not persisted');
  await evaluate('location.reload()');await until(()=>evaluate("document.querySelector('#surface-preset')?.value==='glass' && document.querySelector('#surface-blur')?.value==='8'"),'Glass preset not restored');
  await evaluate("document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=appearance]').click();document.querySelector('.background-options').open=true;let r=document.querySelector('#background-scale');r.value='150';r.dispatchEvent(new Event('input',{bubbles:true}));r.dispatchEvent(new Event('change',{bubbles:true}))");
  await until(()=>JSON.parse(fs.readFileSync(settings,'utf8')).Background?.Scale===1.5,'Background scale not persisted');
  await until(()=>evaluate("!document.querySelector('#background-dim-color').disabled"),'Background controls remained disabled');
  await evaluate("(()=>{let c=document.querySelector('#background-dim-color');c.value='#123456';c.dispatchEvent(new Event('input',{bubbles:true}));c.dispatchEvent(new Event('change',{bubbles:true}))})()");
  await until(()=>JSON.parse(fs.readFileSync(settings,'utf8')).Background?.DimColor==='#123456','Overlay color not persisted');
  await evaluate('location.reload()');await until(()=>evaluate("document.querySelector('#background-scale')?.value==='150' && document.querySelector('#background-dim-color')?.value==='#123456'"),'Background display settings not restored');
  console.log('Isolated WPF/WebView2: grouping, columns and background appearance settings saved and restored on reload.');
 }finally{ws?.close();if(proc.exitCode===null){proc.kill();await Promise.race([new Promise(r=>proc.once('exit',r)),sleep(5000)])}console.log('Test application closed; isolated profile:',tmp)}
}
main().catch(error=>{console.error(error);process.exitCode=1});
