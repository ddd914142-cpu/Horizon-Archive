// Isolated WPF + WebView2 integration test. Never touches the user's profile.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{spawn,spawnSync}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),version=fs.readFileSync(path.join(root,'HorizonArchive.csproj'),'utf8').match(/<Version>([^<]+)<\/Version>/)[1];
const exe=path.join(root,'bin',`preview-${version}-win-x64`,'HorizonArchive.exe'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-shortcuts-wpf-')),port=9227;
const sleep=ms=>new Promise(r=>setTimeout(r,ms));
async function run(restart){
  const proc=spawn(exe,[],{env:{...process.env,HORIZON_ARCHIVE_DATA_DIR:tmp,WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS:`--remote-debugging-port=${port} --remote-allow-origins=*`},stdio:'ignore'});let ws;
  try{
    let target;
    for(let i=0;i<120;i++){if(proc.exitCode!==null)throw Error('Application exited: '+proc.exitCode);try{const pages=await(await fetch(`http://127.0.0.1:${port}/json`)).json();target=pages.find(x=>x.type==='page' && x.webSocketDebuggerUrl && !x.url.startsWith('devtools:'));if(target)break}catch{}await sleep(250)}
    if(!target)throw Error('WebView2 debugging target unavailable');
    ws=new WebSocket(target.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let id=0;const waiting=new Map();ws.onmessage=e=>{const m=JSON.parse(e.data);if(waiting.has(m.id)){const w=waiting.get(m.id);waiting.delete(m.id);m.error?w.reject(Error(m.error.message)):w.resolve(m.result)}};
    const send=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;waiting.set(n,{resolve,reject});ws.send(JSON.stringify({id:n,method,params}))});
    const evalJs=async expression=>{const r=await send('Runtime.evaluate',{expression,returnByValue:true});if(r.exceptionDetails)throw Error(JSON.stringify(r.exceptionDetails));return r.result.value};
    for(let i=0;i<100;i++){if(await evalJs("!!document.querySelector('[data-settings-section=shortcuts]')"))break;if(i===99)throw Error('Settings did not initialize');await sleep(250)}
    if(restart==='sourceOnly'){
      await evalJs("document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=data]').click()");
      const displayed=await evalJs("document.querySelector('#settings-profile-path')?.textContent");if(displayed!==path.join(tmp,'absent-save'))throw Error('Selected path was not displayed');
      const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,'profile-source.png'),Buffer.from(shot.data,'base64'));
      await evalJs("document.querySelector('#settings-profile-auto').click()");
      for(let i=0;i<40;i++){try{const s=JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8'));if(s.ProfilePath===null){console.log('Manual source cleared through native bridge.');return}}catch(e){if(!['EBUSY','ENOENT'].includes(e.code))throw e}await sleep(200)}throw Error('Manual path did not clear');
    }
    if(restart==='verifySource'){
      if(await evalJs('window.HA_INITIAL.settings.profilePath')!==null)throw Error('Automatic source not restored after restart');
      console.log('Automatic source restored after restart.');return;
    }
    if(restart==='unitsOnly'){
      await evalJs("document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=units]').click();const p=document.querySelector('[data-unit-preset]');p.value='imperial';p.dispatchEvent(new Event('change',{bubbles:true}))");
      async function waitPrefs(predicate){for(let i=0;i<50;i++){try{const s=JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8'));if(predicate(s)){await sleep(250);return}}catch(e){if(!['EBUSY','ENOENT'].includes(e.code))throw e}await sleep(200)}throw Error('Units were not saved')}
      await waitPrefs(s=>s.Units?.Preset==='imperial'&&s.Units.Speed==='mph'&&s.LengthUnit==='in');
      await evalJs("const power=document.querySelector('[data-unit=power]');power.value='kW';power.dispatchEvent(new Event('change',{bubbles:true}))");
      await waitPrefs(s=>s.Units?.Preset==='custom'&&s.Units.Power==='kW'&&s.Units.Speed==='mph'&&s.LengthUnit==='in');
      const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,'units.png'),Buffer.from(shot.data,'base64'));
      console.log('Unit preset and customization saved via WebView2.');return;
    }
    if(restart==='verifyUnits'){
      const u=await evalJs("({units:window.HA_INITIAL.settings.units,length:window.HA_INITIAL.settings.lengthUnit})");
      if(u.units?.preset!=='custom'||u.units.power!=='kW'||u.units.speed!=='mph'||u.length!=='in')throw Error('Units did not survive restart: '+JSON.stringify(u));
      await evalJs("document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=data]').click()");
      const dataShot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,'auto-garage-settings.png'),Buffer.from(dataShot.data,'base64'));
      console.log('Unit preferences restored after restart.');return;
    }
    if(restart==='verifyZoom'){
      const restored=await evalJs('window.horizonZoomValue');
      if(Math.abs(restored-1.1)>.01)throw Error('Zoom did not survive restart: '+restored);
      await evalJs("document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=about]').click();Object.defineProperty(navigator,'clipboard',{configurable:true,value:{writeText:async text=>{window.copiedDiagnostics=text}}});document.querySelector('#settings-copy-diagnostics').click()");
      await sleep(200);const diagnostic=await evalJs("({path:document.querySelector('#settings-data-path').textContent,copied:window.copiedDiagnostics,libs:document.querySelectorAll('.about-dependencies li').length})");
      if(diagnostic.path!==tmp||!diagnostic.copied?.includes('Horizon Archive')||diagnostic.copied.includes(tmp)||diagnostic.libs<7)throw Error('About or diagnostics failed: '+JSON.stringify(diagnostic));
      const aboutShot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,'about.png'),Buffer.from(aboutShot.data,'base64'));
      await evalJs("document.querySelector('[data-settings-section=units]').click();const p=document.querySelector('[data-unit-preset]');p.value='imperial';p.dispatchEvent(new Event('change',{bubbles:true}))");
      async function waitUnits(predicate){for(let i=0;i<50;i++){try{const settings=JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8'));if(predicate(settings)){await sleep(250);return settings}}catch(e){if(!['EBUSY','ENOENT'].includes(e.code))throw e}await sleep(200)}throw Error('Unit preferences not saved')}
      await waitUnits(s=>s.Units?.Preset==='imperial'&&s.Units.Speed==='mph'&&s.LengthUnit==='in');
      await evalJs("const power=document.querySelector('[data-unit=power]');power.value='kW';power.dispatchEvent(new Event('change',{bubbles:true}))");
      await waitUnits(s=>s.Units?.Preset==='custom'&&s.Units.Power==='kW'&&s.Units.Speed==='mph'&&s.LengthUnit==='in');
      const unitsShot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,'units.png'),Buffer.from(unitsShot.data,'base64'));
      console.log('Unit preset and customization saved via WebView2.');
      console.log('Native zoom persisted after restart.');return;
    }
    await evalJs("document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=shortcuts]').click()");
    if(!restart){
      await evalJs("document.querySelector('[data-settings-panel=shortcuts] .settings-row button').click()");
      await send('Input.dispatchKeyEvent',{type:'rawKeyDown',code:'KeyG',key:'g',windowsVirtualKeyCode:71,nativeVirtualKeyCode:71,modifiers:10});
      await send('Input.dispatchKeyEvent',{type:'keyUp',code:'KeyG',key:'g',windowsVirtualKeyCode:71,nativeVirtualKeyCode:71,modifiers:10});
      let saved;
      for(let i=0;i<40;i++){try{saved=JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8'));if(saved.Shortcuts?.settings?.Code==='KeyG')break}catch{}await sleep(250)}
      if(saved?.Shortcuts?.settings?.Code!=='KeyG'||!saved.Shortcuts.settings.Ctrl||!saved.Shortcuts.settings.Shift)throw Error('Shortcut was not saved via the real bridge: '+JSON.stringify(await evalJs("({status:document.querySelector('[data-settings-panel=shortcuts] [role=status]')?.textContent,error:document.querySelector('#settings-error')?.textContent,dialog:document.querySelector('.settings-dialog')?.open})")));
    }else{
      const displayed=await evalJs("document.querySelector('[data-settings-panel=shortcuts] .settings-row button').textContent");
      if(!displayed.includes('Ctrl')||!displayed.includes('Shift')||!displayed.includes('G'))throw Error('Saved shortcut not restored: '+displayed);
      await evalJs("document.querySelector('.settings-dialog').close()");
      await send('Input.dispatchKeyEvent',{type:'rawKeyDown',code:'KeyG',key:'g',windowsVirtualKeyCode:71,nativeVirtualKeyCode:71,modifiers:10});
      const opened=await evalJs("document.querySelector('.settings-dialog').open");if(!opened)throw Error('Restored shortcut did not open settings');
      await evalJs("document.querySelector('[data-settings-section=shortcuts]').click()");
      async function assign(index,code,key,action){
        await evalJs(`document.querySelectorAll('[data-settings-panel=shortcuts] .settings-row')[${index}].querySelector('button').click()`);
        await send('Input.dispatchKeyEvent',{type:'rawKeyDown',code,key,windowsVirtualKeyCode:key.toUpperCase().charCodeAt(0),nativeVirtualKeyCode:key.toUpperCase().charCodeAt(0),modifiers:10});
        await send('Input.dispatchKeyEvent',{type:'keyUp',code,key,windowsVirtualKeyCode:key.toUpperCase().charCodeAt(0),nativeVirtualKeyCode:key.toUpperCase().charCodeAt(0),modifiers:10});
        for(let i=0;i<40;i++){try{const saved=JSON.parse(fs.readFileSync(path.join(tmp,'settings.json'),'utf8'));if(saved.Shortcuts?.[action]?.Code===code){await sleep(250);return}}catch(e){if(!['EBUSY','ENOENT'].includes(e.code))throw e}await sleep(250)}throw Error('Shortcut was not saved: '+action);
      }
      await assign(10,'KeyJ','j','closeDialog');await assign(11,'KeyH','h','zoomIn');await assign(14,'KeyK','k','video');
      await send('Input.dispatchKeyEvent',{type:'rawKeyDown',code:'KeyJ',key:'j',windowsVirtualKeyCode:74,nativeVirtualKeyCode:74,modifiers:10});
      if(await evalJs("document.querySelector('.settings-dialog').open"))throw Error('Close-dialog shortcut failed');
      for(let i=0;i<50;i++){if(await evalJs("!document.querySelector('#background-video').hidden && !document.querySelector('#background-video').paused"))break;if(i===49)throw Error('Fixture video did not start');await sleep(200)}
      await send('Input.dispatchKeyEvent',{type:'rawKeyDown',code:'KeyK',key:'k',windowsVirtualKeyCode:75,nativeVirtualKeyCode:75,modifiers:10});await sleep(300);
      if(!await evalJs("document.querySelector('#background-video').paused"))throw Error('Video shortcut did not pause playback');
      await send('Input.dispatchKeyEvent',{type:'keyUp',code:'KeyK',key:'k',windowsVirtualKeyCode:75,nativeVirtualKeyCode:75,modifiers:10});
      await send('Input.dispatchKeyEvent',{type:'rawKeyDown',code:'KeyK',key:'k',windowsVirtualKeyCode:75,nativeVirtualKeyCode:75,modifiers:10});await sleep(300);
      if(await evalJs("document.querySelector('#background-video').paused"))throw Error('Video shortcut did not resume playback');
      await send('Input.dispatchKeyEvent',{type:'keyUp',code:'KeyK',key:'k',windowsVirtualKeyCode:75,nativeVirtualKeyCode:75,modifiers:10});
      const zoomBefore=await evalJs('window.horizonZoomValue');
      await evalJs("window.testKeySeen=0;window.testMessages=[];const originalPost=window.chrome.webview.postMessage.bind(window.chrome.webview);window.chrome.webview.postMessage=m=>{window.testMessages.push(m);originalPost(m)};document.addEventListener('keydown',e=>{if(e.code==='KeyH')window.testKeySeen++},true)");
      await send('Input.dispatchKeyEvent',{type:'rawKeyDown',code:'KeyH',key:'h',windowsVirtualKeyCode:72,nativeVirtualKeyCode:72,modifiers:10});
      for(let i=0;i<30;i++){if((await evalJs('window.horizonZoomValue'))>zoomBefore+.05)break;if(i===29)throw Error('Zoom shortcut did not reach native WebView2: '+JSON.stringify(await evalJs("({zoom:window.horizonZoomValue,active:document.activeElement?.tagName,keySeen:window.testKeySeen,messages:window.testMessages,error:document.querySelector('#settings-error')?.textContent})")));await sleep(200)}
      console.log('Dialog close, video pause/resume and native zoom passed.');
    }
    console.log(restart?'Restart and shortcut dispatch passed.':'WebView2 shortcut capture and native persistence passed.');
  }finally{ws?.close();if(proc.exitCode===null){proc.kill();await Promise.race([new Promise(r=>proc.once('exit',r)),sleep(5000)])}}
}
(async()=>{if(!fs.existsSync(exe))throw Error('Missing published executable');await new Promise((resolve,reject)=>{const server=net.createServer();server.once('error',reject);server.listen(port,'127.0.0.1',()=>server.close(resolve))});const id='6ba7b810-9dad-11d1-80b4-00c04fd430c8',assets=path.join(tmp,'background-assets');fs.mkdirSync(assets);const media=path.join(assets,id.replaceAll('-','')+'.mp4');const ff=spawnSync('ffmpeg',['-hide_banner','-loglevel','error','-f','lavfi','-i','testsrc2=size=128x72:rate=10','-t','4','-c:v','libx264','-pix_fmt','yuv420p','-y',media],{timeout:30000,windowsHide:true});if(ff.status!==0)throw Error('Could not generate test video');fs.writeFileSync(path.join(tmp,'backgrounds.json'),JSON.stringify({Version:1,Items:[{Id:id,Name:'fixture.mp4',Extension:'.mp4'}]}));fs.writeFileSync(path.join(tmp,'settings.json'),JSON.stringify({SchemaVersion:1,BackgroundId:id,ProfilePath:process.argv.includes('--source-only')?path.join(tmp,'absent-save'):null}));if(process.argv.includes('--source-only')){await run('sourceOnly');await sleep(1000);await run('verifySource')}else if(process.argv.includes('--units-only')){await run('unitsOnly');await sleep(1000);await run('verifyUnits')}else{await run(false);await sleep(1000);await run(true);await sleep(1000);await run('verifyZoom')}console.log('Isolated test data:',tmp)})().catch(error=>{console.error(error);process.exitCode=1});
