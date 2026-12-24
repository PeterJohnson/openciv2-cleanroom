#!/usr/bin/env python3
"""Build/verify the pinned desktop AVI provider; no system FFmpeg dependency.

The executables statically include FFmpeg libraries, use only OS C/math libraries,
and ship with unmodified source, license and the exact build recipe. Other hosts
remain deferred. --archive supports offline builds.
"""
import argparse
import hashlib
import json
import os
from pathlib import Path
import platform
import shutil
import subprocess
import tarfile
import tempfile
import urllib.request

ROOT = Path(__file__).resolve().parents[2]
RECEIPT = 'oc2-video-build.json'
OPTIONS = [
    '--prefix=/oc2-video', '--disable-autodetect', '--disable-network',
    '--disable-doc', '--disable-debug', '--disable-x86asm', '--disable-shared',
    '--enable-static', '--disable-gpl', '--disable-nonfree', '--disable-version3',
    '--disable-programs', '--enable-ffmpeg', '--enable-ffprobe', '--disable-everything',
    '--enable-decoders', '--enable-demuxer=avi,ogg', '--enable-muxer=rawvideo,pcm_f32le',
    '--enable-encoder=rawvideo,pcm_f32le', '--enable-protocol=file,pipe',
    '--enable-filter=trim,setpts,atrim,asetpts,format,aformat,scale,aresample,null,anull',
]


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def pin():
    return json.loads((ROOT / 'dependencies.json').read_text())['libraries']['FFmpeg']


def names(dependency):
    extra = ['video_macos.py'] if platform.system() == 'Darwin' else []
    return extra + ['ffmpeg', 'ffprobe', 'FFMPEG-LICENSE.txt', 'FFMPEG-REBUILD.txt',
            'build_video.py', f"ffmpeg-{dependency['version']}.tar.xz"]


def expected(dependency):
    return dict(format='openciv2-video-build/1', version=dependency['version'],
                archiveSha256=dependency['sha256'], builderSha256=sha(Path(__file__)),
                platform=platform.system(), machine=platform.machine(), configure=OPTIONS)


def inspect(output, dependency):
    versions = {}
    for name in ('ffmpeg', 'ffprobe'):
        version = subprocess.check_output([str(output / name), '-version'], text=True)
        if not version.startswith(name + ' version ' + dependency['version'] + ' '):
            raise ValueError('Unexpected video tool version: ' + name)
        license_text = ' '.join(subprocess.check_output([str(output / name), '-L'], text=True, stderr=subprocess.DEVNULL).split())
        if 'GNU Lesser General Public License' not in license_text or 'version 2.1' not in license_text:
            raise ValueError('Unexpected video tool license: ' + name)
        if platform.system() == 'Darwin':
            import video_macos
            libraries = video_macos.libraries(output / name)
        else:
            dynamic = subprocess.check_output(['readelf', '-d', str(output / name)], text=True)
            libraries = [line.split('[')[1].split(']')[0] for line in dynamic.splitlines() if '(NEEDED)' in line]
            if not libraries or set(libraries) - {'libc.so.6', 'libm.so.6', 'libpthread.so.0', 'libdl.so.2', 'librt.so.1', 'libgcc_s.so.1'}:
                raise ValueError('Unexpected external video library: ' + repr(libraries))
        versions[name] = dict(version=version, libraries=libraries)
    def formats(option):
        text = subprocess.check_output([str(output / 'ffmpeg'), '-hide_banner', option], text=True)
        return sorted(line.split()[1] for line in text.splitlines() if len(line.split()) >= 2 and line.split()[0] in {'D', 'E', 'DE'})
    muxers, demuxers = formats('-muxers'), formats('-demuxers')
    protocols = subprocess.check_output([str(output / 'ffmpeg'), '-hide_banner', '-protocols'], text=True)
    protocols = sorted(set(line.strip() for line in protocols.splitlines() if line.startswith('  ')))
    if muxers != ['f32le', 'rawvideo'] or demuxers != ['avi', 'ogg'] or protocols != ['file', 'pipe']:
        raise ValueError('Video provider capability profile mismatch')
    versions['capabilities'] = dict(muxers=muxers, demuxers=demuxers, protocols=protocols)
    return versions


def verify(output, execute=True):
    output = Path(output).resolve(); dependency = pin()
    receipt = json.loads((output / RECEIPT).read_text())
    if any(receipt.get(key) != value for key, value in expected(dependency).items()):
        raise ValueError('Video build receipt/source/profile mismatch')
    files = receipt.get('files', {})
    if set(files) != set(names(dependency)) or any(not (output / name).is_file() or sha(output / name) != digest for name, digest in files.items()):
        raise ValueError('Video build files are missing or changed')
    if files[f"ffmpeg-{dependency['version']}.tar.xz"] != dependency['sha256'] or files['build_video.py'] != sha(Path(__file__)):
        raise ValueError('Video source/rebuild input mismatch')
    if 'video_macos.py' in files and files['video_macos.py'] != sha(Path(__file__).with_name('video_macos.py')):
        raise ValueError('Mac video builder mismatch')
    if execute and receipt.get('tools') != inspect(output, dependency):
        raise ValueError('Video executable identity changed')
    return receipt


def build(output, archive, jobs):
    dependency = pin(); output.mkdir(parents=True, exist_ok=True)
    archive = archive or output / f"ffmpeg-{dependency['version']}.tar.xz"
    if not archive.is_file():
        with urllib.request.urlopen(dependency['url'], timeout=60) as response:
            archive.write_bytes(response.read())
    if sha(archive) != dependency['sha256']:
        raise ValueError('FFmpeg archive differs from dependency pin')
    with tempfile.TemporaryDirectory(prefix='video-build-', dir=output) as directory:
        work = Path(directory)
        with tarfile.open(archive) as bundle:
            bundle.extractall(work, filter='data')
        source = work / ('ffmpeg-' + dependency['version'])
        # Do not inherit optional compiler/linker flags or third-party detection.
        env = os.environ.copy()
        for key in ('CFLAGS', 'CPPFLAGS', 'LDFLAGS', 'LIBS', 'PKG_CONFIG_PATH'):
            env.pop(key, None)
        compiler = shutil.which('cc')
        if not compiler:
            raise ValueError('A host C compiler is required')
        command = ['./configure', *OPTIONS, '--cc=' + compiler]
        subprocess.run(command, cwd=source, env=env, check=True)
        subprocess.run(['make', '-j', str(jobs), 'ffmpeg', 'ffprobe'], cwd=source, env=env, check=True)
        staging = work / 'provider'; staging.mkdir()
        for name in ('ffmpeg', 'ffprobe'):
            shutil.copy2(source / name, staging / name)
        shutil.copyfile(archive, staging / f"ffmpeg-{dependency['version']}.tar.xz")
        shutil.copyfile(Path(__file__), staging / 'build_video.py')
        (staging / 'FFMPEG-LICENSE.txt').write_bytes((source / 'COPYING.LGPLv2.1').read_bytes())
        if platform.system() == 'Darwin':
            shutil.copyfile(Path(__file__).with_name('video_macos.py'), staging / 'video_macos.py')
        host = 'Apple silicon macOS with Command Line Tools' if platform.system() == 'Darwin' else 'Linux with a C compiler, binutils and GNU make'
        compiler_version = subprocess.check_output([compiler, '--version'], text=True)
        recipe = ('OpenCiv2 uses the separate FFmpeg command-line tools, licensed under LGPL 2.1 or later.\n'
                  'Upstream: https://ffmpeg.org/\nSource: ' + dependency['url'] + '\n'
                  'Source SHA-256: ' + dependency['sha256'] + '\nNo source modifications.\n'
                  f'Build on {host}. Extract the included archive, then run:\n'
                  ' '.join(command) + '\nmake -j' + str(jobs) + ' ffmpeg ffprobe\n\n'
                  'The tools statically include FFmpeg libraries and dynamically use OS runtime libraries.\n'
                  'The application communicates over pipes; it does not link against FFmpeg.\n\n' + compiler_version)
        (staging / 'FFMPEG-REBUILD.txt').write_text(recipe)
        receipt = expected(dependency) | dict(compiler=compiler, compilerVersion=compiler_version,
                                             tools=inspect(staging, dependency),
                                             files={name: sha(staging / name) for name in names(dependency)})
        for name in names(dependency):
            os.replace(staging / name, output / name)
        # Publish the receipt last. Interrupted/mixed output fails subsequent verification.
        (output / RECEIPT).write_text(json.dumps(receipt, indent=2) + '\n')
    verify(output)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--archive', type=Path)
    parser.add_argument('--output', type=Path, default=ROOT / 'build/video/native')
    parser.add_argument('--jobs', type=int, default=min(8, os.cpu_count() or 1))
    parser.add_argument('--verify', action='store_true')
    args = parser.parse_args()
    if platform.system() != 'Linux' and (platform.system(), platform.machine()) != ('Darwin', 'arm64'):
        raise ValueError('The pinned video build is available on Linux and Apple silicon macOS')
    if not 1 <= args.jobs <= 64:
        raise ValueError('Build jobs must be 1..64')
    if args.archive and not args.archive.is_file():
        raise ValueError('Offline source archive does not exist')
    output = args.output.resolve()
    if args.verify:
        verify(output)
    else:
        build(output, args.archive.resolve() if args.archive else None, args.jobs)
    print('Verified pinned FFmpeg: ' + str(output))


if __name__ == '__main__':
    main()
