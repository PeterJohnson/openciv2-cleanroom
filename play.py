#!/usr/bin/env python3
"""Prepare the pinned Modern desktop content, build Release and play from a checkout."""
import argparse
import hashlib
import json
import os
from pathlib import Path
import shutil
import subprocess
import sys
import tarfile
import tempfile
import urllib.request
import zipfile

from tools import stage_media
from tools.dotnet.stage_browser_content import verified_graphics

ROOT = Path(__file__).resolve().parent
BUILD = ROOT / 'build'
CONTENT = BUILD / 'desktop/content'
PROJECT = 'src/OpenCiv2.Desktop'


def report(message):
    print(f'[OpenCiv2] {message}', flush=True)


def matches(path, pin):
    if not path.is_file():
        return False
    with path.open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest() == pin['sha256']


def archive(pin, path):
    """Publish downloads only after checking the repository's archive hash."""
    if matches(path, pin):
        return path
    report(f"Downloading {pin['url']}")
    path.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(dir=path.parent) as work:
        candidate = Path(work) / path.name
        with urllib.request.urlopen(pin['url'], timeout=90) as response, candidate.open('wb') as output:
            shutil.copyfileobj(response, output, 1024 * 1024)
        if not matches(candidate, pin):
            raise ValueError(f'{path.name} differs from the pinned SHA-256. Download discarded.')
        candidate.replace(path)
    return path


def graphics(pins):
    report('Checking HD graphics and DejaVu fonts')
    try:
        verified_graphics(CONTENT / 'assets', CONTENT / 'fonts')
        return
    except (FileNotFoundError, ValueError):
        pass

    downloads = BUILD / 'desktop/downloads'
    atlas = pins['assets']
    dejavu = pins['libraries']['DejaVu']
    assets_zip = archive(atlas, downloads / Path(atlas['url']).name)
    fonts_tar = archive(dejavu, downloads / Path(dejavu['url']).name)
    art = json.loads((ROOT / 'docs/content/assets.json').read_text())
    fonts = json.loads((ROOT / 'docs/content/fonts.json').read_text())
    with tempfile.TemporaryDirectory(dir=downloads) as work:
        assets_root, fonts_root = Path(work) / 'assets', Path(work) / 'fonts'
        # Only extract data named by the checkout, including its required notices.
        with zipfile.ZipFile(assets_zip) as bundle:
            for name in ['package.json', *art['selectedRuntimeFiles']]:
                bundle.extract(name, assets_root)
        with tarfile.open(fonts_tar) as bundle:
            for item in [fonts['license'], *fonts['faces']]:
                path = fonts_root / item['file']
                path.parent.mkdir(parents=True, exist_ok=True)
                with bundle.extractfile(f"dejavu-fonts-ttf-{dejavu['version']}/{item['file']}") as source:
                    with path.open('wb') as output:
                        shutil.copyfileobj(source, output)
        for source, relative in verified_graphics(assets_root, fonts_root):
            target = CONTENT / relative
            target.parent.mkdir(parents=True, exist_ok=True)
            source.replace(target)


def native(kind, pin, filename):
    builder = [sys.executable, str(ROOT / 'tools/dotnet' / f'build_{kind}.py')]
    output = BUILD / kind / 'native'
    if (output / f'oc2-{kind}-build.json').is_file():
        if subprocess.run([*builder, '--verify'], capture_output=True).returncode == 0:
            return
    required = ['cc', 'make', 'readelf'] if kind == 'video' else [os.environ.get('CC', 'cl' if os.name == 'nt' else 'cc')]
    missing = [tool for tool in required if not shutil.which(tool)]
    if missing:
        raise ValueError(f"Building {kind} support requires {', '.join(missing)} on PATH.")
    source = archive(pin, output / filename)
    log = output.parent / 'build.log'
    report(f'Building native {kind} support. This may take several minutes. See {log} for progress.')
    with log.open('wb') as stream:
        result = subprocess.run([*builder, '--archive', str(source)], stdout=stream, stderr=subprocess.STDOUT)
    if result.returncode:
        raise ValueError(f'Native {kind} build failed. See {log}')


def prepare():
    pins = json.loads((ROOT / 'dependencies.json').read_text())
    libraries = pins['libraries']
    report('Restoring locked desktop dependencies')
    subprocess.run(['dotnet', 'restore', PROJECT, '--locked-mode', '-v:q'], cwd=ROOT, check=True)
    native('audio', libraries['miniaudio'], 'miniaudio.tar.gz')
    if sys.platform == 'linux':
        ffmpeg = libraries['FFmpeg']
        native('video', ffmpeg, f"ffmpeg-{ffmpeg['version']}.tar.xz")
    graphics(pins)
    media = BUILD / 'media/runtime'
    manifest = stage_media.inventory()
    try:
        stage_media.verify(media, manifest)
    except (FileNotFoundError, ValueError):
        if any(p.is_file() and p.relative_to(media).as_posix() not in manifest['files'] for p in media.rglob('*')):
            raise ValueError(f'Unexpected files in {media}. Move that directory aside and rerun play.py.')
        report('Downloading free sound effects, music and movies')
        stage_media.stage(media)
    report('Building the Release desktop')
    subprocess.run(['dotnet', 'build', PROJECT, '-c', 'Release', '--no-restore', '-v:q'],
                   cwd=ROOT, env=dict(os.environ, Oc2Python=sys.executable), check=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument('--setup-only', action='store_true', help='prepare and build without opening a window')
    mode.add_argument('--no-build', action='store_true', help='play offline using a previously prepared Release build')
    parser.add_argument('desktop', nargs=argparse.REMAINDER, help='pass desktop options after --')
    args = parser.parse_args()
    if args.desktop and (args.desktop[0] != '--' or args.setup_only):
        parser.error('use play.py -- [desktop options] to launch the game with options')
    if sys.version_info < (3, 12):
        parser.error('Python 3.12 or newer is required')
    version = json.loads((ROOT / 'global.json').read_text())['sdk']['version']
    if not shutil.which('dotnet') or subprocess.run(
            ['dotnet', '--version'], cwd=ROOT, capture_output=True, text=True).stdout.strip() != version:
        parser.error(f'install .NET SDK {version} from global.json and make dotnet available on PATH')
    if not args.no_build:
        prepare()
    if args.setup_only:
        report(f"Ready. Run {'python' if os.name == 'nt' else 'python3'} play.py --no-build to play.")
        return 0
    if not (CONTENT / 'assets/package.json').is_file() or not (CONTENT / 'fonts/LICENSE').is_file():
        parser.error('run play.py without --no-build to prepare Modern content')
    report('Starting the desktop')
    return subprocess.call(['dotnet', 'run', '--project', PROJECT, '-c', 'Release', '--no-build',
                            '--no-restore', *args.desktop], cwd=ROOT)


if __name__ == '__main__':
    try:
        sys.exit(main())
    except (OSError, ValueError, tarfile.TarError, zipfile.BadZipFile, subprocess.CalledProcessError) as error:
        sys.exit(f'OpenCiv2 setup failed. {error}\nSee docs/BUILDING.md for prerequisites and manual setup.')
