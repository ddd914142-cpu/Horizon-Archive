"""Check unknown car labels in the actual WebUI without modifying a real garage."""
import json
from pathlib import Path
import re
import subprocess
import tempfile

root = Path(__file__).resolve().parents[2]
web = root / 'WebUI'
locales = {lang: json.loads((web / 'locales' / f'{lang}.json').read_text(encoding='utf-8-sig')) for lang in ('ru', 'en')}
ratings = dict.fromkeys(('speed', 'handling', 'acceleration', 'launch', 'braking', 'offroad'), 5)
car = {'instanceId': 7, 'carId': 123, 'name': 'Неизвестная машина (CarId 123)', 'catalogName': None,
       'make': '', 'year': 0, 'class': 'A', 'performanceIndex': 650, 'ratings': ratings, 'upgrades': []}
initial = {'cars': [], 'owned': [], 'profile': {'instances': [car]}, 'settings': {'language': 'en'},
           'locales': locales, 'customThemes': [], 'backgrounds': []}
bootstrap = '<head><base href="' + web.as_uri() + '/"><script>window.HA_INITIAL=' + json.dumps(initial, ensure_ascii=False).replace('</', '<\\/') + ';window.chrome={webview:{postMessage(){},addEventListener(){}}};</script>'
html = (web / 'index.html').read_text(encoding='utf-8-sig').replace('<head>', bootstrap, 1)
exercise = r'''<script>
try {
 setTab('garage');
 const name='Unknown car (CarId 123)', ru='Неизвестная машина (CarId 123)';
 if(!document.querySelector('#garage-rows').textContent.includes(name))throw Error('English table label');
 showCarDetails(profileInstances[0]);
 if(document.querySelector('#car-dialog-title').textContent!==name)throw Error('English details label');
 detailsDialog.close();
 if(!radarMarkup(profileInstances).includes(name))throw Error('English comparison label');
 currentView='cards';render();
 if(!document.querySelector('#garage-cards').textContent.includes(name))throw Error('English card label');
 HorizonI18n.setLanguage('ru');render();
 if(!document.querySelector('#garage-cards').textContent.includes(ru))throw Error('Russian card label');
 if(profileInstances[0].name!==ru||profileInstances[0].carId!==123||profileInstances[0].instanceId!==7)throw Error('Original instance changed');
 document.body.dataset.unknownCarTest='pass';
} catch(e) { document.body.dataset.unknownCarTest='fail: '+e.message; }
</script>'''
with tempfile.TemporaryDirectory(prefix='ha-unknown-car-') as tmp:
    page = Path(tmp) / 'fixture.html'
    page.write_text(html.replace('</body>', exercise + '</body>'), encoding='utf-8')
    edge = 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
    result = subprocess.run([edge, '--headless', '--disable-gpu', '--no-first-run', '--allow-file-access-from-files',
                             '--user-data-dir=' + str(Path(tmp) / 'profile'), '--dump-dom', page.as_uri()],
                            capture_output=True, text=True, encoding='utf-8', errors='replace', timeout=30, check=True)
    outcome = re.search(r'data-unknown-car-test="([^"]*)"', result.stdout)
    assert outcome and outcome.group(1) == 'pass', outcome.group(1) if outcome else 'Test did not finish'
print('Unknown car: real WebUI table, cards, details, comparison and language change passed.')
