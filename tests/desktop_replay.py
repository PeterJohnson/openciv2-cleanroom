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
    start, length = manifest_extent(data)
    manifest = bytearray(data[start:start + length])
    mutate(manifest)
    tape = hashlib.sha256(manifest).digest() + data[start + length + 32:-32]
    result = data[:start - 4] + struct.pack('<i', len(manifest)) + manifest + tape
    return result + hashlib.sha256(result).digest()


def manifest_extent(document):
    version, = struct.unpack_from('<I', document, 8)
    offset = 13 if version >= 7 else 12  # v7+ carries scenario-presence before the manifest
    length, = struct.unpack_from('<i', document, offset)
    return offset + 4, length


def text(data, position):
    count, = struct.unpack_from('<i', data, position)
    end = position + 4 + count * 2
    return data[position + 4:end].decode('utf-16-le'), end


def string(value):
    encoded = value.encode('utf-16-le')
    return struct.pack('<i', len(encoded) // 2) + encoded


def advance_runs(document):
    """Locate run fields in a valid version 3–5 fixture using the declared wire layout."""
    version, = struct.unpack_from('<I', document, 8)
    if version not in (3, 4, 5): return []
    manifest_size, = struct.unpack_from('<i', document, 12)
    position = 16 + manifest_size + 64 + (32 if version >= 4 else 0) + 148
    def take(count):
        nonlocal position
        start = position; position += count
        assert position <= len(document) - 32
        return document[start:position]
    def byte(): return take(1)[0]
    def integer(): return struct.unpack('<i', take(4))[0]
    def skip_text(): take(integer() * 2)
    def optional(count):
        if byte(): take(count)
    runs = []
    for _ in range(integer()):
        if byte():
            take(8); optional(6)
        kind = byte()
        if kind == 0:
            optional(8); step = byte()
            if step == 0:
                take(1); skip_text()
                for _ in range(integer()):
                    skip_text(); value = byte()
                    if value == 2: skip_text()
                    else: take({0: 4, 1: 1, 3: 1, 4: 6, 5: 6}[value])
                take(9); skip_text()
            elif step in (1, 2, 3):
                take(9 if step == 3 else 13)
                if step == 2: skip_text()
                take(1); skip_text()
            elif step == 4:
                take(9); skip_text(); optional(8); take(4)
            elif step in (5, 6): take(8)
            else: raise AssertionError('Unknown command step')
        elif kind == 1: take(9)
        elif kind == 2: take(8)
        elif kind == 3:
            if version >= 5: take(1)
            skip_text(); take(1); optional(32)
        elif kind == 4: pass
        elif kind == 5:
            offset = position; count = integer(); take(32)
            runs.append((offset, count))
        else: raise AssertionError('Unknown replay input')
        take(148)
    assert position == len(document) - 32
    return runs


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
    parser.add_argument('--require-pattern-clock', action='store_true', help='Require a captured premade pattern clock step')
    parser.add_argument('--require-runs', action='store_true', help='Require compact advance runs')
    args = parser.parse_args()
    encoded = args.capsule.read_bytes()
    assert encoded[:8] == b'OC2CAPS1' and hashlib.sha256(encoded[:-32]).digest() == encoded[-32:]
    length, = struct.unpack_from('<i', encoded, 8)
    original, data = encoded[12:12 + length], encoded[12 + length:-32]
    manifest_start, manifest_length = manifest_extent(original)
    manifest = original[manifest_start:manifest_start + manifest_length]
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
            assert any(part.lower() in run.stderr.lower() for part in (message if isinstance(message, tuple) else (message,))), (name, run.stderr)
            checks.append(name)
        reject('missing-resource-bytes', capsule(original, data[:-1]), 'payload length')
        reject('changed-resource', capsule(original, bytes([data[0] ^ 1]) + data[1:]), 'integrity')
        runs = advance_runs(original)
        assert not args.require_runs or runs, 'Missing compact advance runs'
        if runs:
            offset, count = next((run for run in runs if run[1] > 1), runs[0])
            def changed_run(name, start, value, message):
                changed = bytearray(original)
                changed[start:start + len(value)] = value
                changed[-32:] = hashlib.sha256(changed[:-32]).digest()
                reject(name, capsule(changed, data), message)
            changed_run('zero-advance-run', offset, struct.pack('<i', 0), 'advance-run limit')
            changed_run('excessive-advance-run', offset, struct.pack('<i', 65537), 'advance-run limit')
            changed_run('changed-advance-count', offset, struct.pack('<i', count - 1 if count > 1 else 2),
                        ('diverged', 'advance run stopped'))
            changed_run('changed-advance-audit', offset + 4, bytes([original[offset + 4] ^ 1]), 'diverged')
        reject('trailing-resource-bytes', capsule(original, data + b'undeclared'), 'payload length')
        reject('damaged-capsule', encoded[:-1] + bytes([encoded[-1] ^ 1]), 'integrity')
        broken = bytearray(original)
        broken[-1] ^= 1
        reject('damaged-document', capsule(bytes(broken), data), 'integrity')
        reject('document-length', b'OC2CAPS1' + struct.pack('<i', -1) + hashlib.sha256(b'OC2CAPS1' + struct.pack('<i', -1)).digest(), 'document exceeds')
        def profile(manifest):
            value, end = text(manifest, 0)
            assert value in ('desktop-generated/1', 'desktop-loaded/1', 'desktop-setup/1',
                             'desktop-generated/2', 'desktop-loaded/2', 'desktop-setup/2',
                             'desktop-generated/3', 'desktop-loaded/3', 'desktop-setup/3')
            manifest[end - 2] = ord('9')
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
            ('seed', seed, ('initial execution boundary', 'question does not match')), ('file-count', file_count, 'file count'),
            ('duplicate-resource', duplicate, 'resource identity'), ('resource-limit', resource_limit, 'byte limit'),
            ('aggregate-limit', aggregate_limit, 'budget'), ('unknown-resource', unknown, 'unknown replay input')]:
            reject(name, capsule(rebind(original, mutate), data), message)
        blobs, position = {}, 0
        for name, count, _ in files:
            blobs[name] = data[position:position + count]
            position += count
        def changed_blob(name, resource, value, message):
            updated = dict(blobs)
            if value is None:
                del updated[resource]
            else:
                updated[resource] = value
            entries = [(key, len(value), hashlib.sha256(value).digest()) for key, value in sorted(updated.items())]
            changed = rebind(original, lambda m: replace_resources(m, entries))
            reject(name, capsule(changed, b''.join(value for _, value in sorted(updated.items()))), message)
        if 'gameplay/manifest' in blobs:
            changed_blob('missing-gameplay-manifest', 'gameplay/manifest', None, 'missing captured gameplay manifest')
            changed_blob('invalid-gameplay-manifest', 'gameplay/manifest', b'{}', ('format', 'required'))
            source = next(key for key in blobs if key.startswith('gameplay/') and key != 'gameplay/manifest')
            changed_blob('missing-gameplay-source', source, None, 'missing captured gameplay source')
            changed_blob('changed-gameplay-source', source, b'{}', ('hash', 'sha256'))
        if text(manifest, 0)[0].endswith('/3'):
            media = blobs['media/ordinary']
            changed_blob('missing-media', 'media/ordinary', None, 'missing replay media')
            changed_blob('truncated-media', 'media/ordinary', media[:20], ('truncated', 'unexpected end'))
            changed_blob('trailing-media', 'media/ordinary', media + b'x', 'trailing ordinary replay media')
            changed_blob('invalid-media', 'media/ordinary', b'invalid', 'invalid ordinary replay media')
            size, = struct.unpack_from('<i', media, 8)
            publication_offset = 12 + size
            changed_blob('excessive-sound-publications', 'media/ordinary',
                         media[:publication_offset] + struct.pack('<i', 65537), 'count')
            if struct.unpack_from('<i', media, publication_offset)[0]:
                changed_blob('missing-sound-publications', 'media/ordinary',
                             media[:publication_offset] + struct.pack('<i', 0), 'unrecorded desktop sound publication')
            for parameter in ('startup-home', 'startup-source'):
                changed = rebind(original, lambda m: set_text_parameter(m, parameter, 'relative'))
                reject(parameter + '-relative', capsule(changed, data), 'paths must be absolute')
        if text(manifest, 0)[0] in ('desktop-setup/1', 'desktop-setup/2', 'desktop-setup/3'):
            transcript = blobs['setup/choices']
            changed_blob('missing-transcript', 'setup/choices', None, 'missing setup')
            changed_blob('empty-transcript', 'setup/choices', b'OC2SETU1' + struct.pack('<i', 0), 'missing setup replay input')
            changed_blob('truncated-transcript', 'setup/choices', transcript[:20], 'truncated setup')
            changed_blob('trailing-transcript', 'setup/choices', transcript + b'x', 'trailing setup')
            changed_blob('setup-byte-limit', 'setup/choices', bytes(4 * 1024 * 1024 + 1), 'resource exceeds')
            def change(offset, value):
                result = bytearray(transcript)
                result[offset:offset + len(value)] = value
                return bytes(result)
            changed_blob('setup-step-limit', 'setup/choices', change(8, struct.pack('<i', 4097)), 'count exceeds')
            changed_blob('setup-step-kind', 'setup/choices', change(12, b'\x02'), 'unknown setup')
            changed_blob('setup-question', 'setup/choices', change(13, bytes([transcript[13] ^ 1])), 'question does not match')
            changed_blob('setup-choice', 'setup/choices', change(45, struct.pack('<i', 2147483647)), 'invalid setup replay choice')
            changed_blob('setup-value-count', 'setup/choices', change(49, struct.pack('<i', 33)), 'count exceeds')
            count, = struct.unpack_from('<i', transcript, 8)
            changed_blob('unused-setup-step', 'setup/choices', change(8, struct.pack('<i', count + 1)) + b'\x01\x00\x00\x00\x00', 'unused setup')
            position = 12
            field_case = check_case = clock_case = False
            for _ in range(count):
                kind = transcript[position]; position += 1
                if kind == 1:
                    if not clock_case:
                        start = position - 1
                        wrong = transcript[:start] + bytes(45) + transcript[position + 4:]
                        changed_blob('setup-clock-kind', 'setup/choices', wrong, 'expected a pattern seed')
                    clock_case = True
                    position += 4
                    continue
                position += 36
                field_start = position
                values, = struct.unpack_from('<i', transcript, position); position += 4
                names = []
                for _ in range(values):
                    start = position
                    key, position = text(transcript, position)
                    end = position
                    _, position = text(transcript, position)
                    names.append((key, start, end))
                if len(names) >= 2 and not field_case:
                    key, key_start, _ = names[0]
                    changed_blob('setup-text-limit', 'setup/choices', change(key_start, struct.pack('<i', 16385)), 'count exceeds')
                    _, start, end = names[1]
                    duplicated = transcript[:start] + string(key) + transcript[end:]
                    changed_blob('duplicate-setup-field', 'setup/choices', duplicated, 'duplicate setup')
                    missing = transcript[:field_start] + struct.pack('<i', 0) + transcript[position:]
                    changed_blob('missing-setup-fields', 'setup/choices', missing, 'reply fields do not match')
                    field_case = True
                values, = struct.unpack_from('<i', transcript, position); position += 4
                for _ in range(values):
                    _, position = text(transcript, position)
                    if not check_case:
                        changed_blob('setup-boolean', 'setup/choices', change(position, b'\x02'), 'invalid setup replay check')
                        check_case = True
                    position += 1
            assert not args.require_pattern_clock or clock_case, 'Missing recorded pattern clock input'
            assert field_case and check_case, 'Fixture must include real text and checkbox answers'
            if 'map/source' in blobs:
                changed_blob('malformed-selected-map', 'map/source', b'not a classic map', 'selected classic map')
        if text(manifest, 0)[0] in ('desktop-loaded/1', 'desktop-loaded/2', 'desktop-loaded/3'):
            for name, target, value, message in [
                ('load-name-traversal', 'load-name', '../escape.SAV', 'ordinary .SAV'),
                ('load-scenario-name', 'load-name', 'scenario.SCN', 'ordinary .SAV'),
                ('load-location-traversal', 'load-location', 'home/../../escape', 'resource location'),
                ('load-location-absolute', 'load-location', '/tmp/escape', 'resource location'),
                ('load-alternative-location', 'load-location', 'home/game.SCN', 'resource location')]:
                changed = rebind(original, lambda m: set_text_parameter(m, target, value))
                reject(name, capsule(changed, data), message)
            def changed_source(name, value, message):
                changed_blob(name, 'save/source', value, message)
            changed_source('missing-selected-save', None, 'missing selected')
            changed_source('malformed-selected-save', b'not a classic save', ('could not be read', 'unsupported rule continuation'))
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
