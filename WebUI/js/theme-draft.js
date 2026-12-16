// A reversible draft for semantic color edits; storage and UI are intentionally separate.
const HorizonThemeDraft = (() => {
  function create(themes, preset='horizon', initial={}, preserved={}) {
    if (!themes || !themes.presets.includes(preset)) throw new Error('Unknown theme preset');
    const known = new Map(themes.tokens.map(token => [token.id, token]));
    const clone = obj => Object.assign(Object.create(null), obj);
    if(!preserved||typeof preserved!=='object'||Array.isArray(preserved)||Object.entries(preserved).some(([id,value])=>known.has(id)||typeof value!=='string'))throw new Error('Invalid preserved theme tokens');
    let current = clone(initial), extra = clone(preserved), past = [], future = [];
    themes.resolve(preset,current);
    const same=(a,b)=>{const aKeys=Object.keys(a),bKeys=Object.keys(b);return aKeys.length===bKeys.length&&aKeys.every(key=>Object.hasOwn(b,key)&&a[key]===b[key])};
    const state=()=>({current:clone(current),extra:clone(extra)});
    function commit(next,nextExtra=extra) {
      themes.resolve(preset,next); // validate first: rejected changes leave draft and history untouched
      if(same(current,next)&&same(extra,nextExtra))return false;
      past.push(state());if(past.length>100)past.shift();
      current=clone(next);extra=clone(nextExtra);future=[];return true;
    }
    function set(id,value){if(!known.has(id))throw new Error('Unknown theme token: '+id);const next=clone(current);next[id]=value;return commit(next)}
    function resetToken(id){if(!known.has(id))throw new Error('Unknown theme token: '+id);const next=clone(current);delete next[id];return commit(next)}
    function resetCategory(category){if(!themes.tokens.some(token=>token.category===category))throw new Error('Unknown theme category: '+category);const next=clone(current);for(const token of themes.tokens)if(token.category===category)delete next[token.id];return commit(next)}
    function resetAll(){return commit(Object.create(null),Object.create(null))}
    function undo(){if(!past.length)return false;future.push(state());const previous=past.pop();current=previous.current;extra=previous.extra;return true}
    function redo(){if(!future.length)return false;past.push(state());const next=future.pop();current=next.current;extra=next.extra;return true}
    function snapshot(){return {preset,overrides:{...current},preserved:{...extra},values:{...themes.resolve(preset,current)},canUndo:past.length>0,canRedo:future.length>0}}
    return Object.freeze({set,resetToken,resetCategory,resetAll,undo,redo,snapshot});
  }
  return Object.freeze({create});
})();
if(typeof module!=='undefined'&&module.exports)module.exports=HorizonThemeDraft;
