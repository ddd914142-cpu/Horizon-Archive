const assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm');
const line=fs.readFileSync('WebUI/js/state.js','utf8').split('\n').find(x=>x.startsWith('const initialViews='));
function views(settings){const ctx={window:{HA_INITIAL:{settings}}};vm.createContext(ctx);vm.runInContext(line+';this.result=viewByTab',ctx);return JSON.parse(JSON.stringify(ctx.result))}
assert.deepEqual(views({catalogView:'cards',garageView:'table',rememberViews:false,lastCatalogView:'table',lastGarageView:'cards'}),{catalog:'cards',garage:'table'});
assert.deepEqual(views({catalogView:'cards',garageView:'table',rememberViews:true,lastCatalogView:'table',lastGarageView:'cards'}),{catalog:'table',garage:'cards'});
assert.deepEqual(views({catalogView:'cards',garageView:'table',rememberViews:true}),{catalog:'cards',garage:'table'});
console.log('Independent remembered views and missing-value fallback: OK');
const app=fs.readFileSync('WebUI/js/app.js','utf8'),line2=app.split('\n').find(x=>x.startsWith('window.horizonApplyDefaultView='));const sent=[],context={window:{horizonRememberViews:true,chrome:{webview:{postMessage:m=>sent.push(m)}}},viewByTab:{catalog:'table',garage:'table'},currentTab:'catalog',currentView:'table',render(){}};vm.createContext(context);vm.runInContext(line2,context);context.window.horizonApplyDefaultView('garage','cards');assert.equal(sent[0].section,'garage');assert.equal(context.viewByTab.garage,'cards');context.window.horizonApplyDefaultView('bad','cards');assert.equal(sent.length,1);
