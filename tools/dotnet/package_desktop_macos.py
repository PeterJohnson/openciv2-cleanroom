#!/usr/bin/env python3
"""Wrap the ordinary locked desktop publish for Apple silicon. Run play.py --setup-only and build_video.py first."""
import argparse
import json
import os
from pathlib import Path
import plistlib
import shutil
import subprocess
import tempfile

import build_video
from package_cli import ROOT, archive_tree, host_rid, inventory, sha, verify_notices
from stage_browser_content import verified_graphics

RID = 'osx-arm64'
GRAPHICS = 'OpenCiv2 Graphics'
MARKER = 'ExternalGraphics'
ATLAS = Path('data/atlas-hd.pack')
PART_SIZE = 32 * 1024 * 1024
PARTS = tuple(f'part-{i}' for i in range(8))
PROJECT = ROOT / 'src/OpenCiv2.Desktop'
CONTENT = ROOT / 'build/desktop/content'
VIDEO = ROOT / 'build/video/native'
START = """OpenCiv2 for Apple silicon
{instructions}
This unsigned test build may be blocked by macOS.
The .NET runtime is included. No SDK, checkout or original installation is needed.
Allow 250 MiB of temporary disk space per loaded graphics pack. The app keeps
a private copy while in use. The system releases it when the app exits.

Choose Start a New Game for one player or Hotseat for shared play.
Use the game's Save command and keep any related files together. The default
profile is under ~/Library/Application Support/OpenCiv2/storage. Files selected
in a save panel go to the folder you choose. Back up saves before upgrading.

CPU composition is the default. This build includes Modern graphics, fonts,
free media and separate FFmpeg tools. It excludes Lua automation and SQLite
export. Networking, accessibility and physical media output remain unqualified.
See Contents/MacOS/DEPENDENCIES.json, DEPENDENCY-NOTICES and video for licenses,
source and build information. Graphics and font notices accompany their data.
"""


def publish(work, output):
    # A RID restore requires an additional graph key in each project. Permit no
    # RID-specific packages. Keep all versions and content hashes verbatim.
    for source in (ROOT / 'src').glob('*/packages.lock.json'):
        lock = json.loads(source.read_text())
        if set(lock['dependencies']) == {'net11.0'}:
            lock['dependencies']['net11.0/' + RID] = {}
            (work / (source.parent.name + '.json')).write_text(json.dumps(lock))
    targets = work / 'mac.targets'
    targets.write_text("""<Project>
  <PropertyGroup>
    <NuGetLockFilePath>$(MSBuildThisFileDirectory)$(MSBuildProjectName).json</NuGetLockFilePath>
  </PropertyGroup>
</Project>
""")
    common = [str(PROJECT), '-r', RID, '-p:SelfContained=true', '-p:CustomAfterMicrosoftCommonTargets=' + str(targets)]
    subprocess.run(['dotnet', 'restore', *common, '--locked-mode'], cwd=ROOT, check=True)
    receipt = build_video.verify(VIDEO)
    for name in [*receipt['files'], build_video.RECEIPT]:
        shutil.copy2(VIDEO / name, output / 'video' / name)
    subprocess.run(['dotnet', 'publish', *common, '-c', 'Release', '--no-restore',
                    '-p:DebugType=None', '-o', str(output)], cwd=ROOT, check=True)
    # Keep the reproducible compiler arguments without the builder's temporary home path.
    audio = output / 'oc2-audio-build.json'
    details = json.loads(audio.read_text())
    details['command'] = [Path(arg).name if arg.startswith('/') and i else arg
                          for i, arg in enumerate(details['command'])]
    audio.write_text(json.dumps(details, indent=2) + '\n')
    dependencies = output / 'DEPENDENCIES.json'
    report = json.loads(dependencies.read_text())
    report['native']['miniaudio']['build'] = details
    dependencies.write_text(json.dumps(report, indent=2, sort_keys=True) + '\n')
    shutil.copyfile(work / 'OpenCiv2.Desktop.json', output / 'desktop.lock.json')


def graphics_root(app):
    resources = app / 'Contents/Resources'
    return app.parent / GRAPHICS if (resources / MARKER).is_file() else resources


def package_atlas(source, target):
    # The Mac host starts much faster on first launch with smaller resources.
    # This is a physical layout only. The published content pin never changes.
    target.mkdir()
    with source.open('rb') as stream:
        for name in PARTS:
            block = stream.read(PART_SIZE)
            if not block:
                raise ValueError('Too few atlas bytes for Mac layout')
            (target / name).write_bytes(block)
        if stream.read(1):
            raise ValueError('Atlas exceeds Mac layout capacity')


def verify_graphics(graphics, standalone):
    assets, fonts = graphics / 'assets', graphics / 'fonts'
    if not standalone:
        verified_graphics(assets, fonts)
        return

    parts = assets / ATLAS
    if not parts.is_dir() or sorted(p.name for p in parts.iterdir()) != list(PARTS):
        raise ValueError('Unexpected Mac atlas parts')
    # Reuse the standard release verifier on a temporary logical package.
    # This happens only during packaging and offline verification.
    with tempfile.TemporaryDirectory() as scratch:
        logical = Path(scratch) / 'assets'
        shutil.copytree(assets, logical, ignore=shutil.ignore_patterns(ATLAS.name))
        with (logical / ATLAS).open('xb') as output:
            for name in PARTS:
                part = parts / name
                size = part.stat().st_size
                if not 0 < size <= PART_SIZE or (name != PARTS[-1] and size != PART_SIZE):
                    raise ValueError('Invalid atlas part size: ' + name)
                with part.open('rb') as source:
                    shutil.copyfileobj(source, output)
        verified_graphics(logical, fonts)


def verify(app):
    contents = app / 'Contents'
    mac = contents / 'MacOS'
    resources = contents / 'Resources'
    info = plistlib.loads((contents / 'Info.plist').read_bytes())
    if info['CFBundlePackageType'] != 'APPL' or info['CFBundleExecutable'] != 'OpenCiv2.Desktop':
        raise ValueError('Wrong bundle entry point')
    for name in ('OpenCiv2.Desktop', 'video/ffmpeg', 'video/ffprobe'):
        if not os.access(mac / name, os.X_OK):
            raise ValueError('Missing executable: ' + name)
    manifest = json.loads((resources / 'PACKAGE.json').read_text())
    files = inventory(app)
    del files['Contents/Resources/PACKAGE.json']
    if manifest['rid'] != RID or manifest['builderSha256'] != sha(Path(__file__)):
        raise ValueError('Unexpected bundle recipe')
    if files != manifest['files'] or any(p.is_symlink() for p in app.rglob('*')):
        raise ValueError('Bundle inventory mismatch')
    graphics = graphics_root(app)
    if graphics != resources:
        if graphics.is_symlink() or any(p.is_symlink() for p in graphics.rglob('*')):
            raise ValueError('Unexpected link in graphics folder')
        if inventory(graphics) != manifest.get('graphics'):
            raise ValueError('Graphics folder inventory mismatch')
    elif 'graphics' in manifest:
        raise ValueError('Missing external graphics marker')
    verify_graphics(graphics, standalone=graphics == resources)
    report = verify_notices(mac)
    if (report['runtime'].get('pack') != RID or report['lockSha256'] != sha(mac / 'desktop.lock.json')
            or report['native']['miniaudio']['build']['testOnly'] or not (mac / 'libcoreclr.dylib').is_file()):
        raise ValueError('Incorrect managed desktop dependencies')
    audio = report['native']['miniaudio']['build']
    if (audio != json.loads((mac / 'oc2-audio-build.json').read_text())
            or audio['librarySha256'] != sha(mac / 'liboc2_audio.dylib')):
        raise ValueError('Audio library differs from receipt')
    names = [p['id'] for p in report['packages']] + [p.name for p in mac.iterdir()]
    if any('lua' in name.lower() or 'sqlite' in name.lower() for name in names):
        raise ValueError('Optional dependency in ordinary desktop')


def package(destination, folder=False):
    instructions = (
        "Unzip and move the entire OpenCiv2 folder to a writable local folder.\n"
        "Keep OpenCiv2 Graphics beside OpenCiv2.app. Double-click the app in Finder."
        if folder else
        "Unzip the whole archive, move OpenCiv2.app to a writable local folder and\n"
        "double-click it in Finder."
    )
    notes = START.format(instructions=instructions)
    destination.mkdir(exist_ok=True, parents=True)
    archive = destination / ('OpenCiv2-' + RID + ('-folder.zip' if folder else '.zip'))
    checksum = archive.with_suffix('.zip.sha256')
    if archive.exists() or checksum.exists() or (destination / 'START.txt').exists():
        raise FileExistsError('Choose a fresh output directory')
    with tempfile.TemporaryDirectory(dir=destination) as directory:
        work = Path(directory)
        installation = work / 'OpenCiv2' if folder else work
        app = installation / 'OpenCiv2.app'
        contents = app / 'Contents'
        mac = contents / 'MacOS'
        (mac / 'video').mkdir(parents=True)
        publish(work, mac)
        resources = contents / 'Resources'
        resources.mkdir(exist_ok=True)
        if folder:
            (resources / MARKER).touch()
        graphics = graphics_root(app)
        for source, relative in verified_graphics(CONTENT / 'assets', CONTENT / 'fonts'):
            path = graphics / relative
            path.parent.mkdir(parents=True, exist_ok=True)
            if not folder and relative == Path('assets') / ATLAS:
                package_atlas(source, path)
            else:
                shutil.copyfile(source, path)
        (resources / 'START.txt').write_text(notes)
        (contents / 'Info.plist').write_bytes(plistlib.dumps(dict(
            CFBundleExecutable='OpenCiv2.Desktop', CFBundleIdentifier='org.openciv2.desktop',
            CFBundleName='OpenCiv2', CFBundlePackageType='APPL', CFBundleVersion='1',
            CFBundleInfoDictionaryVersion='6.0', NSHighResolutionCapable=True,
            LSApplicationCategoryType='public.app-category.strategy-games')))
        manifest = dict(rid=RID, builderSha256=sha(Path(__file__)), files=inventory(app))
        if folder:
            manifest['graphics'] = inventory(graphics)
        (resources / 'PACKAGE.json').write_text(json.dumps(manifest, indent=2) + '\n')
        verify(app)
        candidate = work / archive.name
        archive_tree(installation if folder else app, candidate)
        candidate.rename(archive)
    checksum.write_text(sha(archive) + '  ' + archive.name + '\n')
    (destination / 'START.txt').write_text(notes)
    print(checksum.read_text())


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output', type=Path, default=ROOT / 'build/packages/macos')
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument('--verify', type=Path, metavar='APP')
    mode.add_argument('--folder', action='store_true', help='Keep pinned graphics next to the app in a movable folder')
    args = parser.parse_args()
    if host_rid() != RID:
        parser.error('Run on Apple silicon with native Python')
    if args.verify:
        verify(args.verify.resolve())
    else:
        package(args.output.resolve(), args.folder)
