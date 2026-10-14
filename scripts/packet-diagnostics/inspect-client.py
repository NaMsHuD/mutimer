"""Offline, exact-build-only disassembly. Requires locally installed Capstone."""
import hashlib
import pathlib
import struct
import sys

EXPECTED = '9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6'
if len(sys.argv) < 4:
    raise SystemExit('inspect-client.py Main.exe HEX_ADDRESS HEX_SIZE [capstone_module_directory]')
if len(sys.argv) > 4:
    sys.path.insert(0, sys.argv[4])
import capstone

raw = pathlib.Path(sys.argv[1]).read_bytes()
assert hashlib.sha256(raw).hexdigest() == EXPECTED, 'Unsupported executable'
pe = struct.unpack_from('<I', raw, 60)[0]
count = struct.unpack_from('<H', raw, pe + 6)[0]
table = pe + 24 + struct.unpack_from('<H', raw, pe + 20)[0]
address, size = int(sys.argv[2], 16), int(sys.argv[3], 16)
rva = address - 0x400000
for i in range(count):
    section = table + i * 40
    va, raw_size, offset = struct.unpack_from('<III', raw, section + 12)
    if va <= rva < va + raw_size:
        start = offset + rva - va
        md = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_32)
        for instruction in md.disasm(raw[start:start+size], address):
            print(f'{instruction.address:08x} {instruction.bytes.hex():24s} {instruction.mnemonic:7s} {instruction.op_str}')
        break
else:
    raise ValueError('Address outside a file-backed PE section')
