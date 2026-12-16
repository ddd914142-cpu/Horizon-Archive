"""Check themed comparison and vehicle details with actual UI markup."""
import json,subprocess,tempfile,re
from pathlib import Path
root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-dialog-theme-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')};ratings={x:5 for x in ('speed','handling','acceleration','launch','braking','offroad')}
cars=[{'instanceId':i,'carId':7,'name':'Same model','class':'B','performanceIndex':500,'ratings':ratings,'upgrades':[{'slot':'Brakes','name':'Race Brakes','category':'Chassis'}]} for i in range(1,11)]
initial={'cars':[],'owned':[],'profile':{'instances':cars},'settings':{'language':'en'},'locales':locales,'customThemes':[],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig').replace('<head>','<head><base href="'+web.as_uri()+'/"><script>window.HA_INITIAL='+json.dumps(initial)+';window.chrome={webview:{postMessage(){},addEventListener(){}}};</script>',1)
exercise='''<script>
try {
 HorizonThemes.apply(document.documentElement,'daylight',{});const v=HorizonThemes.resolve('daylight'),c=HorizonColor.parseHex(v['base.muted']),expected=`rgb(${c.r}, ${c.g}, ${c.b})`;
 for(let i=1;i<=10;i++)compareIds.add(String(i));updateCompareButton();document.getElementById('compare-open').click();
 for(let i=0;i<10;i++){const series=document.querySelector('.compare-dialog .radar-series[data-series="'+i+'"]'),dot=document.querySelector('.rating-row[data-series="'+i+'"] .compare-dot');if(!series||!dot||getComputedStyle(series).stroke!==getComputedStyle(dot).backgroundColor)throw Error('Contour and marker mismatch '+i)}
 const canvas=document.createElement('canvas');canvas.width=canvas.height=1;const ctx=canvas.getContext('2d');
 for(const preset of HorizonThemes.presets){HorizonThemes.apply(document.documentElement,preset,{});const bg=HorizonColor.parseHex(HorizonThemes.resolve(preset)['modal.background']);for(let i=0;i<10;i++){const series=document.querySelector('.compare-dialog .radar-series[data-series="'+i+'"]'),dot=document.querySelector('.rating-row[data-series="'+i+'"] .compare-dot'),stroke=getComputedStyle(series).stroke;if(stroke!==getComputedStyle(dot).backgroundColor)throw Error('Marker mismatch '+preset+'/'+i);ctx.clearRect(0,0,1,1);ctx.fillStyle=stroke;ctx.fillRect(0,0,1,1);const [r,g,b,a]=ctx.getImageData(0,0,1,1).data;if(HorizonColor.contrast({r,g,b,a:a/255},bg)<3)throw Error('Low contour contrast '+preset+'/'+i)}}
 HorizonThemes.clear(document.documentElement);const defaultLine=getComputedStyle(document.querySelector('.compare-dialog .radar-series[data-series="0"]')).stroke;if(defaultLine!=='rgb(212, 255, 79)')throw Error('Default palette changed: '+defaultLine);HorizonThemes.apply(document.documentElement,'daylight',{});
 const header=document.querySelector('.rating-table th'),scale=document.querySelector('.radar-scale');if(!header||!scale||getComputedStyle(header).color!==expected||getComputedStyle(scale).fill!==expected)throw Error('Comparison theme mismatch');
 const select=document.getElementById('reference-car');select.value='0';select.dispatchEvent(new Event('change',{bubbles:true}));const badge=document.querySelector('.reference-badge');if(!badge)throw Error('Missing reference badge');
 document.getElementById('compare-close').click();showCarDetails(window.HA_INITIAL.profile.instances[0]);const count=document.querySelector('.part-group summary span');if(!count||getComputedStyle(count).color!==expected)throw Error('Upgrade group theme mismatch');const series=document.querySelector('.single-radar .radar-series'),accent=HorizonColor.parseHex(v['chart.accent']),accentRgb=`rgb(${accent.r}, ${accent.g}, ${accent.b})`;if(!series||getComputedStyle(series).stroke!==accentRgb)throw Error('Single car radar accent mismatch');
 document.body.dataset.dialogTheme='pass';
}catch(e){document.body.dataset.dialogTheme='fail: '+e.message;}
</script>'''
page=tmp/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf8');edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
r=subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile'),'--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf8',errors='replace',timeout=30,check=True)
assert 'data-dialog-theme="pass"' in r.stdout,re.search(r'data-dialog-theme="[^"]*"',r.stdout).group(0)
print('Light theme: comparison labels and upgrade group colors follow the theme.')
for width,height in ((1400,900),(850,700)):
 out=tmp/f'{width}.png';subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/f'shot-{width}'),f'--window-size={width},{height}','--virtual-time-budget=2500','--screenshot='+str(out),page.as_uri()],capture_output=True,timeout=30,check=True);print(out)

comparison=tmp/'comparison.html';comparison.write_text(page.read_text(encoding='utf8').replace("document.body.dataset.dialogTheme='pass';","document.querySelector('#car-dialog-close').click();document.querySelector('#compare-open').click();document.body.dataset.dialogTheme='pass';"),encoding='utf8')
out=tmp/'comparison.png';subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'comparison-profile'),'--window-size=1400,900','--virtual-time-budget=2500','--screenshot='+str(out),comparison.as_uri()],capture_output=True,timeout=30,check=True);print(out)
