(() => {
  const gallery=document.querySelector('.background-gallery');if(!gallery)return;
  const section=document.createElement('section');section.className='background-examples';
  const title=document.createElement('strong');title.textContent=HorizonI18n.text('background.examples');section.append(title);
  const grid=document.createElement('div');grid.className='background-gallery';section.append(grid);
  const buttons=[],add=document.getElementById('background-add');let busy=false;
  const refresh=()=>buttons.forEach(b=>b.disabled=busy||add.disabled);
  for(const [kind,key] of [['image','background.exampleImage'],['video','background.exampleVideo']]){
    const button=document.createElement('button');button.type='button';button.className='background-card-select';button.dataset.example=kind;
    const image=document.createElement('img');image.className='background-card-image';image.src='assets/example-background.jpg';image.alt='';image.loading='lazy';
    const name=document.createElement('strong');name.textContent=HorizonI18n.text(key);button.append(image,name);
    button.addEventListener('click',()=>{if(busy||add.disabled)return;busy=true;refresh();window.chrome.webview.postMessage({type:'settingsImportExampleBackground',value:kind})});buttons.push(button);grid.append(button);
  }
  gallery.after(section);
  const previous=window.horizonExampleBackgroundImported;window.horizonExampleBackgroundImported=id=>{busy=false;previous?.(id);refresh()};
  const previousError=window.horizonSettingsError;window.horizonSettingsError=message=>{busy=false;previousError?.(message);refresh()};
  new MutationObserver(refresh).observe(add,{attributes:true,attributeFilter:['disabled']});refresh();
})();
