const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const root = path.resolve(__dirname, '../..');
const read = file => fs.readFileSync(path.join(root, file), 'utf8');
const locales = { en: JSON.parse(read('WebUI/locales/en.json')), ru: JSON.parse(read('WebUI/locales/ru.json')) };
const sandbox = { window: { HA_INITIAL: { locales } }, Intl, Number, String, Object };
vm.createContext(sandbox);
vm.runInContext(read('WebUI/js/localization.js') + ';globalThis.i18n=HorizonI18n;', sandbox);
const i18n = sandbox.i18n;
for (const [count, expected] of [[0,'0 машин'],[1,'1 машина'],[2,'2 машины'],[5,'5 машин'],[11,'11 машин'],[21,'21 машина']])
  assert.equal(i18n.text('common.carCount', {}, count), expected);
i18n.setLanguage('en');
assert.equal(i18n.text('common.carCount', {}, -1), '-1 car');
assert.equal(i18n.text('common.carCount', {}, 2), '2 cars');
assert.equal(i18n.text('settings.title'), 'Settings');
i18n.setLanguage('ru');
delete locales.ru['common.numberExample'];
assert.equal(i18n.text('common.numberExample', {value:1.5}), 'Value: 1,5');
assert.equal(i18n.text('settings.recoveredBackup', {path:'<img onerror=alert(1)>'}).includes('<img'), true);
const element = { textContent:'original', getAttribute: name => name === 'data-i18n' ? 'settings.title' : null, querySelectorAll: () => [] };
i18n.apply(element);
assert.equal(element.textContent, 'Настройки');
const unknown = { textContent:'preserved', getAttribute: name => name === 'data-i18n' ? 'missing.key' : null, querySelectorAll: () => [] };
i18n.apply(unknown);
assert.equal(unknown.textContent, 'preserved');
assert.equal(i18n.text('missing.key'), 'missing.key');
console.log('Localization: plural forms, fallback, formatting, interpolation and text-only DOM application passed.');

// Every catalogue type has a translation; unknown future values retain their source spelling.
const cars = JSON.parse(read('Data/cars.public.json'));
for (const value of new Set(cars.map(car => car.type).filter(Boolean))) {
  const key = 'carType.' + value.toLowerCase().replace(/[^a-z0-9]+/g, '_').replace(/^_+|_+$/g, '');
  assert.ok(Object.hasOwn(locales.ru,key), `Missing Russian type: ${value}`);
}
assert.equal(i18n.label('carType', 'Future Type'), 'Future Type');
assert.equal(i18n.label('acquisition', 'Wheelspin'), 'Колесо удачи');
i18n.setLanguage('en');
assert.equal(i18n.label('carType', 'Rally Monsters'), 'Rally Monsters');
assert.equal(i18n.label('acquisition', 'Wheelspin'), 'Wheelspin');
console.log('Catalogue type and acquisition translations: passed.');
