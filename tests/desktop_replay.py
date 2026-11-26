#!/usr/bin/env python3
"""Reject damaged or incompatible native replay capsules through the actual launcher.

Uses an authored recording from run_generated_desktop.py --record-replay.
No original-game executables or reconstructed implementation are inputs.
"""
import argparse
import hashlib
from pathlib import Path
import struct
import subprocess
import tempfile


def capsule(document, resources):
    payload = b'OC2CAPS1' + struct.pack('<i', len(document)) + document + resources
    return payload + hashlib.sha256(payload).digest()


def rebind(data, mutate):
    length, = struct.unpack_from('<i', data, 12)
    manifest = bytearray(data[16:16 + length])
    mutate(manifest)
    tape = hashlib.sha256(manifest).digest() + data[16 + length + 32:-32]
    result = data[:12] + struct.pack('<i', len(manifest)) + manifest + tape
    return result + hashlib.sha256(result).digest()


def text(data, position):
    count, = struct.unpack_from('<i', data, position)
    end = position + 4 + count * 2
    return data[position + 4:end].decode('utf-16-le'), end


def string(value):
    encoded = value.encode('utf-16-le')
    return struct.pack('<i', len(encoded) // 2) + encoded


def resources(manifest):
    _, position = text(manifest, 0)
    position += 32
    start = position
    count, = struct.unpack_from('<i', manifest, position)
    position += 4
    files = []
    for _ in range(count):
        name, position = text(manifest, position)
        length, = struct.unpack_from('<Q', manifest, position)
        digest = bytes(manifest[position + 8:position + 40])
        position += 40
        files.append((name, length, digest))
    return start, position, files


def replace_resources(manifest, files):
    start, end, _ = resources(manifest)
    manifest[start:end] = struct.pack('<i', len(files)) + b''.join(
        string(name) + struct.pack('<Q', length) + digest for name, length, digest in files)


def set_text_parameter(manifest, target, value):
    _, position, _ = resources(manifest)
    count, = struct.unpack_from('<i', manifest, position)
    position += 4
    for _ in range(count):
        name, position = text(manifest, position)
        kind = manifest[position]
        position += 1
        if kind == 0:
            position += 4
        elif kind == 1:
            position += 1
        elif kind == 2:
            start = position
            _, position = text(manifest, position)
            if name == target:
                manifest[start:position] = string(value)
                return
        else:
            raise AssertionError('Unexpected parameter kind')
    raise AssertionError('Missing parameter ' + target)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('assembly', type=Path)
    parser.add_argument('capsule', type=Path)
    parser.add_argument('--scenario-save', type=Path, help='Authored scenario fixture to verify unsupported-input rejection')
    args = parser.parse_args()
    encoded = args.capsule.read_bytes()
    assert encoded[:8] == b'OC2CAPS1' and hashlib.sha256(encoded[:-32]).digest() == encoded[-32:]
    length, = struct.unpack_from('<i', encoded, 8)
    original, data = encoded[12:12 + length], encoded[12 + length:-32]
    manifest_length, = struct.unpack_from('<i', original, 12)
    manifest = original[16:16 + manifest_length]
    _, _, files = resources(manifest)
    assert {name for name, _, _ in files if name.startswith('content/')} <= {
        'content/RULES.TXT', 'content/LABELS.TXT', 'content/CITY.TXT', 'content/CITYPREF.TXT', 'content/GAME.TXT'}
    assert all(not name.lower().endswith(('.exe', '.dll', '.com')) for name, _, _ in files)
    checks = []
    with tempfile.TemporaryDirectory(prefix='oc2-replay-reject-') as folder:
        root = Path(folder)
        def reject(name, value, message):
            path = root / (name + '.oc2replay')
            path.write_bytes(value)
            output = root / (name + '.SAV')
            run = subprocess.run(['dotnet', str(args.assembly.resolve()), '--replay', str(path), '--output', str(output)],
                                 capture_output=True, text=True, timeout=120)
            assert run.returncode == 2 and not output.exists(), (name, run.returncode, run.stdout, run.stderr)
            assert message.lower() in run.stderr.lower(), (name, run.stderr)
            checks.append(name)
        reject('missing-resource-bytes', capsule(original, data[:-1]), 'payload length')
        reject('changed-resource', capsule(original, bytes([data[0] ^ 1]) + data[1:]), 'integrity')
        reject('trailing-resource-bytes', capsule(original, data + b'undeclared'), 'payload length')
        reject('damaged-capsule', encoded[:-1] + bytes([encoded[-1] ^ 1]), 'integrity')
        broken = bytearray(original)
        broken[-1] ^= 1
        reject('damaged-document', capsule(bytes(broken), data), 'integrity')
        reject('document-length', b'OC2CAPS1' + struct.pack('<i', -1) + hashlib.sha256(b'OC2CAPS1' + struct.pack('<i', -1)).digest(), 'document exceeds')
        def profile(manifest):
            value, end = text(manifest, 0)
            assert value in ('desktop-generated/1', 'desktop-loaded/1')
            manifest[end - 2] = ord('2')
        def engine(manifest):
            _, end = text(manifest, 0)
            manifest[end] ^= 1
        def seed(manifest):
            _, position, _ = resources(manifest)
            count, = struct.unpack_from('<i', manifest, position)
            position += 4
            for _ in range(count):
                name, position = text(manifest, position)
                kind = manifest[position]
                position += 1
                if kind == 0:
                    position += 4
                elif kind == 1:
                    position += 1
                elif kind == 2:
                    value, position = text(manifest, position)
                    if name == 'seed':
                        manifest[position - 2] = ord('8') if value[-1] == '9' else ord('9')
                        return
                else:
                    raise AssertionError('Unexpected parameter kind')
            raise AssertionError('No seed parameter')
        def file_count(manifest):
            replace_resources(manifest, [('input/' + str(i).zfill(4), 0, hashlib.sha256(b'').digest()) for i in range(129)])
        def duplicate(manifest):
            _, _, entries = resources(manifest)
            replace_resources(manifest, [entries[0], *entries])
        def resource_limit(manifest):
            _, _, entries = resources(manifest)
            name, _, digest = entries[0]
            replace_resources(manifest, [(name, 32 * 1024 * 1024 + 1, digest), *entries[1:]])
        def aggregate_limit(manifest):
            replace_resources(manifest, [('storage/' + str(i).zfill(4), 32 * 1024 * 1024, hashlib.sha256(b'').digest()) for i in range(3)])
        def unknown(manifest):
            _, _, entries = resources(manifest)
            name, count, digest = entries[0]
            replace_resources(manifest, [('content/AAAA.TXT', count, digest), *entries[1:]])
        for name, mutate, message in [
            ('profile', profile, 'profile or engine'), ('engine', engine, 'profile or engine'),
            ('seed', seed, 'initial execution boundary'), ('file-count', file_count, 'file count'),
            ('duplicate-resource', duplicate, 'resource identity'), ('resource-limit', resource_limit, 'byte limit'),
            ('aggregate-limit', aggregate_limit, 'budget'), ('unknown-resource', unknown, 'unknown replay input')]:
            reject(name, capsule(rebind(original, mutate), data), message)
        if text(manifest, 0)[0] == 'desktop-loaded/1':
            for name, target, value, message in [
                ('load-name-traversal', 'load-name', '../escape.SAV', 'ordinary .SAV'),
                ('load-scenario-name', 'load-name', 'scenario.SCN', 'ordinary .SAV'),
                ('load-location-traversal', 'load-location', 'home/../../escape', 'resource location'),
                ('load-location-absolute', 'load-location', '/tmp/escape', 'resource location'),
                ('load-alternative-location', 'load-location', 'home/game.SCN', 'resource location')]:
                changed = rebind(original, lambda m: set_text_parameter(m, target, value))
                reject(name, capsule(changed, data), message)
            blobs, position = {}, 0
            for name, count, _ in files:
                blobs[name] = data[position:position + count]
                position += count
            def changed_source(name, value, message):
                updated = dict(blobs)
                if value is None:
                    del updated['save/source']
                else:
                    updated['save/source'] = value
                entries = [(key, len(value), hashlib.sha256(value).digest()) for key, value in sorted(updated.items())]
                changed = rebind(original, lambda m: replace_resources(m, entries))
                reject(name, capsule(changed, b''.join(value for _, value in sorted(updated.items()))), message)
            changed_source('missing-selected-save', None, 'missing selected')
            changed_source('malformed-selected-save', b'not a classic save', 'could not be read')
            if args.scenario_save:
                changed_source('scenario-selected-save', args.scenario_save.read_bytes(), 'without scenario events')
        oversized = root / 'oversized.oc2replay'
        with oversized.open('wb') as file:
            file.truncate(144 * 1024 * 1024 + 1)
        run = subprocess.run(['dotnet', str(args.assembly.resolve()), '--replay', str(oversized), '--output', str(root / 'oversized.SAV')], capture_output=True, text=True, timeout=30)
        assert run.returncode == 2 and 'exceeds' in run.stderr and not (root / 'oversized.SAV').exists(), run.stderr
        checks.append('input-byte-bound')
        existing = root / 'existing.SAV'
        existing.write_bytes(b'keep existing output')
        run = subprocess.run(['dotnet', str(args.assembly.resolve()), '--replay', str(args.capsule.resolve()), '--output', str(existing)], capture_output=True, text=True, timeout=120)
        assert run.returncode == 2 and existing.read_bytes() == b'keep existing output', run.stderr
        checks.append('existing-output')
    print(f'{len(checks)} native replay rejection/output checks passed.')


if __name__ == '__main__':
    main()
