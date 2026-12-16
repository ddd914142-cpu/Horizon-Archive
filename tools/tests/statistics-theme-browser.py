"""Verify live statistics class colors in real Edge without user data."""
import json, subprocess, tempfile
from pathlib import Path
root=Path(__file__).resolve().parents[2]; web=root/'WebUI'; tmp=Path(tempfile.mkdtemp(prefix='ha-stats-theme-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')}
cars=[{'name':'One','year':2000,'make':'Test','class':'A','type':'Rally','country':'USA','collection':'Autoshow'},{'name':'Two','year':2001,'make':'Test','class':'B','type':'Rally','country':'USA','collection':'Autoshow'}]
initial={'cars':cars,'owned':['One'],'profile':{'instances':[]},'settings':{'language':'ru','theme':'horizon'},'locales':locales,'customThemes':[],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig').replace('<head>','<head><base href="'+web.as_uri()+'/"><script>window.HA_INITIAL='+json.dumps(initial,ensure_ascii=False)+';window.chrome={webview:{postMessage(){},addEventListener(){}}};</script>',1)
exercise='''<script>
try {
 setTab('stats');document.querySelector('[data-stats="collection"]').click();
 const donut=document.querySelector('.class-donut'), legend=document.querySelector('.class-legend i'), bar=document.querySelector('#progress-class-stats .distribution-fill');
 if(!donut||!legend||!bar)throw Error('Missing statistics');
 let before=getComputedStyle(legend).backgroundColor;
 HorizonThemes.apply(document.documentElement,'horizon',{'class.a':'#123456'});
 if(getComputedStyle(legend).backgroundColor!=='rgb(18, 52, 86)')throw Error('Legend did not update');
 if(getComputedStyle(bar).backgroundColor!=='rgb(18, 52, 86)')throw Error('Progress did not update');
 if(!getComputedStyle(donut).backgroundImage.includes('18, 52, 86'))throw Error('Donut did not update');
 HorizonThemes.clear(document.documentElement);
 if(getComputedStyle(legend).backgroundColor!==before)throw Error('Default did not restore');
 for(let i=0;i<14;i++)cars.push({name:'Extra '+i,year:2000,make:'Test',class:'A',type:'Rally',country:'Country '+i,collection:'Autoshow'});
 document.querySelector('[data-stats="catalog"]').click();
 let country=document.querySelector('#progress-class-stats');if(country.querySelectorAll('.distribution-row').length!==12)throw Error('Country list should initially be collapsed');
 let expand=country.querySelector('[data-stats-expand="progress-class-stats"]');if(!expand)throw Error('Country expand missing');expand.click();
 country=document.querySelector('#progress-class-stats');if(country.querySelectorAll('.distribution-row').length!==15)throw Error('Not all countries shown');country.querySelector('[data-stats-expand]').click();
 if(document.querySelectorAll('#progress-class-stats .distribution-row').length!==12)throw Error('Country collapse failed');
 document.body.dataset.colorTest='pass';
}catch(e){document.body.dataset.colorTest='fail: '+e.message;}
</script>'''
page=tmp/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf-8')
edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
r=subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile'),'--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=30,check=True)
assert 'data-color-test="pass"' in r.stdout, r.stdout[-3500:]
print('Live donut, legend and progress colors and default fallback passed.')
