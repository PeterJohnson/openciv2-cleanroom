"""Exercise checkout setup with small local archives and no network, SDK or display."""
import hashlib
import io
import json
from pathlib import Path
import sys
import tarfile
import tempfile
import unittest
from unittest.mock import patch
import zipfile

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
import play
from tools.dotnet import stage_browser_content


def pin(data):
    return dict(size=len(data), sha256=hashlib.sha256(data).hexdigest())


class CheckoutTests(unittest.TestCase):
    def setUp(self):
        root = Path(self.enterContext(tempfile.TemporaryDirectory())) / 'checkout with spaces'
        self.content = root / 'build/desktop/content'
        self.enterContext(patch.multiple(play, ROOT=root, BUILD=root / 'build', CONTENT=self.content))
        self.enterContext(patch.object(stage_browser_content, 'ROOT', root))
        self.enterContext(patch.object(play, 'report'))
        inventories = root / 'docs/content'
        inventories.mkdir(parents=True)
        (root / 'global.json').write_text(json.dumps(dict(sdk=dict(version='11.0.test'))))
        files = {'data/atlas-hd.pack': pin(b'art'), 'data/fonts.bin': pin(b'unused')}
        release = dict(version='test', files=files)
        (inventories / 'assets.json').write_text(json.dumps(dict(
            runtimeRelease=release, selectedRuntimeFiles=['data/atlas-hd.pack'], ignoredRuntimeFiles=['data/fonts.bin'])))
        (inventories / 'fonts.json').write_text(json.dumps(dict(
            license=dict(file='LICENSE', **pin(b'notice')), faces=[dict(file='ttf/font.ttf', **pin(b'font'))])))
        art, fonts = root / 'assets.zip', root / 'fonts.tar.bz2'
        with zipfile.ZipFile(art, 'w') as bundle:
            bundle.writestr('package.json', json.dumps(dict(schema=1, kind='openciv2-assets', **release)))
            bundle.writestr('data/atlas-hd.pack', b'art')
            bundle.writestr('data/fonts.bin', b'unused')
        with tarfile.open(fonts, 'w:bz2') as bundle:
            for leaf, data in [('LICENSE', b'notice'), ('ttf/font.ttf', b'font'), ('extra', b'extra')]:
                info = tarfile.TarInfo('dejavu-fonts-ttf-test/' + leaf)
                info.size = len(data)
                bundle.addfile(info, io.BytesIO(data))

        def dependency(path):
            return dict(url=path.as_uri(), version='test', **pin(path.read_bytes()))
        self.pins = dict(assets=dependency(art), libraries=dict(DejaVu=dependency(fonts)))

    def test_verified_selection_and_offline_repair(self):
        play.graphics(self.pins)
        files = {p.relative_to(self.content).as_posix() for p in self.content.rglob('*') if p.is_file()}
        self.assertEqual(files, {'assets/package.json', 'assets/data/atlas-hd.pack', 'fonts/LICENSE', 'fonts/ttf/font.ttf'})
        with patch.object(play.urllib.request, 'urlopen', side_effect=AssertionError('unexpected download')):
            play.graphics(self.pins)
            atlas = self.content / 'assets/data/atlas-hd.pack'
            atlas.write_bytes(b'bad')
            play.graphics(self.pins)
            self.assertEqual(atlas.read_bytes(), b'art')

    def test_reject_changed_archive_before_replacing_content(self):
        play.graphics(self.pins)
        atlas = self.content / 'assets/data/atlas-hd.pack'
        (self.content / 'fonts/LICENSE').unlink()
        self.pins['assets']['sha256'] = '0' * 64
        with self.assertRaisesRegex(ValueError, 'SHA-256'):
            play.graphics(self.pins)
        self.assertEqual(atlas.read_bytes(), b'art')

    def test_setup_only_and_fast_launch(self):
        play.graphics(self.pins)
        with patch.object(play.shutil, 'which', return_value='dotnet'), patch.object(play, 'prepare') as prepare, \
                patch.object(play.subprocess, 'run') as run, patch.object(play.subprocess, 'call', return_value=0) as launch:
            run.return_value.stdout = '11.0.test\n'
            with patch.object(sys, 'argv', ['play.py', '--setup-only']):
                self.assertEqual(play.main(), 0)
            prepare.assert_called_once()
            launch.assert_not_called()
            with patch.object(sys, 'argv', ['play.py', '--no-build', '--', '--map-renderer', 'gpu']):
                self.assertEqual(play.main(), 0)
            prepare.assert_called_once()
            command = launch.call_args.args[0]
            self.assertIn('--no-restore', command)
            self.assertIn('--no-build', command)
            self.assertEqual(command[-3:], ['--', '--map-renderer', 'gpu'])
            self.assertEqual(launch.call_args.kwargs['cwd'], play.ROOT)


if __name__ == '__main__':
    unittest.main()
