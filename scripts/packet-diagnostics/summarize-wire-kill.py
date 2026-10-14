"""Extract an auditable named death from decoded capture records; no live access.

Only the first C2/12 entry is used, avoiding assumptions about variable entry strides.
Names are read at the standard +22 offset and recorded as protocol-derived mappings.
"""
import argparse
import hashlib
import json
import pathlib


def first_character(frame):
    raw = bytes.fromhex(frame['hex'])
    if len(raw) < 41 or raw[:1] != b'\xc2' or raw[3] != 0x12 or not raw[4]:
        return None
    name = raw[27:37].split(b'\0', 1)[0].decode('ascii', errors='strict')
    if not name or any(ord(character) < 32 or ord(character) > 126 for character in name):
        return None
    raw_id = int.from_bytes(raw[5:7], 'big')
    return {'name': name, 'objectId': raw_id & 0x7fff, 'rawId': f'{raw_id:04X}',
        'idOffset': 5, 'nameOffset': 27, 'index': frame['index'], 'local': frame['local'],
        'tcpFrames': frame['tcpFrames'], 'hex': frame['hex']}


def summarize(folder, victim_name, killer_name, independent_hex=None):
    folder = pathlib.Path(folder)
    frames = [json.loads(line) for line in (folder / 'decoded.jsonl').read_text(encoding='utf-8').splitlines()]
    wanted = {victim_name, killer_name}
    mappings = []
    hero = []
    for frame in frames:
        if 'hex' not in frame:
            continue
        raw = bytes.fromhex(frame['hex'])
        if len(raw) == 12 and raw[:5] == bytes.fromhex('C10CF10001'):
            hero.append({'objectId': int.from_bytes(raw[5:7], 'big'), 'index': frame['index'], 'hex': frame['hex']})
        mapping = first_character(frame)
        if mapping and mapping['name'] in wanted:
            mappings.append(mapping)
    deaths = json.loads((folder / 'deaths.json').read_text())
    matches = []
    for death in deaths:
        before = [mapping for mapping in mappings if mapping['index'] < death['index']]
        victim = [mapping for mapping in before if mapping['name'] == victim_name and mapping['objectId'] == death['victimId']]
        killer = [mapping for mapping in before if mapping['name'] == killer_name and mapping['objectId'] == death['candidateKillerId']]
        if victim and killer:
            matches.append({'death': death, 'victimMapping': victim[-1], 'killerMapping': killer[-1],
                'victimMatchesConnectionPlayerId': any(item['objectId'] == death['victimId'] for item in hero)})
    result = {'victim': victim_name, 'userReportedKiller': killer_name,
        'connectionPlayerIds': hero, 'selectedNameMappings': mappings, 'matchingDeaths': matches,
        'interpretation': 'Named death supported by C1/17 ID fields, earlier C2/12 name mappings, connection player ID and user report. No per-hit source ID is asserted.'}
    if independent_hex:
        independently_reassembled = bytes.fromhex(pathlib.Path(independent_hex).read_text())
        wire_frames = [json.loads(line) for line in (folder / 'wire.jsonl').read_text().splitlines()]
        own_reassembly = b''.join(bytes.fromhex(frame['hex']) for frame in wire_frames)
        if own_reassembly != independently_reassembled:
            raise ValueError('Independent tshark reassembly does not match')
        result['independentTsharkReassembly'] = {'matches': True, 'bytes': len(own_reassembly),
            'sha256': hashlib.sha256(own_reassembly).hexdigest()}
    (folder / 'named-kill-evidence.json').write_text(json.dumps(result, indent=2), encoding='utf-8')
    selected = []
    for match in matches:
        epoch = float(match['death']['epoch'])
        selected.extend(frame for frame in frames if abs(float(frame['epoch']) - epoch) <= 2
                        and frame.get('opcode') in ('17', '18', '19', '1E', 'DC', 'F7', '26', '27'))
    (folder / 'kill-window.jsonl').write_text(''.join(json.dumps(frame) + '\n' for frame in selected), encoding='utf-8')
    print(json.dumps({'mappings': [{key: mapping[key] for key in ('name', 'objectId', 'index', 'local')} for mapping in mappings],
        'matchingDeaths': [match['death'] for match in matches], 'windowFrames': len(selected)}, indent=2))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--folder', required=True)
    parser.add_argument('--victim', required=True)
    parser.add_argument('--killer', required=True)
    parser.add_argument('--independent-hex')
    args = parser.parse_args()
    summarize(args.folder, args.victim, args.killer, args.independent_hex)
