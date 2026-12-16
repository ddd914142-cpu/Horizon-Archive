// Keyboard bindings use physical codes so a shortcut remains reachable when the
// user switches between Russian and English keyboard layouts. This module does
// not register listeners or suppress WebView2 defaults.
const HorizonShortcuts = (() => {
  const allowedCode = /^(?:Key[A-Z]|Digit[0-9]|Numpad[0-9]|F(?:[1-9]|1[0-2])|Escape|Space|Arrow(?:Up|Down|Left|Right))$/;
  const reservedCtrl = new Set(['Digit0','Numpad0','Equal','Minus','NumpadAdd','NumpadSubtract','KeyW','KeyT','KeyN','KeyL','KeyR','KeyP','KeyS','KeyC','KeyV','KeyX','KeyA','KeyZ','KeyY','KeyF']);
  function normalize(value) {
    if (!value || typeof value !== 'object' || Array.isArray(value)) return null;
    const {code,ctrl=false,alt=false,shift=false,meta=false} = value;
    if (typeof code !== 'string' || !allowedCode.test(code) || [ctrl,alt,shift,meta].some(x => typeof x !== 'boolean')) return null;
    // Ctrl+Alt can be AltGr; Windows-key chords belong to the operating system.
    if (meta || (ctrl && alt) || (!ctrl && !alt && !/^F(?:[1-9]|1[0-2])$/.test(code) && code !== 'Escape')) return null;
    if (ctrl && reservedCtrl.has(code)) return null;
    return {code,ctrl,alt,shift,meta};
  }
  function signature(binding) {
    const b=normalize(binding);
    return b ? `${+b.ctrl}${+b.alt}${+b.shift}${+b.meta}:${b.code}` : null;
  }
  function conflicts(bindings) {
    const seen=new Map(), result=[];
    for (const [action,binding] of Object.entries(bindings)) {
      if (binding === null) continue;
      const key=signature(binding);
      if (!key) { result.push({action,reason:'invalid'}); continue; }
      if (seen.has(key)) result.push({action,reason:'duplicate',other:seen.get(key)});
      else seen.set(key,action);
    }
    return result;
  }
  function fromEvent(event) {
    if (!event || event.defaultPrevented || event.isComposing || event.repeat || event.getModifierState?.('AltGraph')) return null;
    const target=event.target;
    if (target?.isContentEditable || target?.closest?.('input,textarea,select,[contenteditable]:not([contenteditable="false"])')) return null;
    return normalize({code:event.code,ctrl:!!event.ctrlKey,alt:!!event.altKey,shift:!!event.shiftKey,meta:!!event.metaKey});
  }
  // Dispatch is deliberately injected: callers determine whether an action is
  // available in the active tab/dialog and return true only when it ran.
  function createDispatcher(getBindings, run) {
    if (typeof getBindings !== 'function' || typeof run !== 'function') throw new TypeError('Expected shortcut callbacks');
    return event => {
      const pressed=signature(fromEvent(event));
      if (!pressed) return false;
      const bindings=getBindings();
      if (!bindings || typeof bindings !== 'object') return false;
      const matches=Object.keys(bindings).filter(key=>signature(bindings[key])===pressed);
      // Only ambiguous combinations are disabled; a bad imported binding must
      // not prevent unrelated shortcuts from working.
      if (matches.length!==1 || run(matches[0],event)!==true) return false;
      event.preventDefault();
      return true;
    };
  }
  return Object.freeze({normalize,signature,conflicts,fromEvent,createDispatcher});
})();
if (typeof module !== 'undefined' && module.exports) module.exports=HorizonShortcuts;
