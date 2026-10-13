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
(web / 'index.html').write_text(template.replace('{{CATALOGUE}}', json.dumps(data, ensure_ascii=False, separators=(',', ':'))).replace('{{EVENTS}}', json.dumps(events, ensure_ascii=False, separators=(',', ':'))).replace('{{CLASSES}}',json.dumps(classes,separators=(',',':'))), encoding='utf-8')
print('Updated embedded catalogue.')
