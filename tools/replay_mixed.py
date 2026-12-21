"""Replay the private M6 mixed-session corpus against its public observation manifest."""
import argparse
from collections import Counter
from contextlib import redirect_stdout
import hashlib
import json
import os
from pathlib import Path

from record_peer import replay


def check(actual, expected, label):
    if actual != expected:
        raise ValueError(f'{label} differs from the recorded observation')


def probe(directory, entry, manifest):
    report = json.loads((directory / 'report.json').read_text())
    for key in ('originalExeSha256', 'originalTransportSha256', 'driverSha256', 'checkerSha256'):
        check(report[key], manifest[key], key)
    for key, value in entry.items():
        check(len(report['sendChunks']) if key == 'writes' else report[key], value, key)
    for direction, key in [('sent', 'sentSha256'), ('received', 'wireSha256')]:
        data = (directory / f'{direction}-stream.bin').read_bytes()
        check(hashlib.sha256(data).hexdigest(), entry[key], direction)


def desktop(directory, entry, checker):
    expected = json.loads((directory / 'final.json').read_text())
    check(expected.get('turnTrace'), True, 'trace level')
    with open(os.devnull, 'w') as sink, redirect_stdout(sink):
        check(replay(directory, checker, expected=expected), 0, 'wire, timeline or decoded trace')
    connections = connection_summaries(expected)
    baseline = entry['connections'] if 'connections' in entry else [{key: entry[key] for key in ('rx', 'tx')}]
    check(connections, baseline, 'TCP streams in connection order')
    udp = Counter(str(json.loads(row['output'])['bytes']) for row in expected['streams']
                  if row['file'].startswith('udp-'))
    check(udp, entry.get('udpBySize', {}), 'UDP sizes')
    if 'saveSha256' in entry:
        save, = directory.glob('*.NET')
        check(hashlib.sha256(save.read_bytes()).hexdigest(), entry['saveSha256'], 'saved game')


def connection_summaries(expected):
    # Capture filenames contain random GUIDs. Order links by their first I/O,
    # including a new connection made by the same desktop after leaving.
    links = {}
    for timeline in expected['timelines']:
        for event in timeline['events']:
            if event['file'].startswith('tcp-'):
                links.setdefault(event['file'].rsplit('-', 1)[0], {})
    for row in expected['streams']:
        result = json.loads(row['output'])
        check(result['byteEqual'], True, 'round trip')
        if row['file'].startswith('udp-'):
            continue
        link, direction = Path(row['file']).stem.rsplit('-', 1)
        directions = links[link]
        check(direction in directions, False, 'duplicate TCP direction')
        check(result['oneByteAndCoalesced'], True, 'framing')
        kinds = Counter(str(frame.get('kind', 'transport')) for frame in row['trace']['frames'])
        directions[direction] = dict(bytes=result['bytes'], sha256=row['sha256'], frames=result['frames'], kinds=kinds)
    return list(links.values())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('archive', type=Path)
    parser.add_argument('--checker', required=True, type=Path)
    args = parser.parse_args()
    path = Path(__file__).resolve().parents[1] / 'docs/validation/m6-wine-2026-12-21.json'
    manifest = json.loads(path.read_text())
    for tag, entry in manifest.items():
        if not isinstance(entry, dict):
            continue
        directory = args.archive / tag
        print(f'Checking {tag}', flush=True)
        if 'writes' in entry:
            probe(directory, entry, manifest)
        else:
            desktop(directory, entry, args.checker)


if __name__ == '__main__':
    main()
