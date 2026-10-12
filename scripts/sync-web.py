import json
from pathlib import Path

root = Path(__file__).resolve().parent.parent
web = root / 'src/MuTimer.Desktop/Web'
data = json.loads((root / 'data/boss-catalogue.json').read_text())
data['migration_records'] = json.loads((root / 'data/previous-catalogue.json').read_text())['records']
template = (web / 'index.template.html').read_text()
(web / 'index.html').write_text(template.replace('{{CATALOGUE}}', json.dumps(data, ensure_ascii=False, separators=(',', ':'))))
print('Updated embedded catalogue.')
