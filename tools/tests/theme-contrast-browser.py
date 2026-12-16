"""Exercise theme editor contrast warnings in actual WebUI without user data."""
import json, subprocess, tempfile
from pathlib import Path
root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-contrast-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')}
initial={'cars':[],'owned':[],'profile':{'instances':[]},'settings':{'language':'ru','theme':'horizon'},'locales':locales,'customThemes':[],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig').replace('<head>','<head><base href="'+web.as_uri()+'/"><script>window.HA_INITIAL='+json.dumps(initial,ensure_ascii=False)+';window.chrome={webview:{postMessage(){},addEventListener(){}}};</script>',1)
exercise='''<script>
try {
 HorizonThemeEditor.open({id:'f47ac10b-58cc-4372-a567-0e02b2c3d479',name:'Contrast',basePreset:'horizon',overrides:{'table.text':'#161c18','input.text':'#1b231f','menu.text':'#202923','modal.text':'#1b231f','navigation.text':'#1a221e','button.primary':'#182013','card.background':'#eef2ed','base.panel':'#1b231f80'}});
 const d=document.querySelector('.theme-editor-dialog'), warning=d.querySelector('[data-contrast]');
 if(!d.open||warning.hidden)throw Error('Missing warning');
 for(const name of ['Таблицы','Поля ввода','Меню','Диалоги','Навигация','Кнопки','Карточки'])if(!warning.textContent.includes(name))throw Error('Missing group '+name+': '+warning.textContent);
 if(!warning.textContent.includes('прозрачных'))throw Error('Missing transparency warning');
 const sample=d.querySelector('.theme-sample-action');
 if(!sample||getComputedStyle(sample).backgroundColor!=='rgb(24, 32, 19)')throw Error('Preview did not use active token');
 d.querySelector('[data-reset-all]').click();if(getComputedStyle(sample).backgroundColor==='rgb(24, 32, 19)')throw Error('Preview did not update after reset');
 if(warning.textContent.includes('прозрачных'))throw Error('Transparency persisted after reset');
 d.querySelector('[data-undo]').click();if(!warning.textContent.includes('прозрачных'))throw Error('Undo did not restore warning');
 d.querySelector('[data-reset-all]').click();const mode=d.querySelector('[data-mode]');mode.value='advanced';mode.dispatchEvent(new Event('change',{bubbles:true}));
 const tokens=d.querySelector('[data-tokens]');tokens.value='button.hover';tokens.dispatchEvent(new Event('change',{bubbles:true}));const hex=d.querySelector('[data-hex]');hex.value='#eef2ed';hex.dispatchEvent(new Event('change',{bubbles:true}));
 if(!warning.hidden&&warning.textContent.includes('Кнопки'))throw Error('Button border was mistaken for text background');
 d.querySelector('.theme-editor-preview').scrollIntoView({block:'end'});document.body.dataset.contrastTest='pass';
}catch(e){document.body.dataset.contrastTest='fail: '+e.message;}
</script>'''
page=tmp/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf-8')
edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
r=subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile'),'--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=30,check=True)
assert 'data-contrast-test="pass"' in r.stdout, r.stdout[-3500:]
print('Editor component contrast, transparency, reset and undo passed.')

for width,height in ((1400,900),(850,700)):
 out=tmp/f"contrast-{width}.png"
 subprocess.run([edge,"--headless","--disable-gpu","--no-first-run","--allow-file-access-from-files","--user-data-dir="+str(tmp/f"shot-{width}"),f"--window-size={width},{height}","--virtual-time-budget=2500","--screenshot="+str(out),page.as_uri()],capture_output=True,timeout=30,check=True)
 print(out)
