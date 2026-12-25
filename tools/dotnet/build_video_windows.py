#!/usr/bin/env python3
"""Build the pinned FFmpeg CLI pair in x64 Developer PowerShell with Git Bash and MSYS GNU make."""
import argparse
import json
import os
from pathlib import Path
import platform
import re
import shlex
import shutil
import subprocess
import tarfile
import tempfile
import urllib.request

from build_video import OPTIONS, RECEIPT, ROOT, pin, sha

FLAGS = ['--toolchain=msvc', '--arch=x86_64', '--target-os=win64', *OPTIONS]
SOURCE = 'ffmpeg-' + pin()['version'] + '.tar.xz'
BUILDER = Path(__file__).resolve()
FILES = ['ffmpeg.exe', 'ffprobe.exe', SOURCE, 'FFMPEG-LICENSE.txt', 'FFMPEG-REBUILD.txt',
         BUILDER.name, 'build_video.py']


def inspect(directory):
    def run(*args):
        return subprocess.check_output(args, text=True, stderr=subprocess.DEVNULL)

    tools = {}
    for name in ('ffprobe', 'ffmpeg'):
        exe = directory / (name + '.exe')
        version = run(exe, '-version')
        if (not version.startswith(name + ' version ' + pin()['version'] + ' ')
                or shlex.split(version.splitlines()[2]) != ['configuration:', *FLAGS]):
            raise ValueError('Unexpected version or configure options')
        license_text = ' '.join(run(exe, '-L').split())
        if 'GNU Lesser General Public License' not in license_text or 'version 2.1' not in license_text:
            raise ValueError('Unexpected video license')
        imports = run('dumpbin', '/dependents', exe)
        libraries = sorted(re.findall(r'(?im)^\s*(\S+\.dll)\s*$', imports.lower()))
        if not libraries or set(libraries) - {'kernel32.dll', 'shell32.dll', 'psapi.dll', 'bcrypt.dll'}:
            raise ValueError('Unexpected video DLL imports: ' + repr(libraries))
        tools[name] = dict(version=version, libraries=libraries)

    for option, required in [('-demuxers', ['avi', 'ogg']), ('-muxers', ['f32le', 'rawvideo'])]:
        lines = run(exe, '-hide_banner', option).splitlines()
        if sorted(row[1] for row in map(str.split, lines) if len(row) >= 2 and row[0] in ('D', 'E', 'DE')) != required:
            raise ValueError('Unexpected container profile')
    protocols = run(exe, '-hide_banner', '-protocols').splitlines()
    if {p.strip() for p in protocols if p.startswith('  ')} != {'file', 'pipe'}:
        raise ValueError('Unexpected protocols')
    return tools


def receipt(directory):
    files = {name: sha(directory / name) for name in FILES}
    if (files[SOURCE] != pin()['sha256'] or files[BUILDER.name] != sha(BUILDER)
            or files['build_video.py'] != sha(BUILDER.with_name('build_video.py'))):
        raise ValueError('Changed provider source or builder')
    return dict(format='openciv2-video-windows/1', version=pin()['version'], configure=FLAGS,
                platform='win-x64', files=files)


def verify(directory, execute=False):
    report = json.loads((directory / RECEIPT).read_text())
    if set(p.name for p in directory.iterdir()) != {*FILES, RECEIPT}:
        raise ValueError('Unexpected Windows video files')
    if report != receipt(directory) | dict(tools=report['tools']):
        raise ValueError('Windows video receipt mismatch')
    if execute and report['tools'] != inspect(directory):
        raise ValueError('Windows video tools mismatch')
    return report


def stage(source, archive, output):
    output.mkdir(parents=True, exist_ok=True)
    for name in ('ffmpeg.exe', 'ffprobe.exe'):
        shutil.copyfile(source / name, output / name)
    shutil.copyfile(archive, output / SOURCE)
    for name in (BUILDER.name, 'build_video.py'):
        shutil.copyfile(BUILDER.with_name(name), output / name)
    shutil.copyfile(source / 'COPYING.LGPLv2.1', output / 'FFMPEG-LICENSE.txt')
    (output / 'FFMPEG-REBUILD.txt').write_text(
        'FFmpeg ' + pin()['version'] + ', LGPL 2.1 or later. Unmodified source included.\n'
        + pin()['url'] + '\nSHA-256 ' + pin()['sha256'] + '\n'
        'Independent command line programs with static FFmpeg libraries and Windows system DLLs.\n'
        'Extract the source. In x64 Visual Studio Developer PowerShell with Git Bash and MSYS GNU make,\n'
        'run these commands in Bash from the extracted source directory with cl.exe on PATH.\n'
        + './configure ' + ' '.join(FLAGS) + '\nmake -j6 ffmpeg.exe ffprobe.exe\n')
    report = receipt(output) | dict(tools=inspect(output))
    (output / RECEIPT).write_text(json.dumps(report, indent=2) + '\n')
    verify(output)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--archive', type=Path)
    parser.add_argument('--output', type=Path, default=ROOT / 'build/video/windows')
    parser.add_argument('--verify', action='store_true')
    args = parser.parse_args()
    if platform.system() != 'Windows' or platform.machine().lower() != 'amd64':
        raise ValueError('Requires Windows x64')
    if args.verify:
        verify(args.output, execute=True)
        return
    args.output.parent.mkdir(exist_ok=True, parents=True)
    with tempfile.TemporaryDirectory(dir=args.output.parent) as temp:
        work = Path(temp)
        archive = args.archive or work / SOURCE
        if not args.archive:
            urllib.request.urlretrieve(pin()['url'], archive)
        if sha(archive) != pin()['sha256']:
            raise ValueError('Unpinned archive')
        with tarfile.open(archive) as bundle:
            bundle.extractall(work, filter='data')
        source = work / ('ffmpeg-' + pin()['version'])
        env = os.environ.copy()
        for key in ('CFLAGS', 'CPPFLAGS', 'LDFLAGS', 'LIBS', 'PKG_CONFIG_PATH'):
            env.pop(key, None)
        env['MSYS2_PATH_TYPE'] = 'inherit'
        subprocess.run(['bash.exe', '-c', './configure ' + ' '.join(FLAGS)
                        + ' && make -j6 ffmpeg.exe ffprobe.exe'], cwd=source, env=env, check=True)
        stage(source, archive, args.output)


if __name__ == '__main__':
    main()
