(() => {
  const dialog=document.querySelector('.settings-dialog'),panel=dialog?.querySelector('[data-settings-panel=data]');
  if(!panel)return;
  const label=document.createElement('label');label.className='settings-remember-view';
  const input=document.createElement('input');input.type='checkbox';const text=document.createElement('span');text.dataset.i18n='autoGarage.option';label.append(input,' ',text);
  const help=document.createElement('p');help.dataset.i18n='autoGarage.help';panel.insertBefore(label,panel.querySelector('.settings-row'));panel.insertBefore(help,label.nextSibling);HorizonI18n.apply(panel);
  let saved=window.HA_INITIAL.settings?.autoRefreshGarageOnStartup===true,pending=false;
  function show(){input.checked=saved;input.disabled=pending}
  function save(value){if(pending)return;pending=true;input.disabled=true;window.chrome.webview.postMessage({type:'settingsAutoRefreshGarage',value})}
  input.addEventListener('change',()=>save(input.checked));
  window.horizonAutoGarageSaved=value=>{saved=!!value;pending=false;show()};
  const oldError=window.horizonSettingsError;window.horizonSettingsError=message=>{pending=false;oldError?.(message);show()};
  const oldRecovery=window.horizonSettingsRecovered;window.horizonSettingsRecovered=backup=>{oldRecovery?.(backup);saved=false;pending=false;show()};
  dialog.querySelector('[data-settings-reset=all]').addEventListener('click',event=>{if(!event.defaultPrevented)save(false)});show();
  if(saved){
    let active=true;const status=document.getElementById('update-status');status.textContent=HorizonI18n.text('autoGarage.searching');
    const receive=window.horizonReceive;window.horizonReceive=result=>{receive(result);if(active){status.textContent=result.error||HorizonI18n.text('autoGarage.done');active=false}};
    const profiles=window.horizonProfiles;window.horizonProfiles=result=>{profiles(result);if(active){status.textContent=HorizonI18n.text(result.length?'autoGarage.chooseProfile':'autoGarage.noProfile');active=false}};
    window.chrome.webview.postMessage({type:'autoRefresh'});
  }
})();
