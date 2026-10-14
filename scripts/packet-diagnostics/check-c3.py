"""Offline synthetic checks plus captured Bless combat regression vectors."""
import importlib.util
import pathlib
import random
import struct
import sys
import contextlib
import io
import json
import tempfile
from types import SimpleNamespace
import unittest

spec = importlib.util.spec_from_file_location('decode_c3', pathlib.Path(__file__).with_name('decode-c3.py'))
decoder = importlib.util.module_from_spec(spec)
spec.loader.exec_module(decoder)
EXECUTABLE = sys.argv[1]
KEYS = decoder.receive_keys(EXECUTABLE)
sys.argv = sys.argv[:1]


def fixture_block(data):
    """Independent inverse equations + string-based packing, for tests only."""
    padded = data.ljust(8, b'\0')
    modulus, decrypt, xor = KEYS
    intermediate = []
    previous = 0
    for i, word in enumerate(struct.unpack('<4H', padded)):
        value = ((word ^ xor[i] ^ previous) * pow(decrypt[i], -1, modulus[i])) % modulus[i]
        intermediate.append(value)
        previous = value & 65535
    packed = intermediate[:]
    for i in range(3):
        packed[i] ^= xor[i] ^ (intermediate[i + 1] & 65535)
    bits = ''
    for value in packed:
        bits += f'{value & 255:08b}{(value >> 8) & 255:08b}{value >> 16:02b}'
    checksum = 0xf8
    for byte in padded:
        checksum ^= byte
    return int(bits, 2).to_bytes(9, 'big') + bytes([len(data) ^ checksum ^ 0x3d, checksum])


def fixture_frame(content, large=False):
    payload = b''.join(fixture_block(content[i:i + 8]) for i in range(0, len(content), 8))
    header = 3 if large else 2
    return bytes([0xc4 if large else 0xc3]) + (len(payload) + header).to_bytes(header - 1, 'big') + payload


class Checks(unittest.TestCase):
    def test_real_bless_combat_vectors(self):
        path = pathlib.Path(__file__).with_name('fixtures') / 'c3-bless-receive.json'
        for case in json.loads(path.read_text())['cases']:
            result, _ = decoder.decode_frame(bytes.fromhex(case['wireHex']), KEYS)
            self.assertEqual(result.hex().upper(), case['decodedHex'])

    def test_initializer(self):
        self.assertEqual(KEYS[0], [0x1272c, 0x1080f, 0x12e6b, 0x11988])

    def test_blocks(self):
        rng = random.Random(20261014)
        for length in range(1, 9):
            for _ in range(64):
                data = rng.randbytes(length)
                self.assertEqual(decoder.decode_block(fixture_block(data), KEYS), data)

    def test_frames(self):
        rng = random.Random(42)
        for large in (False, True):
            for size in (2, 7, 8, 9, 15, 16, 17, 96, 180):
                content = rng.randbytes(size)
                wire = fixture_frame(content, large)
                result, counter = decoder.decode_frame(wire, KEYS)
                header = 3 if large else 2
                self.assertEqual(counter, content[0])
                self.assertEqual(result[header:], content[1:])
                self.assertEqual(result[0], 0xc2 if large else 0xc1)
                self.assertEqual(int.from_bytes(result[1:header], 'big'), len(result))

    def test_plaintext(self):
        for frame in (bytes.fromhex('C109174AB700004C0D'), bytes.fromhex('C200051201')):
            self.assertEqual(decoder.decode_frame(frame, KEYS), (frame, None))

    def test_checksum_rejected(self):
        frame = bytearray(fixture_frame(bytes.fromhex('00174AB700004C0D')))
        frame[-1] ^= 1
        with self.assertRaisesRegex(ValueError, 'checksum'):
            decoder.decode_frame(frame, KEYS)

    def test_invalid_lengths(self):
        for frame in (b'', bytes.fromhex('C30D'), bytes.fromhex('C3040000'), bytes.fromhex('C103')):
            with self.assertRaises(ValueError):
                decoder.decode_frame(frame, KEYS)

    def test_short_interior_block(self):
        payload = fixture_block(b'123') + fixture_block(b'12345678')
        with self.assertRaisesRegex(ValueError, 'Short block'):
            decoder.decode_frame(bytes([0xc3, len(payload) + 2]) + payload, KEYS)

    def test_stream_accounting_and_counter_wrap(self):
        with tempfile.TemporaryDirectory() as folder:
            source = pathlib.Path(folder) / 'wire.txt'
            output = pathlib.Path(folder) / 'decoded.jsonl'
            source.write_text('\n'.join(fixture_frame(bytes([counter, 0x17, 1])).hex()
                                        for counter in (255, 0, 2)) + '\nC3040000\n', encoding='utf-8')
            stream = io.StringIO()
            args = SimpleNamespace(exe=EXECUTABLE, input=str(source), output=str(output))
            with contextlib.redirect_stdout(stream):
                self.assertEqual(decoder.run(args), 1)
            summary = json.loads(stream.getvalue())
            self.assertEqual(summary['counts']['decryptedFrames'], 3)
            self.assertEqual(summary['counts']['rejectedFrames'], 1)
            self.assertEqual(summary['counts']['counterDiscontinuities'], 1)
            self.assertEqual(summary['opcodeCounts'], {'17': 3})
            records = [json.loads(line) for line in output.read_text().splitlines()]
            self.assertFalse(records[1]['counterDiscontinuity'])
            self.assertEqual(records[2]['expectedCounter'], 1)
            with self.assertRaises(FileExistsError):
                decoder.run(args)

    def test_wrong_build_refused(self):
        with tempfile.TemporaryDirectory() as folder:
            path = pathlib.Path(folder) / 'wrong.exe'
            path.write_bytes(b'not the supported executable')
            with self.assertRaisesRegex(ValueError, 'SHA-256'):
                decoder.receive_keys(path)


unittest.main()
