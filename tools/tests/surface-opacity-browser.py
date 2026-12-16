"""Check independent surface controls and computed styles in the actual WebUI."""
import json
from pathlib import Path
import subprocess
import tempfile

root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-surface-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')}
initial={'cars':[],'owned':[],'profile':{'instances':[]},'settings':{'language':'ru','solidBackgroundColor':'#79a7de','background':{'surfaceOpacity':.8}},'locales':locales,'customThemes':[],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig').replace('<head>','<head><base href="'+web.as_uri()+'/"><script>window.HA_INITIAL='+json.dumps(initial,ensure_ascii=False)+';window.testMessages=[];window.chrome={webview:{postMessage(m){testMessages.push(m)},addEventListener(){}}};</script>',1)
exercise='''<script>
try{
 document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=appearance]').click();document.querySelector('.background-options').open=true;
 const scale=document.querySelector('#background-scale');scale.value='150';scale.dispatchEvent(new Event('input',{bubbles:true}));
 if(document.querySelector('#background-image').style.transform!=='scale(1.5)'||document.querySelector('#background-video').style.transform!=='scale(1.5)')throw Error('Scale preview missing');
 scale.dispatchEvent(new Event('change',{bubbles:true}));let bgmsg=testMessages.at(-1);if(bgmsg.options.scale!==1.5)throw Error('Scale not sent');window.horizonBackgroundOptionsSaved(bgmsg.options);
 const overlay=document.querySelector('#background-dim-color');overlay.value='#123456';overlay.dispatchEvent(new Event('input',{bubbles:true}));
 if(document.querySelector('#background-dim').style.backgroundColor!=='rgb(18, 52, 86)')throw Error('Overlay color preview missing');
 overlay.dispatchEvent(new Event('change',{bubbles:true}));bgmsg=testMessages.at(-1);if(bgmsg.options.dimColor!=='#123456')throw Error('Overlay color not sent');window.horizonBackgroundOptionsSaved(bgmsg.options);
 const checkbox=document.querySelector('#surface-panel-enabled'),range=document.querySelector('#surface-panel');
 if(checkbox.checked||!range.disabled)throw Error('Default should inherit');
 checkbox.click();let msg=testMessages.at(-1);if(msg.type!=='settingsBackgroundOptions'||msg.options.panelOpacity!==.8)throw Error('Enabling override did not send');
 window.horizonBackgroundOptionsSaved(msg.options);range.value='45';range.dispatchEvent(new Event('input',{bubbles:true}));
 if(document.documentElement.style.getPropertyValue('--surface-panel')!=='45%')throw Error('Preview did not apply');
 range.dispatchEvent(new Event('change',{bubbles:true}));msg=testMessages.at(-1);if(msg.options.panelOpacity!==.45||msg.options.cardOpacity!==null)throw Error('Wrong saved overrides');
 window.horizonBackgroundOptionsSaved(msg.options);const panel=document.querySelector('.stats-card'),card=document.createElement('div');card.className='garage-card';document.body.append(card);
 const panelColor=getComputedStyle(panel).backgroundColor,cardColor=getComputedStyle(card).backgroundColor;
 if(!panelColor.includes('0.45')||!cardColor.includes('0.8')||getComputedStyle(card).opacity!=='1')throw Error('Surface/text alpha mismatch: '+panelColor+' '+cardColor);
 const table=document.querySelector('#surface-table');document.querySelector('#surface-table-enabled').click();msg=testMessages.at(-1);window.horizonBackgroundOptionsSaved(msg.options);
 if(Number(table.value)<90)throw Error('Table readability floor missing');
 let done=false;window.horizonBackgroundThemePreview({appearance:{fit:'cover',positionX:50,positionY:50,backgroundScale:2,dimColor:'#abcdef',backgroundOpacity:1,surfaceOpacity:1,panelOpacity:.55,cardOpacity:.6,tableOpacity:.9,navigationOpacity:.95,dialogOpacity:1,dim:0,blur:0,brightness:100,saturation:100,muted:true,loop:true,volume:0,videoSpeed:1,pauseUnfocused:false,solidColor:'#abcdef'}},ok=>done=ok);
 if(!done||document.documentElement.style.getPropertyValue('--surface-card')!=='60%')throw Error('Theme preview missing overrides');
 if(document.querySelector('#background-image').style.transform!=='scale(2)')throw Error('Theme scale missing');
 window.horizonBackgroundThemeRestore();if(document.documentElement.style.getPropertyValue('--surface-panel')!=='45%'||scale.value!=='150'||overlay.value!=='#123456')throw Error('Theme rollback lost settings');
 const preset=document.querySelector('#surface-preset');preset.value='glass';preset.dispatchEvent(new Event('change',{bubbles:true}));msg=testMessages.at(-1);
 if(msg.options.surfaceOpacity!==.7||msg.options.surfaceBlur!==8||msg.options.panelOpacity!==null)throw Error('Glass preset did not set real parameters');
 window.horizonBackgroundOptionsSaved(msg.options);
 if(getComputedStyle(panel).backdropFilter!=='blur(8px)')throw Error('Glass blur not applied');
 window.horizonResourceSavingSaved(true);if(getComputedStyle(panel).backdropFilter!=='none')throw Error('Resource saver did not disable blur');
 window.horizonResourceSavingSaved(false);if(getComputedStyle(panel).backdropFilter!=='blur(8px)')throw Error('Blur not restored after resource saver');
 const blur=document.querySelector('#surface-blur');blur.value='5';blur.dispatchEvent(new Event('input',{bubbles:true}));
 if(preset.value!=='custom')throw Error('Manual change did not show custom');
 document.querySelector('#background-scale').scrollIntoView({block:'start'});document.body.dataset.surfaceTest='pass';
}catch(error){document.body.dataset.surfaceTest='fail: '+error.message;}
</script>'''
page=tmp/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf-8')
edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe';base=[edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile')]
result=subprocess.run(base+['--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=30,check=True)
assert 'data-surface-test="pass"' in result.stdout, result.stdout[-4000:]
subprocess.run(base+['--window-size=1100,800','--screenshot='+str(tmp/'surfaces.png'),page.as_uri()],capture_output=True,timeout=30,check=True)
print('Independent opacity, preview and rollback: passed. Screenshot:',tmp/'surfaces.png')
