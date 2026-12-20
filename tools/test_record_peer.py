"""Regression checks for private mixed-peer evidence."""
import contextlib
import hashlib
import io
import json
from pathlib import Path
import tempfile
import unittest
from unittest.mock import patch

import record_peer


class TimelineTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.tcp = self.root / "timeline-1.tsv"
        self.udp = self.root / "timeline-2.tsv"
        self.data = "12\ttcp-a-rx.bin\t2\n15\ttcp-a-tx.bin\t3\n15\ttcp-a-rx.bin\t6\n"
        self.tcp.write_bytes(self.data.encode())
        self.udp.write_bytes(b"100\tudp-b-rx.bin\t2\n")
        self.streams = []
        for name, sizes in [("tcp-a-rx.bin", [3, 5]), ("tcp-a-tx.bin", [3]), ("udp-b-rx.bin", [2])]:
            (self.root / name).write_bytes(bytes(sum(sizes)))
            row = dict(file=name)
            if name.startswith("tcp-"):
                row["trace"] = dict(frames=[dict(size=n, offset=sum(sizes[:i])) for i, n in enumerate(sizes)])
            self.streams.append(row)

    def read(self):
        return record_peer.read_timelines(self.root, self.streams)

    @patch("record_peer.replay", return_value=0)
    @patch("record_peer.subprocess.call", return_value=0)
    def test_player_capture(self, launch, replay):
        script = self.root / "private.lua"
        script.write_bytes(b"return function(s) end")
        for version in ([], ["--steps", "17"]):
            folder = self.root / ("steps" if version else "coroutine")
            command = ["record_peer", str(folder), "--desktop", __file__, "--checker", __file__,
                       "--host", "original", "--script", str(script), *version]
            with patch("sys.argv", command):
                self.assertEqual(record_peer.main(), 0)
            arguments = launch.call_args.args[0]
            self.assertEqual(arguments[1:arguments.index("--checkout-content")], ["--script", str(script), *version])
            metadata = json.loads((folder / "run.json").read_text())
            self.assertEqual(metadata.get("stateVersion"), 17 if version else None)
            self.assertEqual(metadata["scriptSHA256"], hashlib.sha256(script.read_bytes()).hexdigest())
            self.assertNotIn(script.name, str(metadata))

    def test_cross_direction(self):
        first, second = self.read()
        self.assertEqual([(e["elapsedMs"], e["offset"], e["completed"]) for e in first["events"]],
                         [(0, 0, []), (3, 0, [0]), (3, 2, [0, 1])])
        self.assertEqual(second["events"][0]["elapsedMs"], 0)

    def test_legacy(self):
        self.udp.unlink()
        self.tcp.unlink()
        self.assertEqual(self.read(), [])

    def test_invalid(self):
        for bad in [self.data[:-1], self.data.replace("12", "16"), self.data.replace("6", "-1"),
                    self.data.replace("6", "5"), self.data.replace("6", "7"),
                    self.data.replace("tcp-a-tx.bin", "../unknown"), self.data + "15\tudp-b-rx.bin\t2\n"]:
            with self.subTest(data=bad), self.assertRaises(ValueError):
                self.tcp.write_bytes(bad.encode())
                self.read()

    def test_missing_provider(self):
        self.udp.unlink()
        with self.assertRaises(ValueError):
            self.read()

    @patch("record_peer.subprocess.run")
    def test_replay_comparison(self, run):
        run.return_value = record_peer.subprocess.CompletedProcess([], 0, '{"frames":[]}', '')
        with contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(record_peer.replay(self.root, "checker", True), 0)
        baseline = json.loads(out.getvalue())
        self.tcp.write_bytes(self.data.replace("15", "18").encode())
        with contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(record_peer.replay(self.root, "checker", True, baseline), 1)
        self.assertEqual(json.loads(out.getvalue())["changed"], ["timelines"])


if __name__ == "__main__":
    unittest.main()
