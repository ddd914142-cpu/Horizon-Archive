const assert=require('node:assert/strict'), themes=require('../../WebUI/js/themes.js');
const css={},classes=new Set(),el={style:{setProperty:(k,v)=>css[k]=v,removeProperty:k=>delete css[k]},classList:{add:k=>classes.add(k),remove:k=>classes.delete(k)}};
const id='951feedd-271e-4e5e-8ee8-d432573f4775', themesList=[{id,basePreset:'midnight',overrides:{'base.accent':'#123456','future.color':'#fff','button.text':'@future.token'}}];
let result=themes.showReference(el,'custom:'+id.toUpperCase(),themesList);assert.equal(result.applied,true);assert.deepEqual(result.skipped,['future.color','button.text']);assert.equal(css['--lime'],'#123456');assert.ok(classes.has('theme-enabled'));
result=themes.showReference(el,'custom:00000000-0000-0000-0000-000000000001',themesList);assert.equal(result.applied,false);assert.equal(classes.has('theme-enabled'),false);assert.equal(Object.keys(css).length,0);
result=themes.showReference(el,'custom:'+id,[{id,basePreset:'horizon',overrides:{'base.panel':'@panel.primary'}}]);assert.equal(result.applied,false);assert.equal(classes.has('theme-enabled'),false);
console.log('Custom theme startup: persisted reference, unknown tokens, missing data and invalid inheritance fallback passed.');
