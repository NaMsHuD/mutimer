"""Build the catalogue from the user's map/interval list, without inventing schedules."""
import json
from pathlib import Path
import re
from decimal import Decimal

ROOT = Path(__file__).resolve().parent.parent
CATEGORIES = {'ANCIENT / SET': 'ancient', 'SHARD OF CONDOR BOSSES': 'shard', 'OTHER HIGH VALUE': 'high-value'}

def slug(value):
    return re.sub(r'[^a-z0-9]+', '-', value.lower()).strip('-')

def seconds(value, unit):
    return int(Decimal(value) * (60 if unit == 'min' else 3600))

def rule(raw):
    if raw == 'Daily':
        return {'kind': 'daily', 'raw': raw, 'approximate': False, 'nominal_seconds': None, 'minimum_seconds': None, 'maximum_seconds': None, 'schedule_time': None}
    match = re.fullmatch(r'(~)?(\d+(?:\.\d+)?)(?:-(\d+(?:\.\d+)?))?(min|h)', raw)
    if not match:
        raise ValueError(raw)
    approx, low, high, unit = match.groups()
    return {'kind': 'window' if high else 'interval', 'raw': raw, 'approximate': bool(approx),
            'nominal_seconds': None if high else seconds(low, unit),
            'minimum_seconds': seconds(low, unit) if high else None,
            'maximum_seconds': seconds(high, unit) if high else None}

category = None
records = []
for line in (ROOT / 'data/user-boss-list.txt').read_text().splitlines():
    if not line or line.startswith('#'):
        continue
    if line.startswith('==='):
        category = CATEGORIES[line.strip('= ')]
        continue
    name, interval, locations = line.split(' - ')
    uncertain = '(not 100%)' in locations
    locations = locations.replace(' (not 100%)', '')
    expanded = []
    for location in locations.split(', '):
        match = re.fullmatch(r'Land of Trial (\d(?:/\d)*)', location)
        if match:
            expanded.extend('Land of Trial ' + part for part in match[1].split('/'))
        else:
            expanded.append('Land of Trial 1' if location == 'Land of Trial' else location)
    for location in expanded:
        # User confirmed unnumbered Land of Trial means part 1; keep the legacy part-1 ID.
        map_id = 'land-of-trial' if location == 'Land of Trial 1' else slug(location)
        base_id = slug(name) + '--' + map_id
        spawn_count = 2 if name == 'Ancient Lord (E)' and location in ('Dungeon 1', 'Dungeon 2') else None
        slots = range(1, spawn_count + 1) if spawn_count else (None,)
        for slot in slots:
            records.append({'id': base_id if slot in (None, 1) else base_id + '--' + str(slot),
                            'boss_id': slug(name), 'name': name,
                            'display_name': f'{name} {slot}' if slot else None,
                            'map': location, 'category': category, 'respawn': rule(interval),
                            'spawn_count': spawn_count, 'spawn_slot': slot,
                            'spawn_group': base_id if spawn_count else None,
                            'uncertain': uncertain, 'uncertainty_note': 'Not 100% — clarification needed' if uncertain else None,
                            'evidence': 'user_configuration_2026-10-18' if spawn_count else 'user_configuration_2026-10-12'})
assert len({r['id'] for r in records}) == len(records), 'Duplicate boss/location identity'
catalogue = {'schema_version': 3, 'profile': {'realm': 'Asgard', 'client_language': 'English'},
             'source': {'records_obtained_from': 'user-supplied full mob list and Dungeon-part corrections', 'date': '2026-10-18', 'independently_verified': False},
             'records': records}
(ROOT / 'data/boss-catalogue.json').write_text(json.dumps(catalogue, ensure_ascii=False, indent=2) + '\n')
print(f'{len(set(r["name"] for r in records))} boss types, {len(records)} boss/location rows, {len(set(r["map"] for r in records))} locations')
