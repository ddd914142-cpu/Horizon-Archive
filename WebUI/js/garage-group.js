// Group visible garage instances by the game's model ID without merging the instances.
(() => {
  let enabled = window.HA_INITIAL?.settings?.groupGarageModels === true;
  const expanded = new Set(), originalRows = renderRows, originalCards = renderCards;
  function groups(items, nodes) {
    const result = [], byId = new Map();
    items.forEach((car, index) => {
      const instance = instanceFor(car), id = instance?.carId;
      if (id == null || String(id) === '' || String(id) === '0') { result.push({cars:[car],nodes:[nodes[index]]}); return; }
      const key = String(id);
      let group = byId.get(key);
      if (!group) { group = {key,cars:[],nodes:[]}; byId.set(key,group); result.push(group); }
      group.cars.push(car); group.nodes.push(nodes[index]);
    });
    return result;
  }
  function label(car,count) { return HorizonI18n.text('garage.groupCount',{car:displayModel(car,true),count}); }
  function button(group, controlledIds, onChange) {
    const control = document.createElement('button'); control.type='button'; control.className='garage-group-toggle';
    control.textContent=label(group.cars[0],group.cars.length);
    control.setAttribute('aria-expanded',String(expanded.has(group.key)));
    control.setAttribute('aria-controls',controlledIds.join(' '));
    control.addEventListener('click',()=>{
      const open=!expanded.has(group.key); if(open)expanded.add(group.key);else expanded.delete(group.key);
      control.setAttribute('aria-expanded',String(open));onChange(open);
    });
    return control;
  }
  function arrange(items, root, isTable) {
    if (!enabled || !items.length) return;
    const nodes=[...root.children]; if(nodes.length!==items.length)return;
    const fragment=document.createDocumentFragment();let serial=0;
    for (const group of groups(items,nodes)) {
      if(group.nodes.length===1){fragment.append(group.nodes[0]);continue}
      const open=expanded.has(group.key);
      if(isTable){
        const head=document.createElement('tr'),cell=document.createElement('td');head.className='garage-group-heading';cell.colSpan=window.HorizonTableColumns?.ids.length||9;
        const ids=group.nodes.map(node=>{node.id='garage-group-row-'+serial++;node.hidden=!open;return node.id});
        cell.append(button(group,ids,value=>group.nodes.forEach(node=>node.hidden=!value)));head.append(cell);fragment.append(head,...group.nodes);
      }else{
        const section=document.createElement('section'),content=document.createElement('div');section.className='garage-group-cards';content.className='card-grid garage-group-content';
        if(root.classList.contains('auto-columns'))content.classList.add('auto-columns');
        content.id='garage-group-cards-'+serial++;content.hidden=!open;content.append(...group.nodes);
        section.append(button(group,[content.id],value=>content.hidden=!value),content);fragment.append(section);
      }
    }
    root.replaceChildren(fragment);
  }
  renderRows=function(items,id){originalRows(items,id);if(id==='garage-rows')arrange(items,document.getElementById(id),true)};
  renderCards=function(items,id){originalCards(items,id);if(id==='garage-cards')arrange(items,document.getElementById(id),false)};
  window.horizonGarageGroupingSaved=value=>{enabled=!!value;render()};
})();
