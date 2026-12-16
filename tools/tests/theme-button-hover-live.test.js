// Verify theme hover token on real CSS pseudo-states in a headless browser.
const fs=require('node:fs'),path=require('node:path'),os=require('node:os'),net=require('node:net'),{pathToFileURL}=require('node:url'),{spawn}=require('node:child_process');
const root=path.resolve(__dirname,'../..'),tmp=fs.mkdtempSync(path.join(os.tmpdir(),'ha-theme-hover-')),sleep=ms=>new Promise(r=>setTimeout(r,ms));
const css=pathToFileURL(path.join(root,'WebUI/styles/themes.css')).href;
const file=path.join(tmp,'test.html');fs.writeFileSync(file,`<html class="theme-enabled" style="--theme-button:#222;--theme-button-text:#fff;--theme-button-border:#444;--theme-button-hover:#12ab34;--theme-button-primary:#aabbcc;--theme-button-primary-text:#000"><head><style>.btn{border:2px solid black}</style><link rel="stylesheet" href="${css}"></head><body><button class="btn" id="normal">Normal</button><button class="btn primary" id="primary">Primary</button></body></html>`);
(async()=>{let proc,ws;try{
 const port=await new Promise((resolve,reject)=>{const s=net.createServer();s.once('error',reject);s.listen(0,'127.0.0.1',()=>{const p=s.address().port;s.close(()=>resolve(p))})});
 proc=spawn('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe',['--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files',`--remote-debugging-port=${port}`,`--user-data-dir=${path.join(tmp,'profile')}`,pathToFileURL(file).href],{stdio:'ignore'});let page;
 for(let i=0;i<100&&!page;i++){try{page=(await(await fetch(`http://127.0.0.1:${port}/json`)).json()).find(x=>x.type==='page'&&x.webSocketDebuggerUrl)}catch{}if(!page)await sleep(100)}if(!page)throw Error('No browser page');
 ws=new WebSocket(page.webSocketDebuggerUrl);await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject});let id=0;const pending=new Map();ws.onmessage=e=>{const x=JSON.parse(e.data);if(!pending.has(x.id))return;const p=pending.get(x.id);pending.delete(x.id);x.error?p.reject(Error(x.error.message)):p.resolve(x.result)};
 const send=(method,params={})=>new Promise((resolve,reject)=>{const n=++id;pending.set(n,{resolve,reject});ws.send(JSON.stringify({id:n,method,params}))});
 await send('DOM.enable');await send('CSS.enable');const doc=await send('DOM.getDocument');
 for(const name of ['normal','primary']){const el=await send('DOM.querySelector',{nodeId:doc.root.nodeId,selector:'#'+name});await send('CSS.forcePseudoState',{nodeId:el.nodeId,forcedPseudoClasses:['hover']});const r=await send('Runtime.evaluate',{expression:`getComputedStyle(document.getElementById('${name}')).borderTopColor`,returnByValue:true});if(r.result.value!=='rgb(18, 171, 52)')throw Error(name+' hover ignored token: '+r.result.value)}
 console.log('Both button variants use the customized hover border.');
 }finally{ws?.close();if(proc&&proc.exitCode===null){proc.kill();await Promise.race([new Promise(r=>proc.once('exit',r)),sleep(5000)])}}})().catch(e=>{console.error(e);process.exitCode=1});
