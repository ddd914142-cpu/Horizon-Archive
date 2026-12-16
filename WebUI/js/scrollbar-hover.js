(() => {
  const root=document.documentElement;
  window.addEventListener('pointermove',event=>{
    if(event.pointerType==='touch')return;
    root.classList.toggle('scrollbar-near',event.clientX>=root.clientWidth-24);
  },{passive:true});
  window.addEventListener('blur',()=>root.classList.remove('scrollbar-near'));
})();
