// Searchable, translated views of semantic theme tokens; values remain data.
const HorizonThemeCatalog = (() => {
  function list(themes, i18n, preset, overrides={}, query='') {
    const defaults=themes.resolve(preset),values=themes.resolve(preset,overrides);
    const normalize=value=>String(value??'').normalize('NFKC').toLocaleLowerCase(i18n.language);
    const needle=normalize(query).trim();
    return themes.tokens.map(token=>({
      ...token,
      name:i18n.text('theme.token.'+token.id+'.name'),
      description:i18n.text('theme.token.'+token.id+'.description'),
      categoryName:i18n.text('theme.category.'+token.category),
      currentValue:values[token.id], standardValue:defaults[token.id],
      override:Object.hasOwn(overrides,token.id)?overrides[token.id]:null
    })).filter(token=>!needle||[token.id,token.css,token.name,token.description,token.categoryName].some(value=>normalize(value).includes(needle)));
  }
  return Object.freeze({list});
})();
if(typeof module!=='undefined'&&module.exports)module.exports=HorizonThemeCatalog;
