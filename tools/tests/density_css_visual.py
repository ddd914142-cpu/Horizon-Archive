"""Check real browser computed spacing for all density presets."""
from pathlib import Path
import subprocess
import tempfile

root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-density-css-'))
links=''.join('<link rel="stylesheet" href="'+(web/'styles'/x).as_uri()+'">' for x in ('base.css','components.css','settings.css','themes.css','density.css'))
html='''<!doctype html>'''+links+'''<table class="table-wrap"><tbody><tr><td>car</td></tr></tbody></table><div class="garage-card">card</div><div class="stat">stat</div><dialog class="settings-dialog" open>settings</dialog><img class="car-preview"><button class="btn">Button</button><div class="progress-fill"></div><p id="result">pending</p><script>
const out=[];for(const density of ['compact','standard','spacious']){document.documentElement.dataset.density=density;out.push(getComputedStyle(document.querySelector('td')).paddingTop+':'+getComputedStyle(document.querySelector('.garage-card')).paddingTop)}document.getElementById('result').textContent=out.join(',');
const corners=[];for(const style of ['small','standard','large']){document.documentElement.dataset.cornerStyle=style;corners.push(getComputedStyle(document.querySelector('.btn')).borderRadius)}document.body.dataset.corners=corners.join(',');
document.documentElement.classList.add('no-interface-animations');document.body.dataset.transition=getComputedStyle(document.querySelector('.progress-fill')).transitionDuration;
document.documentElement.classList.add('theme-enabled');document.documentElement.style.setProperty('--theme-panel','#123456');document.documentElement.style.setProperty('--theme-panel-border','#010203');document.documentElement.style.setProperty('--theme-modal','#abcdef');document.documentElement.style.setProperty('--theme-card-preview','#ab12cd');document.documentElement.style.setProperty('--car-preview-bg','var(--theme-card-preview,#ffffff)');document.body.dataset.theme=[getComputedStyle(document.querySelector('.stat')).backgroundColor,getComputedStyle(document.querySelector('.settings-dialog')).backgroundColor,getComputedStyle(document.querySelector('.car-preview')).backgroundColor].join('|');
</script>'''
page=tmp/'fixture.html';page.write_text(html,encoding='utf-8')
edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
r=subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile'),'--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=30,check=True)
assert '<p id="result">4px:9px,7px:13px,12px:19px</p>' in r.stdout,r.stdout[-1000:]
assert 'data-corners="4px,8px,12px"' in r.stdout and 'data-transition="0s"' in r.stdout,r.stdout[-1000:]
assert 'data-theme="rgb(18, 52, 86)|rgb(171, 205, 239)|rgb(171, 18, 205)"' in r.stdout,r.stdout[-1000:]
print('Computed spacing in three density modes: passed.')
