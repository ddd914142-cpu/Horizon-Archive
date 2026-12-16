// Strict color conversions for the theme editor. RGB channels are bytes; alpha is 0..1.
const HorizonColor = (() => {
  const validNumber=(value,min,max,name)=>{if(typeof value!=='number'||!Number.isFinite(value)||value<min||value>max)throw new RangeError('Invalid '+name);return value};
  const byte=(value,name)=>{validNumber(value,0,255,name);if(!Number.isInteger(value))throw new RangeError('Invalid '+name);return value};
  function rgba(value){if(!value||typeof value!=='object')throw new TypeError('Invalid color');return {r:byte(value.r,'red'),g:byte(value.g,'green'),b:byte(value.b,'blue'),a:validNumber(value.a??1,0,1,'alpha')}}
  function parseHex(input){
    if(typeof input!=='string'||!/^#(?:[\da-f]{3}|[\da-f]{4}|[\da-f]{6}|[\da-f]{8})$/i.test(input))throw new TypeError('Invalid hex color');
    let h=input.slice(1);if(h.length<=4)h=[...h].map(c=>c+c).join('');if(h.length===6)h+='ff';
    return {r:parseInt(h.slice(0,2),16),g:parseInt(h.slice(2,4),16),b:parseInt(h.slice(4,6),16),a:parseInt(h.slice(6,8),16)/255};
  }
  function toHex(input,includeOpaqueAlpha=false){const c=rgba(input),hex=x=>x.toString(16).padStart(2,'0');return '#'+hex(c.r)+hex(c.g)+hex(c.b)+(includeOpaqueAlpha||c.a!==1?hex(Math.round(c.a*255)):'')}
  function toHsl(input){
    const c=rgba(input),r=c.r/255,g=c.g/255,b=c.b/255,max=Math.max(r,g,b),min=Math.min(r,g,b),delta=max-min,l=(max+min)/2;
    let h=0,s=0;if(delta){s=delta/(1-Math.abs(2*l-1));switch(max){case r:h=((g-b)/delta)%6;break;case g:h=(b-r)/delta+2;break;default:h=(r-g)/delta+4}h=(h*60+360)%360}
    return {h,s:Math.min(100,Math.max(0,s*100)),l:Math.min(100,Math.max(0,l*100)),a:c.a};
  }
  function fromHsl(input){
    if(!input||typeof input!=='object')throw new TypeError('Invalid HSL color');const h=validNumber(input.h,0,360,'hue')%360,s=validNumber(input.s,0,100,'saturation')/100,l=validNumber(input.l,0,100,'lightness')/100,a=validNumber(input.a??1,0,1,'alpha');
    const chroma=(1-Math.abs(2*l-1))*s,x=chroma*(1-Math.abs((h/60)%2-1)),m=l-chroma/2;
    const [r,g,b]=h<60?[chroma,x,0]:h<120?[x,chroma,0]:h<180?[0,chroma,x]:h<240?[0,x,chroma]:h<300?[x,0,chroma]:[chroma,0,x];
    return {r:Math.round((r+m)*255),g:Math.round((g+m)*255),b:Math.round((b+m)*255),a};
  }
  function contrast(first,second){
    const a=rgba(first),b=rgba(second);if(a.a!==1||b.a!==1)return null;
    function luminance(c){const v=[c.r,c.g,c.b].map(n=>n/255).map(n=>n<=0.04045?n/12.92:((n+0.055)/1.055)**2.4);return v[0]*0.2126+v[1]*0.7152+v[2]*0.0722}
    const x=luminance(a),y=luminance(b);return (Math.max(x,y)+0.05)/(Math.min(x,y)+0.05);
  }
  return Object.freeze({parseHex,toHex,toHsl,fromHsl,contrast});
})();
if(typeof module!=='undefined'&&module.exports)module.exports=HorizonColor;
