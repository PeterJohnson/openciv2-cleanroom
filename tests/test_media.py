"""Free-media selection and staging regressions; no network or upstream game code."""
import hashlib
import json
from pathlib import Path
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / 'tools'))
import stage_media


class MediaTests(unittest.TestCase):
    def test_reviewed_inventory_covers_the_free_baseline_and_notices(self):
        manifest = stage_media.inventory()
        entries = manifest['entries']
        self.assertEqual(78, sum(e['kind'] == 'sound' for e in entries))
        self.assertEqual(list(range(2, 13)), [e['track'] for e in entries if e['kind'] == 'music'])
        self.assertEqual(2, sum(e['kind'] == 'video' for e in entries))
        self.assertEqual(99, len(manifest['files']))
        for name in manifest['files']:
            self.assertIn(Path(name).suffix, ('.ogg', '.webp', '.md', '.txt', ''))
        self.assertTrue(set(manifest['notices']) <= manifest['files'].keys())
        self.assertIn('LICENSE-media', manifest['notices'])
        self.assertIn('assets/sound/SOURCES.md', manifest['notices'])
        self.assertIn('assets/music/README.md', manifest['notices'])
        self.assertEqual(len(entries), len({e['id'] for e in entries}))
        for entry in entries:
            self.assertIn(entry['file'], manifest['files'])
            if 'audio' in entry:
                self.assertIn(entry['audio'], manifest['files'])

    def test_staging_rejects_changed_data_before_replacing_the_old_selection(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory); source = root / 'source'; output = root / 'output'
            source.mkdir(); output.mkdir()
            (source / 'sound.ogg').write_bytes(b'new')
            (output / 'sound.ogg').write_bytes(b'old')
            manifest = dict(files={'sound.ogg': dict(size=3, sha256=hashlib.sha256(b'new').hexdigest())}, entries=[{}])
            with patch.object(stage_media, 'inventory', return_value=manifest):
                stage_media.stage(output, source)
                self.assertEqual(b'new', (output / 'sound.ogg').read_bytes())
                (source / 'sound.ogg').write_bytes(b'changed')
                with self.assertRaisesRegex(ValueError, 'differs from pin'):
                    stage_media.stage(output, source)
                self.assertEqual(b'new', (output / 'sound.ogg').read_bytes())
                (output / 'unselected.mp4').write_bytes(b'authoring')
                with self.assertRaisesRegex(ValueError, 'exactly the pinned'):
                    stage_media.verify(output, manifest)


if __name__ == '__main__':
    unittest.main()
