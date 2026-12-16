// Opt-in startup refresh with an isolated app profile; the discovered game save is read-only.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),version=fs.readFileSync(path.join(root,'HorizonArchive.csproj'),'utf8').match(/<Version>([^<]+)<\/Version>/)[1];
const exe=path.join(root,'bin',`preview-${version}-win-x64`,'HorizonArchive.exe'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-auto-garage-')),port=9227,sleep=ms=>new Promise(r=>setTimeout(r,ms));
async function run(restart){
  const proc=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let ws;
  try{
    let target;
    for(let i=0;i<120;i++){if(proc.exitCode!==null)throw Error('Application exited: '+proc.exitCode);try{const pages=await(await fetch(`http://127.0.0.1:${port}/json`)).json();target=pages.find(x=>x.type==='page' && x.webSocketDebuggerUrl && !x.url.startsWith('devtools:'));if(target)break}catch{}await sleep(250)}
    if(!target)throw Error('WebView2 target unavailable');
    ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let id=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const w=waiting.get(m.id);waiting.delete(m.id);m.error?w.reject(Error(m.error.message)):w.resolve(m.result)}};
    const send=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;waiting.set(n,{resolve,reject});ws.send(JSON.stringify({id:n,method,params}))});
    const evalJs=async expression=>{const r=await send('Runtime.evaluate',{expression,returnByValue:true});if(r.exceptionDetails)throw Error(JSON.stringify(r.exceptionDetails));return r.result.value};
    for(let i=0;i<100;i++){if(await evalJs("!!document.querySelector('[data-settings-panel=data] input[type=checkbox]')"))break;if(i===99)throw Error('Auto-refresh settings did not initialize');await sleep(250)}
    if(!restart){
      await evalJs("document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=data]').click();document.querySelector('[data-settings-panel=data] input[type=checkbox]').click()");
      for(let i=0;i<50;i++){try{const s=JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8'));if(s.AutoRefreshGarageOnStartup===true){console.log('Auto-refresh enabled and saved.');return}}catch(e){if(!['EBUSY','ENOENT'].includes(e.code))throw e}await sleep(200)}throw Error('Could not save auto-refresh setting');
    }
    for(let i=0;i<180;i++){
      const state=await evalJs("({status:document.querySelector('#update-status').textContent, count:window.HA_INITIAL.profile?.instanceCount||0})");
      if(fs.existsSync(path.join(tmp,'state.json'))){const stored=JSON.parse(fs.readFileSync(path.join(tmp,'state.json'),'utf8'));if(!Array.isArray(stored.Garage)||!stored.Garage.length)throw Error('Imported garage is empty');console.log('Automatic import passed; instances:',stored.Garage.length);return}
      if(state.status.includes('несколько профилей')||state.status.includes('не найдено')){console.log('Discovery correctly requires user action:',state.status);return}
      if(state.status.includes('Ошибка'))throw Error('Automatic import reported an error: '+state.status);
      await sleep(250);
    }throw Error('Automatic refresh timed out');
  }finally{ws?.close();if(proc.exitCode===null){proc.kill();await Promise.race([new Promise(r=>proc.once('exit',r)),sleep(5000)])}}
}
(async()=>{if(!fs.existsSync(exe))throw Error('Missing published executable');await new Promise((resolve,reject)=>{const server=net.createServer();server.once('error',reject);server.listen(port,'127.0.0.1',()=>server.close(resolve))});try{await run(false);await sleep(1000);await run(true)}finally{const base=path.resolve(os.tmpdir())+path.sep,resolved=path.resolve(tmp);if(!resolved.startsWith(base)||!path.basename(resolved).startsWith('ha-auto-garage-'))throw Error('Unsafe test cleanup path');for(const name of ['state.json','settings.json']){const file=path.join(resolved,name);if(fs.existsSync(file))fs.unlinkSync(file)}console.log('Removed isolated garage and settings; WebView test profile remains:',resolved)}})().catch(error=>{console.error(error);process.exitCode=1});
