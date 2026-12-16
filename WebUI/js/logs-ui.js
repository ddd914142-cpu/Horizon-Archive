(() => {
  const dialog=document.querySelector('.settings-dialog'),panel=dialog?.querySelector('[data-settings-panel=data]');if(!panel)return;
  const row=document.createElement('div');row.className='settings-row';
  row.innerHTML='<div><strong data-i18n="logs.title"></strong><p data-i18n="logs.help"></p><p id="logs-path"></p></div><button class="btn small" type="button" id="logs-open" data-i18n="storage.open"></button>';
  panel.insertBefore(row,panel.querySelector('#storage-background-size')?.closest('.settings-row')||null);
  row.querySelector('#logs-path').textContent=String(window.HA_INITIAL.appInfo?.dataDirectory||'')+'\\logs';
  row.querySelector('#logs-open').addEventListener('click',()=>window.chrome.webview.postMessage({type:'settingsOpenLogsDirectory'}));HorizonI18n.apply(row);
})();
