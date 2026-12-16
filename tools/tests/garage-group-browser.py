"""Exercise duplicate groups and independent selection in the actual WebUI."""
import json
from pathlib import Path
import subprocess
import tempfile

root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-groups-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')}
cars=[{'name':'1977 Holden Torana A9X','year':1977,'make':'Holden','model':'Holden Torana A9X','type':'Classic Muscle','class':'C','pi':413,'country':'Australia','collection':'Autoshow'},
      {'name':'1991 Honda Beat','year':1991,'make':'Honda','model':'Honda Beat','type':'Retro','class':'D','pi':350,'country':'Japan','collection':'Autoshow'}]
instances=[{'instanceId':1,'carId':1533,'catalogName':cars[0]['name'],'name':cars[0]['name'],'class':'C','performanceIndex':413},
           {'instanceId':2,'carId':1533,'catalogName':cars[0]['name'],'name':cars[0]['name'],'class':'A','performanceIndex':700},
           {'instanceId':3,'carId':42,'catalogName':cars[1]['name'],'name':cars[1]['name'],'class':'D','performanceIndex':350}]
initial={'cars':cars,'owned':[c['name'] for c in cars],'profile':{'instances':instances,'instanceCount':3,'catalogMatches':3,'unmatchedInstances':0},'settings':{'language':'ru','groupGarageModels':True},'locales':locales,'customThemes':[],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig')
html=html.replace('<head>','<head><base href="'+web.as_uri()+'/"><script>window.HA_INITIAL='+json.dumps(initial,ensure_ascii=False).replace('</','<\\/')+';window.testMessages=[];window.chrome={webview:{postMessage(m){testMessages.push(m)},addEventListener(){}}};</script>',1)
exercise='''<script>
try {
 setTab('garage',false);
 let toggle=document.querySelector('#garage-rows .garage-group-toggle');
 if(!toggle||toggle.getAttribute('aria-expanded')!=='false')throw Error('Missing collapsed group');
 let rows=[...document.querySelectorAll('#garage-rows tr[data-context-instance]')];
 if(rows.length!==3||rows.filter(x=>x.hidden).length!==2||rows.filter(x=>getComputedStyle(x).display==='none').length!==2)throw Error('Rows not grouped');
 toggle.click();rows=[...document.querySelectorAll('#garage-rows tr[data-context-instance]')];
 if(rows.some(x=>x.hidden))throw Error('Group did not open');
 document.querySelector('[data-compare-id="1"]').click();document.querySelector('[data-compare-id="2"]').click();
 if(!compareIds.has('1')||!compareIds.has('2'))throw Error('Copies lost independent selection');
 const classFilter=document.querySelector('#garage-class-filter');classFilter.append(new Option('A','A'));classFilter.value='A';render();
 if(document.querySelector('#garage-rows .garage-group-toggle')||document.querySelectorAll('#garage-rows tr[data-context-instance]').length!==1)throw Error('Filtering did not update groups');
 classFilter.value='';render();
 document.querySelector('#panel-garage [data-view=cards]').click();
 toggle=document.querySelector('#garage-cards .garage-group-toggle');
 if(!toggle||toggle.getAttribute('aria-expanded')!=='true')throw Error('Card group did not preserve state');
 if(document.querySelectorAll('#garage-cards [data-compare-id]').length!==3)throw Error('Card copies missing');
 toggle.click();if(!document.querySelector('.garage-group-content').hidden||getComputedStyle(document.querySelector('.garage-group-content')).display!=='none')throw Error('Card group did not close');
 toggle.click();window.horizonGarageGroupingSaved(false);
 if(document.querySelector('#garage-cards .garage-group-toggle'))throw Error('Disable did not remove groups');
 window.horizonGarageGroupingSaved(true);
 if(!compareIds.has('1')||!compareIds.has('2'))throw Error('Selection lost after changing setting');
 document.body.dataset.groupTest='pass';
}catch(error){document.body.dataset.groupTest='fail: '+error.message;}
</script>'''
page=tmp/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf-8')
edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
base=[edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile')]
result=subprocess.run(base+['--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=30,check=True)
assert 'data-group-test="pass"' in result.stdout, result.stdout[-4000:]
subprocess.run(base+['--window-size=1200,850','--screenshot='+str(tmp/'group.png'),page.as_uri()],capture_output=True,timeout=30,check=True)
print('Grouping, filters, view switch, independent comparison, setting: passed. Screenshot:',tmp/'group.png')
