"""Exercise startup settings with a stub host; never touches the Windows registry."""
import json
from pathlib import Path
import subprocess
import tempfile

root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-startup-ui-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')}
initial={'cars':[],'owned':[],'profile':{'instances':[]},'settings':{'language':'ru'},'appInfo':{'startup':{'available':True,'registered':True,'current':False,'conflict':False,'path':'C:\\Old\\HorizonArchive.exe'}},'locales':locales,'customThemes':[],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig').replace('<head>','<head><base href="'+web.as_uri()+'/"><script>window.HA_INITIAL='+json.dumps(initial,ensure_ascii=False)+';window.testMessages=[];window.chrome={webview:{postMessage(m){testMessages.push(m)},addEventListener(){}}};window.confirm=()=>true;</script>',1)
exercise='''<script>
try{
 document.querySelector('#settings-open').click();
 const box=document.querySelector('#startup-enabled'),button=document.querySelector('#startup-current'),status=document.querySelector('#startup-status');
 if(!box.checked||button.hidden||!status.textContent.includes('Old'))throw Error('Different build not shown');
 button.click();let msg=testMessages.at(-1);if(msg.type!=='settingsStartupRegistration'||!msg.enabled||!box.disabled)throw Error('Current build request incorrect');
 window.horizonStartupRegistrationSaved({available:true,registered:true,current:true,conflict:false,path:'C:\\New\\HorizonArchive.exe'});
 if(!button.hidden||!box.checked)throw Error('Registration acknowledgement not reflected');
 box.click();msg=testMessages.at(-1);if(msg.type!=='settingsStartupRegistration'||msg.enabled)throw Error('Disable request incorrect');
 window.horizonSettingsError('test');if(!box.checked||box.disabled)throw Error('Failed operation not rolled back');
 window.horizonStartupRegistrationSaved({available:true,registered:false,current:false,conflict:true,path:null});
 if(!box.disabled||!status.textContent.includes('другой командой'))throw Error('Foreign entry not protected');
 window.horizonStartupRegistrationSaved({available:true,registered:true,current:true,conflict:false,path:'C:\\New\\HorizonArchive.exe'});
 document.querySelector('[data-settings-reset=general]').click();if(!testMessages.some(x=>x.type==='settingsStartupRegistration'&&x.enabled===false))throw Error('Reset did not unregister');
 document.querySelector('#startup-enabled').scrollIntoView({block:'center'});document.body.dataset.startupTest='pass';
}catch(error){document.body.dataset.startupTest='fail: '+error.message;}
</script>'''
page=tmp/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf-8')
edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';base=[edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile')]
result=subprocess.run(base+['--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=30,check=True)
assert 'data-startup-test="pass"' in result.stdout, result.stdout[-4000:]
subprocess.run(base+['--window-size=1100,800','--screenshot='+str(tmp/'startup.png'),page.as_uri()],capture_output=True,timeout=30,check=True)
print('Startup settings: other build, update, error, conflict and reset passed. Screenshot:',tmp/'startup.png')
