from html.parser import HTMLParser
from pathlib import Path
import json
root = Path(__file__).resolve().parents[2]
locales = {lang: json.loads((root / 'WebUI/locales' / f'{lang}.json').read_text(encoding='utf-8')) for lang in ('ru','en')}
class Check(HTMLParser):
 def __init__(self): super().__init__(); self.stack=[]; self.keys=[]
 def handle_starttag(self,tag,attrs):
  names=[name for name,_ in attrs]
  assert len(names)==len(set(names)), f'duplicate attributes: {tag} {attrs}'
  if self.stack and self.stack[-1][1]: raise AssertionError(f'localized node contains child: {self.stack[-1]} -> {tag}')
  attrs=dict(attrs); key=attrs.get('data-i18n')
  self.keys.extend(value for name,value in attrs.items() if name in ('data-i18n','data-i18n-title','data-i18n-aria-label','data-i18n-placeholder'))
  if tag not in ('input','meta','link','br','img','hr'): self.stack.append((tag,key))
 def handle_endtag(self,tag):
  if self.stack and self.stack[-1][0]==tag: self.stack.pop()
 def handle_data(self,data):
  if self.stack and self.stack[-1][1]:
   assert locales['ru'][self.stack[-1][1]]==data, (self.stack[-1],data)
parser=Check(); parser.feed((root/'WebUI/index.html').read_text(encoding='utf-8'))
for key in parser.keys:
 for lang in locales: assert key in locales[lang], (lang,key)
assert len(parser.keys)>100
assert set(locales['ru'])==set(locales['en'])
print(f'Static localization: {len(parser.keys)} annotated attributes, locale parity and child safety passed.')
