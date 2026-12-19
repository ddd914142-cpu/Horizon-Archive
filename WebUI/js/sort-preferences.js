(() => {
  const key='ha-sort-preferences-v1',keys=new Set(['make','year','model','class','pi','baseCost']);
  let enabled=!!window.HA_INITIAL.settings?.rememberSorting;
  const defaults=()=>({catalog:{key:'make',ascending:true},garage:{key:'make',ascending:true}});
  function read(){const result=defaults();if(!enabled)return result;try{const data=JSON.parse(localStorage.getItem(key));for(const tab of ['catalog','garage'])if(keys.has(data?.[tab]?.key)&&typeof data[tab].ascending==='boolean')result[tab]={key:data[tab].key,ascending:data[tab].ascending}}catch{}return result}
  function save(value){if(enabled)try{localStorage.setItem(key,JSON.stringify(value))}catch{}}
  function setEnabled(value,sorts){enabled=!!value;try{if(enabled)save(sorts);else localStorage.removeItem(key)}catch{}}
  window.HorizonSortPrefs=Object.freeze({read,save,setEnabled});
})();
