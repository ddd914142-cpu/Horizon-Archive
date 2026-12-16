// Isolated startup/settings integration; never reads the user's app profile or game save.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,execFileSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=path.join(root,'bin/Release/net10.0-windows/HorizonArchive.exe'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-auto-backup-ui-'));
const index=path.join(tmp,'HorizonArchive Backups','index.json'),sleep=ms=>new Promise(r=>setTimeout(r,ms));
async function run(action){
  const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
  const proc=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let ws;
  try{
    let target;
    for(let i=0;i<120;i++){if(proc.exitCode!==null)throw Error('Application exited '+proc.exitCode);try{const pages=await(await fetch(`http://127.0.0.1:${port}/json`)).json();target=pages.find(x=>x.type==='page'&&x.webSocketDebuggerUrl&&x.url.includes('horizon-archive.localhost'));if(target)break}catch{}await sleep(250)}
    if(!target)throw Error('WebView target unavailable');
    ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let id=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const w=waiting.get(m.id);waiting.delete(m.id);m.error?w.reject(Error(m.error.message)):w.resolve(m.result)}};
    const send=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;waiting.set(n,{resolve,reject});ws.send(JSON.stringify({id:n,method,params}))});
    const evaluate=async expression=>{const r=await send('Runtime.evaluate',{expression,returnByValue:true});if(r.exceptionDetails)throw Error(JSON.stringify(r.exceptionDetails));return r.result.value};
    for(let i=0;i<100;i++){if(await evaluate("!!document.querySelector('#auto-backup-enabled')"))break;if(i===99)throw Error('Auto backup settings missing');await sleep(200)}
    await action({send,evaluate,proc});
  }finally{ws?.close();if(proc.exitCode===null){proc.kill();await Promise.race([new Promise(r=>proc.once('exit',r)),sleep(5000)])}}
}
async function until(predicate,message){for(let i=0;i<120;i++){try{if(await predicate())return}catch{}await sleep(200)}throw Error(message)}
(async()=>{
  try{
    const chosen=path.join(tmp,'chosen');fs.mkdirSync(chosen);
    await run(async({send,evaluate,proc})=>{
      await sleep(1000);if(fs.existsSync(index))throw Error('Backup ran while disabled');
      await evaluate("document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=data]').click();document.querySelector('#auto-backup-choose').click()");
      await until(()=>{try{execFileSync('python',[path.join(__dirname,'inspect-backup-dialog.py'),String(proc.pid),chosen,'folder'],{encoding:'utf8',stdio:['ignore','pipe','pipe'],timeout:10000});return true}catch{return false}},'Folder dialog not ready');
      await until(()=>fs.realpathSync.native(JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8')).AutoBackupDirectory).toLowerCase()===fs.realpathSync.native(chosen).toLowerCase(),'Selected folder was not saved');
      await until(async()=>!(await evaluate("document.querySelector('#auto-backup-enabled').disabled")),'Folder selection remained busy');
      await evaluate("document.querySelector('#auto-backup-enabled').click()");
      await until(()=>JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8')).AutoBackupEnabled===true,'Enabling was not persisted');
    });
    await run(async({send,evaluate})=>{
      await until(()=>fs.existsSync(path.join(chosen,'HorizonArchive Backups','index.json')),'Backup in selected folder was not created');
      await until(async()=>String(await evaluate("document.querySelector('#auto-backup-status').textContent")).length>0,'Selected folder backup did not finish');
      await until(()=>evaluate("document.querySelector('#auto-backup-path').textContent.includes('chosen')"),'Selected folder was not restored');
      await evaluate("document.querySelector('#auto-backup-reset-path').click()");
      await until(()=>JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8')).AutoBackupDirectory===null,'Folder reset not saved');
      await until(async()=>!(await evaluate("document.querySelector('#auto-backup-enabled').disabled")),'Folder reset remained busy');
      await evaluate("document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=data]').click()");
      await until(()=>JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8')).AutoBackupEnabled===true,'Enabling was not persisted');
      await until(async()=>!(await evaluate("document.querySelector('#auto-backup-count').disabled")),'Settings remained busy');
      await evaluate("(()=>{const n=document.querySelector('#auto-backup-count');n.value='2';n.dispatchEvent(new Event('change',{bubbles:true}))})()");
      await until(()=>JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8')).AutoBackupCount===2,'Backup limit was not persisted');
      const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,'settings.png'),Buffer.from(shot.data,'base64'));
    });
    let firstBackup;
    await run(async({evaluate})=>{
      await until(()=>fs.existsSync(index)&&JSON.parse(fs.readFileSync(index,'utf8')).Entries.length===1,'Startup backup missing');
      await until(async()=>String(await evaluate("document.querySelector('#auto-backup-status').textContent")).length>0,'Status missing');
      await evaluate('location.reload()');await sleep(3500);
      if(JSON.parse(fs.readFileSync(index,'utf8')).Entries.length!==1)throw Error('Page reload created a second backup');
      firstBackup=JSON.parse(fs.readFileSync(index,'utf8')).Entries[0].Name;
    });
    await run(async()=>{await until(()=>JSON.parse(fs.readFileSync(index,'utf8')).Entries.length===2,'Second startup backup missing')});
    await run(async({evaluate})=>{
      await until(()=>{const entries=JSON.parse(fs.readFileSync(index,'utf8')).Entries;return entries.length===2&&!entries.some(x=>x.Name===firstBackup)},'Retention after third startup failed');
      if(fs.existsSync(path.join(path.dirname(index),firstBackup)))throw Error('Old backup still exists');
      await evaluate("document.querySelector('#auto-backup-enabled').click()");
      await until(()=>JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8')).AutoBackupEnabled===false,'Disabling was not persisted');
    });
    await run(async()=>{await sleep(2500);if(JSON.parse(fs.readFileSync(index,'utf8')).Entries.length!==2)throw Error('Disabled backup ran after restart')});
    const invalidParent=path.join(tmp,'not-a-directory');fs.writeFileSync(invalidParent,'keep');
    const settingsPath=path.join(tmp,'settings.json'),settings=JSON.parse(fs.readFileSync(settingsPath,'utf8'));settings.AutoBackupEnabled=true;settings.AutoBackupDirectory=invalidParent;fs.writeFileSync(settingsPath,JSON.stringify(settings));
    await run(async({evaluate})=>{await until(async()=>String(await evaluate("document.querySelector('#auto-backup-status').textContent")).includes('Не удалось'),'Backup failure was not reported');if(fs.readFileSync(invalidParent,'utf8')!=='keep')throw Error('Backup failure changed unrelated file')});
    console.log('Auto backup: disabled, enabled, count setting, startup, page reload, disabled restart and invalid directory passed. Screenshot:',path.join(tmp,'settings.png'));
  }finally{console.log('Test processes closed; isolated test profile retained:',tmp)}
})().catch(error=>{console.error(error);process.exitCode=1});
