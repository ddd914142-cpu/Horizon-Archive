// A data-only registry for semantic theme colors. No user-supplied CSS is executed.
const HorizonThemes = (() => {
  const tokens = [
    ['base.bg','base','--bg','#101311'], ['base.panel','base','--panel','#1b231f'],
    ['base.panelRaised','base','--panel2','#222c26'], ['base.border','base','--line','#303b34'],
    ['base.text','base','--text','#eef2ed'], ['base.muted','base','--muted','#a1aaa3'],
    ['base.accent','base','--lime','#d4ff4f'], ['base.accentText','base','--accent-text','#182013'],
    ['app.icon','base','--theme-app-icon','@base.accent'],
    ['panel.primary','panels','--theme-panel','@base.panel'], ['panel.raised','panels','--theme-panel-raised','@base.panelRaised'],
    ['panel.border','panels','--theme-panel-border','@base.border'],
    ['button.background','buttons','--theme-button','@base.panelRaised'], ['button.text','buttons','--theme-button-text','@base.text'],
    ['button.border','buttons','--theme-button-border','@base.border'], ['button.hover','buttons','--theme-button-hover','#71804a'],
    ['button.primary','buttons','--theme-button-primary','@base.accent'], ['button.primaryText','buttons','--theme-button-primary-text','@base.accentText'],
    ['table.background','tables','--theme-table','#161c18'], ['table.header','tables','--theme-table-header','#222b25'],
    ['table.alternate','tables','--theme-table-alternate','#1b231e'], ['table.hover','tables','--theme-table-hover','#253029'],
    ['table.separator','tables','--theme-table-separator','#263029'], ['table.text','tables','--theme-table-text','@base.text'],
    ['card.background','cards','--theme-card','@base.panel'], ['card.border','cards','--theme-card-border','@base.border'],
    ['card.preview','cards','--theme-card-preview','#ffffff'], ['navigation.background','navigation','--theme-nav','#1a221e'],
    ['navigation.text','navigation','--theme-nav-text','@base.muted'], ['navigation.active','navigation','--theme-nav-active','@base.accent'],
    ['input.background','inputs','--theme-input','@base.panel'], ['input.text','inputs','--theme-input-text','@base.text'],
    ['input.border','inputs','--theme-input-border','@base.border'], ['input.focus','inputs','--theme-input-focus','#d4ff4f70'],
    ['menu.background','menus','--theme-menu','#202923'], ['menu.text','menus','--theme-menu-text','@base.text'],
    ['menu.hover','menus','--theme-menu-hover','@base.panelRaised'], ['modal.background','modals','--theme-modal','@base.panel'],
    ['modal.text','modals','--theme-modal-text','@base.text'], ['modal.backdrop','modals','--theme-backdrop','#000000bb'],
    ['chart.grid','charts','--theme-chart-grid','#51625a'], ['chart.label','charts','--theme-chart-label','@base.text'],
    ['chart.accent','charts','--theme-chart-accent','@base.accent'], ['chart.track','charts','--theme-chart-track','#303a34'],
    ['class.d','classes','--theme-class-d','#42bdf4'], ['class.c','classes','--theme-class-c','#ffc533'],
    ['class.b','classes','--theme-class-b','#ff632c'], ['class.a','classes','--theme-class-a','#ff1a46'],
    ['class.s1','classes','--theme-class-s1','#b960e8'], ['class.s2','classes','--theme-class-s2','#165edb'],
    ['class.r','classes','--theme-class-r','#d61a9c'], ['class.x','classes','--theme-class-x','#19d858'],
    ['state.positive','states','--theme-positive','#d4ff4f'], ['state.negative','states','--theme-negative','#ff8f8f'],
    ['state.warning','states','--theme-warning','#a87b33'], ['state.error','states','--theme-error','#ff8f8f'],
    ['scrollbar.track','scrollbars','--theme-scroll-track','#202923'], ['scrollbar.thumb','scrollbars','--theme-scroll-thumb','#69776d']
  ].map(([id,category,css,defaultValue])=>Object.freeze({id,category,css,defaultValue}));
  const byId = new Map(tokens.map(token=>[token.id,token]));
  const palettes = Object.freeze({
    horizon:{},
    midnight:{'base.bg':'#10141e','base.panel':'#1d2636','base.panelRaised':'#29384e','base.border':'#41536c','base.text':'#f1f5ff','base.muted':'#b4c1d5','base.accent':'#68adff','base.accentText':'#102035'},
    carbon:{'base.bg':'#101010','base.panel':'#242424','base.panelRaised':'#303030','base.border':'#494949','base.text':'#f6f2ef','base.muted':'#c3b9b3','base.accent':'#ff7947','base.accentText':'#2b130b'},
    daylight:{'base.bg':'#e8ebe9','base.panel':'#ffffff','base.panelRaised':'#f1f5f2','base.border':'#b3c2b5','base.text':'#18251b','base.muted':'#516559','base.accent':'#467e32','base.accentText':'#ffffff'},
    neon:{'base.bg':'#15101e','base.panel':'#292036','base.panelRaised':'#392c4a','base.border':'#5a496b','base.text':'#f8f1ff','base.muted':'#c8b7d5','base.accent':'#ca8aff','base.accentText':'#241331'},
    monochrome:{'base.bg':'#111111','base.panel':'#242424','base.panelRaised':'#303030','base.border':'#505050','base.text':'#f2f2f2','base.muted':'#b6b6b6','base.accent':'#d0d0d0','base.accentText':'#181818'}
  });
  // Non-default presets inherit surfaces from their own base palette, not the Horizon colors.
  const derivedSurfaceDefaults = Object.freeze({
    'navigation.background':'@base.panel', 'button.hover':'@base.accent',
    'table.background':'@base.panel', 'table.header':'@base.panelRaised',
    'table.alternate':'@base.panelRaised', 'table.hover':'@base.panelRaised',
    'table.separator':'@base.border', 'input.focus':'@base.accent',
    'menu.background':'@base.panel', 'chart.grid':'@base.border',
    'chart.track':'@base.panelRaised', 'state.positive':'@base.accent',
    'scrollbar.track':'@base.panel', 'scrollbar.thumb':'@base.muted'
  });
  const colorPattern=/^#(?:[\da-f]{3}|[\da-f]{4}|[\da-f]{6}|[\da-f]{8})$/i;
  function resolve(preset='horizon',overrides={}) {
    if(!Object.hasOwn(palettes,preset))throw new Error('Unknown theme preset');
    if(!overrides || typeof overrides!=='object' || Array.isArray(overrides))throw new Error('Invalid theme overrides');
    for(const [id,value] of Object.entries(overrides)){
      if(!byId.has(id)||typeof value!=='string'||(!colorPattern.test(value)&&!(value.startsWith('@')&&byId.has(value.slice(1)))))throw new Error('Invalid theme token: '+id);
    }
    const values={...(preset==='horizon'?{}:derivedSurfaceDefaults),...palettes[preset],...overrides},result=Object.create(null),visiting=new Set();
    function visit(id){
      if(Object.hasOwn(result,id))return result[id];
      if(visiting.has(id))throw new Error('Cyclic theme inheritance: '+id);
      visiting.add(id);const value=values[id]??byId.get(id).defaultValue;
      result[id]=value.startsWith('@')?visit(value.slice(1)):value;
      visiting.delete(id);return result[id];
    }
    for(const token of tokens)visit(token.id);
    return result;
  }
  function apply(element,preset='horizon',overrides={}) {
    const values=resolve(preset,overrides);
    for(const token of tokens)element.style.setProperty(token.css,values[token.id]);
    element.classList?.add('theme-enabled');
    notifyIcon(element,values['app.icon']);
    return values;
  }
  function clear(element) {
    for(const token of tokens) element.style.removeProperty(token.css);
    element.classList?.remove('theme-enabled');
    notifyIcon(element,resolve('horizon')['app.icon']);
  }
  function notifyIcon(element,value) {
    if(typeof document==='undefined'||element!==document.documentElement||!globalThis.chrome?.webview?.postMessage)return;
    let hex=value.slice(1);
    if(hex.length===3||hex.length===4)hex=[...hex].map(c=>c+c).join('');
    if(hex.length===6)hex+='ff';
    if(/^[\da-f]{8}$/i.test(hex))globalThis.chrome.webview.postMessage({type:'themeIcon',value:'#'+hex.toLowerCase()});
  }
  function show(element,preset) { if(preset==='horizon') { clear(element); return; } apply(element,preset); }
  function compatible(overrides) {
    const result=Object.create(null), skipped=[];
    for(const [id,value] of Object.entries(overrides||{})) {
      if(!byId.has(id)||typeof value!=='string'||(!colorPattern.test(value)&&!(value.startsWith('@')&&byId.has(value.slice(1))))) { skipped.push(id); continue; }
      result[id]=value;
    }
    return {overrides:result,skipped};
  }
  function showReference(element,reference,customThemes=[]) {
    if(presets.includes(reference)) { show(element,reference); return {applied:true,skipped:[]}; }
    const id=typeof reference==='string'&&reference.startsWith('custom:')?reference.slice(7):'';
    const custom=customThemes.find(theme=>String(theme.id).toLowerCase()===id.toLowerCase());
    if(!custom||!presets.includes(custom.basePreset)) { show(element,'horizon'); return {applied:false,skipped:[]}; }
    const filtered=compatible(custom.overrides);
    try { apply(element,custom.basePreset,filtered.overrides); return {applied:true,skipped:filtered.skipped}; }
    catch { show(element,'horizon'); return {applied:false,skipped:filtered.skipped}; }
  }
  const presets=Object.freeze(Object.keys(palettes));
  return Object.freeze({tokens:Object.freeze(tokens),presets,resolve,apply,clear,show,compatible,showReference});
})();
if(typeof module!=='undefined'&&module.exports)module.exports=HorizonThemes;
