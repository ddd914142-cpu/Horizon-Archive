// Watches only an isolated copy of a discovered save; never writes the game's file.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),crypto=require('node:crypto'),{spawn,spawnSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),version=fs.readFileSync(path.join(root,'HorizonArchive.csproj'),'utf8').match(/<Version>([^<]+)<\/Version>/)[1];
const exe=path.join(root,'bin',`preview-${version}-win-x64`,'HorizonArchive.exe'),tmp=fs.realpathSync(fs.mkdtempSync(path.join(os.tmpdir(),'ha-watch-garage-'))),fixture=path.join(tmp,'profile-copy'),port=9227,sleep=ms=>new Promise(r=>setTimeout(r,ms));
function cleanup(){const base=fs.realpathSync(os.tmpdir())+path.sep,resolved=path.resolve(tmp);if(!resolved.startsWith(base)||!path.basename(resolved).startsWith('ha-watch-garage-'))throw Error('Unsafe test cleanup path');for(const name of ['profile-copy','profile-copy.renamed','state.json','settings.json']){const f=path.join(resolved,name);if(fs.existsSync(f))fs.unlinkSync(f)}return resolved}
async function main(){
  if(!fs.existsSync(exe))throw Error('Missing published executable');
  await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(port,'127.0.0.1',()=>s.close(resolve))});
  const env={...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`};
  const copy=spawnSync('dotnet',['run','--no-build','--project',path.join(root,'tools/GarageProbe'),'--','--watch-fixture',fixture],{cwd:root,env,encoding:'utf8',timeout:30000,windowsHide:true});
  if(copy.status!==0)throw Error('Could not create isolated profile fixture: '+copy.stderr);
  fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,ProfilePath:fixture,WatchGarageChanges:false}));
  const proc=spawn(exe,[],{env,stdio:'ignore'});let ws,lockProc;
  try{
    let target;
    for(let i=0;i<120;i++){if(proc.exitCode!==null)throw Error('Application exited: '+proc.exitCode);try{const pages=await(await fetch(`http://127.0.0.1:${port}/json`)).json();target=pages.find(x=>x.type==='page'&&x.webSocketDebuggerUrl&&!x.url.startsWith('devtools:'));if(target)break}catch{}await sleep(250)}
    if(!target)throw Error('WebView2 target unavailable');ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let id=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const w=waiting.get(m.id);waiting.delete(m.id);m.error?w.reject(Error(m.error.message)):w.resolve(m.result)}};
    const send=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;waiting.set(n,{resolve,reject});ws.send(JSON.stringify({id:n,method,params}))});
    const evalJs=async expression=>{const r=await send('Runtime.evaluate',{expression,returnByValue:true});if(r.exceptionDetails)throw Error(JSON.stringify(r.exceptionDetails));return r.result.value};
    for(let i=0;i<100;i++){if(await evalJs("!!document.querySelector('#settings-watch-garage')"))break;if(i===99)throw Error('Watch UI unavailable');await sleep(250)}
    await evalJs("document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=data]').click();document.querySelector('#settings-watch-garage').click()");
    for(let i=0;i<100;i++){if((await evalJs("document.querySelector('#watch-status').textContent")).includes('включено'))break;if(i===99)throw Error('Watcher did not start');await sleep(250)}
    if(JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8')).WatchGarageChanges!==true)throw Error('Watcher preference not saved');
    const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,'watch-settings.png'),Buffer.from(shot.data,'base64'));
    for(let i=0;i<7;i++){fs.utimesSync(fixture,new Date(),new Date());await sleep(200)}
    if(fs.existsSync(path.join(tmp,'state.json')))throw Error('Watcher imported before the change burst settled');
    let state;for(let i=0;i<160;i++){try{state=JSON.parse(fs.readFileSync(path.join(tmp,'state.json'),'utf8'));if(state.Garage?.length)break}catch(e){if(!['EBUSY','ENOENT'].includes(e.code))throw e}await sleep(250)}
    if(!state?.Garage?.length)throw Error('File change did not import the garage');
    console.log('Watched fixture imported; instances:',state.Garage.length);
    for(let i=0;i<80;i++){if((await evalJs("document.querySelector('#watch-status').textContent")).includes('обновлён'))break;if(i===79)throw Error('First import did not finish');await sleep(250)}
    const statePath=path.join(tmp,'state.json'),digest=()=>crypto.createHash('sha256').update(fs.readFileSync(statePath)).digest('hex');
    let beforeRename=digest();fs.renameSync(fixture,fixture+'.renamed');await sleep(200);fs.renameSync(fixture+'.renamed',fixture);
    for(let i=0;i<160;i++){try{if(digest()!==beforeRename)break}catch(e){if(!['EBUSY','ENOENT'].includes(e.code))throw e}if(i===159)throw Error('Renamed save was not re-imported');await sleep(250)}
    for(let i=0;i<80;i++){if((await evalJs("document.querySelector('#watch-status').textContent")).includes('обновлён'))break;await sleep(250)}
    const beforeLock=digest();
    lockProc=spawn('dotnet',['run','--no-build','--project',path.join(root,'tools/GarageProbe'),'--','--hold-watch-test-state',statePath],{cwd:root,env,stdio:['pipe','pipe','pipe'],windowsHide:true});
    await new Promise((resolve,reject)=>{let output='';const timer=setTimeout(()=>reject(Error('Could not lock test state')),10000);lockProc.stdout.on('data',data=>{output+=data;if(output.includes('LOCKED')){clearTimeout(timer);resolve()}});lockProc.once('error',reject);lockProc.once('exit',code=>{if(code!==0)reject(Error('Lock helper exited: '+code))})});
    fs.utimesSync(fixture,new Date(),new Date());
    for(let i=0;i<160;i++){if((await evalJs("document.querySelector('#watch-status').textContent")).includes('Отслеживание:'))break;if(i===159)throw Error('Disk write error was not reported');await sleep(250)}
    lockProc.stdin.end('\n');await new Promise(resolve=>{if(lockProc.exitCode!==null)return resolve();lockProc.once('exit',resolve)});lockProc=null;
    if(digest()!==beforeLock)throw Error('A failed write changed the previous garage');
    fs.utimesSync(fixture,new Date(),new Date());
    for(let i=0;i<160;i++){try{if(digest()!==beforeLock)break}catch(e){if(!['EBUSY','ENOENT'].includes(e.code))throw e}if(i===159)throw Error('Watcher did not recover after disk lock');await sleep(250)}
    console.log('Rename and disk-lock recovery passed; previous state preserved on failure.');
    await evalJs("document.querySelector('#settings-watch-garage').click()");
    for(let i=0;i<60;i++){if((await evalJs("document.querySelector('#watch-status').textContent")).includes('выключено'))break;if(i===59)throw Error('Watcher did not stop');await sleep(250)}
    if(JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8')).WatchGarageChanges!==false)throw Error('Watcher off state not saved');
    const before=crypto.createHash('sha256').update(fs.readFileSync(statePath)).digest('hex');
    fs.utimesSync(fixture,new Date(),new Date());await sleep(6000);
    const after=crypto.createHash('sha256').update(fs.readFileSync(statePath)).digest('hex');if(before!==after)throw Error('Disabled watcher changed the saved garage');
    console.log('Disabled watcher did not re-import; fixture only was modified.');
  }finally{
    if(lockProc && lockProc.exitCode===null){lockProc.kill();await Promise.race([new Promise(r=>lockProc.once('exit',r)),sleep(5000)])}
    ws?.close();if(proc.exitCode===null){proc.kill();await Promise.race([new Promise(r=>proc.once('exit',r)),sleep(5000)])}
    console.log('Deleted isolated save copy and state; test WebView profile remains:',cleanup());
  }
}
main().catch(e=>{try{cleanup()}catch(cleanupError){console.error('Test cleanup failed:',cleanupError.message)}console.error(e);process.exitCode=1});
