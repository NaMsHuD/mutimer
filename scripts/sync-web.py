import json
from pathlib import Path

root = Path(__file__).resolve().parent.parent
web = root / 'src/MuTimer.Desktop/Web'
catalogue_path = root / 'data/boss-catalogue.json'
try:
    catalogue_text = catalogue_path.read_text(encoding='utf-8')
except UnicodeDecodeError:
    catalogue_text = catalogue_path.read_text(encoding='cp1252')
data = json.loads(catalogue_text)
data['migration_records'] = json.loads((root / 'data/previous-catalogue.json').read_text(encoding='utf-8'))['records']
template = (web / 'index.template.html').read_text(encoding='utf-8')
events = json.loads((root / 'data/event-catalogue.json').read_text(encoding='utf-8'))
classes = json.loads((root / 'data/class-formulas.json').read_text(encoding='utf-8'))
quests = json.loads((root / 'data/quest-catalogue.json').read_text(encoding='utf-8'))
for key, value in {'CATALOGUE': data, 'EVENTS': events, 'CLASSES': classes, 'QUESTS': quests}.items():
    template = template.replace('{{' + key + '}}', json.dumps(value, ensure_ascii=False, separators=(',', ':')).replace('<', '\\u003c'))
(web / 'index.html').write_text(template, encoding='utf-8')
print('Updated embedded catalogues.')
