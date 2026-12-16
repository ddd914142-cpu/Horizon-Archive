"""Exercise themed comparison with 2, 5 and 10 distinct instances."""
import json,subprocess,tempfile,re
from pathlib import Path
root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-compare-theme-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')};axes=('speed','handling','acceleration','launch','braking','offroad')
cars=[{'instanceId':i,'carId':7 if i<4 else i,'name':'A very long repeated automobile model name for comparison' if i<4 else f'Automobile {i}','class':'B','performanceIndex':500+i,'ratings':{axis:round(3+((i*3+j*2)%7)*.8,1) for j,axis in enumerate(axes)}} for i in range(1,11)]
initial={'cars':[],'owned':[],'profile':{'instances':cars},'settings':{'language':'en'},'locales':locales,'customThemes':[],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig').replace('<head>','<head><base href="'+web.as_uri()+'/"><script>window.HA_INITIAL='+json.dumps(initial)+';window.chrome={webview:{postMessage(){},addEventListener(){}}};</script>',1)
exercise='''<script>
try {
 HorizonThemes.apply(document.documentElement,'daylight',{});
 for(const count of [2,5,10]){
  compareIds.clear();for(let i=1;i<=count;i++)compareIds.add(String(i));updateCompareButton();document.getElementById('compare-open').click();
  const content=document.getElementById('compare-content'),rows=[...content.querySelectorAll('.rating-row')],lines=[...content.querySelectorAll('.radar-series')],chart=content.querySelector('.radar-chart');
  if(rows.length!==count||lines.length!==count)throw Error('Incorrect count '+count);
  for(let i=0;i<count;i++){const dot=rows[i].querySelector('.compare-dot');if(getComputedStyle(lines[i]).stroke!==getComputedStyle(dot).backgroundColor)throw Error('Marker mismatch '+count+'/'+i)}
  if(!rows[0].textContent.includes('ID 1')||!rows[1].textContent.includes('ID 2'))throw Error('Duplicate identity missing');
  rows[0].querySelector('[data-series-toggle]').click();if(lines[0].style.display!=='none'||chart.classList.contains('many-series')!==(count-1>=4))throw Error('Visibility or density mismatch '+count);
  rows[0].querySelector('[data-series-toggle]').click();rows[1].dispatchEvent(new MouseEvent('mouseover',{bubbles:true}));
  rows[1].focus();if(!chart.classList.contains('is-highlighting')||!content.querySelector('.radar-series[data-series="1"]').classList.contains('is-active'))throw Error('Highlight failed '+count);
  if(count!==10)document.getElementById('compare-close').click();
 }
 document.body.dataset.compareTheme='pass';
}catch(e){document.body.dataset.compareTheme='fail: '+e.message;}
</script>'''
page=tmp/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf8');edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
r=subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile'),'--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf8',errors='replace',timeout=30,check=True)
assert 'data-compare-theme="pass"' in r.stdout,re.search(r'data-compare-theme="[^"]*"',r.stdout).group(0)
print('Comparison 2/5/10: colors, duplicates, visibility, density and highlight passed.')
for width,height in ((1400,900),(850,700)):
 out=tmp/f'{width}.png';subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/f'shot-{width}'),f'--window-size={width},{height}','--virtual-time-budget=2500','--screenshot='+str(out),page.as_uri()],capture_output=True,timeout=30,check=True);print(out)
