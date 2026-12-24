"""Evidence selection for MGE's rotating and sometimes unnamed autosaves."""
import os
from pathlib import Path
import struct
import tempfile
import unittest

from capture_peer_save import capture


class CaptureTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.target = self.root / 'host2.NET'
        marker = self.root / 'run-start'
        marker.touch()
        os.utime(marker, (10, 10))

    def save(self, name, turn=2, mask=6, timestamp=11):
        data = bytearray(48)
        data[:12] = b'CIVILIZE\x00\x1a\x2c\x00'
        struct.pack_into('<h', data, 28, turn)
        data[47] = mask
        path = self.root / name
        path.write_bytes(data)
        os.utime(path, (timestamp, timestamp))

    def test_blank_ruler_after_rotation(self):
        self.save('Sc_Auto.NET', timestamp=9)
        self.save('_Auto.NET', turn=3)
        self.save('Ca_Auto.NET', mask=4)
        self.save('_Auto2.net')
        self.assertEqual(capture(self.root, self.target, 2, 6)[0], '_Auto2.net')
        self.assertEqual(self.target.read_bytes(), (self.root / '_Auto2.net').read_bytes())
        with self.assertRaises(FileExistsError):
            capture(self.root, self.target, 2, 6)

    def test_missing_and_ambiguous_do_not_publish(self):
        self.save('Sc_Auto.NET', timestamp=10)
        with self.assertRaisesRegex(ValueError, 'found 0'):
            capture(self.root, self.target, 2, 6)
        self.save('_Auto.NET')
        self.save('_Auto2.NET')
        with self.assertRaisesRegex(ValueError, 'found 2'):
            capture(self.root, self.target, 2, 6)
        self.assertFalse(self.target.exists())
