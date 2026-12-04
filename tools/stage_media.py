#!/usr/bin/env python3
"""Verify/stage only the reviewed free media data, never upstream game or build code."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import tempfile
import urllib.request

ROOT = Path(__file__).resolve().parents[1]


def inventory():
    raw = (ROOT / 'docs/content/media.json').read_bytes()
    manifest = json.loads(raw)
    pin = json.loads((ROOT / 'dependencies.json').read_text())['media']
    if (manifest['schemaVersion'] != 1 or manifest['defaultProfile'] != 'free'
            or any(manifest[key] != pin[key] for key in ('sourceRepository', 'sourceRevision'))
            or hashlib.sha256(raw).hexdigest() != pin['inventorySha256']):
        raise ValueError('Media inventory differs from dependency pin')
    for name in manifest['files']:
        if '\\' in name or ':' in name or any(p in ('', '.', '..') for p in name.split('/')):
            raise ValueError('Unsafe media path: ' + name)
    return manifest


def verify(root, manifest):
    actual = {p.relative_to(root).as_posix() for p in root.rglob('*') if p.is_file()}
    if actual != set(manifest['files']):
        raise ValueError('Media directory must contain exactly the pinned runtime selection')
    for name, pin in manifest['files'].items():
        path = (root / name).resolve()
        if not path.is_relative_to(root.resolve()) or not path.is_file():
            raise ValueError('Missing/outside media file: ' + name)
        if path.stat().st_size != pin['size'] or hashlib.sha256(path.read_bytes()).hexdigest() != pin['sha256']:
            raise ValueError('Media content differs from pin: ' + name)


def stage(output, source=None):
    manifest = inventory()
    output = output.resolve()
    output.parent.mkdir(parents=True, exist_ok=True)
    for name in manifest['files']:
        if not (output / name).resolve().is_relative_to(output):
            raise ValueError('Outside media destination: ' + name)
    with tempfile.TemporaryDirectory(prefix='media-', dir=output.parent) as work:
        staging = Path(work)
        for name, pin in manifest['files'].items():
            destination = staging / name
            destination.parent.mkdir(parents=True, exist_ok=True)
            if source is not None:
                path = (source / name).resolve()
                if not path.is_relative_to(source.resolve()):
                    raise ValueError('Outside media source: ' + name)
                shutil.copyfile(path, destination)
            else:
                url = ('https://raw.githubusercontent.com/PeterJohnson/openciv2-assets/'
                       + manifest['sourceRevision'] + '/' + name)
                with urllib.request.urlopen(url, timeout=60) as response:
                    data = response.read(pin['size'] + 1)
                destination.write_bytes(data)
        verify(staging, manifest)
        # Validate the entire candidate before replacing an earlier selection.
        for name in manifest['files']:
            destination = output / name
            destination.parent.mkdir(parents=True, exist_ok=True)
            shutil.copyfile(staging / name, destination)
    print(f"Staged {len(manifest['entries'])} free media resources in {output}")


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source', type=Path, help='Offline pinned openciv2-assets checkout')
    parser.add_argument('--output', type=Path, default=ROOT / 'build/media/runtime')
    parser.add_argument('--verify', action='store_true')
    args = parser.parse_args()
    if args.verify:
        verify(args.output, inventory())
        print('Verified pinned free media: ' + str(args.output))
    else:
        stage(args.output, args.source)
