function instanceDisplayName(instance){const name=String(instance?.name||'');const match=/^Неизвестная машина \(CarId (\d+)\)$/.exec(name);return match&&String(instance?.carId)===match[1]?HorizonI18n.text('garage.unknownCar',{id:match[1]}):name}
const ratingAxes=['speed','handling','acceleration','launch','braking','offroad'].map(key=>[key,'rating.'+key]);
function ratingLabel(key){return HorizonI18n.text(key)}
const compareColors=['#d4ff4f','#58baff','#ff6f80','#e5a84c','#c68fff','#4be2bd','#ff8bd4','#e4df68','#91aaff','#ffad72'];
function compareColor(index){const i=index%compareColors.length;return 'var(--compare-color-'+i+','+compareColors[i]+')'}
window.horizonRadarOptions={scale:window.HA_INITIAL.settings?.radarShowScale!==false,best:window.HA_INITIAL.settings?.radarHighlightBest!==false,stock:window.HA_INITIAL.settings?.radarShowStock!==false,reference:!!window.HA_INITIAL.settings?.radarRememberReference,fill:window.HA_INITIAL.settings?.radarFill||'auto',opacity:window.HA_INITIAL.settings?.radarFillOpacity??.1,width:window.HA_INITIAL.settings?.radarLineWidth??2};
const radarReferenceStorageKey='horizon.radar.reference.v1';
let rememberedRadarReference=null,activeComparisonItems=[];
function radarInstanceKey(item){return item?.instanceId==null||item?.carId==null?null:JSON.stringify([String(item.instanceId),String(item.carId)])}
function saveRadarReference(key){rememberedRadarReference=key;try{if(key===null)localStorage.removeItem(radarReferenceStorageKey);else localStorage.setItem(radarReferenceStorageKey,key)}catch{}}
if(window.horizonRadarOptions.reference)try{const key=localStorage.getItem(radarReferenceStorageKey),parts=JSON.parse(key);if(Array.isArray(parts)&&parts.length===2&&parts.every(x=>typeof x==='string'&&x.length>0&&x.length<=100))rememberedRadarReference=JSON.stringify(parts)}catch{}
else try{localStorage.removeItem(radarReferenceStorageKey)}catch{}
function radarReferenceIndex(items){return window.horizonRadarOptions.reference&&rememberedRadarReference!==null?items.findIndex(item=>radarInstanceKey(item)===rememberedRadarReference):-1}
window.horizonClearRadarReference=()=>saveRadarReference(null);
window.horizonSyncRadarReference=items=>{if(rememberedRadarReference!==null&&!items.some(item=>radarInstanceKey(item)===rememberedRadarReference))saveRadarReference(null)};
function hasRatings(item){return !!item.ratings&&ratingAxes.every(([key])=>typeof item.ratings[key]==='number'&&Number.isFinite(item.ratings[key])&&item.ratings[key]>=0&&item.ratings[key]<=10)}
function ratingText(value){return Number(value).toLocaleString(HorizonI18n.language,{minimumFractionDigits:1,maximumFractionDigits:1})}
function radarSvg(items,stockRatings=null){
  const valid=items.filter(hasRatings);
  const cx=195,cy=176,r=110,point=(i,v)=>{const a=-Math.PI/2+i*Math.PI/3;return [(cx+Math.cos(a)*r*v/10).toFixed(1),(cy+Math.sin(a)*r*v/10).toFixed(1)]};
  const poly=values=>values.map((v,i)=>point(i,v).join(',')).join(' ');
  const opt=window.horizonRadarOptions,fill=['auto','always','never'].includes(opt.fill)?opt.fill:'auto',opacity=Number.isFinite(opt.opacity)?Math.max(0,Math.min(.4,opt.opacity)):.1,width=Number.isFinite(opt.width)?Math.max(1,Math.min(5,opt.width)):2;
  let svg='<svg class="radar-chart radar-fill-'+fill+'" style="--radar-fill-opacity:'+opacity+';--radar-line-width:'+width+'px" viewBox="0 0 390 355" role="img" aria-label="'+esc(HorizonI18n.text('rating.chartLabel'))+'">';
  for(const n of [2,4,6,8,10]){svg+='<polygon class="radar-grid" points="'+poly(Array(6).fill(n))+'"/>';if(window.horizonRadarOptions.scale){const [x,y]=point(0,n);svg+='<text class="radar-scale" x="'+(Number(x)+5)+'" y="'+(Number(y)-2)+'">'+n+'</text>'}}
  for(let i=0;i<6;i++){const [x,y]=point(i,10),[lx,ly]=point(i,12.4);svg+='<line class="radar-axis" x1="'+cx+'" y1="'+cy+'" x2="'+x+'" y2="'+y+'"/><text class="radar-label" text-anchor="middle" x="'+lx+'" y="'+ly+'">'+esc(ratingLabel(ratingAxes[i][1]))+'</text>'}
  if(stockRatings)svg+='<polygon class="radar-stock" points="'+poly(ratingAxes.map(([key])=>stockRatings[key]))+'" fill="none" stroke="#b6c4ba" stroke-width="2" stroke-dasharray="5 4"/>';
  for(const item of valid){const ix=items.indexOf(item),color=compareColor(ix);svg+='<polygon class="radar-series" data-series="'+ix+'" points="'+poly(ratingAxes.map(([key])=>item.ratings[key]))+'" fill="'+color+'" fill-opacity="0.10" stroke="'+color+'" stroke-width="2"/>'}
  svg+='</svg>';
  return svg;
}
function radarMarkup(items){
  const valid=items.filter(hasRatings);
  if(!valid.length)return '<p class="compare-message">'+esc(HorizonI18n.text('rating.noData'))+'</p>';
  const svg=radarSvg(items);
  const nameCounts=new Map();for(const item of items)nameCounts.set(item.name,(nameCounts.get(item.name)||0)+1);
  const instanceLabel=(item,i)=>String(instanceDisplayName(item)||HorizonI18n.text('detail.car'))+(nameCounts.get(item.name)>1?' · '+(item.instanceId!=null?'ID '+item.instanceId:HorizonI18n.text('rating.selection',{number:i+1})):'');
  const best=ratingAxes.map(([key])=>Math.max(...valid.map(item=>Math.round(item.ratings[key]*10))));
  const varied=ratingAxes.map(([key])=>new Set(valid.map(item=>Math.round(item.ratings[key]*10))).size>1);
  let table='<table class="rating-table"><thead><tr><th>'+esc(HorizonI18n.text('ui.car'))+'</th>'+ratingAxes.map(([,label])=>'<th>'+esc(ratingLabel(label))+'</th>').join('')+'</tr></thead><tbody>';
  for(let i=0;i<items.length;i++){const item=items[i],color=compareColor(i);table+='<tr class="rating-row" data-series="'+i+'" tabindex="0"><td><label class="inline-series"><input type="checkbox" data-series-toggle="'+i+'" checked '+(hasRatings(item)?'':'disabled')+' aria-label="'+esc(HorizonI18n.text('rating.showContour',{car:instanceLabel(item,i)}))+'"><svg class="visibility-icon" viewBox="0 0 24 24" aria-hidden="true"><path d="M2 12s3.5-6 10-6 10 6 10 6-3.5 6-10 6-10-6-10-6Z"/><circle cx="12" cy="12" r="3"/><path class="visibility-slash" d="M3 3l18 18"/></svg><span class="compare-dot" style="background:'+color+'" aria-hidden="true"></span></label> '+esc(instanceLabel(item,i))+' · '+esc(item.class)+' '+esc(item.performanceIndex??'—')+'</td>'+ratingAxes.map(([key],axis)=>'<td class="'+(hasRatings(item)&&varied[axis]&&Math.round(item.ratings[key]*10)===best[axis]?'rating-best':'')+'" data-rating="'+(hasRatings(item)?item.ratings[key]:'')+'">'+(hasRatings(item)?ratingText(item.ratings[key]):'—')+'</td>').join('')+'</tr>'}
  table+='</tbody></table>';
  if(items.length===1)return '<div class="radar-wrap">'+svg+'<div style="overflow-x:auto;max-width:100%">'+table+'</div></div>';
  return '<div class="compare-controls"><label class="compare-highlight"><input type="checkbox" id="highlight-best" '+(window.horizonRadarOptions.best?'checked':'')+'> '+esc(HorizonI18n.text('rating.highlightBest'))+'</label><label class="compare-reference">'+esc(HorizonI18n.text('rating.reference'))+': <select class="field" id="reference-car"><option value="">'+esc(HorizonI18n.text('rating.none'))+'</option>'+items.map((item,i)=>'<option value="'+i+'">'+esc(instanceLabel(item,i))+'</option>').join('')+'</select></label></div><div class="compare-layout"><div class="compare-visual">'+svg+'</div><div class="compare-table-scroll">'+table+'</div></div>'+(valid.length<items.length?'<p class="compare-message">'+esc(HorizonI18n.text('rating.someMissing'))+'</p>':'');
}
function compareCheckbox(instance){return instance?'<input type="checkbox" class="compare-select" data-compare-id="'+esc(instance.instanceId)+'" aria-label="'+esc(HorizonI18n.text('rating.selectForComparison',{car:instanceDisplayName(instance)}))+'" '+(compareIds.has(String(instance.instanceId))?'checked':'')+'>':''}
function updateCompareButton(){const b=$('compare-open');b.textContent=HorizonI18n.text('rating.compareCount',{count:compareIds.size});b.disabled=compareIds.size<2}
function highlightSeries(container,index){
  const chart=container.querySelector('.radar-chart');if(!chart)return;
  const series=[...chart.querySelectorAll('.radar-series')],active=index===null?null:series.find(x=>x.dataset.series===String(index));
  chart.classList.toggle('is-highlighting',!!active);
  for(const line of series)line.classList.toggle('is-active',line===active);
  if(active)chart.append(active);
  else series.sort((a,b)=>Number(a.dataset.series)-Number(b.dataset.series)).forEach(line=>chart.append(line));
}
function updateRadarDensity(container){const chart=container.querySelector('.radar-chart');if(!chart)return;const shown=[...container.querySelectorAll('[data-series-toggle]')].filter(box=>box.checked&&!box.disabled).length;chart.classList.toggle('many-series',shown>=4)}
function initCompare(){
  const dialog=document.createElement('dialog');dialog.className='car-dialog compare-dialog';dialog.setAttribute('aria-labelledby','compare-title');dialog.innerHTML='<div class="dialog-head"><h2 id="compare-title" data-i18n="rating.compareTitle">Сравнение автомобилей</h2><button class="btn" type="button" id="compare-close" data-i18n="detail.close">Закрыть</button></div><div id="compare-content"></div>';HorizonI18n.apply(dialog);document.body.append(dialog);
  $('compare-close').addEventListener('click',()=>dialog.close());dialog.addEventListener('click',e=>{if(e.target===dialog)dialog.close()});
  $('compare-open').addEventListener('click',()=>{const items=[...compareIds].map(id=>profileInstances.find(i=>String(i.instanceId)===id)).filter(Boolean);if(items.length<2||items.length>10)return;activeComparisonItems=items;pinned=null;const content=$('compare-content');content.classList.toggle('hide-best',!window.horizonRadarOptions.best);content.innerHTML=radarMarkup(items);updateRadarDensity(content);const index=radarReferenceIndex(items),select=content.querySelector('#reference-car');if(index>=0&&select){select.value=String(index);select.dispatchEvent(new Event('change',{bubbles:true}))}dialog.showModal()});
  const content=$('compare-content');let pinned=null;
  content.addEventListener('click',e=>{if(e.target.closest('.inline-series'))return;const row=e.target.closest('.rating-row');if(!row)return;pinned=pinned===row.dataset.series?null:row.dataset.series;highlightSeries(content,pinned);content.querySelectorAll('.rating-row').forEach(r=>r.classList.toggle('is-pinned',r.dataset.series===pinned))});
  content.addEventListener('change',e=>{const toggle=e.target.closest('[data-series-toggle]');if(toggle){const line=content.querySelector('.radar-series[data-series="'+toggle.dataset.seriesToggle+'"]');if(line)line.style.display=toggle.checked?'':'none';updateRadarDensity(content)}if(e.target.id==='highlight-best')content.classList.toggle('hide-best',!e.target.checked);if(e.target.id==='reference-car'){const ref=e.target.value===''?null:content.querySelector('.rating-row[data-series="'+e.target.value+'"]');const base=ref?[...ref.querySelectorAll('[data-rating]')].map(c=>c.dataset.rating):[];content.querySelectorAll('.reference-badge').forEach(x=>x.remove());content.querySelectorAll('.rating-row').forEach(row=>row.classList.toggle('is-reference',row===ref));if(ref)ref.cells[0].insertAdjacentHTML('beforeend',' <span class="reference-badge">'+esc(HorizonI18n.text('rating.reference'))+'</span>');content.querySelectorAll('.rating-row').forEach(row=>row.querySelectorAll('[data-rating]').forEach((cell,i)=>{const old=cell.querySelector('.rating-delta');if(old)old.remove();if(base[i]!==undefined&&base[i]!==''&&cell.dataset.rating!==''&&row!==ref){const d=Math.round(Number(cell.dataset.rating)*10)-Math.round(Number(base[i])*10);cell.insertAdjacentHTML('beforeend',' <small class="rating-delta '+(d>0?'delta-positive':d<0?'delta-negative':'delta-neutral')+'">'+(d>0?'+':'')+(d/10).toLocaleString(HorizonI18n.language,{minimumFractionDigits:1})+'</small>')}}))}});
  content.addEventListener('change',e=>{if(e.target.id==='reference-car'&&window.horizonRadarOptions.reference)saveRadarReference(e.target.value===''?null:radarInstanceKey(activeComparisonItems[Number(e.target.value)]))});
  for(const eventName of ['mouseover','focusin'])content.addEventListener(eventName,e=>{const row=e.target.closest('.rating-row');if(row&&!pinned)highlightSeries(content,row.dataset.series)});
  for(const eventName of ['mouseout','focusout'])content.addEventListener(eventName,e=>{const row=e.target.closest('.rating-row');if(row&&!row.contains(e.relatedTarget))highlightSeries(content,pinned)});
  document.addEventListener('click',e=>{const button=e.target.closest('[data-compare-image]');if(!button)return;const box=button.closest('.garage-card')?.querySelector('.compare-select');if(box)box.click()});
  document.addEventListener('change',e=>{const box=e.target.closest('.compare-select');if(!box)return;const id=box.dataset.compareId;if(box.checked&&compareIds.size>=10&&!compareIds.has(id)){box.checked=false;window.alert(HorizonI18n.text('rating.maximum'));return}if(box.checked)compareIds.add(id);else compareIds.delete(id);document.querySelectorAll('.compare-select').forEach(el=>{if(el.dataset.compareId===id)el.checked=compareIds.has(id)});document.querySelectorAll('[data-compare-image]').forEach(el=>el.setAttribute('aria-pressed',String(compareIds.has(el.dataset.compareImage))));updateCompareButton()});
}

function singleCarRatings(item){
 if(!hasRatings(item))return '<p class="compare-message">'+esc(HorizonI18n.text('rating.noData'))+'</p>';
 const stock=item.stockRatings&&ratingAxes.every(([k])=>Number.isFinite(item.stockRatings[k])&&item.stockRatings[k]>=0&&item.stockRatings[k]<=10);
 const showStock=!!stock&&window.horizonRadarOptions.stock;
 const svg=radarSvg([item],showStock?item.stockRatings:null);
 const bars=ratingAxes.map(([key,label])=>{
   const v=item.ratings[key],base=stock?item.stockRatings[key]:null,delta=base===null?null:Math.round(v*10)-Math.round(base*10);
   const number=(base===null?'':ratingText(base)+' → ')+ratingText(v)+(delta===null?'':' <small class="'+(delta<0?'delta-negative':delta>0?'delta-positive':'delta-neutral')+'">'+(delta>0?'+':'')+(delta/10).toLocaleString(HorizonI18n.language,{minimumFractionDigits:1})+'</small>');
   const segment=base===null||delta===0?'':'<span class="rating-segment '+(delta>0?'gain':'loss')+'" style="left:'+(Math.min(v,base)*10)+'%;width:'+(Math.abs(v-base)*10)+'%"></span>';
   return '<div class="rating-bar"><div><span>'+esc(ratingLabel(label))+'</span><strong>'+number+'</strong></div><div class="distribution-track rating-change"><span class="rating-base" style="width:'+((base===null?v:Math.min(v,base))*10)+'%"></span>'+segment+'</div></div>';
 }).join('');
 return '<div class="single-ratings"><div class="single-radar">'+svg+(showStock?'<div class="radar-key"><span>--- '+esc(HorizonI18n.text('rating.stock'))+'</span><span>— '+esc(HorizonI18n.text('rating.current'))+'</span></div>':'')+'</div><div class="rating-bars">'+bars+(stock?'<small class="dialog-note">'+esc(HorizonI18n.text('rating.stockCurrent'))+'</small>':'')+'</div></div>';
}
