const assert=require('node:assert/strict');
const themes=require('../../WebUI/js/themes.js');
for(const category of ['base','panels','buttons','tables','cards','navigation','inputs','menus','modals','charts','classes','states','scrollbars'])assert.ok(themes.tokens.some(token=>token.category===category),category);
assert.equal(new Set(themes.tokens.map(t=>t.id)).size,themes.tokens.length);
assert.equal(new Set(themes.tokens.map(t=>t.css)).size,themes.tokens.length);
assert.deepEqual(themes.presets,['horizon','midnight','carbon','daylight','neon','monochrome']);
const base=themes.resolve();assert.equal(base['base.bg'],'#101311');assert.equal(base['base.panel'],'#1b231f');assert.equal(base['button.primary'],base['base.accent']);
for(const preset of themes.presets){const resolved=themes.resolve(preset);assert.equal(resolved['class.x'],'#19d858');assert.equal(resolved['class.r'],'#d61a9c');assert.equal(resolved['button.primary'],resolved['base.accent']);}
const derived=themes.resolve('midnight',{'base.accent':'#12345678','button.primary':'@base.panel'});assert.equal(derived['base.accent'],'#12345678');assert.equal(derived['button.primary'],derived['base.panel']);
assert.equal(derived['app.icon'],'#12345678');
assert.equal(themes.resolve('midnight',{'app.icon':'#ff336688'})['app.icon'],'#ff336688');
assert.throws(()=>themes.resolve('missing'));
assert.throws(()=>themes.resolve('horizon',{'base.bg':'url(https://evil.test/)'}));
assert.throws(()=>themes.resolve('horizon',{'unknown':'#ffffff'}));
assert.throws(()=>themes.resolve('horizon',{'base.bg':'@base.panel','base.panel':'@base.bg'}),/Cyclic/);
const css={};const element={style:{setProperty:(name,value)=>css[name]=value}};themes.apply(element,'horizon');assert.equal(css['--bg'],'#101311');const snapshot=JSON.stringify(css);assert.throws(()=>themes.apply(element,'horizon',{'base.bg':'red; color: red'}));assert.equal(JSON.stringify(css),snapshot);
console.log('Theme registry: presets, inheritance, cycles, strict color validation and transactional apply passed.');
