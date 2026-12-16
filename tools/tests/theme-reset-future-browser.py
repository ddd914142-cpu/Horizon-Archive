"""Exercise reset and undo for newer theme tokens in the actual UI, without visible windows."""
import json
from pathlib import Path
import subprocess
import tempfile

root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-theme-future-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')}
initial={'cars':[],'owned':[],'profile':{'instances':[]},'settings':{'language':'ru','theme':'horizon'},'appInfo':{'dataDirectory':'C:\\fixture'},'locales':locales,'customThemes':[],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig')
bootstrap='<head><base href="'+web.as_uri()+'/"><script>window.HA_INITIAL='+json.dumps(initial,ensure_ascii=False).replace('</','<\\/')+';window.chrome={webview:{postMessage(){},addEventListener(){}}};</script>'
html=html.replace('<head>',bootstrap,1)
exercise='''<script>
try {
 let saved=[];window.HorizonCustomThemeUI={save(value,done){saved.push(value);done(false,'test');return true},showError(message){throw Error(message)}};
 HorizonThemeEditor.open({id:'f47ac10b-58cc-4372-a567-0e02b2c3d479',name:'Future',basePreset:'horizon',overrides:{'future.token':'#123456','base.bg':'#101311'}});
 const dialog=document.querySelector('.theme-editor-dialog');if(!dialog.open)throw Error('Editor did not open');
 dialog.querySelector('[data-reset-all]').click();dialog.querySelector('[data-save]').click();
 if(Object.keys(saved[0].overrides).length)throw Error('Reset kept overrides');
 dialog.querySelector('[data-undo]').click();dialog.querySelector('[data-save]').click();
 if(saved[1].overrides['future.token']!=='#123456'||saved[1].overrides['base.bg']!=='#101311')throw Error('Undo lost tokens');
 dialog.close();document.body.dataset.futureThemeTest='pass';
}catch(e){document.body.dataset.futureThemeTest='fail: '+e.message;}
</script>'''
page=tmp/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf-8')
edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
result=subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile'),'--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=30,check=True)
assert 'data-future-theme-test="pass"' in result.stdout, result.stdout[-3000:]
print('Actual theme editor reset/undo with newer tokens passed; isolated profile:',tmp)
