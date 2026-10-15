"""Exact-build offline evidence only: no process handles, injection, or network calls."""
import hashlib
import json
import pathlib
import struct
import sys

if len(sys.argv) < 3:
    raise SystemExit('inspect-economy-code.py Main.exe OUTPUT.json [capstone_directory]')
if len(sys.argv) > 3:
    sys.path.insert(0, sys.argv[3])
import capstone

raw = pathlib.Path(sys.argv[1]).read_bytes()
assert hashlib.sha256(raw).hexdigest() == '9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6'
pe = struct.unpack_from('<I', raw, 60)[0]
table = pe + 24 + struct.unpack_from('<H', raw, pe + 20)[0]
sections = [struct.unpack_from('<III', raw, table + i * 40 + 12) for i in range(struct.unpack_from('<H', raw, pe + 6)[0])]

def offset(address):
    rva = address - 0x400000
    for va, size, start in sections:
        if va <= rva < va + size:
            return start + rva - va
    raise ValueError(hex(address))

engine = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_32)
ranges = {
    'mix_loader': (0x4b6270, 0x430),
    'rate_calculation_and_override': (0x4b462d, 0xc2),
    'formula_evaluator': (0x4b5f60, 0x1c0),
    'luck_25_value': (0x4b60ef, 0x30),
    'received_override': (0x655737, 0x1d),
    'fb_dispatch_call': (0x676ab0, 0x10),
    'msvc_client_prng': (0x86935e, 0x21),
    'lottery_ticket_label_usage': (0x510bb0, 0x90),
}
evidence = {}
for name, (address, size) in ranges.items():
    start = offset(address)
    evidence[name] = [dict(address=f'{i.address:08x}', bytes=i.bytes.hex(), instruction=f'{i.mnemonic} {i.op_str}') for i in engine.disasm(raw[start:start + size], address)]

subcodes = []
for value in range(1, 51):
    index = raw[offset(0x655950) + value - 1]
    target = struct.unpack_from('<I', raw, offset(0x6558ec) + index * 4)[0]
    if target == 0x655737:
        subcodes.append(value)
assert subcodes == [12]
assert any('0x144' in i['instruction'] for i in evidence['rate_calculation_and_override'])
assert any('0x343fd' in i['instruction'] for i in evidence['msvc_client_prng'])
assert any('0x269ec3' in i['instruction'] for i in evidence['msvc_client_prng'])
evidence['rate_override_packet'] = {'opcode': 'FB', 'subcode': '0C', 'value_byte_offset': 4, 'global': '009e3c0c', 'verification': 'static, not observed in inspected saved traffic'}
pathlib.Path(sys.argv[2]).write_text(json.dumps(evidence, indent=2) + '\n', encoding='utf-8')
print('Verified offline loader, rate cap/override, FB/0C routing and client PRNG evidence.')
