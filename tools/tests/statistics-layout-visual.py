"""Capture real statistics page at wide and narrow sizes in isolated Edge."""
import json,subprocess,tempfile
from pathlib import Path
root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-stats-layout-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')}
cars=json.loads((root/'Data/cars.public.json').read_text(encoding='utf-8-sig'))
initial={'cars':cars,'owned':[],'profile':{'instances':[]},'settings':{'language':'ru','theme':'horizon'},'locales':locales,'customThemes':[],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig').replace('<head>','<head><base href="'+web.as_uri()+'/"><script>window.HA_INITIAL='+json.dumps(initial,ensure_ascii=False).replace('</','<\\/')+';window.chrome={webview:{postMessage(){},addEventListener(){}}};</script>',1)
html=html.replace('</body>','<script>setTab("stats");</script></body>')
page=tmp/'fixture.html';page.write_text(html,encoding='utf-8');edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
for width,height in ((1600,900),(850,700)):
 out=tmp/f'{width}.png';subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/f'profile-{width}'),f'--window-size={width},{height}','--virtual-time-budget=3000','--screenshot='+str(out),page.as_uri()],capture_output=True,timeout=30,check=True);print(out)
