(() => {
  const root=document.getElementById('custom-theme-library'),list=document.getElementById('custom-theme-list'),create=document.getElementById('custom-theme-create'),includeBackground=document.getElementById('custom-theme-include-background'),importButton=document.getElementById('custom-theme-import'),importJson=document.getElementById('custom-theme-import-json'),error=document.getElementById('custom-theme-error');
  const controller=window.HorizonThemeSettings,themes=controller.customThemes;
  let pending=false, onSaved=null;
  function fail(message){error.textContent=message;error.hidden=false}
  function button(label,action,disabled=false){const el=document.createElement('button');el.type='button';el.className='btn small';el.textContent=label;el.disabled=disabled||pending;el.addEventListener('click',action);return el}
  function save(theme,done=null,captureBackground=false){if(pending)return false;pending=true;onSaved=done;error.hidden=true;render();window.chrome.webview.postMessage({type:'settingsCustomThemeSave',theme,captureBackground});return true}
  function previewImage(theme){
    const filtered=HorizonThemes.compatible(theme.overrides),colors=HorizonThemes.resolve(theme.basePreset,filtered.overrides);
    const canvas=document.createElement('canvas');canvas.width=360;canvas.height=200;
    const ctx=canvas.getContext('2d');if(!ctx)throw new Error('Canvas unavailable');
    ctx.fillStyle=colors['base.bg'];ctx.fillRect(0,0,360,200);
    ctx.fillStyle=colors['base.panel'];ctx.fillRect(18,18,324,164);
    ctx.fillStyle=colors['base.text'];ctx.fillRect(33,34,105,10);ctx.fillRect(33,58,185,6);
    ctx.fillStyle=colors['base.panelRaised'];ctx.fillRect(33,82,294,66);
    ctx.fillStyle=colors['base.accent'];ctx.fillRect(33,159,120,11);
    const prefix='data:image/png;base64,',image=canvas.toDataURL('image/png');if(!image.startsWith(prefix))throw new Error('Invalid PNG');return image.slice(prefix.length);
  }
  function exportTheme(theme,includeMedia=true,includePreviews=true){
    let preview;try{preview=previewImage(theme)}catch{fail(HorizonI18n.text('settings.packagePreviewFailed'));return}
    pending=true;error.hidden=true;render();window.chrome.webview.postMessage({type:'settingsExportThemePackage',id:theme.id,preview,includeMedia,includePreviews});
  }
  function askExport(theme){
    const box=document.createElement('dialog');box.className='appearance-prompt';
    const title=document.createElement('strong');title.textContent=HorizonI18n.text('settings.packageExport');box.append(title);
    function check(key){const label=document.createElement('label'),input=document.createElement('input');input.type='checkbox';input.checked=true;label.append(input,document.createTextNode(' '+HorizonI18n.text(key)));box.append(label);return input}
    const media=check('settings.exportMedia'),previews=check('settings.exportPreviews');
    const cancel=button(HorizonI18n.text('editor.cancel'),()=>box.close()),submit=button(HorizonI18n.text('settings.packageExport'),()=>{const a=media.checked,b=previews.checked;box.close();exportTheme(theme,a,b)});submit.classList.add('primary');box.append(cancel,submit);document.body.append(box);box.addEventListener('close',()=>box.remove(),{once:true});box.showModal();
  }
  function askRename(theme){
    const box=document.createElement('dialog');box.className='appearance-prompt';const label=document.createElement('label');label.textContent=HorizonI18n.text('settings.customName');const name=document.createElement('input');name.className='field';name.type='text';name.maxLength=120;name.value=theme.name;label.append(name);box.append(label);
    const cancel=button(HorizonI18n.text('editor.cancel'),()=>box.close()),submit=button(HorizonI18n.text('settings.customRename'),()=>{const value=name.value.trim();if(!value||value.length>120){fail(HorizonI18n.text('settings.customBadName'));return}box.close();save({...theme,name:value,overrides:{...theme.overrides}})});submit.classList.add('primary');box.append(cancel,submit);document.body.append(box);box.addEventListener('close',()=>box.remove(),{once:true});box.showModal();name.focus();name.select();
  }
  function makeCopy(source,captureBackground=false,includeSource=true){
    let id;try{id=crypto.randomUUID()}catch{fail(HorizonI18n.text('settings.customUnavailable'));return}
    const name=HorizonI18n.text('settings.customCopyName',{name:source.name}).slice(0,120);
    save({...source,id,name,basePreset:source.basePreset,overrides:{...source.overrides},backgroundId:includeSource?(source.backgroundId||null):null,appearance:includeSource?(source.appearance||null):null},null,captureBackground);
  }
  function render(){
    list.replaceChildren();create.disabled=pending||!!window.HA_INITIAL.customThemesError;includeBackground.disabled=create.disabled;importButton.disabled=pending||!!window.HA_INITIAL.customThemesError;if(importJson)importJson.disabled=importButton.disabled;
    if(window.HA_INITIAL.customThemesError){fail(HorizonI18n.text('settings.customReadError'));return}
    if(!themes.length){const empty=document.createElement('p');empty.className='custom-theme-empty';empty.textContent=HorizonI18n.text('settings.customEmpty');list.append(empty);return}
    for(const theme of themes){
      const row=document.createElement('div');row.className='custom-theme-card';
      const active=controller.current().toLowerCase()===('custom:'+theme.id).toLowerCase();
      const card=button('',()=>controller.preview('custom:'+theme.id));card.className='theme-preset';card.setAttribute('aria-pressed',String(active));card.setAttribute('aria-label',theme.name);const swatches=document.createElement('span');swatches.className='theme-preset-swatch';const colors=HorizonThemes.resolve(theme.basePreset,HorizonThemes.compatible(theme.overrides).overrides);for(const id of ['base.bg','base.panel','base.accent']){const swatch=document.createElement('i');swatch.style.background=colors[id];swatches.append(swatch)}const title=document.createElement('strong');title.textContent=theme.name;card.append(swatches,title);row.append(card);
      const menu=document.createElement('details');menu.className='appearance-card-menu';const summary=document.createElement('summary');summary.textContent='⋯';summary.setAttribute('aria-label',HorizonI18n.text('settings.themeActions',{name:theme.name}));menu.append(summary);const actions=document.createElement('div');actions.className='appearance-card-actions';
      actions.append(button(HorizonI18n.text('editor.edit'),()=>window.HorizonThemeEditor.open(theme)));
      actions.append(button(HorizonI18n.text('settings.customRename'),()=>askRename(theme)));
      actions.append(button(HorizonI18n.text('settings.customCopy'),()=>makeCopy(theme)));
      if(active)actions.append(button(HorizonI18n.text('settings.customSaveBackground'),()=>{if(pending)return;pending=true;onSaved=success=>{if(success)fail(HorizonI18n.text('settings.customBackgroundSaved'))};error.hidden=true;render();window.chrome.webview.postMessage({type:'settingsCustomThemeUpdateBackground',id:theme.id})}));
      actions.append(button(HorizonI18n.text('settings.packageExport'),()=>askExport(theme)));
      actions.append(button(HorizonI18n.text('themeJson.export'),()=>{if(pending)return;pending=true;error.hidden=true;render();window.chrome.webview.postMessage({type:'settingsExportThemeJson',id:theme.id})}));
      const remove=button(HorizonI18n.text('settings.customDelete'),()=>{if(!confirm(HorizonI18n.text('settings.customDeleteConfirm',{name:theme.name})))return;pending=true;error.hidden=true;render();window.chrome.webview.postMessage({type:'settingsCustomThemeDelete',id:theme.id})},active);
      if(active)remove.title=HorizonI18n.text('error.activeThemeDelete');remove.classList.add('danger');actions.append(remove);menu.append(actions);row.append(menu);row.addEventListener('contextmenu',event=>{event.preventDefault();event.stopPropagation();menu.open=true;summary.focus()});menu.addEventListener('keydown',event=>{if(event.key==='Escape'){event.preventDefault();event.stopPropagation();menu.open=false;summary.focus()}});actions.addEventListener('click',()=>{menu.open=false});list.append(row);
    }
  }
  importButton.addEventListener('click',()=>{if(pending)return;pending=true;error.hidden=true;render();window.chrome.webview.postMessage({type:'settingsImportThemePackage'})});
  importJson?.addEventListener('click',()=>{if(pending)return;pending=true;error.hidden=true;render();window.chrome.webview.postMessage({type:'settingsImportThemeJson'})});
  create.addEventListener('click',()=>{
    const reference=controller.current(),active=themes.find(theme=>('custom:'+theme.id).toLowerCase()===reference.toLowerCase());
    const base=active||{name:reference,basePreset:HorizonThemes.presets.includes(reference)?reference:'horizon',overrides:{}};
    makeCopy(base,includeBackground.checked,false);
  });
  window.horizonCustomThemesUpdated = result => {themes.splice(0,themes.length,...result);pending=false;error.hidden=true;const done=onSaved;onSaved=null;render();done?.(true)};
  window.horizonThemeOperationFinished = success => {pending=false;render();if(success)fail(HorizonI18n.text('settings.packageExportDone'))};
  const report=window.horizonSettingsError;
  window.horizonSettingsError = message => {pending=false;const done=onSaved;onSaved=null;render();done?.(false,message);report?.(message)};
  window.HorizonCustomThemeUI=Object.freeze({render,save,showError:fail});
  render();
})();
