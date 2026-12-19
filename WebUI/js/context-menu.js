(() => {
  const menu = document.createElement('div');
  menu.className = 'context-menu'; menu.setAttribute('role', 'menu'); menu.hidden = true;
  document.body.append(menu);
  function closeMenu() { menu.hidden = true; menu.replaceChildren(); }
  function item(label, action) {
    const button = document.createElement('button'); button.type = 'button'; button.setAttribute('role','menuitem');
    button.textContent = label; button.addEventListener('click', () => { closeMenu(); action(); }); menu.append(button);
  }
  let pendingPaste = null;
  window.horizonContextPaste = value => {
    const request = pendingPaste; pendingPaste = null;
    if (!request) return;
    if (value === null) { window.alert(HorizonI18n.text('context.pasteFailed')); return; }
    if (value === '') return;
    const { field, start, end, original } = request;
    if (!field.isConnected || document.activeElement !== field || field.value !== original || field.readOnly || field.disabled) return;
    field.setSelectionRange(start, end);
    document.execCommand('insertText', false, value);
  };
  document.addEventListener('contextmenu', event => {
    event.preventDefault(); closeMenu();
    const activeDialog=event.target.closest('dialog[open]');
    (activeDialog||document.body).append(menu);
    pendingPaste = null;
    const editable = event.target.closest('input,textarea');
    const textEditable = editable && (editable.tagName === 'TEXTAREA' || ['text','search','url','tel','password'].includes(editable.type));
    const entry = event.target.closest('[data-context-name]');
    if (textEditable && !editable.disabled) {
      editable.focus();
      const start = editable.selectionStart, end = editable.selectionEnd;
      const restoreSelection = () => { editable.focus(); editable.setSelectionRange(start, end); };
      if (editable.selectionStart !== editable.selectionEnd) {
        item(HorizonI18n.text('context.copy'), () => { restoreSelection(); document.execCommand('copy'); });
        if (!editable.readOnly) item(HorizonI18n.text('context.cut'), () => { restoreSelection(); document.execCommand('cut'); });
      }
      if (!editable.readOnly) item(HorizonI18n.text('context.paste'), () => {
        restoreSelection();
        pendingPaste = { field: editable, start, end, original: editable.value };
        window.chrome.webview.postMessage({type:'contextPaste'});
      });
      item(HorizonI18n.text('context.selectAll'), () => { editable.focus(); editable.select(); });
    } else if (entry) {
      const name = entry.dataset.contextName, id = entry.dataset.contextInstance;
      const instance = id && profileInstances.find(x => String(x.instanceId) === id);
      if (instance) item(HorizonI18n.text('context.carDetails'), () => showCarDetails(instance));
      const compare = entry.querySelector('.compare-select');
      if (compare) item(compare.checked ? HorizonI18n.text('context.removeCompare') : HorizonI18n.text('context.addCompare'), () => compare.click());
      const ownedBox = entry.querySelector('.owned');
      if (ownedBox) item(ownedBox.checked ? HorizonI18n.text('context.unmark') : HorizonI18n.text('context.mark'), () => ownedBox.click());
      item(HorizonI18n.text('context.copyName'), () => navigator.clipboard.writeText(instance ? instanceDisplayName(instance) : name).catch(() => window.alert(HorizonI18n.text('context.copyFailed'))));
    } else {
      item(HorizonI18n.text('ui.updateGarage'), () => $('update-garage').click());
      if (currentTab === 'catalog' || currentTab === 'garage') item(HorizonI18n.text('context.resetFilters'), () => {
        const panel = $('panel-' + currentTab);
        panel.querySelectorAll('.toolbar select,.toolbar input[type=search],.toolbar input[type=number]').forEach(control => { control.value = ''; });
        window.HorizonFilterPrefs?.save();
        render();
      });
      item(HorizonI18n.text('ui.settings'), () => $('settings-open').click());
      item(HorizonI18n.text('context.zoomIn'), () => window.chrome.webview.postMessage({type:'settingsZoom',value:Math.min(5,(window.horizonZoomValue || 1) + .1)}));
      item(HorizonI18n.text('context.zoomOut'), () => window.chrome.webview.postMessage({type:'settingsZoom',value:Math.max(.25,(window.horizonZoomValue || 1) - .1)}));
      item(HorizonI18n.text('context.zoomReset'), () => window.chrome.webview.postMessage({type:'settingsZoom',value:1}));
    }
    menu.hidden = false;
    const bounds=activeDialog?.getBoundingClientRect();
    const left=Math.max(4,bounds?.left??0),top=Math.max(4,bounds?.top??0),right=Math.min(window.innerWidth-4,bounds?.right??window.innerWidth),bottom=Math.min(window.innerHeight-4,bounds?.bottom??window.innerHeight);
    menu.style.left = Math.max(left, Math.min(event.clientX, right - menu.offsetWidth)) + 'px';
    menu.style.top = Math.max(top, Math.min(event.clientY, bottom - menu.offsetHeight)) + 'px';
    menu.querySelector('button')?.focus();
  });
  document.addEventListener('click', event => { if (!menu.hidden && !menu.contains(event.target)) closeMenu(); });
  document.addEventListener('keydown', event => { if (event.key === 'Escape' && !menu.hidden) { event.preventDefault(); event.stopPropagation(); closeMenu(); } });
  window.addEventListener('resize', closeMenu);
  document.addEventListener('scroll', closeMenu, true);
})();
