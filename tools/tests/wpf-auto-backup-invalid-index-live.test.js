// Corrupt an isolated auto-backup index, preserving existing test data and files.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn}=require('node:child_process');
const exe=process.env.HORIZON_ARCHIVE_TEST_EXE;if(!exe)throw Error('Set HORIZON_ARCHIVE_TEST_EXE');
const tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-invalid-auto-index-')),backup=path.join(tmp,'chosen'),dir=path.join(backup,'HorizonArchive Backups'),sleep=ms=>new Promise(r=>setTimeout(r,ms)),notDirectory=process.env.HORIZON_ARCHIVE_TEST_BAD_BACKUP_PATH==='1';
const index=path.join(dir,'index.json'),sentinel=notDirectory?backup:path.join(dir,'keep.habackup'),state=path.join(tmp,'state.json');
if(notDirectory)fs.writeFileSync(backup,'unrelated test backup');else{fs.mkdirSync(dir,{recursive:true});fs.writeFileSync(index,'{broken index');fs.writeFileSync(sentinel,'unrelated test backup')}
fs.writeFileSync(state,JSON.stringify({Version:2,SavedAt:'2026-01-01T00:00:00Z',Owned:['fixture'],Overrides:{fixture:true},Garage:[]}));
const language=process.env.HORIZON_ARCHIVE_TEST_LANGUAGE||'ru';
fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,Language:language,AutoBackupEnabled:true,AutoBackupCount:2,AutoBackupDirectory:backup,AutoUpdateCatalog:'off'}));
const tracked=notDirectory?[sentinel,state]:[index,sentinel,state],originals=tracked.map(p=>fs.readFileSync(p));
async function until(fn,message){for(let i=0;i<120;i++){try{if(await fn())return}catch{}await sleep(250)}throw Error(message)}
(async()=>{let app,ws;try{
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 app=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let page;
 await until(async()=>{if(app.exitCode!==null)throw Error('Application exited');const all=await(await fetch(`http://127.0.0.1:${port}/json`)).json();page=all.find(p=>p.type==='page'&&p.webSocketDebuggerUrl&&p.url.includes('horizon-archive.localhost'));return !!page},'WebView unavailable');
 ws=new WebSocket(page.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let n=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const x=waiting.get(m.id);waiting.delete(m.id);m.error?x.reject(Error(m.error.message)):x.resolve(m.result)}};
 const send=(method,params)=>new Promise((resolve,reject)=>{const i=++n;waiting.set(i,{resolve,reject});ws.send(JSON.stringify({id:i,method,params}))});
 const evaluate=async expression=>{const r=await send('Runtime.evaluate',{expression,returnByValue:true});if(r.exceptionDetails)throw Error(JSON.stringify(r.exceptionDetails));return r.result.value};
 const expected=notDirectory?(language==='en'?'The selected path points to a file':'Выбранный путь указывает на файл'):(language==='en'?'The automatic backup index is damaged':'Индекс автоматических копий повреждён');
 await until(()=>evaluate(`document.querySelector('#update-status')?.textContent.includes(${JSON.stringify(expected)})`),'Automatic backup error not reported');
 for(let i=0;i<originals.length;i++)if(!fs.readFileSync(tracked[i]).equals(originals[i]))throw Error('Test data changed');
 if(!notDirectory&&fs.readdirSync(dir).length!==2)throw Error('Unexpected backup directory changes');
 const logDir=path.join(tmp,'logs');await until(()=>fs.existsSync(logDir)&&fs.readdirSync(logDir).some(x=>x.endsWith('.jsonl')),'Diagnostic log unavailable');
 const logs=fs.readdirSync(logDir).filter(x=>x.endsWith('.jsonl')).map(x=>fs.readFileSync(path.join(logDir,x),'utf8')).join('\n');
 const events=logs.split(/\r?\n/).filter(Boolean).map(line=>JSON.parse(line));if(!events.some(e=>e.operation==='automatic-backup'&&(notDirectory||e.errorType==='InvalidDataException')))throw Error('Expected diagnostic event absent');
 if(logs.includes(tmp)||logs.includes('broken index')||logs.includes('unrelated test backup'))throw Error('Private fixture data leaked into log');
 const screenshot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,'auto-backup-error.png'),Buffer.from(screenshot.data,'base64'));
 console.log((notDirectory?'Non-directory backup path reported; existing file and state preserved:':'Corrupt automatic backup index reported; state, index and existing backup preserved:'),tmp);
 }finally{ws?.close();if(app&&app.exitCode===null){app.kill();await Promise.race([new Promise(r=>app.once('exit',r)),sleep(5000)])}}})().catch(e=>{console.error(e);process.exitCode=1});
