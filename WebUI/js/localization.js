// Locale resources are injected by the host from the same embedded and optional user JSON files used by C#.
// Rendering callers must use textContent or escape returned text when building HTML.
const HorizonI18n = (() => {
  const catalogs = window.HA_INITIAL?.locales || {};
  let language = 'ru';
  const normalize = value => { const name=String(value || '').toLowerCase(), base=name.split('-')[0]; return Object.keys(catalogs).find(key=>key.toLowerCase()===name) || Object.keys(catalogs).find(key=>key.toLowerCase()===base) || 'en'; };
  language = normalize(window.HA_INITIAL?.settings?.language || 'ru');
  if(typeof document !== "undefined" && document.documentElement) document.documentElement.lang = language;
  function resolve(key, locale, count) {
    const entry = catalogs[locale]?.[key];
    if (typeof entry === 'string') return entry;
    if (entry && typeof entry === 'object' && typeof count === 'number' && Number.isFinite(count)) {
      const form = new Intl.PluralRules(locale).select(count);
      return typeof entry[form] === 'string' ? entry[form] : typeof entry.other === 'string' ? entry.other : undefined;
    }
  }
  function text(key, args = {}, count) {
    const template = resolve(key, language, count) ?? resolve(key, 'en', count);
    if (template === undefined) return key;
    return template.replace(/\{([A-Za-z][A-Za-z0-9_]*)\}/g, (match, name) => {
      const value = name === 'count' && count !== undefined ? count : args[name];
      return value === undefined || value === null ? match : typeof value === 'number' ? new Intl.NumberFormat(language).format(value) : String(value);
    });
  }
  function label(domain, raw) {
    const original = String(raw ?? '');
    const key = domain + '.' + original.toLowerCase().replace(/[^a-z0-9]+/g, '_').replace(/^_+|_+$/g, '');
    const result = text(key);
    return result === key ? original : result;
  }
  function apply(root) {
    const elements = [root, ...root.querySelectorAll('[data-i18n],[data-i18n-title],[data-i18n-aria-label],[data-i18n-placeholder]')];
    for (const element of elements) {
      if (!element?.getAttribute) continue;
      for (const [data, target] of [['data-i18n',null],['data-i18n-title','title'],['data-i18n-aria-label','aria-label'],['data-i18n-placeholder','placeholder']]) {
        const key = element.getAttribute(data); if (!key) continue;
        // Preserve the original UI if a resource is absent, rather than replacing it with a key.
        if (resolve(key, language) === undefined && resolve(key, 'en') === undefined) continue;
        if (target) element.setAttribute(target, text(key)); else element.textContent = text(key);
      }
    }
  }
  return { text, label, apply, get language(){return language}, setLanguage(value){language=normalize(value);if(typeof document !== "undefined" && document.documentElement) document.documentElement.lang=language} };
})();
