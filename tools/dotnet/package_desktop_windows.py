#!/usr/bin/env python3
"""Build the unsigned, managed win-x64 desktop with the repository SDK and MSVC."""
import argparse
import json
from pathlib import Path
import shutil
import subprocess
import tempfile
from xml.sax.saxutils import escape

import build_video_windows
from package_cli import ROOT, archive_tree, host_rid, inventory, sha, verify_package
from stage_browser_content import stage

RID = 'win-x64'
COMMAND = 'OpenCiv2.Desktop'
NAME = COMMAND + '-' + RID
PROJECT = ROOT / 'src' / COMMAND

README = r"""OpenCiv2 for 64-bit Windows | unsigned test build

Extract the entire ZIP to a new folder. Open OpenCiv2.Desktop.exe.
Keep the files together. The .NET runtime is included. No SDK, source
checkout, original game installation or administrator rights are needed.
Use Settings to choose another supported graphics package.

Choose Start a New Game or Hotseat. Use the game's save controls before
quitting. Paste %APPDATA%\OpenCiv2\storage into Explorer to find local
saves and settings. Back up that folder before replacing a test build.
Keep saves separate from the program folder.

Press Alt+Enter to switch between fullscreen and windowed play.
CPU rendering is the default. Lua scripting and SQLite export are separate
products. PCM WAV, Ogg and supported video use the included tools.
See video/FFMPEG-REBUILD.txt for FFmpeg source and license details.
Missing media may be skipped. This build is not signed or release qualified.

See LICENSE, DEPENDENCIES.json, DEPENDENCY-NOTICES and content for licenses.
PACKAGE.json lists file hashes. The adjacent .sha256 checks the whole ZIP.
"""


def publish(work, target):
    # Reuse every ordinary package pin, admitting no RID-specific dependencies.
    # The SDK's implicit runtime pack is checked separately by publish_notices.
    for source in (ROOT / 'src').glob('*/packages.lock.json'):
        lock = json.loads(source.read_text())
        lock['dependencies'].setdefault('net11.0/' + RID, {})
        (work / (source.parent.name + '.json')).write_text(json.dumps(lock))
    props = work / 'Windows.props'
    props.write_text(f"""<Project>
  <Import Project="{escape(str(ROOT / 'Directory.Build.props'))}" />
  <PropertyGroup>
    <NuGetLockFilePath>$(MSBuildThisFileDirectory)$(MSBuildProjectName).json</NuGetLockFilePath>
  </PropertyGroup>
</Project>""", encoding='utf-8')
    options = ['-p:DirectoryBuildPropsPath=' + str(props), '-p:RuntimeIdentifier=' + RID,
               '-p:SelfContained=true']
    subprocess.run(['dotnet', 'restore', PROJECT, '--locked-mode', *options], cwd=ROOT, check=True)
    subprocess.run(['dotnet', 'publish', PROJECT, '--no-restore', '-c', 'Release',
                    '-o', target, *options], cwd=ROOT, check=True)


def check_dependencies(files):
    for name in files:
        leaf = Path(name).name.lower()
        if ('sqlite' in leaf or 'lua' in leaf
                or leaf.startswith(('openciv2.automation.', 'openciv2.desktop.automation.'))):
            raise ValueError('Unexpected optional dependency: ' + name)


def package(output, assets, fonts):
    if host_rid() != RID:
        raise ValueError('Build on Windows x64')
    output.mkdir(exist_ok=True, parents=True)
    archive = output / (NAME + '.zip')
    checksum = archive.with_suffix('.zip.sha256')
    if archive.exists() or checksum.exists():
        raise FileExistsError('Choose a fresh output directory')
    with tempfile.TemporaryDirectory(dir=ROOT / 'build') as temp:
        work = Path(temp)
        target = work / NAME
        video = ROOT / 'build/video/windows'
        build_video_windows.verify(video, execute=True)
        shutil.copytree(video, target / 'video')
        publish(work, target)
        stage(target, assets, fonts)
        shutil.copyfile(ROOT / 'LICENSE', target / 'LICENSE')
        (target / 'START-HERE.txt').write_text(README, encoding='utf-8')
        for symbol in target.glob('*.pdb'):
            symbol.unlink()
        files = inventory(target)
        check_dependencies(files)
        manifest = dict(command=COMMAND, rid=RID, files=files, format='openciv2-windows-desktop/1')
        (target / 'PACKAGE.json').write_text(json.dumps(manifest, indent=2) + '\n')
        verify_package(target)
        candidate = work / archive.name
        archive_tree(target, candidate)
        with candidate.open('rb') as source, archive.open('xb') as destination:
            shutil.copyfileobj(source, destination)
        with checksum.open('x', encoding='ascii') as stream:
            stream.write(sha(archive) + '  ' + archive.name + '\n')
        print(checksum.read_text())


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output', type=Path, default=ROOT / 'build/packages')
    for name in ('assets', 'fonts'):
        parser.add_argument('--' + name, type=Path, default=ROOT / 'build/desktop/content' / name)
    args = parser.parse_args()
    package(args.output, args.assets, args.fonts)
