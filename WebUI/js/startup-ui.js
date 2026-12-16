(() => {
  const panel=document.querySelector('[data-settings-panel=general]');if(!panel)return;
  const block=document.createElement('div');block.className='startup-settings';
  block.innerHTML='<label class="settings-remember-view"><input type="checkbox" id="startup-enabled"> <span data-i18n="startup.title"></span></label><p class="settings-help" data-i18n="startup.help"></p><p class="settings-help" id="startup-status" role="status"></p><button class="btn small" type="button" id="startup-current" data-i18n="startup.useCurrent" hidden></button>';
  panel.querySelector('[data-settings-reset]').before(block);HorizonI18n.apply(block);
  const input=block.querySelector('#startup-enabled'),status=block.querySelector('#startup-status'),current=block.querySelector('#startup-current');
  let saved=window.HA_INITIAL.appInfo?.startup||{available:false,registered:false,current:false,conflict:false},pending=false;
  function draw(){
    input.checked=!!saved.registered;input.disabled=pending||!saved.available||saved.conflict;
    current.hidden=!(saved.available&&saved.registered&&!saved.current&&!saved.conflict);current.disabled=pending;
    const key=!saved.available?'startup.unavailable':saved.conflict?'startup.conflict':!saved.registered?'startup.none':saved.current?'startup.current':'startup.other';
    status.textContent=HorizonI18n.text(key,{path:saved.path||''});
  }
  function save(enabled){if(pending||!saved.available||saved.conflict)return;pending=true;input.disabled=true;current.disabled=true;window.chrome.webview.postMessage({type:'settingsStartupRegistration',enabled})}
  input.addEventListener('change',()=>save(input.checked));current.addEventListener('click',()=>save(true));
  window.horizonStartupRegistrationSaved=value=>{saved=value;pending=false;draw()};
  const oldError=window.horizonSettingsError;window.horizonSettingsError=message=>{pending=false;draw();oldError?.(message)};
  document.querySelectorAll('[data-settings-reset]').forEach(control=>control.addEventListener('click',event=>{if(!event.defaultPrevented&&['general','all'].includes(control.dataset.settingsReset)&&saved.registered)save(false)}));
  draw();
})();
