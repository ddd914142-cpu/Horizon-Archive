const assert=require('node:assert/strict'),c=require('../../WebUI/js/theme-color.js');
assert.deepEqual(c.parseHex('#abc'),{r:170,g:187,b:204,a:1});assert.equal(c.toHex(c.parseHex('#abcd')),'#aabbccdd');assert.equal(c.toHex(c.parseHex('#0000')),'#00000000');assert.equal(c.toHex(c.parseHex('#ffffff')),'#ffffff');assert.equal(c.toHex(c.parseHex('#123456ff'),true),'#123456ff');
for(const hex of ['#ff0000','#00ff00','#0000ff','#000000','#ffffff','#808080','#d4ff4f','#12345678','#aabbcc00']){const color=c.parseHex(hex),round=c.fromHsl(c.toHsl(color));assert.equal(c.toHex(round,true),c.toHex(color,true),hex)}
for(let i=0;i<2048;i++){const color={r:(i*17)%256,g:(i*73+11)%256,b:(i*131+3)%256,a:(i%256)/255};assert.deepEqual(c.fromHsl(c.toHsl(color)),color)}
assert.deepEqual(c.fromHsl({h:360,s:100,l:50,a:0}),{r:255,g:0,b:0,a:0});assert.deepEqual(c.toHsl({r:0,g:0,b:0,a:1}),{h:0,s:0,l:0,a:1});
for(const bad of ['red','#12','#xyz','#1234567','url(x)'])assert.throws(()=>c.parseHex(bad));for(const bad of [{r:256,g:0,b:0},{r:1.2,g:0,b:0},{r:0,g:0,b:0,a:2}])assert.throws(()=>c.toHex(bad));for(const bad of [{h:-1,s:0,l:0},{h:0,s:101,l:0},{h:0,s:0,l:NaN}])assert.throws(()=>c.fromHsl(bad));
assert.equal(c.contrast(c.parseHex('#ffffff'),c.parseHex('#000000')),21);assert.equal(c.contrast(c.parseHex('#ffffff80'),c.parseHex('#000000')),null);
console.log('Color conversion: HEX/RGBA/HSL, alpha, boundary and invalid input checks passed.');
