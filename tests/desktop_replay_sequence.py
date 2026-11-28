#!/usr/bin/env python3
"""Check replacement replay capsules through the actual native launcher.

Use a native recording with accepted replacement owners, from the production-policy
driver or run_setup_desktop.py --record-replay --record-replacements.
"""
import argparse
import hashlib
from pathlib import Path
import struct
import subprocess
import tempfile


def envelope(payload):
    return payload + hashlib.sha256(payload).digest()


def sequence(segments):
    return envelope(b'OC2MULT1' + struct.pack('<i', len(segments)) +
                    b''.join(struct.pack('<i', len(segment)) + segment for segment in segments))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('assembly', type=Path)
    parser.add_argument('capsule', type=Path)
    parser.add_argument('expected_save', type=Path)
    parser.add_argument('--owners', type=int, choices=range(2, 17), default=2)
    args = parser.parse_args()
    encoded = args.capsule.read_bytes()
    assert encoded[:8] == b'OC2MULT1' and hashlib.sha256(encoded[:-32]).digest() == encoded[-32:]
    count, = struct.unpack_from('<i', encoded, 8)
    assert count == args.owners, count
    position = 12
    segments = []
    for _ in range(count):
        length, = struct.unpack_from('<i', encoded, position)
        position += 4
        segments.append(encoded[position:position + length])
        position += length
    assert position == len(encoded) - 32
    assert all(segment[:8] in (b'OC2CAPS1', b'OC2DNR01') for segment in segments)
    checks = []
    with tempfile.TemporaryDirectory(prefix='oc2-sequence-check-') as directory:
        root = Path(directory)

        def run(name, data, error=None):
            source = root / (name + '.oc2replay')
            output = root / (name + '.SAV')
            source.write_bytes(data)
            result = subprocess.run(['dotnet', str(args.assembly.resolve()), '--replay', str(source), '--output', str(output)],
                                    capture_output=True, text=True, timeout=180)
            if error:
                assert result.returncode == 2 and not output.exists(), (name, result)
                assert error.lower() in result.stderr.lower(), (name, result.stderr)
            else:
                assert result.returncode == 0, (name, result.stderr)
                assert output.exists()
            checks.append(name)
            return output

        # Every owner must replay, and only the last owner's save/world image is exported.
        final = b''
        for index, segment in enumerate(segments):
            final = run('owner-' + str(index), segment).read_bytes()
        assert final == args.expected_save.read_bytes()
        assert run('all-owners', encoded).read_bytes() == final
        run('outer-integrity', encoded[:-1] + bytes([encoded[-1] ^ 1]), 'integrity')
        for count in [-1, 0, 1, 17]:
            run('count-' + str(count), envelope(b'OC2MULT1' + struct.pack('<i', count)), 'game count')
        run('truncated-length', envelope(b'OC2MULT1' + struct.pack('<i', 2) + b'\0'), 'truncated')
        run('negative-length', envelope(b'OC2MULT1' + struct.pack('<ii', 2, -1)), 'segment length')
        run('oversized-segment', envelope(b'OC2MULT1' + struct.pack('<ii', 2, 144 * 1024 * 1024 + 1)), 'segment length')
        run('trailing-bytes', envelope(encoded[:-32] + b'\0'), 'trailing')
        run('nested-sequence', sequence([encoded, segments[-1]]), 'single-game capsules')
        damaged = segments[0][:-1] + bytes([segments[0][-1] ^ 1])
        run('invalid-first-owner', sequence([damaged, segments[-1]]), 'envelope' if segments[0][:8] == b'OC2DNR01' else 'integrity')
        damaged = segments[-1][:-1] + bytes([segments[-1][-1] ^ 1])
        run('invalid-last-owner', sequence([segments[0], damaged]), 'envelope' if segments[-1][:8] == b'OC2DNR01' else 'integrity')
    print(f'{len(checks)} native replacement replay checks passed.')


if __name__ == '__main__':
    main()
