"""Check real table secondary text colors for each built-in theme."""
import json,subprocess,tempfile,re
from pathlib import Path
root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-table-theme-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')};cars=json.loads((root/'Data/cars.public.json').read_text(encoding='utf-8-sig'))
initial={'cars':cars,'owned':[],'profile':{'instances':[]},'settings':{'language':'ru'},'locales':locales,'customThemes':[],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig').replace('<head>','<head><base href="'+web.as_uri()+'/"><script>window.HA_INITIAL='+json.dumps(initial,ensure_ascii=False).replace('</','<\\/')+';window.chrome={webview:{postMessage(){},addEventListener(){}}};</script>',1)
exercise='''<script>
try {
 for(const preset of HorizonThemes.presets){
  HorizonThemes.apply(document.documentElement,preset,{});const v=HorizonThemes.resolve(preset);
  const expected=HorizonColor.parseHex(v['base.muted']),rgb=`rgb(${expected.r}, ${expected.g}, ${expected.b})`;
  for(const selector of ['#table-view thead th[data-column=year]','#rows .year-cell','#rows .make','#rows .collection']){const el=document.querySelector(selector);if(!el)throw Error('Missing '+selector);if(getComputedStyle(el).color!==rgb)throw Error(preset+' '+selector+' '+getComputedStyle(el).color+' != '+rgb)}
  for(const bg of ['table.background','table.header','table.alternate'])if(HorizonColor.contrast(expected,HorizonColor.parseHex(v[bg]))<4.5)throw Error(preset+' low contrast for '+bg);
 }
 document.body.dataset.tableTheme='pass';
}catch(e){document.body.dataset.tableTheme='fail: '+e.message;}
</script>'''
page=tmp/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf8');edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
r=subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile'),'--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf8',errors='replace',timeout=30,check=True)
assert 'data-table-theme="pass"' in r.stdout,re.search(r'data-table-theme="[^"]*"',r.stdout).group(0)
print('Table headings and secondary text follow all six themes with sufficient checked contrast.')

light=tmp/'light.html';light.write_text(page.read_text(encoding='utf8').replace("document.body.dataset.tableTheme='pass';","HorizonThemes.apply(document.documentElement,'daylight',{});document.body.dataset.tableTheme='pass';"),encoding='utf8')
out=tmp/'daylight.png';subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'shot'),'--window-size=1400,900','--virtual-time-budget=2500','--screenshot='+str(out),light.as_uri()],capture_output=True,timeout=30,check=True);print(out)
