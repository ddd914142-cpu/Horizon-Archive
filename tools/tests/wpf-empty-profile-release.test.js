// Smoke-test a published executable with a new isolated app-data folder.
// This does not emulate Windows without .NET, WebView2, the game or network access.
const fs = require('node:fs'), path = require('node:path'), os = require('node:os');
const net = require('node:net'), { spawn, spawnSync } = require('node:child_process');
const crypto = require('node:crypto');
const exe = process.env.HORIZON_ARCHIVE_TEST_EXE;
if (!exe || !fs.existsSync(exe)) throw Error('Set HORIZON_ARCHIVE_TEST_EXE to the published executable');
const garageCopy = process.env.HORIZON_ARCHIVE_TEST_GARAGE_COPY === '1';
const tmp = fs.realpathSync(fs.mkdtempSync(path.join(os.tmpdir(), garageCopy ? 'ha-watch-garage-' : 'ha-empty-profile-')));
const fixture = path.join(tmp, 'profile-copy');
if (garageCopy) {
  const root = path.resolve(__dirname, '../..');
  const result = spawnSync(process.env.HORIZON_ARCHIVE_TEST_DOTNET || 'dotnet', ['run', '--no-build', '--project', path.join(root, 'tools/GarageProbe'), '--', '--watch-fixture', fixture], { cwd: root, env: { ...process.env, HORIZON_ARCHIVE_DATA_DIR: tmp }, encoding: 'utf8', timeout: 30000, windowsHide: true });
  if (result.status !== 0) throw Error('Could not create isolated save copy: ' + result.stderr);
  fs.writeFileSync(path.join(tmp, 'settings.json'), JSON.stringify({ SchemaVersion: 1, ProfilePath: fixture, WatchGarageChanges: false, RememberScroll: process.env.HORIZON_ARCHIVE_TEST_LAYOUT === '1' }));
}
const offline = process.env.HORIZON_ARCHIVE_TEST_OFFLINE === '1';
const catalogPath = path.join(tmp, 'catalog.json');
if (offline) {
  const cars = JSON.parse(fs.readFileSync(path.join(path.dirname(exe), 'Data', 'cars.json'), 'utf8'));
  fs.writeFileSync(catalogPath, JSON.stringify({ version: 1, updatedAt: '2026-01-01T00:00:00Z', cars }));
}
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));
async function until(fn, message) {
  let last;
  for (let i = 0; i < 120; i++) { try { if (await fn()) return; } catch (e) { last = e; } await sleep(250); }
  throw Error(message + (last ? ': ' + last.message : ''));
}
(async () => {
  const port = await new Promise((resolve, reject) => { const s = net.createServer(); s.once('error', reject); s.listen(0, '127.0.0.1', () => { const p = s.address().port; s.close(() => resolve(p)); }); });
  const env = { ...process.env, HORIZON_ARCHIVE_DATA_DIR: tmp, WEBVIEW2_ADDITIONAL_BROWSER_ARGUMENTS: `--remote-debugging-port=${port} --remote-allow-origins=*` };
  if (offline) Object.assign(env, { HTTP_PROXY: 'http://127.0.0.1:9', HTTPS_PROXY: 'http://127.0.0.1:9', ALL_PROXY: 'http://127.0.0.1:9', NO_PROXY: '' });
  const app = spawn(exe, [], { env, stdio: 'ignore' });
  let ws;
  try {
    let page;
    await until(async () => { if (app.exitCode !== null) throw Error('Application exited: ' + app.exitCode); const pages = await (await fetch(`http://127.0.0.1:${port}/json`)).json(); page = pages.find(p => p.type === 'page' && p.url.includes('horizon-archive.localhost') && p.webSocketDebuggerUrl); return !!page; }, 'WebView unavailable');
    ws = new WebSocket(page.webSocketDebuggerUrl); await new Promise((resolve, reject) => { ws.onopen = resolve; ws.onerror = reject; });
    let id = 0; const pending = new Map();
    ws.onmessage = e => { const m = JSON.parse(e.data); const item = pending.get(m.id); if (item) { pending.delete(m.id); m.error ? item.reject(Error(m.error.message)) : item.resolve(m.result); } };
    const send = (method, params = {}) => new Promise((resolve, reject) => { const n = ++id; pending.set(n, { resolve, reject }); ws.send(JSON.stringify({ id: n, method, params })); });
    const evaluate = async expression => { const r = await send('Runtime.evaluate', { expression, returnByValue: true }); if (r.exceptionDetails) throw Error(JSON.stringify(r.exceptionDetails)); return r.result.value; };
    await until(() => evaluate("!!window.HA_INITIAL && document.querySelectorAll('#rows tr').length > 0"), 'Catalogue not rendered');
    const initial = await evaluate("({cars:window.HA_INITIAL.cars.length, instances:window.HA_INITIAL.profile.instances.length, rows:document.querySelectorAll('#rows tr').length, title:document.querySelector('#tab-catalog').getAttribute('aria-selected')})");
    if (!initial.cars || initial.instances !== 0 || !initial.rows || initial.title !== 'true') throw Error('Unexpected initial state: ' + JSON.stringify(initial));
    await evaluate("(()=>{const s=document.querySelector('#search');s.value='Abarth';s.dispatchEvent(new Event('input',{bubbles:true}));})()");
    await until(() => evaluate("document.querySelector('#rows').textContent.includes('Abarth')"), 'Catalogue search failed');
    await evaluate("document.querySelector('#tab-garage').click()");
    if (!(await evaluate("document.querySelector('#tab-garage').getAttribute('aria-selected') === 'true'"))) throw Error('Garage tab not selected');
    await evaluate("document.querySelector('#tab-stats').click()");
    if (!(await evaluate("document.querySelector('#tab-stats').getAttribute('aria-selected') === 'true'"))) throw Error('Statistics tab not selected');
    await evaluate("document.querySelector('#tab-catalog').click()");
    if (garageCopy) {
      const digest = () => crypto.createHash('sha256').update(fs.readFileSync(fixture)).digest('hex');
      const before = digest();
      await evaluate("document.querySelector('#update-garage').click()");
      const statePath = path.join(tmp, 'state.json');
      await until(() => { try { return JSON.parse(fs.readFileSync(statePath, 'utf8')).Garage?.length > 0; } catch { return false; } }, 'Garage copy import did not complete');
      await until(() => evaluate("profileInstances.length > 0"), 'Imported garage not displayed');
      const state = JSON.parse(fs.readFileSync(statePath, 'utf8'));
      const uiCount = await evaluate("profileInstances.length");
      if (state.Garage.length !== uiCount || digest() !== before) throw Error('Import changed the save copy or UI count differs');
      console.log('Published EXE imported isolated save copy; saved and UI instances:', uiCount, '; save copy unchanged');
    }
    if (process.env.HORIZON_ARCHIVE_TEST_PERF === '1') {
      if (!garageCopy) throw Error('Performance scenario requires an isolated garage copy');
      const measurements = await evaluate(`(()=>{
        const out={};
        for(const tab of ['catalog','garage']){
          setTab(tab);const prefix=tab==='garage'?'garage-':'',query=document.querySelector('#'+prefix+'search');
          for(const view of ['table','cards']){
            document.querySelector('#panel-'+tab+' [data-view="'+view+'"]').click();
            const area=document.querySelector(tab==='garage'?(view==='table'?'#garage-rows':'#garage-cards'):(view==='table'?'#rows':'#cards-view'));
            const samples=[];let filtered=0;
            for(let i=0;i<6;i++){
              query.value=i%2?'':'toyota';const start=performance.now();query.dispatchEvent(new Event('input',{bubbles:true}));void area.offsetHeight;
              samples.push(performance.now()-start);if(i===0)filtered=area.querySelectorAll(view==='table'?'tr':'.garage-card').length;
            }
            const stats=values=>{const x=values.sort((a,b)=>a-b);return {median:x[1],max:x[2]}};
            out[tab+'-'+view]={filtered,full:area.querySelectorAll(view==='table'?'tr':'.garage-card').length,search:stats(samples.filter((_,i)=>!(i%2))),clear:stats(samples.filter((_,i)=>i%2))};
          }
        }return out;
      })()`);
      const count = await evaluate('profileInstances.length');
      if (!measurements['catalog-table'].full || !measurements['garage-table'].full || measurements['garage-cards'].full !== count) throw Error('Unexpected performance fixture: '+JSON.stringify(measurements));
      console.log('Native WebView filtering and layout in milliseconds:',JSON.stringify(measurements));
      console.log('Timings exclude asynchronous image completion, startup and GPU utilisation.');
    }
    if (process.env.HORIZON_ARCHIVE_TEST_CATALOG === '1' || offline) {
      const statePath = path.join(tmp, 'state.json');
      const markedName = await evaluate("(()=>{const box=document.querySelector('#rows input.owned');if(!box)throw Error('Missing checkbox');const name=box.dataset.name;box.click();return name})()");
      await until(() => { try { return JSON.parse(fs.readFileSync(statePath, 'utf8')).Overrides?.[markedName] === true; } catch { return false; } }, 'Test mark was not saved');
      const previousCatalog = offline ? fs.readFileSync(catalogPath) : null;
      await evaluate("document.querySelector('#update-catalog').click()");
      if (offline) {
        await until(() => evaluate("!document.querySelector('#update-catalog').disabled && document.querySelector('#update-status').textContent.includes('Каталог не изменён')"), 'Offline error not displayed');
        if (!fs.readFileSync(catalogPath).equals(previousCatalog)) throw Error('Failed update changed the catalogue');
      } else {
        await until(async () => fs.existsSync(catalogPath) && await evaluate("!document.querySelector('#update-catalog').disabled && document.querySelector('#update-status').textContent.includes('Обновлено')"), 'Live catalogue update failed');
      }
      const saved = JSON.parse(fs.readFileSync(path.join(tmp, 'catalog.json'), 'utf8'));
      if (!Array.isArray(saved.cars) || saved.cars.length < 500) throw Error('Saved catalogue invalid');
      if (JSON.parse(fs.readFileSync(statePath, 'utf8')).Overrides?.[markedName] !== true || !(await evaluate("document.querySelector('#rows input.owned')?.checked"))) throw Error('Test mark lost after update');
      console.log(offline ? 'Offline error displayed; previous catalogue preserved:' : 'Official catalogue update through UI saved models:', saved.cars.length, '; test mark retained:', markedName);
    }
    if (process.env.HORIZON_ARCHIVE_TEST_LAYOUT === '1') {
      await evaluate("(()=>{const s=document.querySelector('#search');s.value='';s.dispatchEvent(new Event('input',{bubbles:true}))})()");
      for (const [width,height] of [[1400,900],[900,700]]) {
        const resized=spawnSync('python',[path.join(__dirname,'window-control.py'),String(app.pid),'resize',String(width),String(height)],{encoding:'utf8',timeout:7000,windowsHide:true});
        if(resized.status!==0)throw Error('Window resize failed: '+resized.stderr);
        await sleep(600);
        for(const tab of ['catalog','garage','stats']) {
          await evaluate(`document.querySelector('#tab-${tab}').click();window.scrollTo(0,0)`);await sleep(300);
          const layout=await evaluate("({width:innerWidth,height:innerHeight,horizontalOverflow:document.documentElement.scrollWidth>document.documentElement.clientWidth})");
          const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,`${width}-${tab}.png`),Buffer.from(shot.data,'base64'));
          console.log('Layout',width,tab,JSON.stringify(layout));
          if (layout.horizontalOverflow) throw Error('Page overflows horizontally: '+width+' '+tab);
          if(width===1400 && (tab==='catalog'||(tab==='garage'&&garageCopy))) {
            await evaluate('window.scrollTo(0,1000)');await sleep(250);
            const result=await evaluate(`(()=>{const p=document.querySelector('#panel-${tab}'),t=p.querySelector('.catalog-toolbar').getBoundingClientRect(),h=p.querySelector('thead th').getBoundingClientRect();return {scrollY:window.scrollY,offset:h.top-t.bottom,position:getComputedStyle(p.querySelector('thead th')).position}})()`);
            if(result.scrollY<100||Math.abs(result.offset)>4||result.position!=='sticky')throw Error('Wide sticky header failed: '+JSON.stringify(result));
            const scrolled=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,`${width}-${tab}-scrolled.png`),Buffer.from(scrolled.data,'base64'));
          }
          if(width===900 && (tab==='catalog'||(tab==='garage'&&garageCopy))) {
            const result=await evaluate(`(()=>{const s=document.querySelector('#${tab==='catalog'?'table-view':'garage-table-view'} .scroll'),h=s.querySelector('thead th');s.scrollTop=500;s.scrollLeft=50;const a=s.getBoundingClientRect(),b=h.getBoundingClientRect();return {scrollTop:s.scrollTop,scrollLeft:s.scrollLeft,headerOffset:b.top-a.top,computed:getComputedStyle(h).position}})()`);
            if(result.scrollTop<1||result.scrollLeft<1||result.headerOffset< -2||result.computed!=='sticky')throw Error('Table scroll/header failed: '+JSON.stringify(result));
            const scrolled=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,`${width}-${tab}-scrolled.png`),Buffer.from(scrolled.data,'base64'));
            await evaluate('window.scrollTo(0,350)');await sleep(300);
            const overlap=await evaluate(`(()=>{const panel=document.querySelector('#panel-${tab}'),s=panel.querySelector('.table-wrap .scroll'),h=s.querySelector('thead th[data-column=model]'),toolbar=panel.querySelector('.catalog-toolbar');const a=h.getBoundingClientRect(),b=toolbar.getBoundingClientRect();return {pageY:window.scrollY,headerTop:a.top,headerBottom:a.bottom,toolbarBottom:b.bottom,headerAtViewport:a.bottom>0&&a.top<innerHeight}})()`);
            console.log('Narrow scrolled header visibility',tab,JSON.stringify(overlap));
            if(overlap.headerAtViewport && overlap.headerTop+2<overlap.toolbarBottom)throw Error('Table header covered by toolbar: '+tab+' '+JSON.stringify(overlap));
          }
        }
        if(width===900 && garageCopy){
          for(const tab of ['catalog','garage']){
            await evaluate(`document.querySelector('#tab-${tab}').click()`);await sleep(400);
            const restored=await evaluate(`(()=>{const s=document.querySelector('#${tab==='catalog'?'table-view':'garage-table-view'} .scroll');return {top:s.scrollTop,left:s.scrollLeft}})()`);
            if(restored.top<450||restored.left<40)throw Error('Table scroll was not restored: '+tab+' '+JSON.stringify(restored));
          }
          console.log('Narrow table scroll positions survived tab switches.');
        }
      }
      await evaluate("window.chrome.webview.postMessage({type:'settingsZoom',value:1.25})");
      await until(()=>evaluate("Math.abs(window.horizonZoomValue-1.25)<.001"),'Application zoom not applied');await sleep(400);
      for(const tab of ['catalog','garage','stats']) {
        await evaluate(`document.querySelector('#tab-${tab}').click();window.scrollTo(0,0)`);await sleep(250);
        const layout=await evaluate("({width:innerWidth,height:innerHeight,horizontalOverflow:document.documentElement.scrollWidth>document.documentElement.clientWidth})");
        if(layout.horizontalOverflow)throw Error('Zoomed page overflows: '+tab+' '+JSON.stringify(layout));
        const shot=await send('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(tmp,`zoom125-${tab}.png`),Buffer.from(shot.data,'base64'));
        console.log('Zoom 125%',tab,JSON.stringify(layout));
      }
    }
    if (process.env.HORIZON_ARCHIVE_TEST_ICON === '1') {
      for (const [label,expression] of [
        ['default',"HorizonThemes.show(document.documentElement,'horizon')"],
        ['preset',"HorizonThemes.show(document.documentElement,'midnight')"],
        ['custom',"HorizonThemes.apply(document.documentElement,'horizon',{'app.icon':'#ff3366'})"],
        ['restored',"HorizonThemes.show(document.documentElement,'horizon')"]
      ]) {
        await evaluate(expression); await sleep(600);
        const output=path.join(tmp,`icon-${label}.png`);
        const result=spawnSync('powershell',['-NoProfile','-ExecutionPolicy','Bypass','-File',path.join(__dirname,'capture-window-icon.ps1'),String(app.pid),output],{encoding:'utf8',timeout:12000,windowsHide:true});
        if(result.status!==0)throw Error('Could not inspect '+label+' window icon: '+result.stderr);
      }
      const read=label=>fs.readFileSync(path.join(tmp,`icon-${label}.png`));
      if(read('default').equals(read('preset'))||read('default').equals(read('custom'))||!read('default').equals(read('restored')))throw Error('Theme icon did not update or restore');
      console.log('Window icon follows theme preset, custom override and restore.');
    }
    if (process.env.HORIZON_ARCHIVE_TEST_RESOLUTIONS === '1') {
      await evaluate("(()=>{const s=document.querySelector('#search');s.value='';s.dispatchEvent(new Event('input',{bubbles:true}))})()");
      for (const [width, height] of [[800,600],[1366,768],[1920,1080],[2560,1440],[3440,1440],[3840,2160]]) {
        await send('Emulation.setDeviceMetricsOverride', {width, height, deviceScaleFactor:1, mobile:false});
        await sleep(350);
        for (const tab of ['catalog','garage','stats']) {
          await evaluate(`document.querySelector('#tab-${tab}').click();window.scrollTo(0,0)`);
          await sleep(250);
          const layout = await evaluate("({width:innerWidth,height:innerHeight,horizontalOverflow:document.documentElement.scrollWidth>document.documentElement.clientWidth})");
          const capture = await send('Page.captureScreenshot', {format:'png'});
          fs.writeFileSync(path.join(tmp, `resolution-${width}x${height}-${tab}.png`), Buffer.from(capture.data, 'base64'));
          console.log('Emulated viewport', tab, JSON.stringify(layout));
        }
      }
      await send('Emulation.clearDeviceMetricsOverride');
    }
    const shot = await send('Page.captureScreenshot', { format: 'png' }); fs.writeFileSync(path.join(tmp, 'catalog.png'), Buffer.from(shot.data, 'base64'));
    const close = spawnSync('powershell', ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', path.join(__dirname, 'invoke-backup-dialog.ps1'), String(app.pid), 'Закрыть'], { encoding: 'utf8', timeout: 12000, windowsHide: true });
    if (close.status !== 0) throw Error('Close button failed: ' + close.stderr);
    await until(() => app.exitCode !== null, 'Application did not close');
    if (app.exitCode !== 0) throw Error('Unexpected exit: ' + app.exitCode);
    console.log('Published EXE empty-profile smoke passed:', JSON.stringify(initial));
    console.log('Isolated profile and screenshot:', tmp);
  } finally {
    ws?.close(); if (app.exitCode === null) { app.kill(); await Promise.race([new Promise(resolve => app.once('exit', resolve)), sleep(5000)]); }
    if (garageCopy) for (const name of ['profile-copy', 'state.json', 'settings.json']) { const file = path.join(tmp, name); if (fs.existsSync(file)) fs.unlinkSync(file); }
  }
})().catch(error => { console.error(error); process.exitCode = 1; });
