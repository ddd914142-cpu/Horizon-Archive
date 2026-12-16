// Native startup/retention check using a dedicated profile and backup folder.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,spawnSync}=require('node:child_process');
const exe=process.env.HORIZON_ARCHIVE_TEST_EXE;if(!exe)throw Error('Set HORIZON_ARCHIVE_TEST_EXE');
const tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-retention-release-')),backup=path.join(tmp,'chosen'),sleep=ms=>new Promise(r=>setTimeout(r,ms));
fs.mkdirSync(path.join(backup,'HorizonArchive Backups'),{recursive:true});const sentinel=path.join(backup,'HorizonArchive Backups','keep.txt');fs.writeFileSync(sentinel,'unrelated fixture');
fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,Language:'ru',AutoBackupEnabled:true,AutoBackupCount:2,AutoBackupDirectory:backup,AutoUpdateCatalog:'off'}));
fs.writeFileSync(path.join(tmp,'state.json'),JSON.stringify({Version:2,SavedAt:'2026-01-01T00:00:00Z',Owned:[],Overrides:{},Garage:[]}));
const index=path.join(backup,'HorizonArchive Backups','index.json');
async function until(fn,message){for(let i=0;i<120;i++){try{if(await fn())return}catch{}await sleep(250)}throw Error(message)}
async function run(expected,old){let app;try{
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 app=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});
 await until(()=>{if(app.exitCode!==null)throw Error('Application exited');const entries=JSON.parse(fs.readFileSync(index,'utf8')).Entries;return entries.length===expected&&(!old||!entries.some(e=>e.Name===old))},'Expected automatic backup unavailable');
 const entries=JSON.parse(fs.readFileSync(index,'utf8')).Entries;if(fs.readFileSync(sentinel,'utf8')!=='unrelated fixture')throw Error('Unrelated file changed');
 const close=spawnSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'invoke-backup-dialog.ps1'),String(app.pid),'Закрыть'],{encoding:'utf8',timeout:12000,windowsHide:true});if(close.status!==0)throw Error('Close button failed');
 await until(()=>app.exitCode!==null,'Application did not close');if(app.exitCode!==0)throw Error('Unexpected exit '+app.exitCode);return entries;
 }finally{if(app&&app.exitCode===null){app.kill();await Promise.race([new Promise(r=>app.once('exit',r)),sleep(5000)])}}}
(async()=>{const first=await run(1),firstPath=path.join(path.dirname(index),first[0].Name);if(process.env.HORIZON_ARCHIVE_TEST_MODIFIED_BACKUP==='1'){
 fs.appendFileSync(firstPath,'fixture modification');const modified=fs.readFileSync(firstPath);await run(2);const last=await run(3);
 if(!fs.existsSync(firstPath)||!fs.readFileSync(firstPath).equals(modified)||!last.some(x=>x.Name===first[0].Name))throw Error('Modified backup was not preserved');
 console.log('Native automatic backups: modified old copy and unrelated file preserved; isolated profile:',tmp,'registered:',last.length);
 }else{await run(2);const last=await run(2,first[0].Name);if(fs.existsSync(firstPath))throw Error('Old managed backup still present');console.log('Native automatic backups: three startups, retention=2 and unrelated file preserved; isolated profile:',tmp,'remaining:',last.length)}})().catch(e=>{console.error(e);process.exitCode=1});
