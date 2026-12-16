// Actual image/video WebView playback in one app instance, with an isolated profile.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,execFileSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),exe=process.env.HORIZON_ARCHIVE_TEST_EXE||path.join(root,'bin/Release/net10.0-windows/HorizonArchive.exe'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-media-display-'));
const png='6ba7b810-9dad-11d1-80b4-00c04fd430c8',video='6ba7b810-9dad-11d1-80b4-00c04fd430c9',assets=path.join(tmp,'background-assets'),sleep=ms=>new Promise(r=>setTimeout(r,ms));
const animations=[['6ba7b810-9dad-11d1-80b4-00c04fd430d0','.gif',false],['6ba7b810-9dad-11d1-80b4-00c04fd430d1','.gif',true],['6ba7b810-9dad-11d1-80b4-00c04fd430d2','.webp',false],['6ba7b810-9dad-11d1-80b4-00c04fd430d3','.webp',true]];
fs.mkdirSync(assets);
fs.writeFileSync(path.join(assets,png.replaceAll('-','')+'.png'),Buffer.from('iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/lOUAAAAASUVORK5CYII=','base64'));
execFileSync('ffmpeg',['-hide_banner','-loglevel','error','-f','lavfi','-i','testsrc2=size=320x180:rate=15','-t','5','-c:v','libx264','-pix_fmt','yuv420p','-y',path.join(assets,video.replaceAll('-','')+'.mp4')],{timeout:45000,stdio:'pipe'});
if(process.env.HORIZON_ARCHIVE_LARGE_VIDEO)fs.truncateSync(path.join(assets,video.replaceAll('-','')+'.mp4'),65*1024*1024);
for(const [id,extension,animated] of animations)execFileSync('ffmpeg',['-hide_banner','-loglevel','error','-f','lavfi','-i','testsrc2=size=64x64:rate=5',...(animated?['-t','1']:['-frames:v','1']),'-c:v',extension==='.gif'?'gif':'libwebp_anim','-y',path.join(assets,id.replaceAll('-','')+extension)],{timeout:45000,stdio:'pipe'});
fs.writeFileSync(path.join(tmp,'backgrounds.json'),JSON.stringify({Version:1,Items:[{Id:png,Name:'fixture.png',Extension:'.png'},{Id:video,Name:'fixture.mp4',Extension:'.mp4'},...animations.map(([id,extension])=>({Id:id,Name:'fixture'+extension,Extension:extension}))]}));
fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,Language:'ru',AutoBackupEnabled:false,AutoUpdateCatalog:'off'}));
async function until(predicate,message){for(let i=0;i<100;i++){try{if(await predicate())return}catch(error){if(error.code!=='EBUSY')throw error}await sleep(200)}throw Error(message)}
function processes(rootPid){
 const script=`$all=Get-CimInstance Win32_Process; $ids=New-Object 'System.Collections.Generic.HashSet[int]'; [void]$ids.Add(${Number(rootPid)}); do {$changed=$false; foreach($p in $all){if($ids.Contains([int]$p.ParentProcessId) -and $ids.Add([int]$p.ProcessId)){$changed=$true}}} while($changed); @($ids | ForEach-Object {Get-Process -Id $_ -ErrorAction SilentlyContinue} | ForEach-Object {[pscustomobject]@{id=$_.Id;cpu=$_.CPU;working=$_.WorkingSet64}}) | ConvertTo-Json -Compress`;
 const output=execFileSync('powershell',['-NoProfile','-Command',script],{encoding:'utf8',timeout:15000}).trim();const value=JSON.parse(output||'[]');return Array.isArray(value)?value:[value];
}
async function sample(proc,label){const first=processes(proc.pid),start=Date.now();await sleep(10000);const last=processes(proc.pid),seconds=(Date.now()-start)/1000,old=new Map(first.map(p=>[p.id,p.cpu||0]));let cpu=0;for(const p of last)if(old.has(p.id))cpu+=Math.max(0,(p.cpu||0)-old.get(p.id));return {label,seconds,processes:last.length,cpuPercentOneCore:cpu/seconds*100,workingSetMiBSum:last.reduce((sum,p)=>sum+(p.working||0),0)/1048576}}
async function main(){
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 const proc=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let ws;
 try{
  let target;await until(async()=>{if(proc.exitCode!==null)throw Error('Application exited '+proc.exitCode);try{const pages=await(await fetch(`http://127.0.0.1:${port}/json`)).json();target=pages.find(x=>x.type==='page'&&x.webSocketDebuggerUrl&&x.url.includes('horizon-archive.localhost'));return !!target}catch{return false}},'WebView unavailable');
  ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let id=0;const waiting=new Map();
  ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const w=waiting.get(m.id);waiting.delete(m.id);m.error?w.reject(Error(m.error.message)):w.resolve(m.result)}};
  const send=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;waiting.set(n,{resolve,reject});ws.send(JSON.stringify({id:n,method,params}))});
  const evaluate=async expression=>{const r=await send('Runtime.evaluate',{expression,returnByValue:true});if(r.exceptionDetails)throw Error(JSON.stringify(r.exceptionDetails));return r.result.value};
  const settings=()=>JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8'));
  await until(()=>evaluate("document.querySelector('#background-select')?.options.length>=4 && !document.querySelector('#background-select').disabled"),'Background settings unavailable');
  await evaluate(`document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=appearance]').click();document.querySelector('.background-options').open=true;let s=document.querySelector('#background-select');s.value='${png}';s.dispatchEvent(new Event('change',{bubbles:true}))`);
  await until(()=>settings().BackgroundId===png,'PNG did not load or save');
  await until(()=>evaluate("!document.querySelector('#background-scale').disabled"),'Controls remained disabled');
  await evaluate("(()=>{const fit=document.querySelector('#background-fit');fit.value='repeat';fit.dispatchEvent(new Event('input',{bubbles:true}));fit.dispatchEvent(new Event('change',{bubbles:true}))})()");
  await until(()=>settings().Background?.Fit==='repeat','Image repeat did not save');await until(()=>evaluate("!document.querySelector('#background-select').disabled"),'Image repeat not acknowledged');
  await evaluate(`(()=>{const s=document.querySelector('#background-select');s.value='${video}';s.dispatchEvent(new Event('change',{bubbles:true}))})()`);
  await until(()=>settings().BackgroundId===video,'Video selection after repeat did not save');await until(()=>evaluate("!document.querySelector('#background-select').disabled && !document.querySelector('#background-video').hidden"),'Video selection not acknowledged');
  if(!(await evaluate("document.querySelector('#background-fit option[value=repeat]').disabled && document.querySelector('#background-fit').value==='cover' && document.querySelector('#background-video').style.objectFit==='cover'")))throw Error('Repeat option was not disabled for video');
  if(settings().Background.Fit!=='repeat')throw Error('Image fit was overwritten by video');
  if(!(await evaluate("(()=>{const x=document.querySelector('#background-brightness');x.value='90';x.dispatchEvent(new Event('input',{bubbles:true}));const correct=document.querySelector('#background-fit').value==='cover';x.dispatchEvent(new Event('change',{bubbles:true}));return correct})()")))throw Error('Video fit showed repeat during preview');
  await until(()=>settings().Background?.Brightness===90,'Video brightness did not save');if(settings().Background.Fit!=='repeat')throw Error('Unrelated video setting overwrote image repeat');
  await until(()=>evaluate("!document.querySelector('#background-select').disabled"),'Video brightness not acknowledged');
  await evaluate(`(()=>{const s=document.querySelector('#background-select');s.value='${png}';s.dispatchEvent(new Event('change',{bubbles:true}))})()`);
  await until(()=>settings().BackgroundId===png,'Image selection after video did not save');await until(()=>evaluate("!document.querySelector('#background-select').disabled"),'Image selection not acknowledged');
  if(!(await evaluate("!document.querySelector('#background-fit option[value=repeat]').disabled && document.querySelector('#background-fit').value==='repeat' && document.querySelector('#background-image').style.backgroundRepeat==='repeat'")))throw Error('Image repeat was not restored');
  for(const [id,extension,animated] of animations){
   const actual=await evaluate(`window.HA_INITIAL.backgrounds.find(x=>x.id==='${id}')?.isAnimated`);if(actual!==animated)throw Error('Animation detection failed for '+extension+' expected '+animated+' got '+actual);
   await evaluate(`(()=>{const s=document.querySelector('#background-select');s.value='${id}';s.dispatchEvent(new Event('change',{bubbles:true}))})()`);
   await until(()=>settings().BackgroundId===id,'Animation fixture did not save');await until(()=>evaluate("!document.querySelector('#background-select').disabled"),'Animation fixture not acknowledged');
   const state=await evaluate("({disabled:document.querySelector('#background-fit option[value=repeat]').disabled,fit:document.querySelector('#background-fit').value,repeat:document.querySelector('#background-image').style.backgroundRepeat})");
   if(state.disabled!==animated||state.fit!==(animated?'cover':'repeat')||state.repeat!==(animated?'no-repeat':'repeat'))throw Error('Animation fit mismatch '+extension+' '+animated+' '+JSON.stringify(state));
  }
  await evaluate(`(()=>{const s=document.querySelector('#background-select');s.value='${png}';s.dispatchEvent(new Event('change',{bubbles:true}))})()`);await until(()=>settings().BackgroundId===png,'PNG did not return after animation');await until(()=>evaluate("!document.querySelector('#background-select').disabled"),'PNG return not acknowledged');
  await evaluate("(()=>{let r=document.querySelector('#background-scale');r.value='150';r.dispatchEvent(new Event('input',{bubbles:true}));r.dispatchEvent(new Event('change',{bubbles:true}))})()");
  await until(()=>settings().Background?.Scale===1.5,'Scale did not save');
  await until(()=>evaluate("!document.querySelector('#background-fit').disabled"),'Controls remained disabled after scale');
  await evaluate("(()=>{let x=document.querySelector('#background-fit');x.value='contain';x.dispatchEvent(new Event('input',{bubbles:true}));x.dispatchEvent(new Event('change',{bubbles:true}))})()");
  await until(()=>settings().Background?.Fit==='contain','Fit did not save');
  await until(()=>evaluate("!document.querySelector('#background-dim-color').disabled"),'Controls remained disabled after fit');
  await evaluate("(()=>{let x=document.querySelector('#background-dim-color');x.value='#123456';x.dispatchEvent(new Event('input',{bubbles:true}));x.dispatchEvent(new Event('change',{bubbles:true}))})()");
  await until(()=>settings().Background?.DimColor==='#123456','Overlay color did not save');
  await until(()=>evaluate("!document.querySelector('#background-dim-amount').disabled"),'Controls remained disabled after color');
  await evaluate("(()=>{let x=document.querySelector('#background-dim-amount');x.value='50';x.dispatchEvent(new Event('input',{bubbles:true}));x.dispatchEvent(new Event('change',{bubbles:true}))})()");
  await until(()=>settings().Background?.Dim===.5,'Overlay opacity did not save');
  await until(()=>evaluate("!document.querySelector('#background-select').disabled"),'Controls remained disabled after overlay');
  if(!(await evaluate("document.querySelector('#background-dim').style.backgroundColor==='rgb(18, 52, 86)' && document.querySelector('#background-dim').style.opacity==='0.5'")))throw Error('Overlay rendering settings missing');
  if(!(await evaluate("document.querySelector('#background-image').style.transform==='scale(1.5)' && document.querySelector('#background-image').style.backgroundSize==='contain' && !document.querySelector('#app-background').hidden")))throw Error('PNG rendering settings missing');
  if(!(await evaluate("document.documentElement.classList.contains('background-active') && !['transparent','rgba(0, 0, 0, 0)'].includes(getComputedStyle(document.querySelector('.tabs')).backgroundColor)")))throw Error('Navigation background missing over image');
  await evaluate("document.querySelector('[data-settings-close]').click()");let shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,'png.png'),Buffer.from(shot.data,'base64'));
  await evaluate(`(()=>{document.querySelector('#settings-open').click();let s=document.querySelector('#background-select');s.value='${video}';s.dispatchEvent(new Event('change',{bubbles:true}))})()`);
  await until(()=>settings().BackgroundId===video,'Video did not load or save');
  await until(()=>evaluate("!document.querySelector('#background-video').hidden && document.querySelector('#background-video').currentTime>0.1"),'Video did not start');
  const before=await evaluate("document.querySelector('#background-video').currentTime");await sleep(800);const after=await evaluate("document.querySelector('#background-video').currentTime");
  if(after<=before)throw Error('Video playback did not advance');
  if(!(await evaluate("document.querySelector('#background-video').style.transform==='scale(1.5)' && document.querySelector('#background-video').style.objectFit==='contain'")))throw Error('Video rendering settings missing');
  if(!(await evaluate("document.documentElement.classList.contains('background-active') && !['transparent','rgba(0, 0, 0, 0)'].includes(getComputedStyle(document.querySelector('.tabs')).backgroundColor)")))throw Error('Navigation background missing over video');
  await evaluate("document.querySelector('[data-settings-close]').click()");shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,'video.png'),Buffer.from(shot.data,'base64'));
  const normal=process.env.HORIZON_ARCHIVE_SKIP_RESOURCE_SAMPLES?null:await sample(proc,'video');
  await evaluate("document.querySelector('#resource-saving').click()");await until(()=>settings().ResourceSaving===true,'Resource saving did not save');await until(()=>evaluate("document.querySelector('#background-video').paused"),'Resource saving did not pause video');
  const saving=process.env.HORIZON_ARCHIVE_SKIP_RESOURCE_SAMPLES?null:await sample(proc,'resource-saving');if(normal)console.log('Resource samples (CPU percent of one core; working sets summed, may share pages):',JSON.stringify({normal,saving}));
  await evaluate("document.querySelector('#resource-saving').click()");await until(()=>settings().ResourceSaving===false,'Resource saving did not turn off');await until(()=>evaluate("!document.querySelector('#background-video').paused"),'Video did not resume');
  await evaluate('location.reload()');await until(()=>evaluate("!document.querySelector('#background-video')?.hidden && document.querySelector('#background-video')?.style.transform==='scale(1.5)'"),'Video or scale did not survive reload');
  console.log('Isolated WPF/WebView2: real PNG and MP4 loaded, scale and fit applied, video played and settings survived reload. Screenshots:',tmp);
 }finally{ws?.close();if(proc.exitCode===null){proc.kill();await Promise.race([new Promise(r=>proc.once('exit',r)),sleep(5000)])}console.log('Test application closed.');}
}
async function restart(){
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 const proc=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let ws;
 try {
  let target;await until(async()=>{if(proc.exitCode!==null)throw Error('Restart exited '+proc.exitCode);try{const pages=await(await fetch(`http://127.0.0.1:${port}/json`)).json();target=pages.find(x=>x.type==='page'&&x.webSocketDebuggerUrl&&x.url.includes('horizon-archive.localhost'));return !!target}catch{return false}},'Restart WebView unavailable');
  ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let id=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const w=waiting.get(m.id);waiting.delete(m.id);m.error?w.reject(Error(m.error.message)):w.resolve(m.result)}};
  const send=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;waiting.set(n,{resolve,reject});ws.send(JSON.stringify({id:n,method,params}))});
  const evaluate=async expression=>{const r=await send('Runtime.evaluate',{expression,returnByValue:true});if(r.exceptionDetails)throw Error(JSON.stringify(r.exceptionDetails));return r.result.value};
  await until(()=>evaluate("!!document.querySelector('#background-video') && !document.querySelector('#background-video').hidden && document.querySelector('#background-video').currentTime>0.1"),'Restart video playback did not resume');
  const state=await evaluate(`(()=>{const v=document.querySelector('#background-video'),d=document.querySelector('#background-dim');return {scale:v.style.transform,fit:v.style.objectFit,color:d.style.backgroundColor,opacity:d.style.opacity,time:v.currentTime}})()`);
  if(state.scale!=='scale(1.5)'||state.fit!=='contain'||state.color!=='rgb(18, 52, 86)'||state.opacity!=='0.5')throw Error('Restart settings mismatch '+JSON.stringify(state));
  const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,'video-restarted.png'),Buffer.from(shot.data,'base64'));
  console.log('After process restart: saved video playing, fit, scale and overlay restored. Screenshot:',path.join(tmp,'video-restarted.png'));
 } finally {ws?.close();if(proc.exitCode===null){proc.kill();await Promise.race([new Promise(r=>proc.once('exit',r)),sleep(5000)])}}
}
main().then(()=>process.env.HORIZON_ARCHIVE_TEST_RESTART ? restart() : undefined).catch(error=>{console.error(error);process.exitCode=1});
