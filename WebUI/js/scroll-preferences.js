(() => {
  const key='ha-scroll-preferences-v1',tabs=new Set(['catalog','garage']);
  let enabled=!!window.HA_INITIAL.settings?.rememberScroll,active=null,suppressed=false,generation=0,timer=null;
  if(window.history)window.history.scrollRestoration=enabled?'manual':'auto';
  const positions={catalog:0,garage:0,catalogTable:0,garageTable:0,catalogTableX:0,garageTableX:0};
  if(enabled)try{const data=JSON.parse(localStorage.getItem(key));for(const name of Object.keys(positions)){const n=data?.[name];if(Number.isFinite(n)&&n>=0&&n<=10000000)positions[name]=n}}catch{}
  const table=tab=>typeof document==='undefined'?null:document.querySelector('#'+(tab==='catalog'?'table-view':'garage-table-view')+' .scroll');
  function persist(){if(enabled)try{localStorage.setItem(key,JSON.stringify(positions))}catch{}}
  function capture(){if(enabled&&active&&tabs.has(active)){positions[active]=Math.max(0,window.scrollY||0);const node=table(active);if(node){positions[active+'Table']=Math.max(0,node.scrollTop||0);positions[active+'TableX']=Math.max(0,node.scrollLeft||0)}persist()}}
  window.addEventListener('scroll',()=>{if(!enabled||suppressed||!active)return;clearTimeout(timer);timer=setTimeout(capture,150)},{passive:true});
  for(const tab of tabs)table(tab)?.addEventListener('scroll',()=>{if(!enabled||suppressed||active!==tab)return;clearTimeout(timer);timer=setTimeout(capture,150)},{passive:true});
  window.addEventListener('pagehide',()=>{clearTimeout(timer);if(!suppressed)capture()});
  function before(){if(!enabled)return;clearTimeout(timer);if(!suppressed)capture();suppressed=true;generation++}
  function after(tab){if(!enabled)return;active=tabs.has(tab)?tab:null;const id=generation;if(!active){suppressed=false;return}requestAnimationFrame(()=>{if(id!==generation||!enabled)return;window.scrollTo(0,positions[tab]);const node=table(tab);if(node){node.scrollTop=positions[tab+'Table'];const target=positions[tab+'TableX'];node.scrollLeft=target;const applied=node.scrollLeft;if(applied<target)setTimeout(()=>{if(id===generation&&enabled&&active===tab&&node.scrollLeft===applied)node.scrollLeft=target},300)}requestAnimationFrame(()=>{if(id===generation)suppressed=false})})}
  function setEnabled(value,tab){generation++;clearTimeout(timer);enabled=!!value;if(window.history)window.history.scrollRestoration=enabled?'manual':'auto';suppressed=false;active=enabled&&tabs.has(tab)?tab:null;if(enabled)capture();else try{localStorage.removeItem(key)}catch{}}
  function flush(){clearTimeout(timer);if(!suppressed)capture()}
  window.HorizonScrollPrefs=Object.freeze({before,after,setEnabled,flush});
})();
