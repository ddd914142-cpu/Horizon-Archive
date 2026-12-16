(() => {
  const panel=document.querySelector('[data-settings-panel=general]');if(!panel)return;
  const block=document.createElement('div');block.className='tray-settings';
  block.innerHTML='<label class="settings-remember-view"><input type="checkbox" id="tray-minimize"> <span data-i18n="tray.minimize"></span></label><div class="settings-row"><strong data-i18n="tray.closeAction"></strong><select class="field" id="tray-close-action"><option value="exit" data-i18n="tray.closeExit"></option><option value="tray" data-i18n="tray.closeHide"></option></select></div>';
  panel.querySelector('[data-settings-reset]').before(block);HorizonI18n.apply(block);
  const minimize=block.querySelector('#tray-minimize'),action=block.querySelector('#tray-close-action');
  let saved={minimize:!!window.HA_INITIAL.settings?.minimizeToTray,closeAction:window.HA_INITIAL.settings?.closeAction==='tray'?'tray':'exit'},pending=false;
  function draw(){minimize.checked=saved.minimize;action.value=saved.closeAction;minimize.disabled=pending;action.disabled=pending}
  function save(value){if(pending)return;pending=true;minimize.disabled=true;action.disabled=true;window.chrome.webview.postMessage({type:'settingsTray',...value})}
  minimize.addEventListener('change',()=>save({minimize:minimize.checked,closeAction:action.value}));
  action.addEventListener('change',()=>save({minimize:minimize.checked,closeAction:action.value}));
  window.horizonTraySettingsSaved=value=>{saved={minimize:!!value.minimize,closeAction:value.closeAction==='tray'?'tray':'exit'};pending=false;draw()};
  const previousError=window.horizonSettingsError;window.horizonSettingsError=message=>{pending=false;draw();previousError?.(message)};
  const previousRecovery=window.horizonSettingsRecovered;window.horizonSettingsRecovered=backup=>{previousRecovery?.(backup);saved={minimize:false,closeAction:'exit'};pending=false;draw()};
  document.querySelectorAll('[data-settings-reset]').forEach(control=>control.addEventListener('click',event=>{if(!event.defaultPrevented&&['general','all'].includes(control.dataset.settingsReset))save({minimize:false,closeAction:'exit'})}));
  draw();
})();
