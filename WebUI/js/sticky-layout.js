// Keep sticky table headings below the actual toolbar, even when it wraps.
(() => {
  if(typeof ResizeObserver!=='function')return;
  const topbar=document.querySelector('.topbar');if(!topbar)return;
  const panels=[...document.querySelectorAll('#panel-catalog,#panel-garage')];
  const update=()=>{const top=topbar.offsetHeight;for(const panel of panels){const toolbar=panel.querySelector('.catalog-toolbar');if(!toolbar||!toolbar.offsetHeight)continue;panel.style.setProperty('--sticky-toolbar-top',top+'px');panel.style.setProperty('--sticky-table-top',(top+toolbar.offsetHeight)+'px');const scroll=panel.querySelector('.table-wrap .scroll'),header=scroll?.querySelector('thead th');if(!scroll||!header||!scroll.clientHeight)continue;const available=Math.max(0,scroll.clientHeight-header.offsetHeight),offset=window.innerWidth<=980?Math.max(0,Math.min(available,toolbar.getBoundingClientRect().bottom-scroll.getBoundingClientRect().top)):0;scroll.style.setProperty('--inner-sticky-offset',offset+'px')}};
  let pending=false;const schedule=()=>{if(pending)return;pending=true;requestAnimationFrame(()=>{pending=false;update()})};
  const observer=new ResizeObserver(update);observer.observe(topbar);for(const panel of panels){const toolbar=panel.querySelector('.catalog-toolbar');if(toolbar)observer.observe(toolbar)}
  window.addEventListener('scroll',schedule,{passive:true});window.addEventListener('resize',schedule,{passive:true});
  update();
})();
