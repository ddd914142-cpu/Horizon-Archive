const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const root = path.resolve(__dirname,'../..');
const read = f => fs.readFileSync(path.join(root,f),'utf8');
const locales = Object.fromEntries(['ru','en'].map(l=>[l,JSON.parse(read(`WebUI/locales/${l}.json`))]));
const elements={},events={},alerts=[],confirmations=[];let allow=false,saves=0;
const element=id=>elements[id]??=({value:'',files:[],hidden:false,classList:{add(){},remove(){},toggle(){}},addEventListener(type,fn){events[id+':'+type]=fn},replaceChildren(){},append(){},click(){}});
const sandbox={window:{HA_INITIAL:{locales,settings:{}},chrome:{webview:{postMessage(){}}},alert:x=>alerts.push(x),confirm:x=>(confirmations.push(x),allow)},document:{querySelectorAll:()=>[],addEventListener(){},createElement:()=>element('created')},Intl,Number,String,Object,Set,Map,JSON,console,$:element,owned:new Set(['old']),cars:[{name:'2020 Test',model:'Test',year:2020}],profileInstances:[],compareIds:new Set(),currentTab:'catalog',parseName:x=>({year:2020,model:x.replace(/^\d+\s+/, '')}),modelOf:x=>x.model,yearOf:x=>x.year,saveOwned:()=>saves++,render(){},renderInstances(){},setTab(){},initCompare(){},savedProfile:null,normalizeCars(){},fillFilters(){}};
vm.createContext(sandbox);vm.runInContext(read('WebUI/js/localization.js')+'\n'+read('WebUI/js/bridge.js')+'\nthis.i18n=HorizonI18n;this.currentOwned=()=>[...owned];',sandbox);
(async()=>{for(const lang of ['ru','en']){sandbox.i18n.setLanguage(lang);const handler=events['import-file:change'];const input={value:'x',files:[{text:async()=>JSON.stringify(['2020 Test','Unknown'])}]};allow=false;await handler({target:input});assert.deepEqual(Array.from(sandbox.currentOwned()),['old']);assert.equal(saves,0);assert.match(confirmations.at(-1),lang==='ru'?/Заменить текущие отметки/:/Replace the current collection marks/);}
allow=true;await events['import-file:change']({target:{value:'x',files:[{text:async()=>JSON.stringify(['2020 Test','Unknown'])}]}});assert.deepEqual(Array.from(sandbox.currentOwned()),['2020 Test','Unknown']);assert.equal(saves,1);assert.match(alerts.at(-1),/Names imported: 2/);await events['import-file:change']({target:{value:'x',files:[{text:async()=>'{broken'}]}});assert.match(alerts.at(-1),/Could not read JSON/);assert.equal(saves,1);console.log('JSON import: RU/EN confirmation, cancellation, acceptance and invalid input passed.');})().catch(e=>{console.error(e);process.exitCode=1});
