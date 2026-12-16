"""Verify the existing background layer remains fixed during page scrolling."""
import json,subprocess,tempfile,re
from pathlib import Path
root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-background-fixed-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')};cars=json.loads((root/'Data/cars.public.json').read_text(encoding='utf-8-sig'))
initial={'cars':cars,'owned':[],'profile':{'instances':[]},'settings':{'language':'ru'},'locales':locales,'customThemes':[],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig').replace('<head>','<head><base href="'+web.as_uri()+'/"><script>window.HA_INITIAL='+json.dumps(initial,ensure_ascii=False).replace('</','<\\/')+';window.chrome={webview:{postMessage(){},addEventListener(){}}};</script>',1)
exercise='''<script>
try {
 const layer=document.getElementById('app-background');layer.hidden=false;
 const start=layer.getBoundingClientRect().top;window.scrollTo(0,600);
 if(window.scrollY<100)throw Error('Fixture did not scroll');
 if(getComputedStyle(layer).position!=='fixed'||Math.abs(layer.getBoundingClientRect().top-start)>.1)throw Error('Background moved with content');
 document.body.dataset.backgroundFixed='pass';
}catch(e){document.body.dataset.backgroundFixed='fail: '+e.message;}
</script>'''
page=tmp/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf8');edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
r=subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile'),'--window-size=1200,700','--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf8',errors='replace',timeout=30,check=True)
assert 'data-background-fixed="pass"' in r.stdout, re.search(r'data-background-fixed="[^"]*"',r.stdout).group(0)
print('Background stayed fixed while full catalog scrolled.')
