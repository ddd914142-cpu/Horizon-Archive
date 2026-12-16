"""Exercise live theme previews and shared background restoration in actual WebUI."""
import json
from pathlib import Path
import subprocess
import tempfile

root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-theme-shared-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')}
options={'fit':'cover','positionX':50,'positionY':50,'scale':1,'dimColor':'#000000','opacity':1,'surfaceOpacity':1,'surfaceBlur':0,'panelOpacity':None,'cardOpacity':None,'tableOpacity':None,'navigationOpacity':None,'dialogOpacity':None,'dim':0,'blur':0,'brightness':100,'saturation':100,'videoMuted':True,'videoLoop':True,'videoVolume':.5,'videoSpeed':1,'videoPauseUnfocused':False}
appearance={'fit':'cover','positionX':50,'positionY':50,'backgroundScale':1,'dimColor':'#000000','backgroundOpacity':1,'surfaceOpacity':1,'dim':0,'blur':0,'brightness':100,'saturation':100,'muted':True,'loop':True,'volume':0,'videoSpeed':1,'pauseUnfocused':False,'solidColor':'#ff0000','carPreviewMode':'white','carPreviewColor':'#ffffff'}
shared={'backgroundId':None,'solidBackgroundColor':'#0000ff','background':options,'carPreview':{'mode':'custom','color':'#123456'},'partPreview':{'mode':'dark','color':'#ffffff'}}
themeid='951feedd-271e-4e5e-8ee8-d432573f4775';themeid2='951feedd-271e-4e5e-8ee8-d432573f4776'
theme={'id':themeid,'name':'Red','basePreset':'horizon','overrides':{},'appearance':appearance,'backgroundId':None}
theme2={'id':themeid2,'name':'Green','basePreset':'horizon','overrides':{},'appearance':{**appearance,'solidColor':'#00ff00','carPreviewMode':None,'carPreviewColor':None},'backgroundId':None}
initial={'cars':[],'owned':[],'profile':{'instances':[]},'settings':{'language':'ru','theme':'custom:'+themeid,'solidBackgroundColor':'#ff0000','background':options,'carPreview':{'mode':'white','color':'#ffffff'},'partPreview':shared['partPreview'],'sharedThemeBackground':shared},'locales':locales,'customThemes':[theme,theme2],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig').replace('<head>','<head><base href="'+web.as_uri()+'/"><script>window.HA_INITIAL='+json.dumps(initial,ensure_ascii=False)+';window.testMessages=[];window.chrome={webview:{postMessage(m){testMessages.push(m)},addEventListener(){}}};</script>',1)
exercise='''<script>
try{
 const image=document.querySelector('#background-image'),car=()=>document.documentElement.style.getPropertyValue('--car-preview-bg');
 document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=appearance]').click();
 for(const [section,target] of [['themes','#theme-presets'],['custom','#custom-theme-library'],['background','#background-source'],['layout','#settings-density']]){document.querySelector('[data-appearance-section='+section+']').click();const element=document.querySelector(target);if(!element||!element.getClientRects().length||document.querySelectorAll('[data-appearance-panel]:not([hidden])').length!==1)throw Error('Appearance section unavailable: '+section)}
 for(const preset of ['daylight','midnight']){HorizonThemes.show(document.documentElement,preset);const active=document.querySelector('[data-appearance-section=layout]'),inactive=document.querySelector('[data-appearance-section=background]');if(getComputedStyle(active).color===getComputedStyle(inactive).color)throw Error('Active appearance section indistinguishable in '+preset)}window.HorizonThemeSettings.restore();
 window.HorizonThemeSettings.preview('horizon');
 if(image.style.backgroundColor!=='rgb(0, 0, 255)'||car()!=='#123456')throw Error('Shared preview missing');
 window.HorizonThemeSettings.restore();if(image.style.backgroundColor!=='rgb(255, 0, 0)'||car()!=='#ffffff')throw Error('Cancel did not restore theme');
 window.HorizonThemeSettings.preview('horizon');document.querySelector('[data-theme-keep]').click();
 if(testMessages.at(-1)?.type!=='settingsTheme')throw Error('Theme save not sent');window.horizonThemeSaved('horizon',null);
 if(image.style.backgroundColor!=='rgb(0, 0, 255)'||car()!=='#123456')throw Error('Shared commit missing');
 window.HorizonThemeSettings.preview('custom:THEME_A');document.querySelector('[data-theme-keep]').click();window.horizonThemeSaved('custom:THEME_A',window.HA_INITIAL.settings.sharedThemeBackground);
 if(image.style.backgroundColor!=='rgb(255, 0, 0)')throw Error('First theme not applied');
 window.HorizonThemeSettings.preview('custom:THEME_B');
 if(image.style.backgroundColor!=='rgb(0, 255, 0)'||car()!=='#123456')throw Error('Second theme lost shared preview fallback');
 window.HorizonThemeSettings.restore();if(image.style.backgroundColor!=='rgb(255, 0, 0)'||car()!=='#ffffff')throw Error('Second preview cancel failed');
 const source=document.querySelector('#background-source');source.value='default';source.dispatchEvent(new Event('change'));
 if(testMessages.at(-1)?.type!=='settingsThemeBackgroundMode'||testMessages.at(-1)?.value!=='default')throw Error('Mode change not sent');
 window.horizonThemeBackgroundModeSaved({themeBackgroundMode:'default',backgroundId:null,solidBackgroundColor:null,background:window.HA_INITIAL.settings.background,carPreview:{mode:'white',color:'#ffffff'},partPreview:{mode:'white',color:'#ffffff'},sharedThemeBackground:window.HA_INITIAL.settings.sharedThemeBackground});
 if(!document.querySelector('#background-select').disabled||!document.querySelector('#preview-car-mode').disabled||!document.querySelector('#app-background').hidden)throw Error('Default appearance not applied or controls unlocked');
 window.HorizonThemeSettings.preview('custom:THEME_B');if(!document.querySelector('#app-background').hidden)throw Error('Theme preview replaced default background');window.HorizonThemeSettings.restore();
 window.HorizonThemeSettings.preview('horizon');if(!document.querySelector('#app-background').hidden)throw Error('Preset preview replaced default background');window.HorizonThemeSettings.restore();
 source.value='shared';source.dispatchEvent(new Event('change'));window.horizonThemeBackgroundModeSaved({themeBackgroundMode:'shared',backgroundId:null,solidBackgroundColor:'#0000ff',background:window.HA_INITIAL.settings.background,carPreview:{mode:'custom',color:'#123456'},partPreview:{mode:'dark',color:'#ffffff'},sharedThemeBackground:null});
 if(document.querySelector('#background-select').disabled||car()!=='#123456'||image.style.backgroundColor!=='rgb(0, 0, 255)')throw Error('Shared mode not restored');
 window.HorizonThemeSettings.preview('custom:THEME_B');if(image.style.backgroundColor!=='rgb(0, 0, 255)')throw Error('Theme preview replaced shared background');window.HorizonThemeSettings.restore();
 document.body.dataset.sharedTest='pass';
}catch(error){document.body.dataset.sharedTest='fail: '+error.message;}
</script>'''.replace('THEME_A',themeid).replace('THEME_B',themeid2)
page=tmp/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf-8')
edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
result=subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile'),'--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=30,check=True)
assert 'data-shared-test="pass"' in result.stdout, result.stdout[-4000:]
print('Shared background: live preview, cancellation, commit and second theme passed.')
