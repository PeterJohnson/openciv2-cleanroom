"""Preserve one fresh MGE autosave from a private mixed-peer trial."""
import argparse
import hashlib
import os
from pathlib import Path
import struct


def capture(directory, output, turn, mask):
    start = (output.parent / 'run-start').stat().st_mtime_ns
    matches = []
    for path in directory.iterdir():
        if not path.name.lower().endswith(('_auto.net', '_auto2.net')) or not path.is_file():
            continue
        before = path.stat()
        if before.st_mtime_ns <= start:
            continue
        data = path.read_bytes()
        after = path.stat()
        if (not os.path.samestat(before, after) or before.st_mtime_ns != after.st_mtime_ns
                or before.st_size != len(data) or after.st_size != len(data)):
            raise ValueError(f'{path.name} changed during capture')
        if len(data) < 48 or not data.startswith(b'CIVILIZE\x00\x1a\x2c\x00'):
            raise ValueError(f'{path.name} lacks an MGE header')
        if (struct.unpack_from('<h', data, 28)[0], data[47]) == (turn, mask):
            matches.append((path, data))
    if len(matches) != 1:
        raise ValueError(f'expected one fresh autosave for turn {turn}, mask {mask}, found {len(matches)}')
    source, data = matches[0]
    with output.open('xb') as stream:
        stream.write(data)
    return source.name, hashlib.sha256(data).hexdigest()


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('directory', type=Path, help='original autosave directory')
    parser.add_argument('output', type=Path, help='new file next to the run-start marker')
    parser.add_argument('turn', type=int)
    parser.add_argument('mask', type=lambda value: int(value, 0))
    try:
        print(*capture(**vars(parser.parse_args())))
    except (ValueError, OSError) as error:
        parser.error(str(error))
