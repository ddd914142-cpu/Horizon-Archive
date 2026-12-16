const assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm'),path=require('node:path');
const source=fs.readFileSync(path.resolve(__dirname,'../../WebUI/js/filter-preferences.js'),'utf8');
const storage=new Map(),localStorage={setItem:(k,v)=>storage.set(k,v),getItem:k=>storage.get(k)||null,removeItem:k=>storage.delete(k)};
function session(enabled){const nodes={},events={};const document={getElementById:id=>nodes[id]??=({id,value:''}),addEventListener:(key,fn)=>events[key]=fn};for(const id of ['search','garage-search','garage-duplicates-filter'])document.getElementById(id);const window={HA_INITIAL:{settings:{rememberFilters:enabled}}};vm.runInNewContext(source,{window,document,localStorage,Object,JSON,Set});window.HorizonFilterPrefs.bind();return {window,nodes,events}}
let a=session(true);a.nodes.search.value='Toyota';a.events.input({target:a.nodes.search});a.nodes['garage-search'].value='Mazda';a.nodes['garage-duplicates-filter'].value='duplicates';a.events.change({target:a.nodes['garage-duplicates-filter']});
let b=session(true);assert.equal(b.nodes.search.value,'Toyota');assert.equal(b.nodes['garage-search'].value,'Mazda');assert.equal(b.nodes['garage-duplicates-filter'].value,'duplicates');
b.nodes.search.value='';b.window.HorizonFilterPrefs.save();assert.equal(session(true).nodes.search.value,'');
b.window.HorizonFilterPrefs.setEnabled(false);assert.equal(storage.size,0);b.nodes.search.value='ignored';b.events.input({target:b.nodes.search});assert.equal(storage.size,0);
b.window.HorizonFilterPrefs.setEnabled(true);assert.equal(session(true).nodes.search.value,'ignored');
storage.set('ha-filter-preferences-v1','invalid');assert.doesNotThrow(()=>session(true));
console.log('Independent filter persistence, reset, disable and malformed data: passed.');
