"""Replay the original 205 running joins to a local desktop.

Use Player and select Louis XIV. The input comes from a frozen capture.
For --late use Player6 and Hammurabi, then move the new Warrior north.
After the final heartbeat the recorded stream ends. Keep the desktop connected
until the replay closes to distinguish losing the seat from losing transport.
For --linux-release use Player, choose Germany, acknowledge the simultaneous
turn prompt and use Game > Quit (Ctrl+Q) once the host releases the seat.
"""
import argparse
import hashlib
import json
from pathlib import Path
import socket
import struct
import time

from observe_running_profile import request
from replay_campaign_join import exchange
from replay_mixed import check


def recording(root, direction='rx', trial='early'):
    manifest = Path(__file__).resolve().parents[1] / 'docs/validation/m6-sandbox-recovery-2026-12-22.json'
    expected = json.loads(manifest.read_bytes())[trial]['connections'][0][direction]
    path, = (root / trial).glob(f'tcp-*-{direction}.bin')
    data = path.read_bytes()
    check(hashlib.sha256(data).hexdigest(), expected['sha256'], f'205 {trial} join recording')
    return data


def feed(peer, data):
    check(len(data), 73408, 'early stream length')
    steps = [(64, (47, 18)), (6144, (48,)), (6400, (46,)), (52160, (43,)),
             (53056, (43,)), (73344, (43,)), (73408, ())]
    with peer.makefile('rb') as incoming:
        exchange(peer, incoming, data, steps, 3)


def linux_release(peer, root):
    manifest = Path(__file__).resolve().parents[1] / 'docs/validation/m6-linux-clock-2026-12-24.json'
    streams = json.loads(manifest.read_bytes())['lx32c']['connections']
    digest, = [s['rx']['sha256'] for s in streams if '45' not in s['tx']['kinds']]
    data, = [raw for path in (root / 'lx32c').glob('tcp-*-rx.bin')
             if hashlib.sha256(raw := path.read_bytes()).hexdigest() == digest]
    # Cumulative offsets of the second connection only. This includes the
    # original's delayed roster removal after a successful world exchange.
    steps = [(64, (47, 18)), (6656, (48,)), (6912, (46,)), (67008, (43,)),
             (68352, (160, 161, 140)), (68992, (43,)), (69056, (43,)),
             (69184, (109, 143, 43)), (69248, ())]
    with peer.makefile('rb') as incoming:
        exchange(peer, incoming, data, steps, 3)
        print('Press Ctrl+Q on the released desktop', flush=True)
        check(incoming.read(1), b'', 'local exit without a second departure')
        print('Released desktop disconnected', flush=True)


def profile_recording(root):
    manifest = Path(__file__).resolve().parents[1] / 'docs/validation/m6-sandbox-profiles-2026-12-22.json'
    expected = json.loads(manifest.read_bytes())['overlap']['after']['rx']
    data = (root / 'overlap248/after/profile-rx.bin').read_bytes()
    check(hashlib.sha256(data).hexdigest(), expected, '248 final profile')
    return data


def profile_close(peer, data, before):
    with peer.makefile('rb') as incoming:
        exchange(peer, incoming, data, [(64, (47, 18))], None)
        peer.sendall(data[64:])
        print('Close the window at Game profile', flush=True)
        if not before:
            check(incoming.read(64), request(1, 50, 2), 'client cancellation')
        check(incoming.read(1), b'', 'end of client stream')
        print('Verified profile close', 'without cancellation' if before else 'after cancellation')


def late_replies(actual, expected, start=0):
    check(len(actual), len(expected), 'reply length')
    # In this pinned stream the first client 21 has two raw F06 records
    # covering V04's locally drawn senate toggle and diplomacy byte.
    compare = bytearray(actual)
    for offset, field in [(851, 0), (885, 0x16)]:
        i = offset - start
        if not 0 <= i < len(compare):
            continue
        header = i - field % 4 - 12
        check(struct.unpack_from('<III', actual, header), (3, 2 * 0x594 + (field & ~3), 4),
              'Babylonian raw difference')
        if field == 0:
            check((actual[i] ^ expected[i]) & ~4, 0, 'non-senate flags')
        else:
            check(actual[i] < 100, True, 'diplomacy range')
        compare[i] = expected[i]
    check(compare, expected, f'client bytes {start}..{start + len(actual)}')


def feed_late(peer, data, expected):
    # Cumulative receive and reply boundaries from the 205 late timeline.
    steps = [(64, 192), (6400, 256), (6656, 576), (52544, 640),
             (53632, 768), (54016, 1600), (54208, 2048), (54336, 2240),
             (54656, 2304), (62912, 2304)]
    check((len(data), len(expected)), steps[-1], 'late recording lengths')
    sent = received = 0
    with peer.makefile('rb') as incoming:
        for end, reply in steps:
            peer.sendall(data[sent:end])
            actual = incoming.read(reply - received)
            late_replies(actual, expected[received:reply], received)
            print(f'{end} sent, {reply} verified', flush=True)
            sent, received = end, reply
            if end == 52544:
                # Preserve the gap before the host heartbeat so the next client
                # poll falls after the move, as it did in the live recording.
                time.sleep(40)


def verify(root, folder, data, before):
    sent = recording(root, 'tx')
    for direction, expected in (('rx', data), ('tx', sent)):
        path, = (folder / 'wire').glob(f'tcp-*-{direction}.bin')
        check(path.read_bytes(), expected, f'{direction} bytes')
    released = ('Waiting for Titan…' if before else
                'The host released your civilization. Leave and rejoin to choose a seat.')
    for phase, message in [('arrived', 'Waiting for another player…'), ('recount', released),
                           ('closed', 'Lost connection to the host.')]:
        state = json.loads((folder / f'{phase}.json').read_bytes())
        play, task = state['play'], state['automation']
        check(state['message'], message, phase)
        check((play['Ruler'], play['Civilization'], play['Turn'], play['Gold']),
              ('Louis XIV', 'French', 4, 4) if phase == 'arrived' else ('Louis XIV', 'French', 6, 8), phase)
        check((play['Stopped'], play['CanAct'], play['CompletedRounds']),
              (phase == 'closed', False, 0), phase)
        check((task['Status'], task['Detail'], task['CanStart']), ('Ready', 'network-steps.lua', False), phase)
    print('Verified early join replay', folder.name)


def verify_task(task, phase, scripted):
    if scripted and phase in ('next', 'closed'):
        expected = ('Completed', 'Warrior moved north', False)
    else:
        expected = ('Ready', 'move.lua' if scripted else 'network-steps.lua', phase == 'orders')
    check((task['Status'], task['Detail'], task['CanStart']), expected, phase)
    check((task['CanPause'], task['CanCancel'], task['Paused']), (False, False, False), phase)


def verify_late(root, folder, data, scripted):
    rx, = (folder / 'wire').glob('tcp-*-rx.bin')
    tx, = (folder / 'wire').glob('tcp-*-tx.bin')
    check(rx.read_bytes(), data, 'late host bytes')
    actual = tx.read_bytes()
    expected = recording(root, 'tx', 'late')
    late_replies(actual, expected)
    waiting = 'Waiting for another player…'
    for phase, message, spent, order in [
            ('joined', waiting, 3, 1), ('prompt', 'Resolving command…', 0, 1),
            ('orders', '', 0, 2), ('next', waiting, 3, 2),
            ('closed', 'Lost connection to the host.', 3, 2)]:
        state = json.loads((folder / f'{phase}.json').read_bytes())
        play, task = state['play'], state['automation']
        moved = phase in ('next', 'closed')
        ready = phase == 'orders'
        check(state['message'], message, phase)
        if phase == 'prompt':
            check(state['visiblePrompt'], 'Emperor Hammurabi, it is your turn.', phase)
        check((play['Ruler'], play['Civilization'], play['Observation']['Observer']['Value']),
              ('Hammurabi', 'Babylonians', 2), phase)
        check((play['Turn'], play['Gold'], play['CompletedRounds']),
              (7 if moved else 6, 39 if moved or ready else 38, int(moved)), phase)
        check((play['Stopped'], play['CanAct']), (phase == 'closed', ready), phase)
        verify_task(task, phase, scripted)
        warriors = [(2, 14, 2, 30, 30, spent, order)]
        if ready or moved:
            warriors.append((9, 17, 2, 30, 28 if moved else 30, 3 if moved else 0, -1))
        units = (row['Unit'] for row in play['Units'])
        check(sorted((u['Slot']['Value'], u['Token']['Value'], u['Type']['Value'],
                      u['Position']['X'], u['Position']['Y'], u['MovesUsed'], u['Orders'])
                     for u in units), warriors, phase)
    print('Verified late join replay', folder.name, 'flags and diplomacy (live, replay)',
          [(buf[851], buf[885]) for buf in (expected, actual)])


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('archive', type=Path)
    parser.add_argument('--port', type=int, default=4993)
    parser.add_argument('--verify', type=Path, help='offline desktop observations and wire folder')
    parser.add_argument('--before', action='store_true', help='check the previous waiting message or window close')
    parser.add_argument('--profile-close', action='store_true', help='close the desktop window at the 248 profile')
    parser.add_argument('--late', action='store_true', help='replay the successful Babylonian replacement')
    parser.add_argument('--linux-release', action='store_true', help='replay the released German return from 312')
    parser.add_argument('--scripted', action='store_true', help='verify the 247 Lua move instead of keyboard input')
    args = parser.parse_args()
    if args.scripted and not (args.late and args.verify):
        parser.error('--scripted requires --late and --verify')
    if args.before and args.late:
        parser.error('--before applies only to the early join')
    if args.profile_close and (args.verify or args.late):
        parser.error('--profile-close is a separate interactive replay')
    if args.linux_release:
        if args.verify or args.late or args.profile_close or args.before:
            parser.error('--linux-release is a separate interactive replay')
    else:
        data = profile_recording(args.archive) if args.profile_close else recording(
            args.archive, trial='late' if args.late else 'early')
    if args.verify:
        if args.late:
            verify_late(args.archive, args.verify, data, args.scripted)
        else:
            verify(args.archive, args.verify, data, args.before)
        return
    if args.before and not args.profile_close:
        parser.error('--before requires --verify or --profile-close')
    with socket.socket() as listener:
        listener.bind(('127.0.0.1', args.port))
        listener.listen(1)
        listener.settimeout(300)
        print('Waiting for the desktop', flush=True)
        peer, _ = listener.accept()
        with peer:
            peer.settimeout(300)
            if args.linux_release:
                linux_release(peer, args.archive)
                return
            if args.profile_close:
                profile_close(peer, data, args.before)
                return
            if args.late:
                feed_late(peer, data, recording(args.archive, 'tx', 'late'))
            else:
                feed(peer, data)
            print('All input sent. Closing in 15 seconds.', flush=True)
            time.sleep(15)


if __name__ == '__main__':
    main()
