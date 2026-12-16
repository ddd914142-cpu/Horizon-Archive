(() => {
  const dialog=document.querySelector('.settings-dialog'),panel=dialog?.querySelector('[data-settings-panel=data]');if(!panel)return;
  const row=document.createElement('div');row.className='settings-row';
  row.innerHTML='<div><strong data-i18n="cache.title"></strong><p data-i18n="cache.help"></p><p id="cache-size" role="status" data-i18n="cache.notLoaded"></p></div><div><button class="btn small" type="button" id="cache-refresh" data-i18n="cache.refresh"></button> <button class="btn small" type="button" id="cache-clear" data-i18n="cache.clear"></button></div>';
  panel.insertBefore(row,panel.querySelector('#storage-background-size')?.closest('.settings-row')||null);HorizonI18n.apply(row);
  const status=row.querySelector('#cache-size'),refresh=row.querySelector('#cache-refresh'),clear=row.querySelector('#cache-clear');let pending=false;
  function request(type){if(pending)return;pending=true;refresh.disabled=true;clear.disabled=true;status.textContent=HorizonI18n.text('cache.loading');window.chrome.webview.postMessage({type})}
  refresh.addEventListener('click',()=>request('settingsCacheInfo'));clear.addEventListener('click',()=>request('settingsCacheClear'));
  dialog.querySelector('[data-settings-section=data]').addEventListener('click',()=>request('settingsCacheInfo'));
  function result(info,cleared){if(!info||!Number.isSafeInteger(info.bytes)||info.bytes<0||typeof info.partial!=='boolean')return;pending=false;refresh.disabled=false;clear.disabled=false;const size=(info.bytes/1048576).toLocaleString(HorizonI18n.language,{maximumFractionDigits:2});status.textContent=HorizonI18n.text(info.partial?'cache.partial':cleared?'cache.cleared':'cache.size',{size})}
  window.horizonCacheInfo=info=>result(info,false);window.horizonCacheCleared=info=>result(info,true);
  const oldError=window.horizonSettingsError;window.horizonSettingsError=message=>{pending=false;refresh.disabled=false;clear.disabled=false;status.textContent=HorizonI18n.text('cache.failed');oldError?.(message)};
})();
