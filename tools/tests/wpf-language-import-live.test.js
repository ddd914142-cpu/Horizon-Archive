// Real file dialog and restart using only an isolated synthetic translation/profile.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,execFileSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=process.env.HORIZON_ARCHIVE_TEST_EXE||path.join(root,'bin/Release/net10.0-windows/HorizonArchive.exe'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-language-live-')),sourceDir=path.join(tmp,'source'),data=path.join(tmp,'data'),sleep=ms=>new Promise(r=>setTimeout(r,ms));
fs.mkdirSync(sourceDir);fs.mkdirSync(data);const input=path.join(sourceDir,'es.json');fs.writeFileSync(input,JSON.stringify({'settings.title':'Ajustes'}));
fs.writeFileSync(path.join(data,'settings.json'),JSON.stringify({SchemaVersion:1,Language:'ru',AutoBackupEnabled:false,AutoUpdateCatalog:'off'}));
fs.writeFileSync(path.join(data,'state.json'),JSON.stringify({Version:2,SavedAt:'2026-01-01T00:00:00Z',Owned:[],Overrides:{},Garage:[{InstanceId:1,CarId:123,Class:'D',Pi:100,Name:'Private fixture car',Make:'Fixture',Year:2000,IsFavorite:false,Upgrades:[{Slot:'Brakes',PartId:7,Level:3,Name:'Тормоза',NameEnglish:'Race Brakes',NameKey:'_&123',Category:'Шасси',CategoryEnglish:'Platform',CategoryKey:'_&456',IconPath:''}],PurchasedParts:[]}]}));
async function until(fn,message){for(let i=0;i<100;i++){try{if(await fn())return}catch{}await sleep(200)}throw Error(message)}
async function run(port,phase){let app,ws;try{
 app=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:data,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let target;
 await until(async()=>{if(app.exitCode!==null)throw Error('Application exited');const pages=await(await fetch(`http://127.0.0.1:${port}/json`)).json();target=pages.find(x=>x.type==='page'&&x.webSocketDebuggerUrl&&x.url.includes('horizon-archive.localhost'));return !!target},'WebView unavailable');
 ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let id=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const x=waiting.get(m.id);waiting.delete(m.id);m.error?x.reject(Error(m.error.message)):x.resolve(m.result)}};
 const evaluate=expression=>new Promise((resolve,reject)=>{const n=++id;waiting.set(n,{resolve:r=>r.exceptionDetails?reject(Error(JSON.stringify(r.exceptionDetails))):resolve(r.result.value),reject});ws.send(JSON.stringify({id:n,method:'Runtime.evaluate',params:{expression,returnByValue:true}}))});
 await until(()=>evaluate("document.readyState==='complete' && typeof render==='function' && !!document.querySelector('#settings-language-import')"),'Settings unavailable');
 if(phase==='import'){
  await evaluate("document.querySelector('#settings-open').click();document.querySelector('#settings-language-template').click()");
  const template=path.join(sourceDir,'translation-template.json');await until(()=>{try{execFileSync('python',[path.join(__dirname,'inspect-backup-dialog.py'),String(app.pid),template,'submit'],{timeout:10000,stdio:'ignore',windowsHide:true});return true}catch{return false}},'Template file picker unavailable');
  await until(()=>fs.existsSync(template),'Template not saved');const generated=JSON.parse(fs.readFileSync(template,'utf8'));if(generated['upgrade.name.123']!=='Race Brakes'||generated['upgrade.category.456']!=='Platform'||fs.readFileSync(template,'utf8').includes('Private fixture car'))throw Error('Upgrade template mismatch');
  await until(()=>{try{execFileSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'invoke-backup-dialog.ps1'),'-TargetPid',String(app.pid),'-ButtonText','Понятно'],{timeout:7000,stdio:'ignore',windowsHide:true});return true}catch{return false}},'Template success unavailable');await sleep(250);
  await evaluate("document.querySelector('#settings-language-import').click()");
  await until(()=>{try{execFileSync('python',[path.join(__dirname,'inspect-backup-dialog.py'),String(app.pid),input,'submit'],{timeout:10000,stdio:'ignore',windowsHide:true});return true}catch{return false}},'File picker unavailable');
  await until(()=>fs.existsSync(path.join(data,'locales','es.json')),'Translation not installed');
  await until(()=>{try{execFileSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'invoke-backup-dialog.ps1'),'-TargetPid',String(app.pid),'-ButtonText','Понятно'],{timeout:7000,stdio:'ignore',windowsHide:true});return true}catch{return false}},'Success dialog unavailable');
  if(fs.readFileSync(input,'utf8')!==fs.readFileSync(path.join(data,'locales','es.json'),'utf8'))throw Error('Imported translation differs');
  await sleep(250);fs.writeFileSync(input,JSON.stringify({'settings.title':'Ajustes nuevo','upgrade.name.123':'Frenos','upgrade.category.456':'Chasis'}));
  const submit=async()=>{await evaluate("document.querySelector('#settings-language-import').click()");await until(()=>{try{execFileSync('python',[path.join(__dirname,'inspect-backup-dialog.py'),String(app.pid),input,'submit'],{timeout:10000,stdio:'ignore',windowsHide:true});return true}catch{return false}},'Replacement picker unavailable')};
  const press=async text=>until(()=>{try{execFileSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'invoke-backup-dialog.ps1'),'-TargetPid',String(app.pid),'-ButtonText',text],{timeout:7000,stdio:'ignore',windowsHide:true});return true}catch{return false}},'Confirmation button unavailable: '+text);
  await submit();await press('Отмена');await sleep(250);if(!fs.readFileSync(path.join(data,'locales','es.json'),'utf8').includes('Ajustes"'))throw Error('Cancelled replacement changed translation');
  await submit();await press('Продолжить');await until(()=>fs.readFileSync(path.join(data,'locales','es.json'),'utf8').includes('Ajustes nuevo'),'Replacement not saved');await press('Понятно');
  const backups=fs.readdirSync(path.join(data,'locales')).filter(name=>name.startsWith('es.json.')&&name.endsWith('.bak'));if(backups.length!==1||!fs.readFileSync(path.join(data,'locales',backups[0]),'utf8').includes('Ajustes"'))throw Error('Previous translation backup missing');
 }else{
  await evaluate("document.querySelector('#settings-open').click();(()=>{const s=document.querySelector('#settings-language');s.value='es';s.dispatchEvent(new Event('change',{bubbles:true}))})()");
  await until(()=>JSON.parse(fs.readFileSync(path.join(data,'settings.json'),'utf8')).Language==='es','Language selection not saved');
  await until(()=>evaluate("document.documentElement.lang==='es' && document.querySelector('#settings-title')?.textContent==='Ajustes nuevo'"),'Custom language did not load');
  if(await evaluate("HorizonI18n.text('settings.close')")!=='Close')throw Error('English fallback unavailable');
  const details=await evaluate("showCarDetails({name:'Fixture',class:'D',performanceIndex:100,upgrades:[{slot:'Brakes',partId:7,name:'Тормоза',nameEnglish:'Brakes',nameKey:'_&123',category:'Шасси',categoryEnglish:'Platform',categoryKey:'_&456'}]});document.querySelector('#car-dialog-content').textContent");
  if(!details.includes('Frenos')||!details.includes('Chasis'))throw Error('Custom upgrade names not applied');
 }
 }finally{ws?.close();if(app&&app.exitCode===null){app.kill();await Promise.race([new Promise(r=>app.once('exit',r)),sleep(5000)])}}
}
async function main(){const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});await run(port,'import');await run(port,'restart');console.log('Isolated WPF: imported JSON through native picker, restarted, selected language and verified English fallback.');}
main().catch(e=>{console.error(e);process.exitCode=1});
