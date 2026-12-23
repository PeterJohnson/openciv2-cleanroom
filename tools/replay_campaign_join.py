"""Feed the private 220, 277 or 279 campaign to one loopback desktop.

This is a recorded input experiment, not a live original host. Use a fresh
desktop with the Rivers scenario installed. Join as Player, choose seat two
and save before ending the first actionable turn. End Turn disconnects
the replay by default. Use --handoff for recorded host departure or
--drop-after-end to close after the submission and heartbeat.
Use --check-save to validate the resulting manual save offline.
Use --rivers-host with the rivers277 folder to replay installed host input
through the transfer confirmation, or --roster with rivers279 for the full handoff.
"""
import argparse
import hashlib
import json
from pathlib import Path
import socket
import struct

from replay_mixed import check, verify_campaign_save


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


def exchange(peer, incoming, data, steps, seat):
    start = 0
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
            if kind in (46, 162) and body[:4] != struct.pack('<i', seat):
                raise ValueError(f'Expected seat {seat} in message {kind}')
            print(f'{end} bytes sent, received {kind}', flush=True)


def feed(peer, data, handoff, drop_after_end=False, *, rivers_host=False, roster=False):
    # Receive boundaries in the 220 timeline, grouped by client replies.
    steps = [(64, (47, 18)), (7296, (48,)), (7424, (46,)),
             (55104, (43,)), (56192, (44,))]
    if rivers_host or roster:
        # Receive boundaries in the 277 and 279 guest logs.
        request, end = (57536, 58496) if roster else (57472, 57536)
        steps = steps[:3] + [(55168, (43,)), (56256, (44, 21, 162, 43)),
                             (56832, (43,)), (request, (16,)), (end, ())]
    elif handoff or drop_after_end:
        steps.append((56192, (21, 162, 43)))
    if handoff and not (rivers_host or roster):
        steps.extend([(57088, (43,)), (57600, (16,)), (58560, ())])
    with peer.makefile('rb') as incoming:
        exchange(peer, incoming, data, steps, 2)
        if drop_after_end:
            print('Disconnecting after the turn submission and heartbeat.', flush=True)
            return
        if handoff:
            if rivers_host:
                print('Stopped at confirmation. Check that the client never takes authority.', flush=True)
            elif roster:
                print('Successor roster sent. Save after the script completes.', flush=True)
            else:
                print('Host departure sent. Save at the first local prompt after promotion.', flush=True)
            if incoming.read(1):
                raise ValueError('Unexpected client data after host departure')
            return
        print('Save the campaign now. Further commands are not replayed.', flush=True)
        incoming.read(1)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('archive', type=Path)
    parser.add_argument('--port', type=int, default=4993, help='loopback port matching the test desktop')
    parser.add_argument('--installed', action='store_true')
    departure = parser.add_mutually_exclusive_group()
    departure.add_argument('--roster', action='store_true', help='replay installed host input through the 279 roster')
    departure.add_argument('--rivers-host', action='store_true', help='use unmodified installed host stream from 277')
    departure.add_argument('--handoff', action='store_true')
    departure.add_argument('--drop-after-end', action='store_true', help='close after turn two without host transfer')
    parser.add_argument('--settle', action='store_true', help='synthetic control changing only type zero to Settle')
    parser.add_argument('--check-save', type=Path)
    parser.add_argument('--after-ai', type=Path, help='also inspect the next turn after the promotion save')
    args = parser.parse_args()
    if not 1 <= args.port <= 65535:
        parser.error('expected a TCP port between 1 and 65535')
    if args.rivers_host or args.roster:
        if args.settle or args.installed:
            parser.error('the capture already contains the installed campaign and original rules')
        args.installed = args.handoff = True
    if args.after_ai and not (args.check_save and args.handoff):
        parser.error('--after-ai requires --handoff and --check-save')
    if args.rivers_host or args.roster:
        manifest = Path(__file__).resolve().parents[1] / 'docs/validation/m6-windows-campaign-task-2026-12-22.json'
        data = (args.archive / 'rx.bin').read_bytes()
        key = 'rivers279' if args.roster else 'rivers277'
        check(hashlib.sha256(data).hexdigest(), json.loads(manifest.read_bytes())[key]['rx.bin'], key)
    else:
        data = campaign(args.archive, args.installed, args.settle)
    if args.check_save:
        verify_campaign_save(args.check_save.read_bytes(), args.installed, args.handoff)
        if args.after_ai:
            verify_campaign_save(args.after_ai.read_bytes(), args.installed, True, after_ai=True, settle=args.settle)
        return
    with socket.socket() as listener:
        listener.bind(('127.0.0.1', args.port))
        listener.listen(1)
        listener.settimeout(300)
        print('Waiting for a local test desktop', flush=True)
        peer, _ = listener.accept()
        with peer:
            listener.close()  # Leave the port available to the promoted desktop.
            peer.settimeout(300)
            feed(peer, data, args.handoff, args.drop_after_end, rivers_host=args.rivers_host, roster=args.roster)


if __name__ == '__main__':
    main()
