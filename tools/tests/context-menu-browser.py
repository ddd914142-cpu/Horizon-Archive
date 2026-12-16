"""Exercise text editing through the real context menu in headless Edge."""
from pathlib import Path
import subprocess
import tempfile

root = Path(__file__).resolve().parents[2]
script = (root / 'WebUI/js/context-menu.js').read_text(encoding='utf-8-sig')
html = r'''<!doctype html><meta charset="utf-8"><style>dialog{width:360px;height:240px;overflow:hidden}.context-menu{position:fixed;z-index:1000;background:#333;padding:6px;min-width:120px}.context-menu[hidden]{display:none}.context-menu button{display:block;width:100%}</style><input id="field" value="abcdef"><input id="other"><input id="readonly" readonly value="locked"><dialog id="modal"><input id="modal-field" value="abcdef"></dialog><script>
const calls=[]; window.HorizonI18n={text:key=>key};
window.chrome={webview:{postMessage:message=>calls.push(message)}};
window.alert=message=>calls.push({alert:message});
const actualCommand=document.execCommand.bind(document);
document.execCommand=(command,...args)=>{
 if(command==='copy'||command==='cut') { calls.push({command,field:document.activeElement.id,start:field.selectionStart,end:field.selectionEnd}); return true; }
 return actualCommand(command,...args);
};
</script><script>''' + script + r'''</script><script>
try {
 const field=document.querySelector('#field'),other=document.querySelector('#other'),ro=document.querySelector('#readonly');
 function open(el,start,end) { el.focus();el.setSelectionRange(start,end);el.dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,clientX:10,clientY:10})); }
 function choose(key) { const button=[...document.querySelectorAll('.context-menu button')].find(x=>x.textContent===key);if(!button)throw Error('Missing '+key);button.click(); }
 open(field,1,3);choose('context.copy');let record=calls.at(-1);
 if(record.command!=='copy'||record.field!=='field'||record.start!==1||record.end!==3)throw Error('Copy lost selection');
 open(field,1,3);choose('context.cut');record=calls.at(-1);
 if(record.command!=='cut'||record.field!=='field'||record.start!==1||record.end!==3)throw Error('Cut lost selection');
 let changed=0;field.addEventListener('input',()=>changed++);
 open(field,1,3);choose('context.paste');if(calls.at(-1).type!=='contextPaste')throw Error('Missing request');
 window.horizonContextPaste('XYZ');if(field.value!=='aXYZdef'||changed!==1)throw Error('Paste did not edit and notify');
 open(field,1,2);choose('context.paste');other.focus();window.horizonContextPaste('BAD');if(field.value!=='aXYZdef')throw Error('Late paste changed wrong field');
 open(ro,0,2);if([...document.querySelectorAll('.context-menu button')].some(x=>['context.cut','context.paste'].includes(x.textContent)))throw Error('Readonly edit');
 const modal=document.querySelector('#modal'),inside=document.querySelector('#modal-field');modal.showModal();inside.focus();inside.setSelectionRange(1,3);const bounds=inside.getBoundingClientRect();inside.dispatchEvent(new MouseEvent('contextmenu',{bubbles:true,clientX:bounds.left+10,clientY:bounds.top+10}));
 const menu=document.querySelector('.context-menu'),box=menu.getBoundingClientRect(),top=document.elementFromPoint(box.left+10,box.top+10);
 if(menu.parentElement!==modal||!menu.contains(top))throw Error('Context menu is hidden behind modal');
 choose('context.paste');window.horizonContextPaste('XYZ');if(inside.value!=='aXYZdef')throw Error('Modal paste failed');modal.close();
 open(field,0,1);if(menu.parentElement!==document.body)throw Error('Menu did not return to main window');
 document.body.dataset.test='pass';
}catch(error){document.body.dataset.test='fail: '+error.message;}
</script>'''
with tempfile.TemporaryDirectory(prefix='ha-context-') as tmp:
    page=Path(tmp)/'test.html';page.write_text(html,encoding='utf-8')
    edge='C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe'
    result=subprocess.run([edge,'--headless','--disable-gpu','--no-first-run','--user-data-dir='+str(Path(tmp)/'profile'),'--dump-dom',page.as_uri()],capture_output=True,text=True,encoding='utf-8',errors='replace',timeout=30,check=True)
    assert 'data-test="pass"' in result.stdout, result.stdout[-3000:]
print('Context menu copy/cut focus, paste, late response and read-only: passed in headless Edge')
