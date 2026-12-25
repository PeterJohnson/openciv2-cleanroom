#!/usr/bin/env python3
"""Exercise a locally built Apple silicon archive outside the checkout."""
import argparse
import json
import os
from pathlib import Path
import subprocess
import tempfile

from package_desktop_macos import GRAPHICS, MARKER, RID, graphics_root, host_rid, sha, verify


def rejected(app):
    try:
        verify(app)
    except ValueError:
        return
    raise AssertionError('Unexpectedly accepted a modified bundle')


def test_archive(archive):
    checksum = archive.with_suffix('.zip.sha256').read_text().strip()
    if checksum != sha(archive) + '  ' + archive.name:
        raise ValueError('Archive checksum mismatch')
    with tempfile.TemporaryDirectory(prefix='Mac release 試 ') as directory:
        root = Path(directory).resolve()
        subprocess.run(['ditto', '-x', '-k', archive, root], check=True)
        folder = root / 'OpenCiv2'
        if folder.is_dir():
            folder = folder.rename(root / 'Moved game 京都')
            app = folder / 'OpenCiv2.app'
            if graphics_root(app) != folder / GRAPHICS or (app / 'Contents/Resources/assets').exists():
                raise AssertionError('Folder package must use adjacent graphics')
            displaced = (folder / GRAPHICS).rename(root / 'Detached graphics')
            rejected(app)
            displaced.rename(folder / GRAPHICS)
            marker = app / 'Contents/Resources' / MARKER
            marker.unlink()
            rejected(app)
            marker.touch()
        else:
            app = root / 'OpenCiv2.app'
            if graphics_root(app) != app / 'Contents/Resources':
                raise AssertionError('Standalone app must use internal resources')
        mac = app / 'Contents/MacOS'
        binary = mac / 'OpenCiv2.Desktop'
        verify(app)
        subprocess.run(['plutil', '-lint', app / 'Contents/Info.plist'], check=True)
        for path in [binary, mac / 'liboc2_audio.dylib', mac / 'video/ffmpeg', mac / 'video/ffprobe']:
            subprocess.run(['lipo', '-verify_arch', 'arm64', path], check=True)
        mode = binary.stat().st_mode
        binary.chmod(0o644)
        rejected(app)
        binary.chmod(mode)
        notice = mac / 'video/FFMPEG-LICENSE.txt'
        original = notice.read_bytes()
        notice.write_bytes(b'changed')
        rejected(app)
        notice.unlink()
        rejected(app)
        notice.write_bytes(original)
        verify(app)
        empty = root / 'empty'
        empty.mkdir()
        trace = root / 'host.log'
        env = dict(PATH='/usr/bin:/bin', HOME=str(root), DOTNET_ROOT=str(empty),
                   DOTNET_ROOT_ARM64=str(empty), DOTNET_HOST_TRACE='1', DOTNET_HOST_TRACEFILE=str(trace))
        # Missing required media must be diagnosed before opening a window.
        result = subprocess.run([binary, '--storage-directory', root / 'storage',
                                 '--renderer-settings', root / 'renderer.json', '--media', empty],
                                cwd=root, env=env, capture_output=True, text=True, timeout=30)
        if result.returncode <= 0 or not result.stderr or str(empty) not in result.stderr:
            raise AssertionError((result.returncode, result.stderr))
        if 'CoreCLR path = ' + repr(str(mac / 'libcoreclr.dylib')) not in trace.read_text():
            raise AssertionError('Runtime was not loaded from the extracted bundle')
        # Exercise the snapshot path with a same-size change at the very end.
        # Admission must fail before launching the UI, even for unused sprites.
        resources = graphics_root(app)
        assets = resources / 'assets'
        with (assets / 'data/atlas-hd.pack').open('r+b') as pack:
            pack.seek(-1, os.SEEK_END)
            changed = pack.read(1)[0] ^ 1
            pack.seek(-1, os.SEEK_END)
            pack.write(bytes([changed]))
        rejected(app)
        scratch = root / 'scratch'
        scratch.mkdir()
        result = subprocess.run([binary, '--game', 'riverbend', '--assets', assets,
                                 '--fonts', resources / 'fonts', '--storage-directory', root / 'storage',
                                 '--renderer-settings', root / 'renderer.json'],
                                cwd=root, env=dict(env, TMPDIR=str(scratch)), capture_output=True,
                                text=True, timeout=30)
        if result.returncode <= 0 or "SHA-256 mismatch for 'data/atlas-hd.pack'" not in result.stderr:
            raise AssertionError((result.returncode, result.stderr))
        if any(scratch.iterdir()):
            raise AssertionError('Failed admission left temporary files')
        print('Verified archive, arm64 executables, notices, local CoreCLR, missing media and atlas rejection')


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('archive', type=Path)
    args = parser.parse_args()
    if host_rid() != RID:
        parser.error('Run on Apple silicon')
    test_archive(args.archive.resolve())
