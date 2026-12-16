(() => {
  const dialog=document.querySelector('.settings-dialog'),panel=dialog?.querySelector('[data-settings-panel=data]');if(!panel)return;
  const row=document.createElement('div');row.className='settings-row';
  row.innerHTML='<div><strong data-i18n="catalogAuto.title"></strong><p data-i18n="catalogAuto.help"></p></div><select class="field" id="settings-catalog-auto" data-i18n-aria-label="catalogAuto.title"><option value="off" data-i18n="catalogAuto.off"></option><option value="startup" data-i18n="catalogAuto.startup"></option><option value="daily" data-i18n="catalogAuto.daily"></option><option value="weekly" data-i18n="catalogAuto.weekly"></option></select>';
  panel.insertBefore(row,panel.querySelector('.settings-row'));HorizonI18n.apply(row);
  const select=row.querySelector('select');let saved=window.HA_INITIAL.settings?.autoUpdateCatalog||'off',pending=false;
  function show(){select.value=saved;select.disabled=pending}
  select.addEventListener('change',()=>{if(pending)return;const value=select.value;pending=true;show();window.chrome.webview.postMessage({type:'settingsCatalogAuto',value})});
  window.horizonCatalogAutoSaved=value=>{saved=value;pending=false;show()};
  const oldError=window.horizonSettingsError;window.horizonSettingsError=message=>{pending=false;show();oldError?.(message)};
  const oldRecovery=window.horizonSettingsRecovered;window.horizonSettingsRecovered=backup=>{oldRecovery?.(backup);saved='off';pending=false;show()};
  dialog.querySelector('[data-settings-reset=all]').addEventListener('click',event=>{if(!event.defaultPrevented&&!pending){pending=true;show();window.chrome.webview.postMessage({type:'settingsCatalogAuto',value:'off'})}});
  show();
})();
