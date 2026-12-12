"""Classification is separate from selecting or executing a classic input."""
from pathlib import Path
import sys
import tempfile
import unittest

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "tools"))
from inventory_classic_text import inspect


class InventoryTests(unittest.TestCase):
    def test_selection_and_ancillary_files(self):
        with tempfile.TemporaryDirectory() as root:
            directory = Path(root)
            for name in ("README.TXT", "GAME.FRE", "CITYPREF.GER", "events1.txt", "events2.dat",
                         "other.txt", "Rome.txt", "Final.scn", "Final.SPA", "SC.txt", "HELP.txt"):
                (directory / name).write_bytes(b"@AUTOBUILD")
            report = inspect(directory, "Final.scn", "events2.dat")
            rows = {row["file"]: row for row in report}
            self.assertEqual(rows["README.TXT"]["disposition"], "documentation-only")
            self.assertEqual(rows["GAME.FRE"]["component"], "text")
            self.assertEqual(rows["HELP.txt"]["component"], "text")
            self.assertEqual(rows["CITYPREF.GER"]["component"], "cityPreferences")
            self.assertEqual(rows["events2.dat"]["component"], "events")
            self.assertEqual(rows["Final.SPA"]["component"], "documents + text")
            self.assertEqual(rows["SC.txt"]["disposition"], "legacy-unconfirmed")
            for name in ("other.txt", "events1.txt", "Rome.txt"):
                self.assertEqual(rows[name]["disposition"], "unclassified/ancillary")
                self.assertEqual((directory / name).read_bytes(), b"@AUTOBUILD")
            with self.assertRaises(ValueError):
                inspect(directory, "../Final.scn")
            with self.assertRaises(ValueError):
                inspect(directory, events="absent")
