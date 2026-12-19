(() => {
  const api=window.HorizonTableColumns,panel=document.querySelector('[data-settings-panel=catalog]');if(!api||!panel)return;
  const block=document.createElement('section');block.className='table-column-settings';
  block.innerHTML='<h4 data-i18n="columns.title"></h4><p class="settings-help" data-i18n="columns.help"></p><select class="field" id="columns-tab" data-i18n-aria-label="columns.title"><option value="catalog" data-i18n="ui.catalog"></option><option value="garage" data-i18n="ui.garageShort"></option></select><div id="columns-list"></div><button type="button" class="btn small" id="columns-reset" data-i18n="columns.reset"></button>';
  panel.querySelector('[data-settings-reset]').before(block);HorizonI18n.apply(block);
  const select=block.querySelector('#columns-tab'),list=block.querySelector('#columns-list'),reset=block.querySelector('#columns-reset');
  const pending=new Set(),labels={year:'ui.year',make:'ui.make',model:'ui.car',type:'ui.type',class:'ui.class',pi:null,price:'ui.baseCost',acquisition:'ui.acquisition'};
  let dragged=null;
  function clearDrop(){list.querySelectorAll('.drop-before,.drop-after,.dragging').forEach(row=>row.classList.remove('drop-before','drop-after','dragging'))}
  const columnName=(tab,id)=>id==='action'?HorizonI18n.text(tab==='catalog'?'ui.owned':'ui.compare'):id==='pi'?'PI':HorizonI18n.text(labels[id]);
  function draw(){
    const tab=select.value,cfg=api.get(tab);list.replaceChildren();reset.disabled=pending.has(tab);
    cfg.order.forEach((id,index)=>{
      const row=document.createElement('div');row.className='table-column-row';row.dataset.column=id;row.draggable=!pending.has(tab);
      const grip=document.createElement('span');grip.className='column-drag-handle';grip.textContent='⠿';grip.setAttribute('aria-hidden','true');row.append(grip);
      row.addEventListener('dragstart',event=>{if(pending.has(tab)){event.preventDefault();return}dragged={tab,id};event.dataTransfer.effectAllowed='move';event.dataTransfer.setData('text/plain',id);row.classList.add('dragging')});
      row.addEventListener('dragover',event=>{if(!dragged||dragged.tab!==tab||dragged.id===id)return;event.preventDefault();event.dataTransfer.dropEffect='move';clearDrop();row.classList.add(event.clientY<row.getBoundingClientRect().top+row.offsetHeight/2?'drop-before':'drop-after')});
      row.addEventListener('dragleave',()=>row.classList.remove('drop-before','drop-after'));
      row.addEventListener('drop',event=>{if(!dragged||dragged.tab!==tab||dragged.id===id)return;event.preventDefault();const next=api.get(tab),from=next.order.indexOf(dragged.id);if(from<0)return;next.order.splice(from,1);const target=next.order.indexOf(id),after=event.clientY>=row.getBoundingClientRect().top+row.offsetHeight/2;next.order.splice(target+(after?1:0),0,dragged.id);dragged=null;clearDrop();if(next.order.join('|')!==cfg.order.join('|'))save(tab,next)});
      row.addEventListener('dragend',()=>{dragged=null;clearDrop()});
      const label=document.createElement('label'),check=document.createElement('input');check.type='checkbox';check.checked=!cfg.hidden.includes(id);check.disabled=pending.has(tab)||id==='action'||id==='model';
      label.append(check,document.createTextNode(' '+columnName(tab,id)));row.append(label);
      check.addEventListener('change',()=>{const next=api.get(tab);next.hidden=check.checked?next.hidden.filter(x=>x!==id):[...next.hidden,id];save(tab,next)});
      for(const [delta,key,glyph] of [[-1,'columns.moveUp','↑'],[1,'columns.moveDown','↓']]){
        const move=document.createElement('button');move.type='button';move.className='btn small';move.textContent=glyph;move.setAttribute('aria-label',HorizonI18n.text(key)+': '+columnName(tab,id));move.disabled=pending.has(tab)||(index+delta<0)||(index+delta>=cfg.order.length);
        move.addEventListener('click',()=>{const next=api.get(tab),to=index+delta;[next.order[index],next.order[to]]=[next.order[to],next.order[index]];save(tab,next)});row.append(move);
      }
      list.append(row);
    });
  }
  function save(tab,value){if(pending.has(tab))return;pending.add(tab);draw();window.chrome.webview.postMessage({type:'settingsTableColumns',section:tab,value})}
  select.addEventListener('change',()=>{dragged=null;draw()});reset.addEventListener('click',()=>save(select.value,api.defaults()));
  const previous=window.horizonTableColumnsSaved;window.horizonTableColumnsSaved=(tab,value)=>{previous(tab,value);pending.delete(tab);draw()};
  const previousError=window.horizonSettingsError;window.horizonSettingsError=message=>{pending.clear();draw();previousError?.(message)};
  const previousRecovery=window.horizonSettingsRecovered;window.horizonSettingsRecovered=backup=>{previousRecovery?.(backup);for(const tab of ['catalog','garage'])previous(tab,api.defaults());pending.clear();draw()};
  document.querySelectorAll('[data-settings-reset]').forEach(control=>control.addEventListener('click',event=>{if(event.defaultPrevented||!['catalog','all'].includes(control.dataset.settingsReset))return;for(const tab of ['catalog','garage'])save(tab,api.defaults())}));
  draw();
})();
