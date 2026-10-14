"""Reassemble one direction of one TCP connection exported with documented tshark fields.

Columns: frame.number, frame.time_epoch, ip.src, tcp.srcport, ip.dst,
tcp.dstport, tcp.seq_raw, tcp.len, tcp.payload, retransmission, out_of_order.
Rejects conflicting overlaps and reports gaps without silently resynchronizing MU frames.
"""
import argparse
import collections
import datetime
import decimal
import importlib.util
import json
import pathlib

spec = importlib.util.spec_from_file_location('decode_c3', pathlib.Path(__file__).with_name('decode-c3.py'))
decoder = importlib.util.module_from_spec(spec)
spec.loader.exec_module(decoder)


def reassemble(rows):
    if not rows:
        raise ValueError('No payload segments')
    endpoints = {tuple(row[i] for i in (2, 3, 4, 5)) for row in rows}
    if len(endpoints) != 1:
        raise ValueError('Export mixes connections or directions')
    base = int(rows[0][6])
    cells = {}
    duplicates = 0
    for row in rows:
        data = bytes.fromhex(row[8].replace(':', ''))
        if len(data) != int(row[7]):
            raise ValueError('Truncated TCP payload')
        offset = ((int(row[6]) - base + (1 << 31)) % (1 << 32)) - (1 << 31)
        for i, byte in enumerate(data):
            position = offset + i
            if position in cells:
                if cells[position][0] != byte:
                    raise ValueError(f'Conflicting TCP overlap at offset {position}')
                duplicates += 1
            else:
                cells[position] = (byte, row[1], int(row[0]))
    positions = sorted(cells)
    gaps = []
    for left, right in zip(positions, positions[1:]):
        if right != left + 1:
            gaps.append({'start': left + 1, 'length': right - left - 1})
    return cells, positions, {'segments': len(rows), 'uniqueBytes': len(cells),
        'duplicateBytes': duplicates, 'gaps': gaps,
        'endpoints': dict(zip(('source', 'sourcePort', 'destination', 'destinationPort'), next(iter(endpoints))))}


LOCAL_OFFSET_HOURS = 3


def time_fields(epoch):
    time = datetime.datetime.fromtimestamp(float(epoch), datetime.timezone.utc)
    return {'epoch': epoch, 'utc': time.isoformat(), 'local': time.astimezone(datetime.timezone(datetime.timedelta(hours=LOCAL_OFFSET_HOURS))).isoformat()}


def analyze(tsv, executable, output):
    keys = decoder.receive_keys(executable)
    rows = [line.split('\t') for line in pathlib.Path(tsv).read_text(encoding='utf-8-sig').splitlines() if line.strip()]
    cells, positions, summary = reassemble(rows)
    output = pathlib.Path(output)
    output.mkdir(parents=True, exist_ok=False)
    if summary['gaps']:
        (output / 'summary.json').write_text(json.dumps(summary, indent=2))
        raise ValueError('TCP gaps found; no MU parsing attempted')
    start = positions[0]
    wire = bytes(cells[position][0] for position in positions)
    counts = collections.Counter()
    opcodes = collections.Counter()
    failures = []
    deaths = []
    gaps = []
    expected = None
    cursor = 0
    index = 0
    with (output / 'wire.jsonl').open('w', encoding='utf-8') as raw_file, (output / 'decoded.jsonl').open('w', encoding='utf-8') as decoded_file:
        while cursor < len(wire):
            header = 2 if wire[cursor] in (0xc1, 0xc3) else 3 if wire[cursor] in (0xc2, 0xc4) else 0
            if not header or len(wire) - cursor < header:
                failures.append({'offset': cursor, 'reason': 'Unknown or incomplete MU header'})
                break
            length = int.from_bytes(wire[cursor + 1:cursor + header], 'big')
            if length < header + 1 or cursor + length > len(wire):
                failures.append({'offset': cursor, 'length': length, 'available': len(wire) - cursor, 'reason': 'Invalid or incomplete MU frame'})
                break
            frame = wire[cursor:cursor + length]
            provenance = [cells[start + i] for i in range(cursor, cursor + length)]
            epoch = max((cell[1] for cell in provenance), key=decimal.Decimal)
            index += 1
            metadata = {'index': index, 'streamOffset': cursor, **time_fields(epoch),
                'tcpFrames': sorted({cell[2] for cell in provenance}), 'wireHeader': f'{frame[0]:02X}', 'wireLength': length}
            raw_file.write(json.dumps({**metadata, 'hex': frame.hex().upper()}) + '\n')
            counts[f'{frame[0]:02X}'] += 1
            try:
                decoded, counter = decoder.decode_frame(frame, keys)
                opcode = decoded[2 if decoded[0] == 0xc1 else 3]
                opcodes[f'{opcode:02X}'] += 1
                record = {**metadata, 'opcode': f'{opcode:02X}', 'counter': counter, 'hex': decoded.hex().upper()}
                if counter is not None:
                    if expected is not None and counter != expected:
                        gaps.append({'index': index, 'expected': expected, 'actual': counter, **time_fields(epoch)})
                    expected = (counter + 1) % 256
                if opcode == 0x17 and decoded[0] == 0xc1 and len(decoded) == 9:
                    death = {**record, 'victimId': int.from_bytes(decoded[3:5], 'big'),
                        'candidateSkillId': int.from_bytes(decoded[5:7], 'big'), 'candidateKillerId': int.from_bytes(decoded[7:9], 'big')}
                    deaths.append(death)
                decoded_file.write(json.dumps(record) + '\n')
            except ValueError as error:
                failure = {**metadata, 'error': str(error)}
                failures.append(failure)
                decoded_file.write(json.dumps(failure) + '\n')
            cursor += length
    summary.update({'frames': index, 'wireHeaderCounts': dict(counts), 'decodedOpcodeCounts': dict(sorted(opcodes.items())),
        'decodedFrames': sum(opcodes.values()), 'failures': failures, 'counterDiscontinuities': gaps,
        'parsedBytes': cursor, 'unparsedBytes': len(wire) - cursor,
        'firstPayloadTime': time_fields(min((row[1] for row in rows), key=decimal.Decimal)),
        'lastPayloadTime': time_fields(max((row[1] for row in rows), key=decimal.Decimal))})
    (output / 'summary.json').write_text(json.dumps(summary, indent=2), encoding='utf-8')
    (output / 'deaths.json').write_text(json.dumps(deaths, indent=2), encoding='utf-8')
    print(json.dumps({key: value for key, value in summary.items() if key not in ('failures', 'counterDiscontinuities')} | {
        'failureCount': len(failures), 'counterDiscontinuityCount': len(gaps), 'deathFrames': len(deaths)}, indent=2))


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--input', required=True)
    parser.add_argument('--exe', required=True)
    parser.add_argument('--output', required=True)
    parser.add_argument('--utc-offset-hours', type=int, required=True)
    args = parser.parse_args()
    LOCAL_OFFSET_HOURS = args.utc_offset_hours
    analyze(args.input, args.exe, args.output)
