(() => {
  const defaults={mode:'white',color:'#ffffff'}, modes={white:'#ffffff',light:'#e5e7e8',gray:'#949b98',dark:'#202723',theme:'var(--theme-panel,var(--panel))',transparent:'transparent'};
  const controls=Object.fromEntries(['car','part'].map(key=>[key,{mode:document.getElementById('preview-'+key+'-mode'),color:document.getElementById('preview-'+key+'-color')}]));
  function normalize(value){return value&&['white','light','gray','dark','theme','transparent','custom'].includes(value.mode)&&/^#[0-9a-f]{6}$/i.test(value.color)?{mode:value.mode,color:value.color}: {...defaults}}
  const initial=window.HA_INITIAL.settings||{},saved={car:normalize(initial.carPreview),part:normalize(initial.partPreview)};
  let pending=false,themePreview=null,modeLocked=initial.themeBackgroundMode==='default';
  function show(key,value){const next=normalize(value),c=controls[key];c.mode.value=next.mode;c.color.value=next.color;c.color.hidden=next.mode!=='custom';const background=next.mode==='custom'?next.color:next.mode==='theme'&&key==='car'?'var(--theme-card-preview,#ffffff)':modes[next.mode];document.documentElement.style.setProperty('--'+key+'-preview-bg',background)}
  function disable(value){pending=value;for(const c of Object.values(controls)){c.mode.disabled=value||!!themePreview||modeLocked;c.color.disabled=value||!!themePreview||modeLocked}}
  window.horizonPreviewBackgroundModeSet=mode=>{modeLocked=mode==='default';disable(pending)};
  function send(key){if(pending||themePreview)return;const c=controls[key],value=normalize({mode:c.mode.value,color:c.color.value});show(key,value);disable(true);window.chrome.webview.postMessage({type:'settingsPreviewBackground',section:key,value})}
  for(const key of ['car','part']){const c=controls[key];c.mode.addEventListener('change',()=>send(key));c.color.addEventListener('input',()=>{if(!pending&&!themePreview)show(key,{mode:c.mode.value,color:c.color.value})});c.color.addEventListener('change',()=>send(key));show(key,saved[key])}
  window.horizonPreviewBackgroundThemeRestore=()=>{if(!themePreview)return;themePreview=null;for(const key of ['car','part'])show(key,saved[key]);disable(pending)};
  window.horizonPreviewBackgroundThemePreview=appearance=>{
    if(pending)return false;
    window.horizonPreviewBackgroundThemeRestore();
    const next={};for(const key of ['car','part']){const mode=appearance?.[key+'PreviewMode'],color=appearance?.[key+'PreviewColor'];if(mode==null&&color==null)continue;const value={mode,color};if(normalize(value).mode!==mode||normalize(value).color!==color)return false;next[key]=value}
    if(!Object.keys(next).length)return true;themePreview=next;for(const [key,value] of Object.entries(next))show(key,value);disable(false);return true;
  };
  window.horizonPreviewBackgroundThemeCommit=()=>{if(!themePreview)return;for(const [key,value] of Object.entries(themePreview))saved[key]=normalize(value);themePreview=null;disable(false)};
  window.horizonPreviewBackgroundSaved=(key,value)=>{if(!Object.hasOwn(saved,key))return;saved[key]=normalize(value);show(key,saved[key]);disable(false)};
  window.horizonPreviewBackgroundReset=()=>{if(pending)return;disable(true);window.chrome.webview.postMessage({type:'settingsResetPreviewBackgrounds'})};
  window.horizonPreviewBackgroundsReset=()=>{themePreview=null;for(const key of ['car','part']){saved[key]={...defaults};show(key,saved[key])}disable(false)};
  const report=window.horizonSettingsError;
  window.horizonSettingsError=message=>{if(pending){for(const key of ['car','part'])show(key,saved[key]);disable(false)}report?.(message)};
  disable(false);
  const recovered=window.horizonSettingsRecovered;
  window.horizonSettingsRecovered=backup=>{window.horizonPreviewBackgroundsReset();recovered?.(backup)};
})();
