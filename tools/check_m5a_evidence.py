#!/usr/bin/env python3
"""Read-only integrity audit for M5a local artifacts referenced by tracked manifests."""
from functools import cache
from hashlib import sha256
import json
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[1]
VALIDATION = ROOT / 'docs/validation'
RECONCILIATION = VALIDATION / 'm5a-reconciled.json'


@cache
def digest(path):
    if not path.is_file():
        return None
    with path.open('rb') as stream:
        result = sha256()
        for chunk in iter(lambda: stream.read(1024 * 1024), b''):
            result.update(chunk)
        return result.hexdigest()


def references(value):
    if isinstance(value, list):
        for entry in value:
            yield from references(entry)
    if not isinstance(value, dict):
        return
    for key in ('path', 'report', 'receipt', 'directory', 'base'):
        name = value.get(key)
        if not isinstance(name, str) or not name.startswith('build/'):
            continue
        path = Path(name)
        if 'sha256' in value:
            yield path, value['sha256']
            path = path.parent
        captures = value.get('captures')
        if isinstance(captures, dict):
            for file, checksum in captures.items():
                if isinstance(checksum, str):
                    if file.startswith('.'):
                        capture = Path(name + file)
                    elif file.endswith('.png'):
                        capture = path / file
                    elif name.endswith('receipt.json'):
                        capture = path / file / 'pending.png'
                    else:
                        capture = Path(f'{name}.{file}.png')
                    yield capture, checksum
        if 'identitySha256' in value:
            identities = list((ROOT / path).glob('*.identity.json'))
            if len(identities) == 1:
                yield identities[0].relative_to(ROOT), value['identitySha256']
            else:
                yield path / '*.identity.json', value['identitySha256']
    for key, nested in value.items():
        if key.startswith('build/'):
            if isinstance(nested, str):
                yield Path(key), nested
            elif 'identitySha256' in nested:
                yield Path(key + '.identity.json'), nested['identitySha256']
            elif 'sha256' in nested:
                yield Path(key), nested['sha256']
        yield from references(nested)


def main():
    manifests = sorted(VALIDATION.glob('m5a*.json'))
    records = json.loads(RECONCILIATION.read_text())
    unavailable = {}
    replacements = set()
    for item in records:
        key = item['manifest'], item['unavailable'], item['originalSha256']
        replacement = item['replacement']['path']
        if key in unavailable or replacement in replacements or replacement == key[1]:
            raise ValueError(f'Duplicate evidence or reused replacement for {key}')
        if not replacement.startswith('build/') or '..' in Path(replacement).parts:
            raise ValueError(f'Invalid replacement path {replacement}')
        if not re.fullmatch('[0-9a-f]{64}', item['replacement']['sha256']):
            raise ValueError(f'Invalid replacement digest for {key}')
        replacements.add(replacement)
        unavailable[key] = item['observedSha256']

    checked = errors = reconciled = 0
    for manifest in manifests:
        for path, expected in references(json.loads(manifest.read_text())):
            checked += 1
            if '..' in path.parts or path.parts[0] != 'build' or not re.fullmatch('[0-9a-f]{64}', expected):
                raise ValueError(f'Invalid evidence reference in {manifest.name} {path}')
            actual = digest(ROOT / path)
            collision = unavailable.pop((manifest.name, str(path), expected), False)
            if collision is not False and actual == collision and actual != expected:
                reconciled += 1
            elif actual != expected:
                print(f'{manifest.name} {path} expected {expected}, got {actual}')
                errors += 1
    for key in unavailable:
        print(f'Historical reference missing from its manifest {key}')
        errors += 1
    print(f'{len(manifests)} manifests, {checked} references, {reconciled} unavailable originals with separate reruns, {errors} errors')
    return int(bool(errors) or not checked)


if __name__ == '__main__':
    sys.exit(main())
