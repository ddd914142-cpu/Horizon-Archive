const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const root = path.resolve(__dirname,'../..');
const read = f => fs.readFileSync(path.join(root,f),'utf8');
const locales = Object.fromEntries(['ru','en'].map(l=>[l,JSON.parse(read(`WebUI/locales/${l}.json`))]));
const elements={};
const element=id=>elements[id]??=( {innerHTML:'',textContent:'',hidden:false,style:{},setAttribute(){},addEventListener(){},insertAdjacentHTML(_,html){this.innerHTML+=html}} );
const cars=[{name:'a',year:1990,make:'A',class:'B',type:'Rally Monsters',country:'USA',collection:'Autoshow'},{name:'b',year:2000,make:'B',class:'C',type:'Classic Rally',country:'Japan',collection:'Wheelspin'}];
const sandbox={window:{HA_INITIAL:{locales}},Intl,Number,String,Object,Map,Set,Math,document:{querySelectorAll:()=>[]},$:element,cars,owned:new Set(['a']),currentTab:'stats',profileInstances:[{catalogName:'a',class:'B'},{catalogName:'a',class:'B'}],yearOf:c=>c.year,esc:x=>String(x).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c])),acquisitionText:x=>x,carTypeText:x=>x};
vm.createContext(sandbox);
vm.runInContext(read('WebUI/js/localization.js')+'\nfunction countryText(value){return HorizonI18n.label("country",value)}\n'+read('WebUI/js/statistics.js')+'\nthis.i18n=HorizonI18n;this.setScope=x=>statsScope=x;this.draw=renderStats;',sandbox);
for(const lang of ['ru','en']){sandbox.i18n.setLanguage(lang);for(const scope of ['catalog','collection','missing','garage']){sandbox.setScope(scope);sandbox.draw();assert.equal(elements['count-owned'].textContent,'1');assert.equal(elements['count-missing'].textContent,'1');assert.match(elements['class-stats'].innerHTML,scope==='garage'?/2<\/strong>/:scope==='catalog'?/2<\/strong>/:/1<\/strong>/);if(scope==='garage')assert.match(elements['stats-summary'].innerHTML,lang==='ru'?/Экземпляров в сохранении: 2/:/Instances in save: 2/);if(scope==='collection')assert.equal(elements['class-detail-title'].textContent,lang==='ru'?'Прогресс по классам':'Progress by class');}}
assert.equal(sandbox.i18n.text('bridge.catalogFailed',{error:'boom'}),'Catalog unchanged: boom');
assert.equal(sandbox.i18n.text('bridge.profilesFound',{count:2}),'Profiles found: 2. Select one and choose “Import”.');
sandbox.i18n.setLanguage('ru');sandbox.setScope('catalog');sandbox.draw();assert.match(elements['progress-class-stats'].innerHTML,/Япония/);assert.match(elements['progress-class-stats'].innerHTML,/США/);assert.equal(cars[0].country,'USA');
sandbox.i18n.setLanguage('en');sandbox.draw();assert.match(elements['progress-class-stats'].innerHTML,/Japan/);assert.match(elements['progress-class-stats'].innerHTML,/United States/);
console.log('Dynamic statistics: all four scopes, duplicates, RU/EN and status formatting passed.');
