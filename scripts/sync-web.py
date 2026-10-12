import json
from pathlib import Path

root = Path(__file__).resolve().parent.parent
web = root / 'src/MuTimer.Desktop/Web'
data = json.loads((root / 'data/boss-catalogue.json').read_text())
data['migration_records'] = json.loads((root / 'data/previous-catalogue.json').read_text())['records']
template = (web / 'index.template.html').read_text()
events = json.loads((root / 'data/event-catalogue.json').read_text())
classes = json.loads((root / 'data/class-formulas.json').read_text())
(web / 'index.html').write_text(template.replace('{{CATALOGUE}}', json.dumps(data, ensure_ascii=False, separators=(',', ':'))).replace('{{EVENTS}}', json.dumps(events, ensure_ascii=False, separators=(',', ':'))).replace('{{CLASSES}}',json.dumps(classes,separators=(',',':'))))
print('Updated embedded catalogue.')
