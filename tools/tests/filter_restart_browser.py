"""Check independent saved filters across two isolated Edge processes."""
import json
from pathlib import Path
import subprocess
import tempfile

root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-filter-restart-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')}
initial={'cars':[],'owned':[],'profile':{'instances':[]},'settings':{'language':'ru','rememberFilters':True,'rememberSorting':True},'locales':locales,'customThemes':[],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig')
html=html.replace('<head>','<head><base href="'+web.as_uri()+'/"><script>window.HA_INITIAL='+json.dumps(initial,ensure_ascii=False).replace('</','<\\/')+';window.chrome={webview:{postMessage(){},addEventListener(){}}};</script>',1)
exercise='''<script>
try {const a=document.getElementById('search'),b=document.getElementById('garage-search'),c=document.getElementById('garage-filter');
if(location.search==='?write'){a.value='Toyota';a.dispatchEvent(new Event('input',{bubbles:true}));b.value='Mazda';b.dispatchEvent(new Event('input',{bubbles:true}));c.value='missing';c.dispatchEvent(new Event('change',{bubbles:true}));document.querySelector('#panel-catalog th[data-key=year]').click();document.querySelector('#panel-catalog th[data-key=year]').click();setTab('garage');document.querySelector('#panel-garage th[data-key=pi]').click();}
else {if(a.value!=='Toyota'||b.value!=='Mazda'||c.value!=='missing')throw Error('filters not restored: '+a.value+'/'+b.value+'/'+c.value);if(sortKey!=='year'||sortAsc!==false)throw Error('catalog sort');setTab('garage');if(sortKey!=='pi'||sortAsc!==true)throw Error('garage sort');}
document.body.dataset.filterTest='pass';}catch(e){document.body.dataset.filterTest='fail: '+e.message;}</script>'''
page=tmp/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf-8')
edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
for phase in ('write','read'):
    result=subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile'),'--dump-dom',page.as_uri()+'?'+phase],capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=30,check=True)
    assert 'data-filter-test="pass"' in result.stdout, result.stdout[-3000:]
print('Filters restored across separate browser runs: passed.')
