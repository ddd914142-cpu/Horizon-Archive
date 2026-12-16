// Two sequential isolated launches to verify settings across an actual process restart.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,spawnSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=process.env.HORIZON_ARCHIVE_TEST_EXE||path.join(root,'bin/Release/net10.0-windows/HorizonArchive.exe'),previous=process.env.HORIZON_ARCHIVE_TEST_PREVIOUS_EXE||exe,tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-settings-restart-')),sleep=ms=>new Promise(r=>setTimeout(r,ms));
const imageId='6ba7b810-9dad-11d1-80b4-00c04fd430c8';fs.mkdirSync(path.join(tmp,'background-assets'));fs.mkdirSync(path.join(tmp,'locales'));
const resources={
 'backgrounds.json':JSON.stringify({Version:1,Items:[{Id:imageId,Name:'shared.png',Extension:'.png'}]}),
 'custom-themes.json':JSON.stringify({Version:1,Themes:[{Id:'951feedd-271e-4e5e-8ee8-d432573f4775',Name:'Fixture',BasePreset:'horizon',Overrides:{},Appearance:{SolidColor:'#ff0000'}}]}),
 'locales/fr.json':JSON.stringify({'settings.title':'Paramètres fixture'}),
 ['background-assets/'+imageId.replaceAll('-','')+'.png']:Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/lOUAAAAASUVORK5CYII=','base64')
};
for(const [name,content] of Object.entries(resources))fs.writeFileSync(path.join(tmp,name),content);
fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,Language:'ru',AutoBackupEnabled:false,AutoUpdateCatalog:'off',Theme:'custom:951feedd-271e-4e5e-8ee8-d432573f4775',ThemeBackgroundMode:'shared',BackgroundId:imageId}));
async function until(fn,message){for(let i=0;i<100;i++){try{if(await fn())return}catch{}await sleep(200)}throw Error(message)}
async function launch(phase){let app,ws;try{
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 app=spawn(phase===1?previous:exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let page;
 await until(async()=>{if(app.exitCode!==null)throw Error('Application exited');const all=await(await fetch(`http://127.0.0.1:${port}/json`)).json();page=all.find(p=>p.type==='page'&&p.webSocketDebuggerUrl&&p.url.includes('horizon-archive.localhost'));return !!page},'WebView unavailable');
 ws=new WebSocket(page.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let n=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const x=waiting.get(m.id);waiting.delete(m.id);m.error?x.reject(Error(m.error.message)):x.resolve(m.result)}};
 const evaluate=expression=>new Promise((resolve,reject)=>{const i=++n;waiting.set(i,{resolve:r=>r.exceptionDetails?reject(Error(JSON.stringify(r.exceptionDetails))):resolve(r.result.value),reject});ws.send(JSON.stringify({id:i,method:'Runtime.evaluate',params:{expression,returnByValue:true}}))});
 await until(()=>evaluate("!!document.querySelector('#settings-group-garage') && !!document.querySelector('#table-view th[data-column=year]')"),'UI unavailable');
 if(phase===1){
   await evaluate("document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=catalog]').click();document.querySelector('#settings-group-garage').click()");
   await until(()=>JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8')).GroupGarageModels===true,'Grouping not saved');
   await evaluate("document.querySelectorAll('#columns-list .table-column-row')[1].querySelector('input').click()");
   await until(()=>JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8')).CatalogColumns?.Hidden?.includes('year'),'Column not saved');
   await until(()=>evaluate("!document.querySelectorAll('#columns-list .table-column-row')[1].querySelector('button').disabled"),'Column save not acknowledged');
   await evaluate("(()=>{let rows=document.querySelectorAll('#columns-list .table-column-row'),d=new DataTransfer(),r=rows[1].getBoundingClientRect();rows[5].dispatchEvent(new DragEvent('dragstart',{bubbles:true,dataTransfer:d}));rows[1].dispatchEvent(new DragEvent('drop',{bubbles:true,cancelable:true,dataTransfer:d,clientY:r.top+1}))})()");
   await until(()=>JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8')).CatalogColumns?.Order?.[1]==='class','Dragged order not saved');
 }else if(phase===2) {
   if(!await evaluate("document.querySelector('#settings-group-garage').checked && document.querySelector('#table-view th[data-column=year]').hidden"))throw Error('Settings not restored after process restart');
   if(!await evaluate("[...document.querySelector('#table-view thead tr').children][1].dataset.column==='class'"))throw Error('Dragged column order not restored after process restart');
   if(!await evaluate("window.HA_INITIAL.locales.fr?.['settings.title']==='Paramètres fixture'"))throw Error('Custom language unavailable after upgrade');
   if(!await evaluate("window.HA_INITIAL.customThemes.some(t=>t.name==='Fixture') && window.HA_INITIAL.backgrounds.some(b=>b.id==='"+imageId+"')"))throw Error('Theme or background not loaded');
   await until(()=>evaluate("window.HorizonThemeSettings.current()==='custom:951feedd-271e-4e5e-8ee8-d432573f4775' && getComputedStyle(document.querySelector('#background-image')).backgroundImage.includes('"+imageId+"')"),'Theme or background not applied');
   const screenshot=await new Promise((resolve,reject)=>{const i=++n;waiting.set(i,{resolve,reject});ws.send(JSON.stringify({id:i,method:'Page.captureScreenshot',params:{format:'png'}}))});
   fs.writeFileSync(path.join(tmp,'upgrade.png'),Buffer.from(screenshot.data,'base64'));
   for(const [name,content] of Object.entries(resources))if(!fs.readFileSync(path.join(tmp,name)).equals(Buffer.from(content)))throw Error('User resource changed: '+name);
   await evaluate("document.querySelector('#settings-open').click();(()=>{const s=document.querySelector('#settings-language');s.value='fr';s.dispatchEvent(new Event('change',{bubbles:true}))})()");
   await until(()=>JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8')).Language==='fr','Custom language choice was not saved');
   await until(()=>evaluate("document.documentElement.lang==='fr' && document.querySelector('#settings-title')?.textContent==='Paramètres fixture'"),'Custom language was not applied');
   if(await evaluate("HorizonI18n.text('settings.close')")!=='Close')throw Error('Missing custom translation did not fall back to English');
 }else {
   await until(()=>evaluate("document.documentElement.lang==='fr' && document.querySelector('#settings-title')?.textContent==='Paramètres fixture'"),'Custom language did not survive process restart');
   if(await evaluate("HorizonI18n.text('settings.close')")!=='Close')throw Error('Custom language fallback did not survive process restart');
   for(const [name,content] of Object.entries(resources))if(!fs.readFileSync(path.join(tmp,name)).equals(Buffer.from(content)))throw Error('User resource changed after language restart: '+name);
 }
 const abrupt=phase===1&&process.env.HORIZON_ARCHIVE_TEST_ABRUPT==='1';
 if(abrupt){app.kill()}else{let close;for(const label of (phase>=2?['Close','Закрыть']:['Закрыть'])){close=spawnSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'invoke-backup-dialog.ps1'),String(app.pid),label],{encoding:'utf8',timeout:12000,windowsHide:true});if(close.status===0)break}if(close.status!==0)throw Error('Close button failed: '+close.stderr)}
 await until(()=>app.exitCode!==null||app.signalCode!==null,'Application did not close');if(!abrupt&&app.exitCode!==0)throw Error('Unexpected application exit '+app.exitCode);
 }finally{ws?.close();if(app&&app.exitCode===null&&app.signalCode===null){app.kill();await Promise.race([new Promise(r=>app.once('exit',r)),sleep(5000)])}}}
(async()=>{await launch(1);await launch(2);if(process.env.HORIZON_ARCHIVE_TEST_TWO_LAUNCHES!=='1')await launch(3);console.log('Upgrade/restart: settings, theme, background and custom language retained; isolated profile:',tmp)})().catch(e=>{console.error(e);process.exitCode=1});
