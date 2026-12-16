"""Exercise keyboard shortcuts against the actual UI in an isolated Edge profile."""
import json,subprocess,tempfile
from pathlib import Path
root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-shortcuts-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')}
cars=json.loads((root/'Data/cars.public.json').read_text(encoding='utf-8-sig'))[:30]
initial={'cars':cars,'owned':[],'profile':{'instances':[]},'settings':{'language':'ru','rememberFilters':True,'shortcuts':{'zoomIn':{'code':'KeyI','alt':True}}},'locales':locales,'customThemes':[],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig').replace('<head>','<head><base href="'+web.as_uri()+'/"><script>window.messages=[];window.HA_INITIAL='+json.dumps(initial,ensure_ascii=False).replace('</','<\\/')+';window.chrome={webview:{postMessage(x){window.messages.push(x)},addEventListener(){}}};</script>',1)
exercise='''<script>
try {
 const key=(target,code,extra={})=>target.dispatchEvent(new KeyboardEvent('keydown',{code,key:code,bubbles:true,cancelable:true,...extra}));
 const search=document.getElementById('search');search.value='Abarth';search.dispatchEvent(new Event('input',{bubbles:true}));search.focus();
 key(search,'Digit9',{altKey:true,shiftKey:true});if(search.value!=='Abarth')throw Error('Shortcut triggered while typing');
 search.blur();key(document.body,'Digit9',{altKey:true,shiftKey:true});if(search.value!=='')throw Error('Filter reset shortcut failed');
 const saved=JSON.parse(localStorage.getItem('ha-filter-preferences-v1'));if(saved.catalog.search!=='')throw Error('Reset filters did not persist');
 key(document.body,'KeyI',{altKey:true});if(!messages.some(x=>x.type==='settingsZoom'&&x.value>1))throw Error('Custom zoom shortcut failed');
 key(document.body,'Digit3',{altKey:true,shiftKey:true});if(!document.querySelector('#tab-garage').getAttribute('aria-selected').includes('true'))throw Error('Garage shortcut failed');
 document.body.dataset.shortcutTest='pass';
}catch(e){document.body.dataset.shortcutTest='fail: '+e.message;}
</script>'''
page=tmp/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf-8');edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
r=subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile'),'--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=30,check=True)
assert 'data-shortcut-test="pass"' in r.stdout, __import__('re').search(r'data-shortcut-test="[^"]*"',r.stdout).group(0) if 'data-shortcut-test=' in r.stdout else r.stdout[-1000:]
print('Real UI: typing protection, filter reset and persistence, custom zoom and garage shortcut passed.')

