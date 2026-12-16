(() => {
  const dialog=document.querySelector('.settings-dialog'), panel=dialog?.querySelector('[data-settings-panel=data]');
  if(!panel)return;
  let saved=window.HA_INITIAL.settings?.profilePath||null,pending=false;
  const row=document.createElement('div');row.className='settings-row';
  const description=document.createElement('div'),title=document.createElement('strong'),path=document.createElement('p'),help=document.createElement('p');
  title.dataset.i18n='profileSource.title';help.dataset.i18n='profileSource.help';description.append(title,path,help);
  const controls=document.createElement('div'),choose=document.createElement('button'),clear=document.createElement('button');
  path.id='settings-profile-path';choose.id='settings-profile-choose';clear.id='settings-profile-auto';
  for(const button of [choose,clear]){button.type='button';button.className='btn small'}
  choose.dataset.i18n='profileSource.choose';clear.dataset.i18n='profileSource.auto';controls.append(choose,' ',clear);row.append(description,controls);
  panel.insertBefore(row,panel.querySelector('.settings-row'));HorizonI18n.apply(row);
  function show(){path.textContent=saved||HorizonI18n.text('profileSource.automatic');choose.disabled=pending;clear.disabled=pending||!saved}
  function send(type){if(pending)return;pending=true;show();window.chrome.webview.postMessage({type})}
  choose.addEventListener('click',()=>send('settingsChooseProfile'));clear.addEventListener('click',()=>send('settingsClearProfile'));
  window.horizonProfileSourceSaved=value=>{saved=typeof value==='string'&&value?value:null;pending=false;show()};
  const oldError=window.horizonSettingsError;window.horizonSettingsError=message=>{pending=false;oldError?.(message);show()};
  const oldRecovery=window.horizonSettingsRecovered;window.horizonSettingsRecovered=backup=>{oldRecovery?.(backup);saved=null;pending=false;show()};
  dialog.querySelector('[data-settings-reset=all]').addEventListener('click',event=>{if(!event.defaultPrevented&&saved)send('settingsClearProfile')});show();
})();
