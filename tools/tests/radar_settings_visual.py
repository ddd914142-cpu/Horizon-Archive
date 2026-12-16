"""Capture the real WebUI settings dialog in isolated headless Edge, without user data."""
import json
from pathlib import Path
import subprocess
import sys
import tempfile

root = Path(__file__).resolve().parents[2]
web = root / 'WebUI'
tmp = Path(tempfile.mkdtemp(prefix='ha-radar-settings-'))
locales = {x: json.loads((web / 'locales' / f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru', 'en')}
initial = {'cars': [], 'owned': [], 'profile': {'instances': []}, 'settings': {'language': 'ru'},
           'locales': locales, 'customThemes': [], 'backgrounds': []}
if len(sys.argv) > 2:
    initial['settings']['theme'] = sys.argv[2]
html = (web / 'index.html').read_text(encoding='utf-8-sig')
bootstrap = '<base href="' + web.as_uri() + '/"><script>window.HA_INITIAL=' + json.dumps(initial, ensure_ascii=False).replace('</', '<\\/') + ';window.chrome={webview:{postMessage(){},addEventListener(){}}};</script>'
html = html.replace('<head>', '<head>' + bootstrap, 1)
section = sys.argv[1] if len(sys.argv) > 1 else 'radar'
if section not in ('general', 'radar', 'catalog', 'appearance', 'theme', 'background', 'source', 'data', 'units'): raise SystemExit('Unknown settings section')
if section == 'source': section,scroll='appearance','document.querySelector("[data-appearance-section=background]").click();document.getElementById("background-source").scrollIntoView({block:"center"});'
elif section == 'background': section,scroll='appearance','document.querySelector("[data-appearance-section=background]").click();document.getElementById("background-drop").scrollIntoView({block:"center"});'
elif section == 'theme': section,scroll='appearance','document.querySelector("[data-appearance-section=custom]").click();'
else: scroll = 'document.getElementById("settings-remember-sorting").scrollIntoView({block:"center"});' if section == 'catalog' else 'document.querySelector("[data-appearance-section=layout]").click();document.getElementById("settings-corners").scrollIntoView({block:"center"});' if section == 'appearance' else ''
if section == 'data': scroll += 'window.horizonStorageInfo({path:"C:\\\\Test\\\\HorizonArchive",bytes:5242880,count:3,missing:0});'
html = html.replace('</body>', '<script>document.getElementById("settings-open").click();document.querySelector("[data-settings-section='+section+']").click();'+scroll+'</script></body>')
page = tmp / 'fixture.html'; page.write_text(html, encoding='utf-8')
edge = Path('C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe')
for width, height in ((1400, 900), (850, 700)):
    out = tmp / f'{width}x{height}.png'
    subprocess.run([str(edge), '--headless', '--disable-gpu', '--no-first-run',
        '--user-data-dir=' + str(tmp / f'profile-{width}'), '--allow-file-access-from-files',
        f'--window-size={width},{height}', '--virtual-time-budget=3000', '--screenshot=' + str(out), page.as_uri()],
        check=True, timeout=30, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
    print(out)
