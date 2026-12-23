"""Replay the 222 original-host vote to a Windows desktop on loopback.

Choose Caesar, acknowledge the turn and accept the one-minute vote.
Leave the guest idle. No host replies are generated after the recording.
"""
import argparse
import hashlib
import json
from pathlib import Path
import socket
import struct
import time

from replay_campaign_join import exchange
from replay_mixed import check, desktop

MANIFEST = Path(__file__).resolve().parents[1] / 'docs/validation/m6-sandbox-rounds-2026-12-22.json'


def recording(archive):
    expected = json.loads(MANIFEST.read_bytes())['connections'][0]['rx']
    path, = archive.glob('tcp-*-rx.bin')
    data = path.read_bytes()
    check(hashlib.sha256(data).hexdigest(), expected['sha256'], '222 host stream')
    return data


def feed(peer, data):
    check(len(data), 54784, '222 host length')
    # Group the setup by required replies. Preserve the two recorded gaps
    # after approval, including the final difference during the countdown.
    steps = [(64, (47, 18)), (6912, (48,)), (7040, (46,)), (54016, (43,)),
             (54080, (140, 43)), (54272, (43,)), (54336, (21,)), (54464, (86,))]
    with peer.makefile('rb') as incoming:
        exchange(peer, incoming, data, steps, 1)
        peer.sendall(data[54464:54528])
        time.sleep(20.002)
        start = time.monotonic()
        exchange(peer, incoming, data[54528:54656], [(128, (109,))], 1)
        time.sleep(max(0, start + 8.562 - time.monotonic()))
        peer.sendall(data[54656:])
        print('End of host recording. Observing local expiry.', flush=True)
        time.sleep(max(0, start + 80 - time.monotonic()))


def observations(folder, resumed):
    revision = 0
    for name, seconds in [('approved', None), ('timer', 59), ('lock', 21), ('resumed', resumed),
                          ('last', 5), ('complete', 0), ('closed', 0)]:
        state = json.loads((folder / f'{name}.json').read_bytes())
        play = state['play']
        check(state['automation']['Status'], 'Ready', 'idle script')
        check(state['turnTimer'], '' if seconds is None else f'Time remaining  0:{seconds:02}', name)
        check((play['Ruler'], play['Civilization'], play['Turn'], play['Gold']),
              ('Caesar', 'Romans', 1, 50), 'seat')
        check((play['CanAct'], play['Stopped'], play['CompletedRounds']),
              (seconds != 0, name == 'closed', int(seconds == 0)), name)
        check(play['Observation']['Revision'] > revision, True, 'observation progression')
        revision = play['Observation']['Revision']


def ballot_observations(folder):
    question = {'Kind': 64, 'Sender': 'Titan', 'Description': '01:00'}
    for phase, seconds, rounds in [('pending', 0, 0), ('approved', 0, 0), ('timer', 60, 0), ('complete', 60, 1)]:
        state = json.loads((folder / f'{phase}.json').read_bytes())
        vote = state['networkVote']
        check(vote['Question'], question if phase == 'pending' else None, phase)
        check(vote['VoteNotice'], None if phase == 'pending' else 'Timer change approved.', phase)
        check((vote['Voting'], vote['TimerSeconds']), (False, seconds), phase)
        check((state['play']['Ruler'], state['play']['CompletedRounds']), ('Caesar', rounds), phase)
        if phase == 'complete':
            check(state['turnTimer'].split()[-1], '0:00', phase)


def expiry(signals):
    events = [s for s in signals if s['kind'] in (108, 143)]
    check([(s['direction'], s['kind']) for s in events], [('rx', 108), ('tx', 143)],
          'single timer and completion')
    change, finish = events
    check(change['timerLimitMs'], 60000, 'timer')
    check(finish['civilization'], 1, 'Roman completion')
    return finish['elapsedMs'] - change['elapsedMs']


def verify(archive, root, checker):
    manifest = json.loads(MANIFEST.read_bytes())
    original = manifest['connections'][0]
    trials = manifest['timerReplays']
    path, = archive.glob('tcp-*-tx.bin')
    live = path.read_bytes()
    check(hashlib.sha256(live).hexdigest(), original['tx']['sha256'], '222 guest stream')
    check(struct.unpack_from('<I', live, 1088 + 16), (104,), 'live chat')
    for name, elapsed in trials['elapsedMs'].items():
        folder = root / name
        wire = folder / 'wire'
        desktop(wire, {'rx': original['rx'], 'tx': trials['tx']}, checker)
        trace = json.loads((wire / 'final.json').read_bytes())
        check(expiry(trace['turnSignals'][0]['signals']), elapsed, name)
        path, = wire.glob('tcp-*-tx.bin')
        tx = path.read_bytes()
        check(tx[:1088], live[:1088], 'through timer acknowledgment')
        check(struct.unpack_from('<6i', tx, 1088 + 28), (1, 0, 0, 0, 0, 0), 'completion arguments')
        if name == 'vote265':
            ballot_observations(folder)
        elif name != 'wire253':
            observations(folder, 15 if name == 'timer253' else 17)
        print(f'{name}: Roman completion at +{elapsed} ms')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('archive', type=Path)
    parser.add_argument('--port', type=int, default=4993)
    parser.add_argument('--verify', type=Path, metavar='PRIVATE_ROOT')
    parser.add_argument('--checker', type=Path)
    args = parser.parse_args()
    data = recording(args.archive)
    if args.verify:
        if not args.checker:
            parser.error('--verify requires --checker')
        return verify(args.archive, args.verify, args.checker)
    with socket.socket() as listener:
        listener.bind(('127.0.0.1', args.port))
        listener.listen(1)
        listener.settimeout(300)
        print('Waiting for the desktop', flush=True)
        peer, _ = listener.accept()
        with peer:
            peer.settimeout(300)
            feed(peer, data)


if __name__ == '__main__':
    main()
