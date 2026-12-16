"""Exercise reference selection and restoration with the actual WebUI in isolated Edge."""
import json
from pathlib import Path
import subprocess
import tempfile

root = Path(__file__).resolve().parents[2]; web = root / 'WebUI'
tmp = Path(tempfile.mkdtemp(prefix='ha-reference-'))
locales = {x: json.loads((web / 'locales' / f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru', 'en')}
ratings = {'speed': 5, 'handling': 5, 'acceleration': 5, 'launch': 5, 'braking': 5, 'offroad': 5}
cars = [{'instanceId': i, 'carId': 7, 'name': 'Same model', 'class': 'B', 'performanceIndex': 500, 'ratings': ratings} for i in (1, 2, 3)]
initial = {'cars': [], 'owned': [], 'profile': {'instances': cars}, 'settings': {'language': 'en', 'radarRememberReference': True}, 'locales': locales, 'customThemes': [], 'backgrounds': []}
html = (web / 'index.html').read_text(encoding='utf-8-sig')
html = html.replace('<head>', '<head><base href="' + web.as_uri() + '/"><script>window.HA_INITIAL=' + json.dumps(initial).replace('</', '<\\/') + ';window.chrome={webview:{postMessage(){},addEventListener(){}}};</script>', 1)
exercise = '''<script>
try {
 compareIds.add('1');compareIds.add('2');updateCompareButton();document.getElementById('compare-open').click();
 let select=document.getElementById('reference-car');select.value='1';select.dispatchEvent(new Event('change',{bubbles:true}));
 document.getElementById('compare-close').click();compareIds.delete('1');compareIds.add('3');updateCompareButton();document.getElementById('compare-open').click();
 select=document.getElementById('reference-car');if(select.value!=='0'||!document.querySelector('.rating-row.is-reference'))throw Error('reference not restored');
 document.getElementById('compare-close').click();compareIds.delete('2');compareIds.add('1');updateCompareButton();document.getElementById('compare-open').click();
 if(document.getElementById('reference-car').value!=='')throw Error('absent reference selected');
 document.body.dataset.referenceTest='pass';
} catch(e) { document.body.dataset.referenceTest='fail: '+e.message; }
</script>'''
page = tmp / 'fixture.html'; page.write_text(html.replace('</body>', exercise + '</body>'), encoding='utf-8')
edge = 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
result = subprocess.run([edge, '--headless', '--disable-gpu', '--no-first-run', '--allow-file-access-from-files', '--user-data-dir=' + str(tmp / 'profile'), '--dump-dom', page.as_uri()], capture_output=True, text=True, encoding='utf-8', errors='replace', timeout=30, check=True)
assert 'data-reference-test="pass"' in result.stdout, result.stdout[-3000:]
restart_exercise = '''<script>
try {
 compareIds.add('1');compareIds.add('2');updateCompareButton();document.getElementById('compare-open').click();
 const select=document.getElementById('reference-car');
 if(select.value!=='1'||!document.querySelector('.rating-row.is-reference'))throw Error('reference not restored after browser restart');
 document.body.dataset.referenceRestart='pass';
} catch(e) { document.body.dataset.referenceRestart='fail: '+e.message; }
</script>'''
page.write_text(html.replace('</body>', restart_exercise + '</body>'), encoding='utf-8')
result = subprocess.run([edge, '--headless', '--disable-gpu', '--no-first-run', '--allow-file-access-from-files', '--user-data-dir=' + str(tmp / 'profile'), '--dump-dom', page.as_uri()], capture_output=True, text=True, encoding='utf-8', errors='replace', timeout=30, check=True)
assert 'data-reference-restart="pass"' in result.stdout, result.stdout[-3000:]
restore_initial = {**initial, 'pendingUi': {'digest': 'test', 'preferences': {'version': 1, 'radarReference': ['3', '7']}}}
restore_html = (web / 'index.html').read_text(encoding='utf-8-sig').replace('<head>', '<head><base href="' + web.as_uri() + '/"><script>window.HA_INITIAL=' + json.dumps(restore_initial).replace('</', '<\\/') + ';window.chrome={webview:{postMessage(){},addEventListener(){}}};</script>', 1)
restore_exercise = restart_exercise.replace("compareIds.add('1');compareIds.add('2');", "compareIds.add('2');compareIds.add('3');")
page.write_text(restore_html.replace('</body>', restore_exercise + '</body>'), encoding='utf-8')
result = subprocess.run([edge, '--headless', '--disable-gpu', '--no-first-run', '--allow-file-access-from-files', '--user-data-dir=' + str(tmp / 'profile'), '--dump-dom', page.as_uri()], capture_output=True, text=True, encoding='utf-8', errors='replace', timeout=30, check=True)
assert 'data-reference-restart="pass"' in result.stdout, result.stdout[-3000:]
print('Reference identity, dialog restoration, browser restart and backup startup: passed.')
