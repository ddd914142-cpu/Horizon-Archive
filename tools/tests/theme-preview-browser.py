"""Exercise reversible theme preview with the real WebUI in isolated Edge."""
import json
from pathlib import Path
import re
import subprocess
import tempfile

root=Path(__file__).resolve().parents[2];web=root/'WebUI'
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')}
themeid='951feedd-271e-4e5e-8ee8-d432573f4775'
initial={'cars':[],'owned':[],'profile':{'instances':[]},'settings':{'language':'ru','theme':'horizon'},'appInfo':{'dataDirectory':'C:\\Data'},'locales':locales,'customThemes':[{'id':themeid,'name':'Test','basePreset':'midnight','overrides':{}}],'backgrounds':[]}
bootstrap='<head><base href="'+web.as_uri()+'/"><script>window.HA_INITIAL='+json.dumps(initial,ensure_ascii=False)+';window.testMessages=[];window.chrome={webview:{postMessage(m){testMessages.push(m)},addEventListener(){}}};const realTimeout=window.setTimeout,realClear=window.clearTimeout;let previewTimeout=null;window.setTimeout=(fn,ms,...a)=>ms===15000?(previewTimeout=fn,123456):realTimeout(fn,ms,...a);window.clearTimeout=id=>{if(id===123456)previewTimeout=null;else realClear(id)};</script>'
html=(web/'index.html').read_text(encoding='utf-8-sig').replace('<head>',bootstrap,1)
exercise='''<script>
(async()=>{try{
 const root=document.documentElement,keep=document.querySelector('[data-theme-keep]'),dialog=document.querySelector('.settings-dialog');
 document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=appearance]').click();
 window.HorizonThemeSettings.preview('midnight');if(!root.classList.contains('theme-enabled')||!previewTimeout)throw Error('Preview did not start');previewTimeout();if(root.classList.contains('theme-enabled'))throw Error('Timeout did not restore');
 window.HorizonThemeSettings.preview('midnight');keep.click();if(testMessages.at(-1)?.type!=='settingsTheme')throw Error('Save not sent');window.horizonSettingsError('test');if(root.classList.contains('theme-enabled'))throw Error('Save failure did not restore');
 window.HorizonThemeSettings.preview('midnight');keep.click();window.horizonThemeSaved('midnight',null);window.HorizonThemeSettings.preview('horizon');dialog.close();await new Promise(resolve=>setTimeout(resolve,0));if(!root.classList.contains('theme-enabled'))throw Error('Close did not restore saved theme');
 dialog.showModal();window.HorizonThemeSettings.preview('custom:THEME_ID');keep.click();window.horizonThemeSaved('custom:THEME_ID',null);if(window.HorizonThemeSettings.current()!=='custom:THEME_ID')throw Error('Custom theme not saved');
 let done=null,restored=0,committed=0;window.horizonBackgroundThemePreview=(theme,callback)=>{done=callback};window.horizonBackgroundThemeRestore=()=>restored++;window.horizonBackgroundThemeCommit=()=>committed++;
 window.HorizonThemeSettings.preview('midnight');const before=testMessages.length;keep.click();if(testMessages.length!==before)throw Error('Saved before media ready');previewTimeout();done(true);keep.click();if(testMessages.length!==before||!restored)throw Error('Stale media completion accepted');
 window.HorizonThemeSettings.preview('midnight');done(true);keep.click();if(testMessages.at(-1)?.value!=='midnight')throw Error('Ready preview not saved');window.horizonThemeSaved('midnight',null);if(!committed)throw Error('Media commit missing');
 document.body.dataset.themePreviewTest='pass';
}catch(e){document.body.dataset.themePreviewTest='fail: '+e.message}})();
</script>'''.replace('THEME_ID',themeid)
with tempfile.TemporaryDirectory(prefix='ha-theme-preview-') as tmp:
 page=Path(tmp)/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf-8')
 edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
 result=subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(Path(tmp)/'profile'),'--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=30,check=True)
 outcome=re.search(r'data-theme-preview-test="([^"]*)"',result.stdout)
 assert outcome and outcome.group(1)=='pass',outcome.group(1) if outcome else 'Test did not finish'
print('Theme preview: timeout, errors, close, custom theme and asynchronous media passed in real DOM.')
