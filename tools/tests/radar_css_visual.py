"""Exercise actual browser CSS for contour fill, density and highlighting."""
from pathlib import Path
import subprocess
import tempfile

root = Path(__file__).resolve().parents[2]
tmp = Path(tempfile.mkdtemp(prefix='ha-radar-css-'))
css = (root / 'WebUI/styles/features.css').as_uri()
page = tmp / 'test.html'
page.write_text('''<!doctype html><link rel="stylesheet" href="''' + css + '''"><svg class="radar-chart" style="--radar-fill-opacity:.25;--radar-line-width:4px"><polygon class="radar-series"/></svg><p id="result">pending</p><script>
const chart=document.querySelector('svg'),line=document.querySelector('polygon'),values=[];
function sample(classes){chart.setAttribute('class','radar-chart '+classes);values.push(getComputedStyle(line).fillOpacity)}
sample('radar-fill-auto');sample('radar-fill-auto many-series');sample('radar-fill-always many-series');sample('radar-fill-never');
line.classList.add('is-active');sample('radar-fill-never is-highlighting');values.push(getComputedStyle(line).strokeWidth);
document.getElementById('result').textContent=values.join(',');
</script>''', encoding='utf-8')
edge = 'C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
result = subprocess.run([edge, '--headless', '--disable-gpu', '--no-first-run', '--allow-file-access-from-files',
    '--user-data-dir=' + str(tmp / 'profile'), '--dump-dom', page.as_uri()], capture_output=True, text=True, timeout=30, check=True)
assert '<p id="result">0.25,0,0.25,0,0.25,6px</p>' in result.stdout, result.stdout
print('Browser computed styles: auto/always/never, density and highlight passed.')
