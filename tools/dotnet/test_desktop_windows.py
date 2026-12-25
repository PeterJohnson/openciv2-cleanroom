"""Inert regression checks for the Windows FFmpeg receipt and optional dependencies."""
import json
from pathlib import Path
import shutil
import tempfile
import unittest
from unittest.mock import patch

import build_video_windows as video
import package_desktop_windows as package
import publish_notices


class WindowsPackageTests(unittest.TestCase):
    def test_ordinary_host_keeps_accessibility_without_scripting_or_export(self):
        package.check_dependencies(['Avalonia.Win32.Automation.dll', 'OpenCiv2.Desktop.exe'])
        for path in ('Lua.dll', 'OpenCiv2.Automation.dll', 'oc2_sqlite.dll',
                     'OpenCiv2.Desktop.Automation.dll', 'OpenCiv2.Export.Sqlite.dll'):
            with self.subTest(path=path), self.assertRaises(ValueError):
                package.check_dependencies(['lib/' + path])

    def test_windows_provider_rejects_changed_or_unlisted_files_without_execution(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            for name in video.FILES:
                (root / name).write_bytes(b'fixture')
            for path in [video.BUILDER, video.BUILDER.with_name('build_video.py')]:
                shutil.copyfile(path, root / path.name)
            dep = dict(video.pin(), sha256=video.sha(root / video.SOURCE))
            with patch.object(video, 'pin', return_value=dep):
                report = video.receipt(root) | dict(tools={})
                (root / video.RECEIPT).write_text(json.dumps(report))
                self.assertEqual(publish_notices.verify_video(root), report)
                for name in video.FILES:
                    path = root / name
                    before = path.read_bytes()
                    path.write_bytes(before + b'!')
                    with self.subTest(name=name), self.assertRaises(ValueError):
                        publish_notices.verify_video(root)
                    path.write_bytes(before)
                (root / 'extra.dll').touch()
                with self.assertRaises(ValueError):
                    publish_notices.verify_video(root)
                (root / 'extra.dll').unlink()
                report['configure'] = ['--enable-network']
                (root / video.RECEIPT).write_text(json.dumps(report))
                with self.assertRaises(ValueError):
                    publish_notices.verify_video(root)


if __name__ == '__main__':
    unittest.main()
