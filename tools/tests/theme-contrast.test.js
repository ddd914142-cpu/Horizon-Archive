const themes=require('../../WebUI/js/themes.js'), assert=require('node:assert/strict');
function luminance(hex){const h=hex.slice(1);const channels=[0,2,4].map(i=>parseInt(h.slice(i,i+2),16)/255).map(v=>v<=.04045?v/12.92:((v+.055)/1.055)**2.4);return channels[0]*.2126+channels[1]*.7152+channels[2]*.0722;}
function contrast(a,b){const x=luminance(a),y=luminance(b);return (Math.max(x,y)+.05)/(Math.min(x,y)+.05)}
for(const preset of themes.presets){const v=themes.resolve(preset);for(const [fg,bg] of [['base.text','base.bg'],['base.text','table.background'],['base.text','table.header'],['base.accentText','base.accent']]){const ratio=contrast(v[fg],v[bg]);assert.ok(ratio>=4.5,`${preset}: ${fg} on ${bg}: ${ratio.toFixed(2)}`)}if(preset!=='horizon'){assert.equal(v['table.background'],v['base.panel']);assert.equal(v['menu.background'],v['base.panel']);}}
console.log('All six presets meet 4.5:1 for checked text/background pairs; non-default surfaces inherit their palette.');
