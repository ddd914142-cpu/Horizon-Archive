"""Check visible settings sections for leftover Russian text in the English UI."""
import json,subprocess,tempfile,re,html as html_lib
from pathlib import Path
root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-settings-en-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')}
initial={'cars':[],'owned':[],'profile':{'instances':[]},'settings':{'language':'en'},'locales':locales,'customThemes':[],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig').replace('<head>','<head><base href="'+web.as_uri()+'/"><script>window.HA_INITIAL='+json.dumps(initial)+';window.chrome={webview:{postMessage(){},addEventListener(){}}};</script>',1)
exercise='''<script>
try {
 const found=new Set();function scan(){const w=document.createTreeWalker(document.body,NodeFilter.SHOW_TEXT);while(w.nextNode()){const n=w.currentNode,p=n.parentElement;if(p&&p.getClientRects().length&&/[А-Яа-яЁё]/.test(n.textContent))found.add(n.textContent.trim())}}
 document.querySelector('#settings-open').click();for(const b of document.querySelectorAll('[data-settings-section]')){b.click();scan();if(b.dataset.settingsSection==='appearance')for(const s of document.querySelectorAll('[data-appearance-section]')){s.click();scan()}}
 document.body.dataset.cyrillic=JSON.stringify([...found]);
}catch(e){document.body.dataset.cyrillic=JSON.stringify(['ERROR:'+e.message])}
</script>'''
page=tmp/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf8');edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
r=subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile'),'--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf8',errors='replace',timeout=30,check=True)
m=re.search(r'data-cyrillic="([^"]*)"',r.stdout);assert m,'Audit did not run';found=json.loads(html_lib.unescape(m.group(1)));assert not found,found
print('English settings: no visible Russian text in sections or appearance subsections.')
