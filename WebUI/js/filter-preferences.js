// Filter values are kept separately per tab in the isolated WebView profile.
(() => {
  const key='ha-filter-preferences-v1';
  const fields={catalog:['search','make-filter','class-filter','country-filter','type-filter','tag-filter','garage-filter','price-from','price-to','year-from','year-to'],garage:['garage-search','garage-make-filter','garage-class-filter','garage-country-filter','garage-type-filter','garage-tag-filter','garage-duplicates-filter','garage-price-from','garage-price-to','garage-year-from','garage-year-to']};
  let enabled=!!window.HA_INITIAL.settings?.rememberFilters;
  function snapshot(){return Object.fromEntries(Object.entries(fields).map(([section,ids])=>[section,Object.fromEntries(ids.map(id=>[id,document.getElementById(id)?.value||'']))]))}
  function save(){if(!enabled)return;try{localStorage.setItem(key,JSON.stringify(snapshot()))}catch{}}
  function restore(){if(!enabled)return;try{const data=JSON.parse(localStorage.getItem(key));if(!data||typeof data!=='object')return;for(const [section,ids] of Object.entries(fields))for(const id of ids){const input=document.getElementById(id),value=data[section]?.[id];if(input&&typeof value==='string'&&value.length<=256)input.value=value}}catch{}}
  function setEnabled(value){enabled=!!value;try{if(enabled)save();else localStorage.removeItem(key)}catch{}}
  function bind(){const ids=new Set(Object.values(fields).flat());for(const type of ['change','input'])document.addEventListener(type,event=>{if(ids.has(event.target?.id))save()});restore()}
  window.HorizonFilterPrefs=Object.freeze({bind,save,setEnabled});
})();
