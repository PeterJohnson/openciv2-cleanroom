"""Desktop driver resource envelopes, including historical captures."""

import hashlib
import struct
import sys
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools/dotnet"))
from run_native_scenario_desktop import scenario_checkpoint


def sealed(data):
    return data + hashlib.sha256(data).digest()


def wrap(block, length=None):
    return sealed(
        b"OC2DSK03"
        + struct.pack("<i", 4)
        + b"save"
        + struct.pack("<i", len(block) if length is None else length)
        + block
    )


class DesktopResources(unittest.TestCase):
    def test_resource_versions(self):
        for version in range(1, 11):
            self.assertEqual(
                scenario_checkpoint(wrap(sealed(f"OC2GRC{version:02d}body".encode()))),
                b"save",
            )

    def test_corrupt(self):
        valid = sealed(b"OC2GRC09body")
        for block in (
            sealed(b"OC2GRC00body"),
            sealed(b"OC2GRC11body"),
            sealed(b"OC2GRC09"),
            valid[:-1],
            valid[:-2] + b"xx",
        ):
            with self.assertRaises(AssertionError):
                scenario_checkpoint(wrap(block))
        for n in (-1, len(valid) - 1, len(valid) + 1):
            with self.assertRaises(AssertionError):
                scenario_checkpoint(wrap(valid, n))
        with self.assertRaises(AssertionError):
            scenario_checkpoint(wrap(valid)[:-1])
