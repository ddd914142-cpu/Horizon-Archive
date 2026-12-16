// Only these application preferences are portable; profile data and the WebView cache are excluded.
(() => {
  const keys=Object.freeze({filters:'ha-filter-preferences-v1',sorting:'ha-sort-preferences-v1',scroll:'ha-scroll-preferences-v1',radarReference:'horizon.radar.reference.v1'});
  const filterIds={catalog:new Set(['search','make-filter','class-filter','country-filter','type-filter','tag-filter','garage-filter','year-from','year-to']),garage:new Set(['garage-search','garage-make-filter','garage-class-filter','garage-country-filter','garage-type-filter','garage-tag-filter','garage-duplicates-filter','garage-year-from','garage-year-to'])};
  const sortKeys=new Set(['make','year','model','class','pi']);
  function entries(value,allowed){
    if(value===null||typeof value!=='object'||Array.isArray(value))throw new Error('Invalid UI preferences object');
    const result=Object.entries(value);
    if(result.some(([key])=>!allowed.has(key)))throw new Error('Unknown UI preference');
    return result;
  }
  function validate(value){
    const fields=entries(value,new Set(['version','filters','sorting','scroll','radarReference']));
    if(value.version!==1)throw new Error('Unsupported UI preferences version');
    for(const [name,data] of fields){
      if(name==='version')continue;
      if(name==='radarReference'){
        if(!Array.isArray(data)||data.length!==2||data.some(x=>typeof x!=='string'||x.length===0||x.length>100))throw new Error('Invalid radar reference');
        continue;
      }
      for(const [tab,item] of entries(data,new Set(name==='scroll'?['catalog','garage','catalogTable','garageTable','catalogTableX','garageTableX']:['catalog','garage']))){
        if(name==='filters'){
          for(const [,text] of entries(item,filterIds[tab]))if(typeof text!=='string'||text.length>256)throw new Error('Invalid filter preference');
        }else if(name==='sorting'){
          const parts=entries(item,new Set(['key','ascending']));
          if(parts.length!==2||!sortKeys.has(item.key)||typeof item.ascending!=='boolean')throw new Error('Invalid sorting preference');
        }else if(typeof item!=='number'||!Number.isFinite(item)||item<0||item>10000000)throw new Error('Invalid scroll preference');
      }
    }
    return value;
  }
  function capture(storage=localStorage){
    window.HorizonScrollPrefs?.flush();
    const data={version:1};
    for(const [name,key] of Object.entries(keys)){const value=storage.getItem(key);if(value!==null)data[name]=JSON.parse(value)}
    return validate(data);
  }
  // Apply before loading preference consumers, or reload the page afterwards.
  function apply(value,storage=localStorage){
    validate(value);
    const before=Object.fromEntries(Object.values(keys).map(key=>[key,storage.getItem(key)]));
    try{
      for(const [name,key] of Object.entries(keys)){
        if(Object.hasOwn(value,name))storage.setItem(key,JSON.stringify(value[name]));else storage.removeItem(key);
      }
    }catch(error){
      const failures=[];
      for(const [key,old] of Object.entries(before))try{if(old===null)storage.removeItem(key);else storage.setItem(key,old)}catch(restoreError){failures.push(restoreError)}
      if(failures.length)throw new AggregateError([error,...failures],'Could not apply or roll back UI preferences');
      throw error;
    }
  }
  window.HorizonUiPreferenceBackup=Object.freeze({capture,apply,validate});
  let busyDialog=null;
  window.horizonBackupBusy=value=>{
    if(value){
      if(!busyDialog){busyDialog=document.createElement('dialog');busyDialog.className='backup-progress';busyDialog.setAttribute('aria-label',HorizonI18n.text('autoBackup.working'));busyDialog.setAttribute('role','status');busyDialog.textContent=HorizonI18n.text('autoBackup.working');busyDialog.addEventListener('cancel',event=>event.preventDefault());document.body.append(busyDialog)}
      if(!busyDialog.open)busyDialog.showModal();
    }else if(busyDialog?.open)busyDialog.close();
    return true;
  };
  const pending=window.HA_INITIAL?.pendingUi;
  if(pending){
    try{apply(pending.preferences);window.chrome.webview.postMessage({type:'uiRestoreApplied',digest:pending.digest})}
    catch{window.chrome.webview.postMessage({type:'uiRestoreFailed'})}
  }
})();
