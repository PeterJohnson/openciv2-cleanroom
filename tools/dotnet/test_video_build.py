#!/usr/bin/env python3
"""Exercise source/receipt/publication rejection without compiling or running tools."""
import json
from pathlib import Path
import shutil
import tempfile
import unittest
from unittest.mock import patch

import build_video as video


class VideoBuildTests(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory(); self.addCleanup(temporary.cleanup)
        self.output = Path(temporary.name)
        self.dependency = dict(version='test', sha256=video.hashlib.sha256(b'source archive').hexdigest())
        for name in video.names(self.dependency):
            (self.output / name).write_text(name)
        (self.output / 'ffmpeg-test.tar.xz').write_bytes(b'source archive')
        shutil.copyfile(video.__file__, self.output / 'build_video.py')
        if (self.output / 'video_macos.py').exists():
            shutil.copyfile(Path(video.__file__).with_name('video_macos.py'), self.output / 'video_macos.py')
        self.receipt = video.expected(self.dependency) | dict(files={name: video.sha(self.output / name) for name in video.names(self.dependency)})
        self.write()
        self.patch = patch.object(video, 'pin', return_value=self.dependency)
        self.patch.start(); self.addCleanup(self.patch.stop)

    def write(self):
        (self.output / video.RECEIPT).write_text(json.dumps(self.receipt))

    def test_valid_inert_receipt_and_each_tampered_deliverable(self):
        self.assertEqual(self.receipt, video.verify(self.output, execute=False))
        for name in video.names(self.dependency):
            with self.subTest(name=name):
                path = self.output / name; original = path.read_bytes()
                path.write_bytes(b'changed')
                with self.assertRaisesRegex(ValueError, 'missing or changed'):
                    video.verify(self.output, execute=False)
                path.unlink()
                with self.assertRaisesRegex(ValueError, 'missing or changed'):
                    video.verify(self.output, execute=False)
                path.write_bytes(original)

    def test_changed_profile_and_incomplete_inventory_rejected_before_execution(self):
        self.receipt['configure'] = ['--enable-network']; self.write()
        with self.assertRaisesRegex(ValueError, 'profile mismatch'):
            video.verify(self.output)
        self.receipt.update(video.expected(self.dependency))
        self.receipt['files'].pop('FFMPEG-LICENSE.txt'); self.write()
        with self.assertRaisesRegex(ValueError, 'missing or changed'):
            video.verify(self.output)

    def test_source_hash_cannot_be_relabelled_in_receipt(self):
        path = self.output / 'ffmpeg-test.tar.xz'; path.write_text('other source')
        self.receipt['files'][path.name] = video.sha(path); self.write()
        with self.assertRaisesRegex(ValueError, 'source/rebuild input'):
            video.verify(self.output, execute=False)

    def test_capability_inspection_requires_pcm_output_and_restricted_protocols(self):
        muxers = ' E f32le PCM float output\n E rawvideo Raw frames\n'
        protocols = 'Input:\n  file\n  pipe\nOutput:\n  file\n  pipe\n'
        def output(command, **kwargs):
            if command[0] == 'lipo':
                return 'arm64'
            if command[0] == 'otool':
                return 'ffmpeg:\n\t/usr/lib/libSystem.B.dylib (compatibility version 1.0.0)\n'
            if command[0] == 'readelf':
                return ' (NEEDED) Shared library: [libc.so.6]\n'
            if command[-1] == '-version':
                return Path(command[0]).name + ' version test Copyright\n'
            if command[-1] == '-L':
                return 'GNU Lesser General Public\nLicense; version 2.1\n'
            return {'-muxers': muxers, '-demuxers': ' D avi AVI\n D ogg Ogg\n', '-protocols': protocols}[command[-1]]
        with patch.object(video.subprocess, 'check_output', side_effect=output):
            self.assertEqual(['f32le', 'rawvideo'], video.inspect(self.output, self.dependency)['capabilities']['muxers'])
            muxers = ' E rawvideo Raw frames\n'
            with self.assertRaisesRegex(ValueError, 'capability profile'):
                video.inspect(self.output, self.dependency)
            muxers = ' E f32le PCM float output\n E rawvideo Raw frames\n'
            protocols += '  http\n'
            with self.assertRaisesRegex(ValueError, 'capability profile'):
                video.inspect(self.output, self.dependency)


if __name__ == '__main__':
    unittest.main()
