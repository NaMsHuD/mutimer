"""Offline receive-only MU C3/C4 decoder for the profiled October Bless executable.

Input: one complete inbound wire frame per line, as hex or JSON with a hex field.
No sockets, process access, capture driver, injection, or outbound packet support.
"""
import argparse
import collections
import hashlib
import json
import pathlib
import struct
import sys

EXPECTED = '9d81f75cfe64ffcffb4941a5efeefe646990cdd544277fca16278324a9a67ae6'


def receive_keys(executable):
    raw = pathlib.Path(executable).read_bytes()
    if hashlib.sha256(raw).hexdigest() != EXPECTED:
        raise ValueError('Unsupported executable SHA-256')
    pe = struct.unpack_from('<I', raw, 60)[0]
    table = pe + 24 + struct.unpack_from('<H', raw, pe + 20)[0]
    rva = 0x67d850 - 0x400000
    for i in range(struct.unpack_from('<H', raw, pe + 6)[0]):
        section = table + i * 40
        va, size, offset = struct.unpack_from('<III', raw, section + 12)
        if va <= rva and rva + 0x57 <= va + size:
            start = offset + rva - va
            code = raw[start:start + 0x57]
            break
    else:
        raise ValueError('Receive-key initializer is not file backed')
    fields = {}
    for i in range(12):
        instruction = code[i * 7:(i + 1) * 7]
        if instruction[:2] != b'\xc7\x41':
            raise ValueError('Unexpected receive-key initializer instruction')
        fields[instruction[2]] = struct.unpack_from('<I', instruction, 3)[0]
    if code[84:87] != b'\xc2\x04\x00':
        raise ValueError('Unexpected receive-key initializer return')
    return tuple([fields[base + 4 * i] for i in range(4)] for base in (4, 0x24, 0x34))


def read_bits(data, offset, count):
    value = 0
    for bit in range(offset, offset + count):
        value = (value << 1) | ((data[bit // 8] >> (7 - bit % 8)) & 1)
    return value


def decode_block(block, keys):
    if len(block) != 11:
        raise ValueError('Encrypted block must contain 11 bytes')
    modulus, multiplier, xor = keys
    ring = []
    for i in range(4):
        word = read_bits(block, 18 * i, 16)
        ring.append(((word & 255) << 8) | (word >> 8) | (read_bits(block, 18 * i + 16, 2) << 16))
    for i in range(2, -1, -1):
        ring[i] ^= xor[i] ^ (ring[i + 1] & 65535)
    decoded = bytearray()
    for i in range(4):
        # Native IMUL truncates to unsigned 32 bits before unsigned DIV.
        word = (((ring[i] * multiplier[i]) & 0xffffffff) % modulus[i]) ^ xor[i]
        if i:
            word ^= ring[i - 1] & 65535
        decoded += struct.pack('<H', word & 65535)
    checksum = 0xf8
    for byte in decoded:
        checksum ^= byte
    if checksum != block[10]:
        raise ValueError('Block checksum mismatch')
    length = block[9] ^ block[10] ^ 0x3d
    if not 1 <= length <= 8:
        raise ValueError('Invalid decoded block length')
    return bytes(decoded[:length])


def decode_frame(frame, keys):
    if not frame or frame[0] not in (0xc1, 0xc2, 0xc3, 0xc4):
        raise ValueError('Unknown MU header')
    header = 2 if frame[0] in (0xc1, 0xc3) else 3
    if len(frame) < header + 1 or int.from_bytes(frame[1:header], 'big') != len(frame):
        raise ValueError('Frame length mismatch or missing opcode')
    if frame[0] in (0xc1, 0xc2):
        return frame, None
    payload = frame[header:]
    if len(payload) % 11:
        raise ValueError('Encrypted payload length is not a multiple of 11')
    chunks = [decode_block(payload[i:i + 11], keys) for i in range(0, len(payload), 11)]
    if any(len(chunk) != 8 for chunk in chunks[:-1]):
        raise ValueError('Short block before end of packet')
    content = b''.join(chunks)
    if len(content) < 2:
        raise ValueError('Missing decoded counter or opcode')
    result = bytes([frame[0] - 2]) + (header + len(content) - 1).to_bytes(header - 1, 'big') + content[1:]
    return result, content[0]


def run(args):
    keys = receive_keys(args.exe)
    totals = collections.Counter({key: 0 for key in (
        'inputFrames', 'decryptedFrames', 'plaintextFrames', 'savedFrames',
        'rejectedFrames', 'counterDiscontinuities')})
    opcodes = collections.Counter()
    expected_counter = None
    source = pathlib.Path(args.input).resolve()
    destination = pathlib.Path(args.output).resolve()
    if source == destination or pathlib.Path(args.exe).resolve() == destination:
        raise ValueError('Output must not overwrite an input')
    # Refuse to overwrite any previous result.
    with source.open(encoding='utf-8-sig') as incoming, destination.open('x', encoding='utf-8') as outgoing:
        for line_number, line in enumerate(incoming, 1):
            if not line.strip():
                continue
            totals['inputFrames'] += 1
            try:
                record = json.loads(line) if line.lstrip().startswith('{') else {'hex': line.strip()}
                raw = bytes.fromhex(record['hex'])
                decoded, counter = decode_frame(raw, keys)
                opcode = decoded[2 if decoded[0] == 0xc1 else 3]
                result = {'line': line_number, 'wireHeader': f'{raw[0]:02X}', 'hex': decoded.hex().upper(),
                          'opcode': f'{opcode:02X}', 'counter': counter, 'counterDiscontinuity': False}
                if counter is not None:
                    totals['decryptedFrames'] += 1
                    if expected_counter is not None and counter != expected_counter:
                        totals['counterDiscontinuities'] += 1
                        result.update(counterDiscontinuity=True, expectedCounter=expected_counter)
                    expected_counter = (counter + 1) & 255
                else:
                    totals['plaintextFrames'] += 1
                opcodes[f'{opcode:02X}'] += 1
                totals['savedFrames'] += 1
            except (ValueError, KeyError, TypeError) as error:
                totals['rejectedFrames'] += 1
                result = {'line': line_number, 'error': str(error)}
            outgoing.write(json.dumps(result) + '\n')
    print(json.dumps({'executableSha256': EXPECTED, 'counts': dict(totals), 'opcodeCounts': dict(sorted(opcodes.items())),
                      'scope': 'Offline complete inbound frames; counter gaps are not proven network loss.'}, indent=2))
    return 1 if totals['rejectedFrames'] else 0


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--exe', required=True)
    parser.add_argument('--input', required=True)
    parser.add_argument('--output', required=True)
    options = parser.parse_args()
    try:
        sys.exit(run(options))
    except (ValueError, OSError) as error:
        parser.exit(2, f'{error}\n')
