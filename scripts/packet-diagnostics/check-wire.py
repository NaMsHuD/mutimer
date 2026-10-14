"""TCP reassembly checks independent of the real capture."""
import importlib.util
import pathlib
import unittest

spec = importlib.util.spec_from_file_location('analyze_wire', pathlib.Path(__file__).with_name('analyze-wire.py'))
wire = importlib.util.module_from_spec(spec)
spec.loader.exec_module(wire)


def row(sequence, data, frame=1):
    return [str(frame), '1792003882.250220800', 'server', '56080', 'client', '52514', str(sequence), str(len(data)), data.hex()]


class Checks(unittest.TestCase):
    def test_out_of_order_and_duplicates(self):
        cells, positions, summary = wire.reassemble([row(103, b'def'), row(100, b'abc', 2), row(102, b'cde', 3)])
        self.assertEqual(bytes(cells[position][0] for position in positions), b'abcdef')
        self.assertEqual(summary['duplicateBytes'], 3)
        self.assertEqual(summary['gaps'], [])
        self.assertEqual(cells[-1][2], 2)

    def test_conflict(self):
        with self.assertRaisesRegex(ValueError, 'Conflicting'):
            wire.reassemble([row(100, b'abc'), row(102, b'X')])

    def test_gap(self):
        _, _, summary = wire.reassemble([row(100, b'abc'), row(105, b'X')])
        self.assertEqual(summary['gaps'], [{'start': 3, 'length': 2}])

    def test_wrap(self):
        cells, positions, summary = wire.reassemble([row(0xfffffffe, b'ab'), row(0, b'cd')])
        self.assertEqual(bytes(cells[position][0] for position in positions), b'abcd')
        self.assertEqual(summary['gaps'], [])

    def test_mixed_direction(self):
        other = row(103, b'def')
        other[2] = 'other server'
        with self.assertRaisesRegex(ValueError, 'mixes'):
            wire.reassemble([row(100, b'abc'), other])

    def test_truncated_payload(self):
        truncated = row(100, b'abc')
        truncated[7] = '4'
        with self.assertRaisesRegex(ValueError, 'Truncated'):
            wire.reassemble([truncated])


unittest.main()
