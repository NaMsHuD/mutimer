"""Find exact-build C3 context references without opening a process or socket."""
import hashlib
import pathlib
import struct
import sys

sys.path.insert(0, sys.argv[2])
import capstone

raw = pathlib.Path(sys.argv[1]).read_bytes()
if hashlib.sha256(raw).hexdigest() != '9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6':
    raise SystemExit('Unsupported executable')
pe = struct.unpack_from('<I', raw, 60)[0]
table = pe + 24 + struct.unpack_from('<H', raw, pe + 20)[0]
targets = {0x5ae90d8, 0x5ae9090}
md = capstone.Cs(capstone.CS_ARCH_X86, capstone.CS_MODE_32)
md.detail = True
for i in range(struct.unpack_from('<H', raw, pe + 6)[0]):
    section = table + 40 * i
    va, size, offset = struct.unpack_from('<III', raw, section + 12)
    if not struct.unpack_from('<I', raw, section + 36)[0] & 0x20000000:
        continue
    for target in targets:
        needle = struct.pack('<I', target)
        pos = raw.find(needle, offset, offset + size)
        while pos >= 0:
            # These context references are mov ecx, immediate, not arbitrary decoding windows.
            if raw[pos - 1] == 0xb9:
                start = pos - 1
                print(f'CONTEXT {target:08x}')
                for ins in md.disasm(raw[start:start + 48], 0x400000 + va + start - offset):
                    print(f'{ins.address:08x} {ins.mnemonic:7s} {ins.op_str}')
            pos = raw.find(needle, pos + 4, offset + size)
