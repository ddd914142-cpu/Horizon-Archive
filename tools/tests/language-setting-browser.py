"""Exercise settings against the real DOM with an isolated, stubbed host."""
import json
from pathlib import Path
import subprocess
import tempfile

root = Path(__file__).resolve().parents[2]
web = root / 'WebUI'
locales = {lang: json.loads((web / 'locales' / f'{lang}.json').read_text(encoding='utf-8-sig')) for lang in ('ru', 'en')}
locales['de'] = {'settings.title': 'Einstellungen'}
initial = {'cars': [], 'owned': [], 'profile': {'instances': []}, 'settings': {'language': 'en', 'startupTab': 'garage'}, 'appInfo': {'dataDirectory': 'C:\\Data'}, 'locales': locales, 'customThemes': [], 'backgrounds': []}
bootstrap = '<head><base href="' + web.as_uri() + '/"><script>window.HA_INITIAL=' + json.dumps(initial, ensure_ascii=False).replace('</', '<\\/') + ';window.testMessages=[];window.chrome={webview:{postMessage(m){testMessages.push(m)},addEventListener(){}}};</script>'
html = (web / 'index.html').read_text(encoding='utf-8-sig').replace('<head>', bootstrap, 1)
exercise = r'''<script>
try {
 const q=id=>document.getElementById(id), change=(id,value)=>{const el=q(id);el.value=value;el.dispatchEvent(new Event('change',{bubbles:true}))}, toggle=(id,value)=>{const el=q(id);el.checked=value;el.dispatchEvent(new Event('change',{bubbles:true}))}, sent=type=>{if(testMessages.at(-1)?.type!==type)throw Error('Missing '+type)}, fail=()=>window.horizonSettingsError('test');
 if(![...q('settings-language').options].some(o=>o.value==='de')||q('settings-language').value!=='en'||document.documentElement.lang!=='en')throw Error('Languages missing');
 const speed=document.querySelector('[data-unit=speed] option[value="km/h"]'),power=document.querySelector('[data-unit=power] option[value=PS]');if(speed.textContent!=='km/h'||power.textContent!=='PS')throw Error('English unit labels incorrect');HorizonI18n.setLanguage('ru');HorizonI18n.apply(document.querySelector('[data-settings-panel=units]'));if(speed.textContent!=='км/ч'||power.textContent!=='л.с.')throw Error('Russian unit labels incorrect');HorizonI18n.setLanguage('en');HorizonI18n.apply(document.querySelector('[data-settings-panel=units]'));
 change('settings-language','de');sent('settingsLanguage');fail();if(q('settings-language').value!=='en')throw Error('Language rollback');q('settings-language-template').click();sent('settingsExportLanguageTemplate');
 q('settings-language-import').click();sent('settingsImportLanguage');
 for(const [id,type] of [['settings-export-file','settingsExportSettings'],['settings-import-file','settingsImportSettings'],['storage-refresh','settingsStorageInfo'],['storage-open','settingsOpenDataDirectory']]){q(id).click();sent(type)}
 window.horizonStorageInfo({path:'C:\\Data',bytes:1048576,count:2,missing:1});if(q('storage-path').textContent!=='C:\\Data')throw Error('Storage path');
 for(const [id,type,callback] of [['settings-remember-filters','settingsRememberFilters','horizonRememberFiltersSaved'],['settings-remember-sorting','settingsRememberSorting','horizonRememberSortingSaved'],['settings-remember-scroll','settingsRememberScroll','horizonRememberScrollSaved']]){toggle(id,true);sent(type);fail();if(q(id).checked)throw Error(id+' rollback');window[callback](true);if(!q(id).checked)throw Error(id+' commit')}
 for(const [id,value,type,callback] of [['settings-density','compact','settingsDensity','horizonDensitySaved'],['settings-text-size','large','settingsTextSize','horizonTextSizeSaved'],['settings-corners','large','settingsCornerStyle','horizonCornerStyleSaved']]){change(id,value);sent(type);fail();if(q(id).value!=='standard')throw Error(id+' rollback');window[callback](value);if(q(id).value!==value)throw Error(id+' commit')}
 toggle('settings-animations',false);sent('settingsInterfaceAnimations');fail();if(!q('settings-animations').checked)throw Error('Animation rollback');window.horizonInterfaceAnimationsSaved(false);if(q('settings-animations').checked)throw Error('Animation commit');
 change('settings-length-unit','in');sent('settingsLengthUnit');fail();if(q('settings-length-unit').value!=='original')throw Error('Units rollback');window.horizonLengthUnitSaved('in');if(window.horizonLengthUnit!=='in')throw Error('Units commit');
 toggle('settings-radar-scale',false);sent('settingsRadarOption');if(testMessages.at(-1).section!=='scale')throw Error('Radar option');fail();if(!q('settings-radar-scale').checked)throw Error('Radar rollback');window.horizonRadarOptionSaved('scale',false);
 q('settings-radar-opacity').value='20';q('settings-radar-width').value='3';change('settings-radar-fill','never');sent('settingsRadarStyle');if(testMessages.at(-1).opacity!==.2)throw Error('Radar opacity');fail();if(q('settings-radar-fill').value!=='auto')throw Error('Radar style rollback');window.horizonRadarStyleSaved({fill:'always',opacity:.25,width:4});if(q('settings-radar-fill').value!=='always')throw Error('Radar commit');
 toggle('settings-radar-best',false);sent('settingsRadarOption');window.horizonRadarOptionSaved('best',false);if(window.horizonRadarOptions.best!==false)throw Error('Radar best commit');
 change('settings-garage-view','cards');sent('settingsDefaultView');fail();if(q('settings-garage-view').value!=='table')throw Error('View rollback');window.horizonDefaultViewSaved('garage','cards');if(q('settings-garage-view').value!=='cards')throw Error('View commit');
 toggle('settings-remember-views',true);sent('settingsRememberViews');fail();if(q('settings-remember-views').checked)throw Error('Remember views rollback');window.horizonRememberViewsSaved(true);if(!window.horizonRememberViews)throw Error('Remember views commit');
 toggle('settings-show-liveries',false);sent('settingsShowImages');window.horizonImageOptionSaved('liveries',false);toggle('settings-show-liveries',true);fail();if(q('settings-show-liveries').checked)throw Error('Images rollback');
 window.horizonShortcutsSaved({closeDialog:{code:'Escape',ctrl:false,alt:false,shift:false,meta:false}});
 const inner=document.createElement('dialog'),outer=document.createElement('dialog');inner.innerHTML='<button>inner</button>';outer.innerHTML='<button>outer</button>';document.body.append(inner,outer);outer.showModal();inner.showModal();inner.querySelector('button').focus();
 inner.querySelector('button').dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',code:'Escape',bubbles:true,cancelable:true}));if(inner.open||!outer.open)throw Error('Shortcut closed wrong nested dialog');
 outer.querySelector('button').focus();outer.querySelector('button').dispatchEvent(new KeyboardEvent('keydown',{key:'Escape',code:'Escape',bubbles:true,cancelable:true}));if(outer.open)throw Error('Outer dialog did not close');inner.remove();outer.remove();
 document.body.dataset.languageSettingsTest='pass';
} catch(e) { document.body.dataset.languageSettingsTest='fail: '+e.message; }
</script>'''
with tempfile.TemporaryDirectory(prefix='ha-language-settings-') as tmp:
    page = Path(tmp) / 'fixture.html'
    page.write_text(html.replace('</body>', exercise + '</body>'), encoding='utf-8')
    edge = 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
    result = subprocess.run([edge, '--headless', '--disable-gpu', '--no-first-run', '--allow-file-access-from-files', '--user-data-dir=' + str(Path(tmp) / 'profile'), '--dump-dom', page.as_uri()], capture_output=True, text=True, encoding='utf-8', errors='replace', timeout=30, check=True)
    import re
    outcome = re.search(r'data-language-settings-test="([^"]*)"', result.stdout)
    assert outcome and outcome.group(1) == 'pass', outcome.group(1) if outcome else 'Test did not finish'
print('Language and settings: real DOM, host messages, commit and rollback passed.')
