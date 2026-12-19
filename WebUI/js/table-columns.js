// Keep the same semantic columns in headers and cells when the user changes their layout.
(() => {
  const ids=['action','year','make','model','type','class','pi','price','acquisition'];
  const defaults=()=>({order:[...ids],hidden:[]});
  const valid=value=>value && Array.isArray(value.order) && Array.isArray(value.hidden) && value.order.length===ids.length && new Set(value.order).size===ids.length && value.order.every(id=>ids.includes(id)) && new Set(value.hidden).size===value.hidden.length && value.hidden.every(id=>ids.includes(id)&&!['action','model'].includes(id));
  const copy=value=>({order:[...value.order],hidden:[...value.hidden]});
  const migrate=value=>{if(value && Array.isArray(value.order) && value.order.length===ids.length-1 && !value.order.includes('price')){const order=[...value.order];order.splice(Math.max(0,order.indexOf('acquisition')),0,'price');return {...value,order}}return value};
  const initial={catalog:migrate(window.HA_INITIAL?.settings?.catalogColumns),garage:migrate(window.HA_INITIAL?.settings?.garageColumns)};
  const config={catalog:valid(initial.catalog)?copy(initial.catalog):defaults(),garage:valid(initial.garage)?copy(initial.garage):defaults()};
  const headers={};
  for(const [tab,view] of [['catalog','table-view'],['garage','garage-table-view']]){
    const header=document.querySelector('#'+view+' thead tr');headers[tab]=Object.fromEntries([...header.children].map((node,index)=>{node.dataset.column=ids[index];node.scope='col';return [ids[index],node]}));
  }
  function applyHeader(tab){const header=headers[tab],cfg=config[tab],parent=header.action.parentNode;for(const id of cfg.order){const th=header[id];th.hidden=cfg.hidden.includes(id);parent.append(th)}}
  function applyRows(tab,root){
    const cfg=config[tab];for(const row of root.children){
      if(row.classList.contains('garage-group-heading')){row.firstElementChild.colSpan=ids.length-cfg.hidden.length;continue}
      const cells=[...row.children];if(cells.length!==ids.length)continue;
      const byId=Object.fromEntries(ids.map((id,index)=>[id,cells[index]]));
      for(const id of cfg.order){const cell=byId[id];cell.dataset.column=id;cell.hidden=cfg.hidden.includes(id);row.append(cell)}
    }
  }
  const original=renderRows;
  renderRows=function(items,id){original(items,id);if(id==='rows'||id==='garage-rows')applyRows(id==='rows'?'catalog':'garage',document.getElementById(id))};
  for(const tab of ['catalog','garage'])applyHeader(tab);
  window.HorizonTableColumns=Object.freeze({ids,defaults,get:tab=>copy(config[tab])});
  window.horizonTableColumnsSaved=(tab,value)=>{if(!Object.hasOwn(config,tab)||!valid(value))return;config[tab]=copy(value);applyHeader(tab);render()};
})();
