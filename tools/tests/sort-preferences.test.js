const assert=require('node:assert/strict'),fs=require('node:fs'),vm=require('node:vm'),path=require('node:path');
const source=fs.readFileSync(path.resolve(__dirname,'../../WebUI/js/sort-preferences.js'),'utf8'),storage=new Map();
const localStorage={getItem:k=>storage.get(k)||null,setItem:(k,v)=>storage.set(k,v),removeItem:k=>storage.delete(k)};
function session(enabled){const window={HA_INITIAL:{settings:{rememberSorting:enabled}}};vm.runInNewContext(source,{window,localStorage,Set,JSON});return window.HorizonSortPrefs}
const first=session(true),sorts=first.read();sorts.catalog={key:'year',ascending:false};sorts.garage={key:'pi',ascending:true};first.save(sorts);
const restored=session(true).read();assert.equal(restored.catalog.key,'year');assert.equal(restored.catalog.ascending,false);assert.equal(restored.garage.key,'pi');assert.equal(restored.garage.ascending,true);
first.setEnabled(false,sorts);assert.equal(storage.size,0);first.save(sorts);assert.equal(storage.size,0);
storage.set('ha-sort-preferences-v1',JSON.stringify({catalog:{key:'unknown',ascending:false},garage:{key:'pi',ascending:'yes'}}));const invalid=session(true).read();assert.equal(invalid.catalog.key,'make');assert.equal(invalid.garage.key,'make');
storage.set('ha-sort-preferences-v1','invalid');assert.doesNotThrow(()=>session(true).read());console.log('Independent sorting persistence and invalid data: passed.');
