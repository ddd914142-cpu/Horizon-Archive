(() => {
  const dialog=document.querySelector('.settings-dialog'),panel=dialog?.querySelector('[data-settings-panel=data]');if(!panel)return;
  const label=document.createElement('label');label.className='settings-remember-view';
  const input=document.createElement('input');input.type='checkbox';input.id='settings-watch-garage';const title=document.createElement('span');title.dataset.i18n='watch.option';label.append(input,' ',title);
  const help=document.createElement('p');help.dataset.i18n='watch.help';const status=document.createElement('p');status.id='watch-status';status.setAttribute('role','status');const retry=document.createElement('button');retry.type='button';retry.className='btn small';retry.id='watch-retry';retry.dataset.i18n='watch.retry';
  const anchor=panel.querySelector('#settings-profile-path')?.closest('.settings-row')||panel.querySelector('.settings-row');panel.insertBefore(label,anchor);panel.insertBefore(help,anchor);panel.insertBefore(status,anchor);panel.insertBefore(retry,anchor);HorizonI18n.apply(panel);
  let saved=window.HA_INITIAL.settings?.watchGarageChanges===true,pending=false;
  function show(){input.checked=saved;input.disabled=pending;retry.disabled=pending||!saved}
  function save(value){if(pending)return;pending=true;input.disabled=true;window.chrome.webview.postMessage({type:'settingsWatchGarage',value})}
  input.addEventListener('change',()=>save(input.checked));
  retry.addEventListener('click',()=>{if(!saved)return;status.textContent=HorizonI18n.text('watch.searching');window.chrome.webview.postMessage({type:'watchStart'})});
  window.horizonWatchGarageSaved=value=>{saved=!!value;pending=false;show()};
  window.horizonWatchStatus=message=>{status.textContent=String(message||'');document.getElementById('update-status').textContent=String(message||'')};
  const oldError=window.horizonSettingsError;window.horizonSettingsError=message=>{pending=false;oldError?.(message);show()};
  const oldRecovery=window.horizonSettingsRecovered;window.horizonSettingsRecovered=backup=>{oldRecovery?.(backup);saved=false;pending=false;status.textContent='';show()};
  dialog.querySelector('[data-settings-reset=all]').addEventListener('click',event=>{if(!event.defaultPrevented&&saved)save(false)});show();
  if(saved){status.textContent=HorizonI18n.text('watch.searching');window.chrome.webview.postMessage({type:'watchStart'})}
})();
