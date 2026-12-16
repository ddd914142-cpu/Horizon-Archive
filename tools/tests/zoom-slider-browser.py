"""Check actual zoom control synchronization without a user profile."""
import json,subprocess,tempfile
from pathlib import Path
root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-zoom-range-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')}
initial={'cars':[],'owned':[],'profile':{'instances':[]},'settings':{'language':'ru'},'locales':locales,'customThemes':[],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig').replace('<head>','<head><base href="'+web.as_uri()+'/"><script>window.messages=[];window.HA_INITIAL='+json.dumps(initial,ensure_ascii=False)+';window.chrome={webview:{postMessage(x){messages.push(x)},addEventListener(){}}};</script>',1)
exercise='''<script>
try {
 const slider=document.getElementById('settings-zoom'),label=document.getElementById('settings-zoom-value');
 for(const [factor,pct] of [[.25,25],[1,100],[1.13,113],[1.27,127],[5,500]]){horizonZoomChanged(factor);if(slider.value!==String(pct)||label.textContent!==pct+'%')throw Error('Scale mismatch: '+slider.value+'/'+label.textContent)}
 slider.value='113';slider.dispatchEvent(new Event('input',{bubbles:true}));if(!messages.some(x=>x.type==='settingsZoom'&&x.value===1.13))throw Error('Scale input sent wrong value');
 document.getElementById('settings-zoom-reset').click();if(!messages.some(x=>x.type==='settingsZoom'&&x.value===1))throw Error('Reset failed');
 document.body.dataset.zoomTest='pass';
}catch(e){document.body.dataset.zoomTest='fail: '+e.message;}
</script>'''
page=tmp/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf-8');edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
r=subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile'),'--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf8',errors='replace',timeout=30,check=True)
assert 'data-zoom-test="pass"' in r.stdout, __import__('re').search(r'data-zoom-test="[^"]*"',r.stdout).group(0)
print('Zoom slider, label, input and reset agree at 25–500% and non-5% steps.')
