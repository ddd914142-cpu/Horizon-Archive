"""Verify real table headers, rows and column settings with duplicate garage cars."""
import json
from pathlib import Path
import subprocess
import tempfile

root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-columns-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')}
car={'name':'1977 Holden Torana A9X','year':1977,'make':'Holden','model':'Holden Torana A9X','type':'Classic Muscle','class':'C','pi':413,'country':'Australia','collection':'Autoshow'}
instances=[{'instanceId':i,'carId':1533,'catalogName':car['name'],'name':car['name'],'class':cl,'performanceIndex':pi} for i,cl,pi in [(1,'C',413),(2,'A',700)]]
initial={'cars':[car],'owned':[car['name']],'profile':{'instances':instances,'instanceCount':2,'catalogMatches':2,'unmatchedInstances':0},'settings':{'language':'ru','groupGarageModels':True},'locales':locales,'customThemes':[],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig').replace('<head>','<head><base href="'+web.as_uri()+'/"><script>window.HA_INITIAL='+json.dumps(initial,ensure_ascii=False).replace('</','<\\/')+';window.testMessages=[];window.chrome={webview:{postMessage(m){testMessages.push(m)},addEventListener(){}}};</script>',1)
exercise='''<script>
try{
 const ids=nodes=>[...nodes].map(x=>x.dataset.column).join(',');
 const catalogHeader=()=>document.querySelector('#table-view thead tr'),catalogRow=()=>document.querySelector('#rows tr');
 document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=catalog]').click();
 let list=document.querySelector('#columns-list'),rows=list.querySelectorAll('.table-column-row');
 let transfer=new DataTransfer(),source=rows[5],target=rows[1],rect=target.getBoundingClientRect();
 source.dispatchEvent(new DragEvent('dragstart',{bubbles:true,dataTransfer:transfer}));target.dispatchEvent(new DragEvent('dragover',{bubbles:true,cancelable:true,dataTransfer:transfer,clientY:rect.top+1}));
 if(!target.classList.contains('drop-before'))throw Error('Drop indicator missing');
 target.dispatchEvent(new DragEvent('drop',{bubbles:true,cancelable:true,dataTransfer:transfer,clientY:rect.top+1}));let draggedMessage=testMessages.at(-1);
 if(draggedMessage.value.order[1]!=='class')throw Error('Drag order incorrect');window.horizonTableColumnsSaved(draggedMessage.section,draggedMessage.value);
 document.querySelector('#columns-reset').click();let resetMessage=testMessages.at(-1);window.horizonTableColumnsSaved(resetMessage.section,resetMessage.value);rows=list.querySelectorAll('.table-column-row');
 rows[2].querySelectorAll('button')[0].click();let msg=testMessages.at(-1);
 if(msg.type!=='settingsTableColumns'||msg.section!=='catalog'||msg.value.order[1]!=='make')throw Error('Move request incorrect');
 window.horizonTableColumnsSaved(msg.section,msg.value);
 rows=list.querySelectorAll('.table-column-row');rows[2].querySelector('input').click();msg=testMessages.at(-1);
 if(!msg.value.hidden.includes('year'))throw Error('Hide request incorrect');
 window.horizonTableColumnsSaved(msg.section,msg.value);
 if(ids(catalogHeader().children)!==ids(catalogRow().children)||!catalogHeader().querySelector('[data-column=year]').hidden||getComputedStyle(catalogRow().querySelector('[data-column=year]')).display!=='none')throw Error('Header/cell mismatch');
 catalogHeader().querySelector('[data-column=make]').click();if(sortKey!=='make')throw Error('Reordered sort broken');
 const select=document.querySelector('#columns-tab');select.value='garage';select.dispatchEvent(new Event('change',{bubbles:true}));
 if(window.HorizonTableColumns.get('garage').hidden.length)throw Error('Garage should be independent');
 rows=list.querySelectorAll('.table-column-row');rows[4].querySelector('input').click();msg=testMessages.at(-1);window.horizonTableColumnsSaved(msg.section,msg.value);
 document.querySelector('[data-settings-close]').click();setTab('garage',false);
 const header=document.querySelector('#garage-table-view thead tr');let group=document.querySelector('#garage-rows .garage-group-toggle');group.click();
 const garageRow=document.querySelector('#garage-rows tr[data-context-instance]');
 if(ids(header.children)!==ids(garageRow.children)||!garageRow.querySelector('[data-column=type]').hidden||document.querySelector('.garage-group-heading td').colSpan!==7)throw Error('Garage layout or group colspan incorrect');
 document.querySelector('[data-compare-id="1"]').click();document.querySelector('[data-compare-id="2"]').click();if(compareIds.size!==2)throw Error('Comparison broken');
 document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=catalog]').click();document.querySelector('#columns-reset').click();msg=testMessages.at(-1);window.horizonTableColumnsSaved(msg.section,msg.value);
 if(window.HorizonTableColumns.get('garage').hidden.length)throw Error('Reset failed');
 document.body.dataset.columnsTest='pass';
}catch(error){document.body.dataset.columnsTest='fail: '+error.message;}
</script>'''
page=tmp/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf-8')
edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';base=[edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile')]
result=subprocess.run(base+['--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=30,check=True)
assert 'data-columns-test="pass"' in result.stdout, result.stdout[-4000:]
subprocess.run(base+['--window-size=1100,800','--screenshot='+str(tmp/'columns.png'),page.as_uri()],capture_output=True,timeout=30,check=True)
print('Table columns UI, alignment, grouping and comparison passed. Screenshot:',tmp/'columns.png')
