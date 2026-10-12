"""Decode the public client's terrain attributes; no semantic region inference."""
import argparse
import hashlib
import json
import struct
from collections import Counter
from pathlib import Path

parser = argparse.ArgumentParser()
parser.add_argument('asset', type=Path, help='MuMain Data/World2/EncTerrain2.att')
parser.add_argument('--output', type=Path, default=Path('artifacts/dungeon-terrain.svg'))
parser.add_argument('--gate-asset', type=Path)
parser.add_argument('--move-asset', type=Path)
args = parser.parse_args()
raw = args.asset.read_bytes()
key = bytes.fromhex('d1 73 52 f6 d2 9a cb 27 3e af 59 31 37 b3 e7 a2')
previous = 0x5e
decoded = bytearray()
for index, byte in enumerate(raw):
    decoded.append(((byte ^ key[index % 16]) - previous) & 255)
    previous = (byte + 0x3d) & 255
bux = bytes.fromhex('fc cf ab')
decoded = bytes(byte ^ bux[index % 3] for index, byte in enumerate(decoded))
if decoded[:4] != bytes([0, 2, 255, 255]) or len(decoded) != 256 * 256 + 4:
    raise ValueError('Not the expected byte-based Dungeon terrain format. No region was inferred.')
attributes = decoded[4:]
counts = Counter(attributes)
metadata = dict(asset_sha256=hashlib.sha256(raw).hexdigest(), header=list(decoded[:4]),
                counts=dict(counts), integrity_sentinel_227_120=attributes[120 * 256 + 227],
                dungeon_part_boundary='unverified')
if bool(args.gate_asset) != bool(args.move_asset):
    raise ValueError('Provide both --gate-asset and --move-asset for warp references.')
if args.gate_asset:
    gate_raw, move_raw = args.gate_asset.read_bytes(), args.move_asset.read_bytes()
    def bux_decode(data):
        return bytes(byte ^ bux[index % 3] for index, byte in enumerate(data))
    if len(gate_raw) != 512 * 14:
        raise ValueError('Unsupported gate record format.')
    count = struct.unpack_from('<i', move_raw)[0]
    if count < 0 or len(move_raw) < 4 + count * 84:
        raise ValueError('Unsupported move record format.')
    anchors = []
    for index in range(count):
        record = bux_decode(move_raw[4+index*84:4+(index+1)*84])
        name = record[4:36].split(b'\0')[0].decode('utf-8')
        if 'dungeon' not in name.lower(): continue
        gate = struct.unpack_from('<i', record, 80)[0]
        if not 0 <= gate < 512: raise ValueError('Invalid gate reference.')
        destination = bux_decode(gate_raw[gate*14:(gate+1)*14])
        anchors.append(dict(name=name, gate=gate, map=destination[1], rectangle=list(destination[2:6])))
    metadata['reference_warp_destinations'] = anchors
    metadata['reference_asset_hashes'] = {str(file.name):hashlib.sha256(file.read_bytes()).hexdigest() for file in [args.gate_asset,args.move_asset]}
colors = {0:'#aad6bb', 4:'#5d6965', 8:'#172824', 12:'#303c38', 14:'#e3bc74'}
parts = ['<svg xmlns="http://www.w3.org/2000/svg" width="800" height="860" viewBox="0 0 800 860">',
         '<rect width="800" height="860" fill="#101713"/>',
         '<g font-family="sans-serif" fill="#dce7de">',
         '<text x="48" y="32" font-size="21">Dungeon terrain · World2</text>',
         '<text x="48" y="57" font-size="13">Tile coordinates only. Dungeon 1/2 labels and boundary are unverified.</text></g>']
scale = 2.5
for y in range(256):
    row = attributes[y * 256:(y + 1) * 256]
    x = 0
    while x < 256:
        end = x + 1
        while end < 256 and row[end] == row[x]: end += 1
        parts.append(f'<rect x="{64+x*scale}" y="{92+(255-y)*scale}" width="{(end-x)*scale}" height="2.5" fill="{colors.get(row[x], "#bc83b7")}"/>')
        x = end
parts.append('<g fill="none" stroke="#829088" stroke-width=".5">')
for tile in [0,32,64,96,128,160,192,224,255]:
    parts.append(f'<path d="M{64+tile*scale} 92V732 M64 {92+(255-tile)*scale}H704" opacity=".3"/>')
parts.append('</g><g font-family="sans-serif" fill="#c0cfc4" font-size="11">')
for tile in [0,32,64,96,128,160,192,224,255]:
    parts.append(f'<text x="{64+tile*scale}" y="750" text-anchor="middle">{tile}</text><text x="54" y="{96+(255-tile)*scale}" text-anchor="end">{tile}</text>')
parts.append('<text x="370" y="771">X (tiles)</text><text x="17" y="405">Y</text>')
parts.append('<text x="48" y="802">Light green: attribute 0 · Gray: NOMOVE (4) · Dark: NOGROUND (8)</text>')
parts.append('<text x="48" y="823">Combined flags: 12 / 14. Collision flags do not identify named Dungeon parts.</text>')
parts.append('</g></svg>')
args.output.parent.mkdir(parents=True, exist_ok=True)
args.output.write_text('\n'.join(parts)+'\n')
args.output.with_suffix('.json').write_text(json.dumps(metadata, indent=2)+'\n')
print(json.dumps(metadata))
