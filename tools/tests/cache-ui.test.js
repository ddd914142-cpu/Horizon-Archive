const assert=require('node:assert/strict'),fs=require('node:fs'),path=require('node:path'),vm=require('node:vm');
const events={},nodes={};
function node(id){return nodes[id]??={disabled:false,textContent:'',addEventListener:(type,fn)=>events[id+':'+type]=fn,querySelector:selector=>node(selector),closest:()=>node('anchor')};}
const row=node('row'),panel=node('panel'),dialog=node('dialog');
panel.insertBefore=()=>{};panel.querySelector=selector=>node(selector);dialog.querySelector=selector=>selector==='[data-settings-panel=data]'?panel:node(selector);
const messages=[],window={chrome:{webview:{postMessage:value=>messages.push(value)}},horizonSettingsError:()=>{}};
const sandbox={window,document:{querySelector:()=>dialog,createElement:()=>row},HorizonI18n:{language:'en',apply(){},text:(key,args)=>key+(args?' '+args.size:'')},Number,String};
vm.runInNewContext(fs.readFileSync(path.resolve(__dirname,'../../WebUI/js/cache-ui.js'),'utf8'),sandbox);
events['[data-settings-section=data]:click']();assert.equal(messages.at(-1).type,'settingsCacheInfo');
assert.equal(nodes['#cache-clear'].disabled,true);window.horizonCacheInfo({bytes:1048576,partial:false});assert.equal(nodes['#cache-size'].textContent,'cache.size 1');
events['#cache-clear:click']();assert.equal(messages.at(-1).type,'settingsCacheClear');window.horizonCacheCleared({bytes:0,partial:false});assert.equal(nodes['#cache-size'].textContent,'cache.cleared 0');
events['#cache-refresh:click']();window.horizonCacheInfo({bytes:524288,partial:true});assert.equal(nodes['#cache-size'].textContent,'cache.partial 0.5');
events['#cache-clear:click']();window.horizonSettingsError('failure');assert.equal(nodes['#cache-size'].textContent,'cache.failed');assert.equal(nodes['#cache-clear'].disabled,false);
console.log('Cache UI: measurement, clear, partial result and error recovery passed.');
