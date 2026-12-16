(() => {
  const dialog=document.querySelector('.settings-dialog'),panel=dialog?.querySelector('[data-settings-panel=data]');if(!panel)return;
  const box=document.createElement('div');box.className='settings-row';
  box.innerHTML='<div><label class="settings-remember-view"><input type="checkbox" id="auto-backup-enabled"> <span data-i18n="autoBackup.option"></span></label><p data-i18n="autoBackup.help"></p><p id="auto-backup-path"></p><p id="auto-backup-status" role="status"></p></div><div><label><span data-i18n="autoBackup.count"></span> <input class="field" type="number" id="auto-backup-count" min="1" max="50" step="1"></label><br><button class="btn small" type="button" id="auto-backup-choose" data-i18n="autoBackup.choose"></button> <button class="btn small" type="button" id="auto-backup-reset-path" data-i18n="autoBackup.defaultPath"></button></div>';
  panel.insertBefore(box,panel.querySelector('.settings-row'));HorizonI18n.apply(box);
  const enabled=box.querySelector('#auto-backup-enabled'),count=box.querySelector('#auto-backup-count'),path=box.querySelector('#auto-backup-path'),status=box.querySelector('#auto-backup-status'),choose=box.querySelector('#auto-backup-choose'),reset=box.querySelector('#auto-backup-reset-path');
  let saved={enabled:!!window.HA_INITIAL.settings?.autoBackupEnabled,count:window.HA_INITIAL.settings?.autoBackupCount||5,directory:window.HA_INITIAL.settings?.autoBackupDirectory||null},pending=false;
  function show(){enabled.checked=saved.enabled;count.value=String(saved.count);path.textContent=HorizonI18n.text('autoBackup.location',{path:(saved.directory||window.HA_INITIAL.appInfo.dataDirectory)+'\\HorizonArchive Backups'});for(const item of [enabled,count,choose,reset])item.disabled=pending;reset.disabled=pending||!saved.directory}
  function send(type,value){if(pending)return;pending=true;show();window.chrome.webview.postMessage({type,...value})}
  enabled.addEventListener('change',()=>send('settingsAutoBackup',{enabled:enabled.checked,count:saved.count}));
  count.addEventListener('change',()=>{const value=Number(count.value);if(!Number.isInteger(value)||value<1||value>50){show();return}send('settingsAutoBackup',{enabled:saved.enabled,count:value})});
  choose.addEventListener('click',()=>send('settingsChooseAutoBackupDirectory',{}));reset.addEventListener('click',()=>send('settingsResetAutoBackupDirectory',{}));
  window.horizonAutoBackupSaved=value=>{saved=value;pending=false;show()};
  window.horizonAutoBackupStatus=message=>{status.textContent=String(message||'');if(message)document.getElementById('update-status').textContent=String(message)};
  const oldError=window.horizonSettingsError;window.horizonSettingsError=message=>{pending=false;show();oldError?.(message)};
  const oldRecovery=window.horizonSettingsRecovered;window.horizonSettingsRecovered=backup=>{oldRecovery?.(backup);saved={enabled:false,count:5,directory:null};pending=false;show()};
  dialog.querySelector('[data-settings-reset=all]').addEventListener('click',event=>{if(!event.defaultPrevented)send('settingsResetAutoBackup',{})});
  show();
})();
