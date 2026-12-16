"""Check unmatched garage vehicles and live imports against the real WebUI."""
import json
from pathlib import Path
import subprocess
import tempfile
root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-garage-filters-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')}
locales['tr']={}
cars=[{'name':'2016 Abarth 695 Biposto','make':'Abarth','year':2016,'model':'695 Biposto','class':'B','type':'Hot Hatch','country':'Italy','collection':'Autoshow'}]
instance={'instanceId':1,'carId':99,'catalogName':None,'name':'2554 UNSC Warthog','make':'UNSC','year':2554,'class':'X','performanceIndex':999,'ratings':None,'upgrades':[]}
initial={'cars':cars,'owned':[],'profile':{'instances':[instance]},'settings':{'language':'en'},'locales':locales,'customThemes':[],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig').replace('<head>','<head><base href="'+web.as_uri()+'/"><script>window.HA_INITIAL='+json.dumps(initial).replace('</','<\\/')+';window.chrome={webview:{postMessage(){},addEventListener(){}}};</script>',1)
exercise='''<script>
try {
 const option=(id,value)=>[...document.getElementById(id).options].some(o=>o.value===value);
 if(!option('garage-make-filter','UNSC')||!option('garage-year-from','2554'))throw Error('Missing unmatched car in garage filters');
 if(option('make-filter','UNSC')||option('year-from','2554'))throw Error('Garage leaked into catalog filters');
 document.getElementById('garage-make-filter').value='UNSC';document.getElementById('garage-year-from').value='2554';
 if(visible(true).length!==1)throw Error('Unmatched car is not filterable');
 const extra={instanceId:2,carId:100,catalogName:null,name:'1932 NewBrand Example',make:'NewBrand',year:1932,class:'D',performanceIndex:300,upgrades:[]};
 window.horizonReceive({owned:[],profile:{instances:[...profileInstances,extra],instanceCount:2,catalogMatches:0,unmatchedInstances:2}});
 if(!option('garage-make-filter','NewBrand')||!option('garage-year-from','1932'))throw Error('Import did not refresh garage options');
 if(document.getElementById('garage-make-filter').value!=='UNSC'||document.getElementById('garage-year-from').value!=='2554'||visible(true).length!==1)throw Error('Import lost active filters');
 document.getElementById('garage-make-filter').value='';document.getElementById('garage-year-from').value='';HorizonI18n.setLanguage('tr');profileInstances.push({instanceId:3,carId:101,catalogName:null,name:'2000 ISIK Example',make:'ISIK',year:2000,class:'D',performanceIndex:300});document.getElementById('garage-search').value='ısık';if(visible(true).length!==1)throw Error('Locale-aware Turkish search failed');
 const controls=[...document.querySelectorAll('.columns-control')];controls[0].querySelector('select').value='3';HorizonI18n.setLanguage('ru');HorizonI18n.apply(document.body);
 if(controls.some(c=>c.querySelector('[data-i18n="ui.perRow"]').textContent!==HorizonI18n.text('ui.perRow')||c.querySelector('option[value=auto]').textContent!==HorizonI18n.text('settings.columnsAuto')||c.querySelector('select').getAttribute('aria-label')!==HorizonI18n.text('ui.cardsPerRow'))||controls[0].querySelector('select').value!=='3')throw Error('Column controls did not relocalize safely');
 document.body.dataset.garageFilterTest='pass';
} catch(e) { document.body.dataset.garageFilterTest='fail: '+e.message; }
</script>'''
page=tmp/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf-8')
edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
r=subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile'),'--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=30,check=True)
assert 'data-garage-filter-test="pass"' in r.stdout,r.stdout[-3000:]
print('Unmatched garage filters, live import, selection preservation and Turkish search: passed.')
