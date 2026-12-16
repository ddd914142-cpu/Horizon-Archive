"""Exercise confirmed and cancelled resets in the real UI, with a stub host and headless Edge."""
import json
from pathlib import Path
import subprocess
import tempfile

root=Path(__file__).resolve().parents[2];web=root/'WebUI';tmp=Path(tempfile.mkdtemp(prefix='ha-settings-reset-'))
locales={x:json.loads((web/'locales'/f'{x}.json').read_text(encoding='utf-8-sig')) for x in ('ru','en')}
locales['de']={'settings.title':'Einstellungen'}
initial={'cars':[],'owned':[],'profile':{'instances':[]},'settings':{'language':'ru','autoRefreshGarageOnStartup':True,'watchGarageChanges':True,'profilePath':'C:\\fixture','autoBackupEnabled':True,'autoBackupCount':9,'autoBackupDirectory':'C:\\backups','autoUpdateCatalog':'weekly'},'appInfo':{'dataDirectory':'C:\\fixture'},'locales':locales,'customThemes':[],'backgrounds':[]}
html=(web/'index.html').read_text(encoding='utf-8-sig')
bootstrap='<head><base href="'+web.as_uri()+'/"><script>window.HA_INITIAL='+json.dumps(initial,ensure_ascii=False).replace('</','<\\/')+';window.testMessages=[];window.chrome={webview:{postMessage(m){testMessages.push(m)},addEventListener(){}}};window.confirm=()=>false;</script>'
html=html.replace('<head>',bootstrap,1)
exercise='''<script>
try {
 const all=document.querySelector('[data-settings-reset=all]'),units=document.querySelector('[data-settings-reset=units]');
 const startup=document.querySelector('#settings-startup');startup.value='garage';startup.dispatchEvent(new Event('change'));if(!startup.disabled||testMessages.at(-1)?.type!=='settingsStartupTab')throw Error('Startup request missing');window.horizonSettingsError('test');if(startup.disabled||startup.value!=='catalog')throw Error('Startup error did not roll back');
 startup.value='last';startup.dispatchEvent(new Event('change'));if(testMessages.at(-1)?.lastTab!=='catalog')throw Error('Last tab not included atomically');window.horizonStartupTabSaved('last');if(startup.disabled||startup.value!=='last')throw Error('Startup acknowledgement failed');
 const language=document.querySelector('#settings-language');if(![...language.options].some(o=>o.value==='de'))throw Error('Custom language absent');language.value='de';language.dispatchEvent(new Event('change'));if(testMessages.at(-1)?.type!=='settingsLanguage'||testMessages.at(-1)?.value!=='de')throw Error('Custom language not sent');window.horizonSettingsError('test');if(language.value!=='ru')throw Error('Language error did not restore selection');
 document.querySelector('#settings-language-template').click();if(testMessages.at(-1)?.type!=='settingsExportLanguageTemplate')throw Error('Language template not sent');
 const backgroundMode=document.querySelector('#background-source');backgroundMode.value='shared';backgroundMode.dispatchEvent(new Event('change'));if(!backgroundMode.disabled||testMessages.at(-1)?.type!=='settingsThemeBackgroundMode')throw Error('Background mode request not pending');window.horizonSettingsError('test');if(backgroundMode.disabled||backgroundMode.value!=='theme')throw Error('Background mode error did not restore selection');
 const zoomNotice=document.querySelector('.zoom-notice'),noticeSetting=document.querySelector('#settings-show-zoom-notice');if(!noticeSetting.checked)throw Error('Zoom notice default');noticeSetting.click();if(testMessages.at(-1)?.type!=='settingsShowZoomNotice'||testMessages.at(-1)?.value!==false)throw Error('Zoom notice change not sent');window.horizonShowZoomNoticeSaved(false);window.horizonZoomChanged(1.1);if(!zoomNotice.hidden)throw Error('Disabled zoom notice visible');noticeSetting.click();window.horizonSettingsError('test');if(noticeSetting.checked)throw Error('Zoom notice rollback failed');window.horizonShowZoomNoticeSaved(true);window.horizonZoomChanged(1.2);if(zoomNotice.hidden)throw Error('Enabled zoom notice missing');
 const windowChoice=document.querySelector('#settings-remember-window');
 if(!windowChoice.checked)throw Error('Window placement default');windowChoice.click();
 if(testMessages.at(-1)?.type!=='settingsRememberWindow'||testMessages.at(-1)?.value!==false)throw Error('Window toggle did not send');
 window.horizonRememberWindowSaved(false);windowChoice.click();window.horizonSettingsError('test');if(windowChoice.checked)throw Error('Window toggle did not roll back');
 const tray=document.querySelector('#tray-minimize');tray.click();if(testMessages.at(-1)?.type!=='settingsTray'||!testMessages.at(-1)?.minimize)throw Error('Tray setting not sent');
 window.horizonTraySettingsSaved({minimize:true,closeAction:'exit'});tray.click();window.horizonSettingsError('test');if(!tray.checked)throw Error('Tray setting did not roll back');
 testMessages.length=0;all.click();units.click();if(testMessages.length)throw Error('Cancelled reset sent '+JSON.stringify(testMessages));
 window.confirm=()=>true;all.click();const types=testMessages.map(x=>x.type);
 if(types.length!==1||types[0]!=='settingsResetAll'||!all.disabled)throw Error('Full reset must send one pending request: '+JSON.stringify(types));
 window.horizonSettingsError('test');if(all.disabled)throw Error('Failed full reset did not unblock button');
 testMessages.length=0;const catalog=document.querySelector('[data-settings-reset=catalog]');catalog.click();if(testMessages.length!==1||testMessages[0].type!=='settingsResetCatalog'||!catalog.disabled)throw Error('Catalog reset was not one pending request');window.horizonSettingsError('test');if(catalog.disabled)throw Error('Catalog reset failure did not unblock button');
 testMessages.length=0;const general=document.querySelector('[data-settings-reset=general]');general.click();if(testMessages.length!==1||testMessages[0].type!=='settingsResetGeneral'||!general.disabled)throw Error('General reset was not one pending request');window.horizonSettingsError('test');if(general.disabled)throw Error('General reset failure did not unblock button');
 testMessages.length=0;const radar=document.querySelector('[data-settings-reset=radar]');radar.click();if(testMessages.length!==1||testMessages[0].type!=='settingsResetRadar'||!radar.disabled)throw Error('Radar reset was not one pending request');window.horizonSettingsError('test');if(radar.disabled)throw Error('Radar reset failure did not unblock button');
 testMessages.length=0;const appearance=document.querySelector('[data-settings-reset=appearance]');appearance.click();if(testMessages.length!==1||testMessages[0].type!=='settingsResetAppearance'||!appearance.disabled)throw Error('Appearance reset was not one pending request');window.horizonSettingsError('test');if(appearance.disabled)throw Error('Appearance reset failure did not unblock button');
 testMessages.length=0;units.click();if(testMessages.length!==1||testMessages[0].type!=='settingsUnits'||testMessages[0].lengthUnit!=='original'||testMessages[0].value.preset!=='custom')throw Error('Units reset was not one request');if(!document.querySelector('[data-unit-preset]').disabled)throw Error('Units controls did not wait for acknowledgement');window.horizonSettingsError('test');if(document.querySelector('[data-unit-preset]').disabled)throw Error('Units reset failure did not unblock controls');
 document.querySelector('#logs-open').click();if(testMessages.at(-1)?.type!=='settingsOpenLogsDirectory')throw Error('Open logs action missing');
 document.querySelector('#settings-open').click();document.querySelector('[data-settings-section=general]').click();document.querySelector('#tray-minimize').scrollIntoView({block:'center'});
 document.body.dataset.resetTest='pass';
} catch(e) { document.body.dataset.resetTest='fail: '+e.message; }
</script>'''
page=tmp/'fixture.html';page.write_text(html.replace('</body>',exercise+'</body>'),encoding='utf-8')
edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
result=subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--user-data-dir='+str(tmp/'profile'),'--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=30,check=True)
assert 'data-reset-test="pass"' in result.stdout, result.stdout[-3000:]
subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--allow-file-access-from-files','--window-size=1100,800','--screenshot='+str(tmp/'general.png'),'--user-data-dir='+str(tmp/'profile'),page.as_uri()],capture_output=True,timeout=30,check=True)
print('Confirmed/cancelled full and unit resets: passed in headless Edge; screenshot:',tmp/'general.png')
