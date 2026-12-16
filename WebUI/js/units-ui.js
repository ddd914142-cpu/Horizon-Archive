(() => {
  const dialog=document.querySelector('.settings-dialog'),panel=dialog?.querySelector('[data-settings-panel=units]');
  if(!panel||typeof HorizonUnits==='undefined')return;
  const names=['speed','power','torque','mass','pressure','temperature','distance'];
  const labels={'km/h':'kmh',mph:'mph',kW:'kw',PS:'ps',hp:'hp',Nm:'nm','lb-ft':'lbft',kg:'kg',lb:'lb',bar:'bar',psi:'psi',kPa:'kpa',C:'celsius',F:'fahrenheit',km:'km',mi:'mi'};
  const fallback={preset:'custom',...Object.fromEntries(names.map(k=>[k,HorizonUnits.presets.metric[k]]))};
  let saved={...fallback,...window.HA_INITIAL.settings?.units},savedLength=window.HA_INITIAL.settings?.lengthUnit||'original',pending=false;
  const presetRow=document.createElement('div');presetRow.className='settings-row';const title=document.createElement('strong');title.dataset.i18n='unit.preset';const preset=document.createElement('select');preset.className='field';preset.dataset.unitPreset='';preset.setAttribute('data-i18n-aria-label','unit.preset');for(const mode of ['metric','imperial','custom']){const o=document.createElement('option');o.value=mode;o.dataset.i18n='unit.preset.'+mode;preset.append(o)}presetRow.append(title,preset);panel.insertBefore(presetRow,panel.querySelector('.settings-row'));
  const note=document.createElement('p');note.dataset.i18n='unit.futureHelp';panel.insertBefore(note,panel.querySelector('[data-settings-reset]'));
  const fields={};for(const name of names){const row=document.createElement('div');row.className='settings-row';const label=document.createElement('strong');label.dataset.i18n='unit.quantity.'+name;const select=document.createElement('select');select.className='field';select.dataset.unit=name;select.setAttribute('data-i18n-aria-label','unit.quantity.'+name);for(const unit of Object.keys(HorizonUnits.definitions[name])){const option=document.createElement('option');option.value=unit;option.dataset.i18n='unit.symbol.'+labels[unit];select.append(option)}row.append(label,select);panel.insertBefore(row,note);fields[name]=select;select.addEventListener('change',()=>{const next={...saved,preset:'custom'};for(const key of names)next[key]=fields[key].value;send(next,savedLength)})}
  function show(){preset.value=saved.preset;for(const name of names)fields[name].value=saved[name];preset.disabled=pending;panel.querySelector('#settings-length-unit').disabled=pending;for(const input of Object.values(fields))input.disabled=pending}
  function send(value,length){if(pending)return;pending=true;show();window.chrome.webview.postMessage({type:'settingsUnits',value,lengthUnit:length})}
  preset.addEventListener('change',()=>{const mode=preset.value;if(mode==='custom'){send({...saved,preset:'custom'},savedLength);return}const values=HorizonUnits.presets[mode];if(!values)return;send({...saved,...Object.fromEntries(names.map(k=>[k,values[k]])),preset:mode},values.length)});
  window.horizonUnitsSaved=(value,length)=>{saved={...fallback,...value};savedLength=length;pending=false;window.horizonLengthUnitSaved?.(length);show()};
  const oldError=window.horizonSettingsError;window.horizonSettingsError=message=>{pending=false;oldError?.(message);show()};
  const oldRecovery=window.horizonSettingsRecovered;window.horizonSettingsRecovered=backup=>{oldRecovery?.(backup);saved={...fallback};savedLength='original';pending=false;show()};
  panel.querySelector('[data-settings-reset=units]').addEventListener('click',event=>{if(!event.defaultPrevented)send({...fallback},'original')});
  dialog.querySelector('[data-settings-reset=all]').addEventListener('click',event=>{if(!event.defaultPrevented)send({...fallback},'original')});
  panel.insertBefore(note,presetRow.nextSibling);HorizonI18n.apply(panel);show();
})();
