"""Feed the private 220 join to one loopback desktop, varying only ServerPath.

This is a recorded input experiment, not a live original host. Use a fresh
desktop with the Rivers scenario installed. Join as Player, choose seat two
and save before ending the first actionable turn. End Turn disconnects
the replay. Use --check-save to validate the resulting manual save offline.
"""
import argparse
import hashlib
import json
from pathlib import Path
import socket
import struct

from replay_mixed import check, verify_campaign_events


def recording(root, name):
    manifest = Path(__file__).resolve().parents[1] / f'docs/validation/m6-sandbox-{name}-2026-12-22.json'
    expected = json.loads(manifest.read_bytes())['connections'][0]['rx']
    path, = (root / name).glob('tcp-*-rx.bin')
    data = path.read_bytes()
    if hashlib.sha256(data).hexdigest() != expected['sha256']:
        raise ValueError(f'{name} does not match the frozen receive stream')
    return data


def campaign(root, installed):
    data = recording(root, 'rivers')
    if installed:
        # Keep the sequence and all retained bytes after the string terminator.
        start = 1152 + 12 + 278
        directory = recording(root, 'installed')[start:start + 262].split(b'\0', 1)[0]
        if directory != rb'\SCENARIO\Rivers' or data[start] != 0:
            raise ValueError('Unexpected campaign directory')
        data = data[:start] + directory + b'\0' + data[start + len(directory) + 1:]
    return data


def feed(peer, data):
    # Receive boundaries in the 220 timeline. Stop before the client order.
    start = 0
    with peer.makefile('rb') as incoming:
        for end, responses in [(64, (47, 18)), (7296, (48,)), (7424, (46,)),
                               (55104, (43,)), (56192, (44,))]:
            peer.sendall(data[start:end])
            start = end
            for expected in responses:
                header = incoming.read(28)
                if len(header) != 28:
                    raise EOFError(f'Disconnected waiting for {expected}')
                size, _, length, _, kind, inner, _ = struct.unpack('<7I', header)
                if kind != expected or not 28 <= size <= 320 or length != inner or length > size - 12:
                    raise ValueError(f'Expected {expected}, received {kind} in {size} bytes')
                body = incoming.read(size - 28)
                if len(body) != size - 28:
                    raise EOFError('Incomplete client frame')
                if kind == 46 and struct.unpack_from('<i', body)[0] != 2:
                    raise ValueError('Expected the campaign seat two ruler')
                print(f'{end} bytes sent, received {kind}', flush=True)
        print('Save the campaign now. Further commands are not replayed.', flush=True)
        incoming.read(1)


def verify_save(path, installed):
    data = path.read_bytes()
    verify_campaign_events(data)
    check(struct.unpack_from('<hh', data, 28), (2, 109), 'campaign calendar')
    check(data[46:48], bytes([7, 6]), 'campaign seats')
    names = [data[i:i + 24].split(b'\0')[0] for i in (586, 610, 828, 852)]
    check(names[:2], [b'Leader', b'tribes 0'] if installed else [b'Caesar', b'Romans'], 'seat one')
    check(names[2:], [b'Scenario Leader 2', b'Scenario People 2'], 'seat two')
    check(struct.unpack_from('<i', data, 12 + 0x14a + 8 * 0xf2 + 2 * 0x594 + 2)[0],
          67, 'campaign gold')
    print('Verified', hashlib.sha256(data).hexdigest())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('archive', type=Path)
    parser.add_argument('--installed', action='store_true')
    parser.add_argument('--check-save', type=Path)
    args = parser.parse_args()
    data = campaign(args.archive, args.installed)
    if args.check_save:
        verify_save(args.check_save, args.installed)
        return
    with socket.socket() as listener:
        listener.bind(('127.0.0.1', 4993))
        listener.listen(1)
        listener.settimeout(300)
        print('Waiting for a local test desktop', flush=True)
        peer, _ = listener.accept()
        with peer:
            peer.settimeout(300)
            feed(peer, data)


if __name__ == '__main__':
    main()
