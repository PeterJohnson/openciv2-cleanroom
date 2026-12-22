"""Feed the private 220 campaign to one loopback desktop.

This is a recorded input experiment, not a live original host. Use a fresh
desktop with the Rivers scenario installed. Join as Player, choose seat two
and save before ending the first actionable turn. End Turn disconnects
the replay unless --handoff continues through the recorded host departure.
Use --check-save to validate the resulting manual save offline.
"""
import argparse
import hashlib
import json
from pathlib import Path
import socket
import struct

from replay_mixed import check, owned_cities, unit_offset, verify_campaign_events


def recording(root, name):
    manifest = Path(__file__).resolve().parents[1] / f'docs/validation/m6-sandbox-{name}-2026-12-22.json'
    expected = json.loads(manifest.read_bytes())['connections'][0]['rx']
    path, = (root / name).glob('tcp-*-rx.bin')
    data = path.read_bytes()
    if hashlib.sha256(data).hexdigest() != expected['sha256']:
        raise ValueError(f'{name} does not match the frozen receive stream')
    return data


def campaign(root, installed, settle):
    data = recording(root, 'rivers')
    # Kind 27 carries 62 20-byte unit rows. The first role is Attack,
    # even when the local display text calls type zero Settlers.
    frame = 51968
    check(struct.unpack_from('<II', data, frame + 16), (27, 44 + 62 * 20), 'unit table')
    role = frame + 12 + 44 + 18
    check(data[role], 0, 'type zero role')
    if settle:
        data = data[:role] + b'\x05' + data[role + 1:]
    if installed:
        # Keep the sequence and all retained bytes after the string terminator.
        start = 1152 + 12 + 278
        directory = recording(root, 'installed')[start:start + 262].split(b'\0', 1)[0]
        if directory != rb'\SCENARIO\Rivers' or data[start] != 0:
            raise ValueError('Unexpected campaign directory')
        data = data[:start] + directory + b'\0' + data[start + len(directory) + 1:]
    return data


def feed(peer, data, handoff):
    # Receive boundaries in the 220 timeline, grouped by client replies.
    steps = [(64, (47, 18)), (7296, (48,)), (7424, (46,)),
             (55104, (43,)), (56192, (44,))]
    if handoff:
        steps.extend([(56192, (21, 162, 43)), (57088, (43,)), (57600, (16,)), (58560, ())])
    start = 0
    with peer.makefile('rb') as incoming:
        for end, responses in steps:
            peer.sendall(data[start:end])
            start = end
            for expected in responses:
                header = incoming.read(28)
                if len(header) != 28:
                    raise EOFError(f'Disconnected waiting for {expected}')
                size, _, length, _, kind, inner, _ = struct.unpack('<7I', header)
                if kind != expected or not 28 <= size <= 384 or length != inner or length > size - 12:
                    raise ValueError(f'Expected {expected}, received {kind} in {size} bytes')
                body = incoming.read(size - 28)
                if len(body) != size - 28:
                    raise EOFError('Incomplete client frame')
                if kind == 46 and struct.unpack_from('<i', body)[0] != 2:
                    raise ValueError('Expected the campaign seat two ruler')
                print(f'{end} bytes sent, received {kind}', flush=True)
        if handoff:
            print('Host departure sent. Save at the first local prompt after promotion.', flush=True)
            if incoming.read(1):
                raise ValueError('Unexpected client data after host departure')
            return
        print('Save the campaign now. Further commands are not replayed.', flush=True)
        incoming.read(1)


def verify_save(path, installed, handoff, after_ai=False, settle=False):
    data = path.read_bytes()
    verify_campaign_events(data)
    turn = 4 if after_ai else 3 if handoff else 2
    check(struct.unpack_from('<hh', data, 28), (turn, 99 + 5 * turn), 'campaign calendar')
    check(data[46:48], bytes([7, 4 if handoff else 6]), 'campaign seats')
    names = [data[i:i + 24].split(b'\0')[0] for i in (586, 610, 828, 852)]
    check(names[2:], [b'Scenario Leader 2', b'Scenario People 2'], 'seat two')
    civs = 12 + 0x14a + 8 * 0xf2
    check(struct.unpack_from('<ih', data, civs + 2 * 0x594 + 2), (67, 1), 'seat two gold and tribe')
    gold, tribe = struct.unpack_from('<ih', data, civs + 0x594 + 2)
    if after_ai and not settle:
        # V01 may choose a different replacement and site on each run.
        check(gold, 0, 'restarted treasury')
        check(owned_cities(data, 1), [], 'restarted cities')
        print('Restart observation, tribe', tribe)
    else:
        check((gold, tribe), (50, 0), 'seat one gold and tribe')
        check(names[:2], [b'Leader', b'tribes 0'] if installed else [b'Caesar', b'Romans'], 'seat one')
    if not after_ai:
        check(struct.unpack_from('<HH', data, 58), (5, 0), 'unit and city extents')
        start = unit_offset(data)
        for slot in (0, 4):
            check(struct.unpack_from('<hh2xBB', data, start + 32 * slot), (53, 29, 0, 1), 'seat one unit')
    elif settle:
        print('Settle observation, cities', owned_cities(data, 1))
    print('Verified', hashlib.sha256(data).hexdigest())


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('archive', type=Path)
    parser.add_argument('--installed', action='store_true')
    parser.add_argument('--handoff', action='store_true')
    parser.add_argument('--settle', action='store_true', help='synthetic control changing only type zero to Settle')
    parser.add_argument('--check-save', type=Path)
    parser.add_argument('--after-ai', type=Path, help='also inspect the next turn after the promotion save')
    args = parser.parse_args()
    if args.after_ai and not (args.check_save and args.handoff):
        parser.error('--after-ai requires --handoff and --check-save')
    data = campaign(args.archive, args.installed, args.settle)
    if args.check_save:
        verify_save(args.check_save, args.installed, args.handoff)
        if args.after_ai:
            verify_save(args.after_ai, args.installed, True, after_ai=True, settle=args.settle)
        return
    with socket.socket() as listener:
        listener.bind(('127.0.0.1', 4993))
        listener.listen(1)
        listener.settimeout(300)
        print('Waiting for a local test desktop', flush=True)
        peer, _ = listener.accept()
        with peer:
            listener.close()  # Leave the port available to the promoted desktop.
            peer.settimeout(300)
            feed(peer, data, args.handoff)


if __name__ == '__main__':
    main()
