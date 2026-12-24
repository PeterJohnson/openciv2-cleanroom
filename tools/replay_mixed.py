"""Replay the private M6 mixed-session corpus against its public observation manifest."""
import argparse
from collections import Counter
from contextlib import redirect_stdout
import hashlib
import io
from itertools import chain
import json
import os
import re
import struct
import subprocess
import tempfile
from pathlib import Path

from record_peer import replay
import replay_rivers_client


def check(actual, expected, label):
    if actual != expected:
        raise ValueError(f'{label} differs from the recorded observation')


def probe(directory, entry, manifest):
    report = json.loads((directory / 'report.json').read_bytes())
    for key in ('originalExeSha256', 'originalTransportSha256', 'driverSha256', 'checkerSha256'):
        check(report[key], manifest[key], key)
    for key, value in entry.items():
        check(len(report['sendChunks']) if key == 'writes' else report[key], value, key)
    for direction, key in [('sent', 'sentSha256'), ('received', 'wireSha256')]:
        data = (directory / f'{direction}-stream.bin').read_bytes()
        check(hashlib.sha256(data).hexdigest(), entry[key], direction)


def accepted_socket(log):
    # Each isolated trial starts a fresh process. The first socket listens.
    check(log.count(b'Client Addr = '), 1, 'client count')
    before, address, _ = log.partition(b'Client Addr = 127.0.0.1')
    check(bool(address), True, 'loopback client')
    sockets = re.findall(rb'Socket (\d+) internal receive buffer size = (\d+)', before)
    check(len(sockets), 2, 'listener and accepted socket')
    check(sockets[0][0] != sockets[1][0], True, 'distinct socket handles')
    return tuple(map(int, sockets[1]))


def sandbox_probe(directory, run, manifest, checker):
    report = (directory / 'report.json').read_bytes()
    check(hashlib.sha256(report).hexdigest(), run['reportSha256'], 'probe report')
    check(accepted_socket((directory / 'XDaemon.log').read_bytes()),
          (run['acceptedSocket'], run['receiveBytes']), 'accepted socket capacity')
    listener = (directory / 'listener.txt').read_text(encoding='utf-16').splitlines()
    check([line.split() for line in listener if line.startswith('0.0.0.0')],
          [['0.0.0.0', '4993', str(run['listenerPid'])]], 'listener owner')
    entry = {k: v for k, v in run.items() if k not in
             ('receiveBytes', 'listenerPid', 'acceptedSocket', 'reportSha256')}
    probe(directory, dict(entry, pingPayloadEqual=True), manifest)
    data = json.loads(report)
    check([chunk['bytes'] for chunk in data['sendChunks']],
          [3] * 42 + [2] if run['sendMode'] == 'three-byte' else [128], 'write schedule')
    for direction, key in [('sent', 'sentCodecCheck'), ('received', 'cleanroomCodecCheck')]:
        path = directory / f'{direction}-stream.bin'
        result = json.loads(subprocess.check_output([checker, path]))
        check(result, data[key], direction)
        check(result['byteEqual'] and result['oneByteAndCoalesced'], True, 'framing')


def hyperv_probes(root, manifest, checker):
    # Two connections per lobby. Reports contain both complete streams in hex.
    runs = iter(manifest['runs'])
    for size, folder in [(65536, 'M6-308'), (120000, 'M6-120'), (32768, 'M6-32')]:
        directory = root / f'{folder}-reports'
        log = (directory / 'after.log').read_bytes()
        sockets = re.findall(rb'Socket (\d+) internal receive buffer size = (\d+)', log)
        check([int(n) for _, n in sockets], [size] * 3, 'listener and two accepted sockets')
        check(log.count(b'Client Addr = 127.0.0.1'), 2, 'loopback clients')
        for index, mode in enumerate(('three', 'single'), 1):
            entry = next(runs)
            check((entry['receiveBytes'], entry['acceptedSocket']),
                  (size, int(sockets[index][0])), 'accepted socket')
            raw = (directory / f'{mode}-report.json').read_bytes()
            check(hashlib.sha256(raw).hexdigest(), entry['reportSha256'], 'probe report')
            report = json.loads(raw)
            for key in ('originalExeSha256', 'originalTransportSha256', 'driverSha256', 'checkerSha256'):
                check(report[key], manifest[key], key)
            for key in ('passed', 'error', 'utc', 'connectionId', 'sendMode', 'greetingMs', 'pingSentMs', 'echoMs'):
                check(report.get(key), entry[key], key)
            schedule = [3] * 42 + [2] if mode == 'three' else [128]
            check([chunk['bytes'] for chunk in report['sendChunks']], schedule, 'writes')
            check(len(schedule), entry['writes'], 'write count')
            tx = bytes.fromhex(report['pingRequestHex'])
            rx = bytes.fromhex(report['receivedStreamHex'])
            check(len(rx), entry['receivedBytes'], 'response size')
            check(rx[:14], struct.pack('<IIIH', 64, 0xfa000000, 2, 1), 'grant')
            # Historical comparison only. Padding is not part of the ID.
            padding = tx[14:64] if index == 2 and entry['passed'] else bytes(50)
            check(rx[14:64], padding, 'recorded grant padding')
            if entry['passed']:
                check(rx[64:140], struct.pack('<III', 128, 0xfd000000, 64) + tx[12:76], 'echo')
            else:
                check((len(rx), report['error']), (64, 'timed out'), 'grant only')
            with tempfile.TemporaryDirectory() as work:
                for data, digest, codec in [(tx, 'sentSha256', 'sentCodecCheck'),
                                            (rx, 'wireSha256', 'cleanroomCodecCheck')]:
                    check(hashlib.sha256(data).hexdigest(), entry[digest], digest)
                    path = Path(work) / 'stream.bin'
                    path.write_bytes(data)
                    result = json.loads(subprocess.check_output([checker, path]))
                    check(result, report[codec], codec)
                    check(result['byteEqual'] and result['oneByteAndCoalesced'], True, 'framing')
            print(f'Checked {size} {mode}')
    check(next(runs, None), None, 'unexpected extra probe')


def desktop(directory, entry, checker):
    expected = json.loads((directory / 'final.json').read_bytes())
    check(expected.get('turnTrace'), True, 'trace level')
    missing = expected.get('missing', [])
    # One-based connection positions follow first I/O, not random capture filenames.
    grants = entry.get('grantOnlyConnections', [1] if entry.get('grantOnly') else [])
    if grants:
        check(len(missing), len(grants), 'missing stream count')
        check(all(name.endswith('-rx.bin') for name in missing), True, 'missing receive streams')
    else:
        check(missing, [], 'unexpected one-sided capture')
    with open(os.devnull, 'w') as sink, redirect_stdout(sink):
        check(replay(directory, checker, expected=expected, expected_missing=missing), 0,
              'wire, timeline or decoded trace')
    connections = connection_summaries(expected)
    check([i for i, link in enumerate(connections, 1) if 'rx' not in link], grants, 'grant-only connections')
    for i in grants:
        check(connections[i - 1]['tx']['bytes'], 64, 'grant length')
        check(connections[i - 1]['tx']['kinds'], {'transport': 1}, 'grant frame')
        check(expected['handshakes'][i - 1].get('grantDirection'), 'tx', 'outbound grant')
    baseline = entry['connections'] if 'connections' in entry else [{key: entry[key] for key in ('rx', 'tx')}]
    check(connections, baseline, 'TCP streams in connection order')
    udp = Counter(str(json.loads(row['output'])['bytes']) for row in expected['streams']
                  if row['file'].startswith('udp-'))
    check(udp, entry.get('udpBySize', {}), 'UDP sizes')


def archived_save(directory, digest):
    """Match the manifest in this run only. A reconnected peer has its own entry."""
    # Flat archives can also retain the driver's original ui/resume.net or
    # ui/{host,join}/Network-*.NET. Only the recorded bytes identify the save.
    for path in chain(directory.iterdir(), (directory / 'ui').rglob('*')):
        if path.suffix.lower() == '.net' and path.is_file():
            data = path.read_bytes()
            if hashlib.sha256(data).hexdigest() == digest:
                return data
    raise ValueError(f'No saved game matches the recorded SHA-256 in {directory}')


def connection_summaries(expected):
    # Use first I/O order within each timeline. Independent timelines have
    # separate clock origins and retain the checker’s stable file ordering.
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


def verify_founding(directory, data):
    """lan7 left the name decision open across the second promotion."""
    naming = None
    for step, turn, tokens in [('turn1-naming', 1, [3, 6]), ('turn1-pending', 1, [3, 6]),
                               ('turn1-named', 1, [6]), ('second', 2, [6])]:
        state = json.loads((directory / f'{step}.json').read_bytes())
        play = state['play']
        check(play['Turn'], turn, step)
        check([u['Unit']['Token']['Value'] for u in play['Units']], tokens, step)
        if step in ('turn1-naming', 'turn1-pending'):
            check(state['founding'], True, step)
            check(state['visiblePrompt'], 'Name the new city', step)
            if step == 'turn1-naming':
                naming = state['command']
            else:
                check(state['command'], naming, 'pending naming command and interaction')
                check(state['message'], 'You are now hosting.', 'promotion during naming')
        else:
            check([city['Name'] for city in state['cities']['Records']], ['river'], step)
    # F06 current NET layout. Count live records independently of the
    # civilization's counter and the global scan bound, which includes holes.
    check(owned_cities(data, 3), [(65, 41, b'river')], 'Viking city records')


def verify_combat_records(directory, initial, completed):
    outcome = None
    for digest in (*initial, *completed):
        data = archived_save(directory, digest)
        fought = digest in completed
        check(struct.unpack_from('<hh', data, 28), (4, -3940), 'duel date')
        check(data[46:48], bytes([255, 0x18]), 'duel seats')
        start = unit_offset(data)
        viking = data[start:start + 32]
        spanish = data[start + 96:start + 128]
        check(struct.unpack_from('<hhHBBBBB', viking),
              (64, 14, 0x2040, 2, 3, 3, 16, 7) if fought else (64, 14, 0, 2, 3, 0, 0, 0),
              'Viking position, flags and damage')
        check(struct.unpack_from('<hh2xBB2xB', spanish),
              (-500, -500, 2, 4, 10) if fought else (66, 14, 2, 4, 0), 'Spanish defender')
        check(struct.unpack_from('<I', spanish, 26)[0] == 0, fought, 'defender freed')
        civ = 12 + 0x14a + 8 * 0xf2 + 4 * 0x594
        check((data[civ + 0xda], data[civ + 0x118]), (0, 1) if fought else (1, 0),
              'active and lost Spanish Warriors')
        if fought:
            if outcome is not None:
                check((viking, spanish), outcome, 'combat records across peers')
            outcome = (viking, spanish)


def verify_duel(directory, entry):
    fixture, before, original, host = entry['saves']
    verify_combat_records(directory, (fixture, before), (original, host))
    for name, active in [('before', False), ('after', True)]:
        play = json.loads((directory / f'{name}.json').read_bytes())['play']
        check((play['Ruler'], play['Turn'], play['CanAct']), ('Isabella', 4, active), 'Spanish turn')
        check([u['Unit']['Position'] for u in play['Units']], [] if active else [{'X': 66, 'Y': 14}],
              'Spanish unit observation')


def verify_viking_attack(directory, entry):
    fixture, host = entry['saves']
    verify_combat_records(directory, (fixture,), (host,))
    trace = json.loads((directory / 'final.json').read_bytes())
    check([(s['direction'], s['civilization']) for s in trace['turnSignals'][0]['signals']
           if s['kind'] == 162], [('tx', 3)], 'one Viking handoff')
    for name in ('ready', 'confirm', 'after'):
        state = json.loads((directory / f'{name}.json').read_bytes())
        play = state['play']
        check((play['Ruler'], play['Civilization'], play['Turn'], play['CanAct']),
              ('Canute', 'Vikings', 4, name == 'ready'), name)
        if name == 'confirm':
            check('Attack the Spanish?' in state['visiblePrompt'], True, 'attack confirmation')
        warrior, = play['Units']
        unit = warrior['Unit']
        check((unit['Slot']['Value'], unit['Position'], warrior['Name']),
              (0, {'X': 64, 'Y': 14}, 'Warriors'), 'Viking attacker')
        check((unit['Damage'], unit['MovesUsed'], warrior['Veteran']),
              {'ready': (0, 0, False), 'confirm': (0, 3, False), 'after': (7, 3, True)}[name], name)
        check(state['battles'], ['Your Warriors defeated Spanish Warriors at 66, 14']
              if name == 'after' else [], 'battle count and target')


def verify_worker_failure(directory, entry):
    trace = json.loads((directory / 'final.json').read_bytes())
    signals = trace['turnSignals'][0]['signals']
    check([(s['kind'], s['direction']) for s in signals if s['kind'] in (14, 15, 16, 162)],
          [(162, 'tx'), (14, 'rx'), (16, 'tx'), (15, 'rx')], 'manual end then promotion')
    for name, status, turn, can_act in [('ready', 'Ready', 6, True), ('failed', 'Failed', 6, True),
                                        ('manual', 'Failed', 6, False), ('promoted', 'Failed', 7, True)]:
        state = json.loads((directory / f'{name}.json').read_bytes())
        play = state['play']
        check((play['Ruler'], play['Observation']['Observer']['Value'], play['Turn'], play['CanAct']),
              ('Hammurabi', 2, turn, can_act), name)
        task = state['automation']
        check((task['Status'], task['Detail']),
              (status, 'network-steps.lua' if status == 'Ready' else 'script_worker_exited'), name)
    check(b'0x800711C7' in (directory / 'second.txt').read_bytes(), True, 'worker load error')
    guest, original, promoted = entry['saves']
    for digest, turn, humans in [(guest, 6, 12), (original, 6, 12), (promoted, 7, 4)]:
        data = archived_save(directory, digest)
        check(struct.unpack_from('<hh', data, 28), (turn, -4020 + 20 * turn), 'manual save date')
        check(data[46:48], bytes([255, humans]), 'manual save seats')
        for seat, city in [(2, (51, 37, b'Babylon')), (3, (64, 14, b'Trondheim')), (4, (44, 18, b'river'))]:
            check(owned_cities(data, seat), [city], 'cities after manual end')


def verify_viking_return(directory, entry, transferred):
    trace = json.loads((directory / 'final.json').read_bytes())
    signals = trace['turnSignals'][1]['signals']
    check([(s['kind'], s['direction']) for s in signals if s['kind'] in (101, 156, 102, 162)],
          [(101, 'tx'), (156, 'tx'), (102, 'tx'), (162, 'rx')], 'return connection')
    before, original, host = entry['saves']
    saves = [(before, 64, 4, 0x18), (original, 66, 4, 0x18), (host, 66, 4, 0x18)]
    if transferred:
        check([(s['kind'], s['direction']) for s in signals if s['kind'] in (14, 15, 16)],
              [(14, 'tx'), (16, 'rx'), (15, 'tx')], 'transfer back to Canute')
        saves.append((entry['afterTransfer']['save'], 66, 5, 0x08))
    for digest, east, turn, humans in saves:
        data = archived_save(directory, digest)
        check(struct.unpack_from('<hh', data, 28), (turn, -4020 + 20 * turn), 'Viking return date')
        check(data[46:48], bytes([255, humans]), 'return seats')
        check(owned_cities(data, 3), [(64, 14, b'Trondheim')], 'Viking capital')
        check(owned_cities(data, 4), [(44, 18, b'river')], 'Spanish city after rejoin')
        units = struct.unpack_from('<H', data, 58)[0]
        start = unit_offset(data)
        records = struct.iter_unpack('<hh2xBB24x', data[start:start + 32 * units])
        check([(x, y, kind) for x, y, kind, owner in records if owner == 3 and x >= 0],
              [(east, 14, 2)], 'Viking warrior')


def unit_offset(data):
    header = 12 + 0x14a + 8 * 0xf2 + 8 * 0x594
    _, _, area, _, _, cw, ch = struct.unpack_from('<7H', data, header)
    return header + 14 + 13 * area + 2 * cw * ch + 0x400


def owned_cities(data, civilization):
    units, cities = struct.unpack_from('<HH', data, 12 + 0x2e)
    civs = 12 + 0x14a + 8 * 0xf2
    count = struct.unpack_from('<h', data, civs + civilization * 0x594 + 0x68)[0]
    start = unit_offset(data) + 32 * units
    records = struct.iter_unpack('<hh4xb23x16s40x', data[start:start + 88 * cities])
    owned = [(x, y, name.split(b'\0')[0]) for x, y, owner, name in records if owner == civilization and x >= 0]
    check(len(owned), count, 'civilization city count')
    return owned


def verify_roman_skip(root, validation, checker):
    verify_roman_cursor(root, validation, checker)
    trial = root / 'pair304'
    hashes = json.loads((validation / 'm6-windows-roman-skip-2026-12-23.json').read_bytes())
    for name, digest in hashes.items():
        check(hashlib.sha256((trial / name).read_bytes()).hexdigest(), digest, name)
    store = trial / 'return/store'
    check((store / 'roman.net').read_bytes(), (root / 'pair301/original/promoted.net').read_bytes(),
          'same takeover input')
    manual = (store / 'ca_b3600.net').read_bytes()
    before = (root / 'pair303/return/store/ca_b3600.net').read_bytes()
    offset = unit_offset(before)
    check(manual[offset:offset+368], before[offset:offset+368], 'same units and cities before skip')
    check(manual[-1172:], before[-1172:], 'same multiplayer settings')
    for name, seconds, active, records in [
        ('turn21-True', 39, 5, [(1, 8, 0, 11), (3, 6, 0, 11), (5, 4, 0, -1)]),
        ('postskip', 20, 1, [(1, 8, 0, -1), (3, 4, 3, -1), (5, 4, 3, -1)]),
    ]:
        state = json.loads((trial / 'return' / f'{name}.json').read_bytes())
        play = state['play']
        check((play['Turn'], play['CanAct'], play['ActiveUnit']['Slot']['Value'],
               state['turnTimer'].split()[-1]), (21, True, active, f'0:{seconds}'), name)
        units = [row['Unit'] for row in play['Units']]
        check([(u['Slot']['Value'], u['Position']['X'], u['MovesUsed'], u['Orders']) for u in units],
              records, name)


def verify_roman_cursor(root, validation, checker):
    verify_roman_wait(root, validation, checker)
    trial = root / 'pair303'
    hashes = json.loads((validation / 'm6-windows-roman-cursor-2026-12-23.json').read_bytes())
    for name, digest in hashes.items():
        check(hashlib.sha256((trial / name).read_bytes()).hexdigest(), digest, name)
    before = root / 'pair301/original'
    store = trial / 'return/store'
    check((store / 'roman.net').read_bytes(), (before / 'promoted.net').read_bytes(), 'same takeover input')
    for year, point in [(3620, (59, 31)), (3600, (4, 22))]:
        name = f'ca_b{year}.net'
        original, desktop = [(folder / name).read_bytes() for folder in (before, store)]
        units = unit_offset(original)
        check(unit_offset(desktop), units, 'matching record layout')
        for save in (original, desktop):
            check(struct.unpack_from('<hh', save, units + 6 * 32 + 2 * 88 + 63), point, 'cursor')
        check([i for i in range(368) if original[units+i] != desktop[units+i]],
              [26, 58, 90, 122, 154, 186, 276, 364], 'only renewed unit and city IDs')
        check([i for i in range(1172) if original[i-1172] != desktop[i-1172]], [308, 309], 'open word')
        check(original[3708:3718], desktop[3708:3718], 'Roman upkeep')

    # Historical desktop stop after skipping the Warrior once, before timer expiry.
    state = json.loads((trial / 'return/turn21.json').read_bytes())
    play = state['play']
    check((play['Turn'], play['CanAct'], play['ActiveUnit']['Slot']['Value'],
           state['turnOptions']['ResumeMovement']), (21, True, 3, False), '303 Phalanx input')
    units = [row['Unit'] for row in play['Units']]
    check([(u['Slot']['Value'], u['MovesUsed'], u['Orders']) for u in units],
          [(1, 0, 11), (3, 0, 11), (5, 3, -1)], '303 pending orders after skip')


def verify_roman_wait(root, validation, checker):
    verify_roman_transfer(root, validation, checker)
    trial = root / 'pair302'
    hashes = json.loads((validation / 'm6-windows-roman-wait-2026-12-23.json').read_bytes())
    for name, digest in hashes.items():
        check(hashlib.sha256((trial / name).read_bytes()).hexdigest(), digest, name)

    def sample(role, number):
        return json.loads((trial / role / f'seen-{number}.json').read_bytes())

    for role, number, turn, rounds, wait, time in [
            ('host', 61, 17, 0, True, '1:00'), ('join', 59, 17, 0, True, '1:00'),
            ('join', 78, 17, 0, True, '0:51'), ('join', 90, 17, 0, True, '0:45'),
            ('host', 112, 18, 1, False, '1:00'), ('join', 111, 18, 1, False, '1:00'),
            ('join', 289, 19, 3, True, '1:00'), ('join', 342, 20, 4, False, '1:00')]:
        state = sample(role, number)
        play = state['play']
        check((play['Turn'], play['CompletedRounds'], play['CanAct'], state['cityOpen']),
              (turn, rounds, True, False), 'local input')
        check((state['turnOptions']['EndOfTurn'], play['ActiveUnit'] is None, state['turnTimer'].split()[-1]),
              (wait, wait, time), 'local wait follows the local army')
    check(sample('host', 77)['message'].startswith('Waiting for other players'), True, 'Rome finished first')
    for role, n, turn, time in [('host', 95, 18, '0:52'), ('join', 94, 18, '0:44'), ('join', 325, 20, '0:43')]:
        state = sample(role, n)
        check((state['play']['Turn'], state['turnTimer'].split()[-1]), (turn, time), 'manual advance')
    for n in (144, 170):
        check(sample('host', n)['resynchronizationPending'], n == 144, 'end of turn resync')
    for n in (201, 202, 250):
        known = sample('host', n)['play']['Research']['Discovered']
        check([tech['Id'] for tech in known], [1, 8, 9] if n == 201 else [1, 8, 9, 46], 'one discovery')
    for role, message in [('host', 'Host transfer sent.'), ('join', 'You are now hosting.')]:
        check(sample(role, 272)['message'], message, 'completed handoff')

    for sender, receiver, expected in [('host', 'join', {7: 2, 139: 3, 142: 3, 14: 1, 15: 1}),
                                       ('join', 'host', {143: 3, 16: 1})]:
        tx, = (trial / sender / 'wire').glob('tcp-*-tx.bin')
        rx, = (trial / receiver / 'wire').glob('tcp-*-rx.bin')
        check(tx.read_bytes(), rx.read_bytes(), 'paired stream')
        trace = json.loads(subprocess.check_output([checker, '--turn-trace', tx]))
        check((trace['stop'], trace['unframed']), ('Exhausted', 0), 'complete frames')
        counts = Counter(f.get('kind') for f in trace['frames'])
        check({k: counts[k] for k in expected}, expected, 'three rounds and one transfer')

    source = (root / 'Sandbox-AB/Results/mixed259/rejoin262.net').read_bytes()
    for role in ('host', 'join'):
        check((trial / role / 'store/roman.net').read_bytes(), source, 'same turn 17 input')
    paired = [(trial / role / 'store/ca_b3640.net').read_bytes() for role in ('host', 'join')]
    start = unit_offset(paired[0])
    check(paired[0][start:start + 336], paired[1][start:start + 336], 'turn 19 armies and cities')
    for save in paired + [(trial / 'join/store' / name).read_bytes() for name in ('promoted.net', 'ca_b3620.net')]:
        verify_saved_claims(save, 10, 1, 60000, open_word=-5088)
        check((save[58], save[3799] & 64), (5, 64), 'Map Making without an extra unit')
        check(struct.unpack_from('<hh', save, start + 32), (8, 22), 'village position')

    # Independent takeover reload from 301. Preserve both historical cursor paths.
    before = root / 'pair301/original'
    for path in ('return/store/roman.net', 'original/promoted.net'):
        check((trial / path).read_bytes(), (before / 'promoted.net').read_bytes(), 'same takeover save')
    for year in (3620, 3600):
        original = (before / f'ca_b{year}.net').read_bytes()
        desktop = (trial / f'return/store/ca_b{year}.net').read_bytes()
        check([i for i in range(1172) if original[i-1172] != desktop[i-1172]], [308, 309], 'open word')
        check(original[3708:3718], desktop[3708:3718], 'same Roman upkeep')
        units = unit_offset(original)
        if year == 3620:
            cursor = units + 6 * 32 + 2 * 88 + 63
            check([struct.unpack_from('<hh', b, cursor) for b in (original, desktop)],
                  [(59, 31), (8, 22)], 'saved and recentered cursors')
            check([i for i in range(368) if original[units+i] != desktop[units+i]],
                  [26, 58, 90, 122, 154, 186, 276, 364], 'unit and city IDs')
        else:
            check([(b[units+32], b[units+40], b[units+111]) for b in (original, desktop)],
                  [(8, 0, 11), (6, 9, 255)], 'Go To timing')
    for name, x, order in [('Ca_Auto.NET', 6, 11), ('ca_b3580.net', 4, 255)]:
        save = (trial / 'original' / name).read_bytes()
        start = unit_offset(save)
        check((save[28], save[start+32], save[start+47], save[start+96]), (22, x, order, 4), 'after Warrior skip')


def verify_roman_transfer(root, validation, checker):
    trial = root / 'pair301'
    hashes = json.loads((validation / 'm6-windows-roman-transfer-2026-12-23.json').read_bytes())
    for name, digest in hashes.items():
        check(hashlib.sha256((trial / name).read_bytes()).hexdigest(), digest, name)

    def stream(role, direction, size):
        path, = [p for p in (trial / role / 'wire').glob(f'tcp-*-{direction}.bin') if p.stat().st_size == size]
        trace = json.loads(subprocess.check_output([checker, '--turn-trace', path]))
        check((trace['stop'], trace['unframed']), ('Exhausted', 0), 'entire TCP stream')
        return path, trace['frames']

    def kinds(frames):
        return [frame['kind'] for frame in frames if 'kind' in frame]

    for sender, receiver, size, expected in [
            ('host', 'join', 448, [19, 5]), ('join', 'host', 192, [47, 18]),
            ('host', 'join', 69440, [14, 21, 15, 21, 22, 4]), ('join', 'host', 4544, [143, 21, 43, 16])]:
        sent, frames = stream(sender, 'tx', size)
        received, _ = stream(receiver, 'rx', size)
        check(sent.read_bytes(), received.read_bytes(), 'paired TCP bytes')
        check(kinds(frames)[-len(expected):], expected, 'decline or handoff sequence')
        if size == 69440:
            check([k for k in kinds(frames) if k in (7, 139, 142, 14, 15)],
                  [7, 139, 142, 139, 142, 7, 139, 142, 139, 142, 14, 15], 'one resync after turn 18')
            # N02 §5 full images transmit the previous descriptor checksums.
            images = [f['sections'] for f in frames if f.get('kind') == 7]
            for sections, units, old in zip(images, [3, 4], [
                    [0, 4, 5, 6, 8, 11, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22], [1, 3, 5, 6, 8, 11, 15, 22]]):
                check([s['id'] for s in sections], list(range(24)), 'full section order')
                check(sections[5]['size'], units * 32, 'trimmed units')
                check([s['id'] for s in sections if s['sent'] != s['computed']], old, 'previous checksums')
        if size == 4544:
            check((kinds(frames).count(143), kinds(frames).count(16)), (4, 1), 'four completions and one ack')

    def state(role, sample):
        return json.loads((trial / role / f'seen-{sample}.json').read_bytes())

    check(state('host', 71)['turnOptions']['EndOfTurn'], True, 'Roman wait')
    for sample, waiting, city in [(57, True, False), (72, False, False), (75, False, True)]:
        current = state('join', sample)
        check((current['play']['ActiveUnit'], current['turnOptions']['EndOfTurn'], current['cityOpen']),
              (None, waiting, city), 'historical Viking wait')
    for sample, pending in [(172, True), (193, False)]:
        check(state('host', sample)['resynchronizationPending'], pending, 'deferred resync')
    for sample, command in zip([211, 223, 262, 288, 300, 335, 376], [13, 14, 15, 16, 17, 17, 22]):
        current = state('host', sample)
        check(current['lastMovement']['Correlation']['Command']['Value'], command, 'movement command')
        check([u['Unit']['Position']['X'] for u in current['play']['Units']],
              [8, 6] if sample == 376 else [6, 6], 'stacked movement')
    check(state('host', 335)['turnTimer'].split()[-1], '0:00', 'turn 19 expiry')
    check(state('host', 423)['message'].startswith('Transferring'), True, 'handoff requested')
    for role, message in [('host', 'Host transfer sent.'), ('join', 'You are now hosting.')]:
        check(state(role, 445)['message'], message, 'handoff confirmation')
    for sample, turn, rounds in [(478, 20, 4), (572, 21, 5), (701, 22, 6)]:
        play = state('join', sample)['play']
        check((play['Turn'], play['CompletedRounds']), (turn, rounds), 'successor progress')

    host, guest = trial / 'host/store', trial / 'join/store'
    source = (root / 'Sandbox-AB/Results/mixed259/rejoin262.net').read_bytes()
    for folder in (host, guest):
        check((folder / 'roman.net').read_bytes(), source, 'original turn 17 input')
    for year, knowledge, target in [(3640, 3, 12), (3620, 19, -1)]:
        a, b = [(folder / f'ca_b{year}.net').read_bytes() for folder in (host, guest)]
        start = unit_offset(a)
        check(a[start:start + 336], b[start:start + 336], 'five unit and two city records')
        check([i for i in range(1172) if a[i-1172] != b[i-1172]], [1124], 'local seat offset')
        for save, seat in [(a, 1), (b, 3)]:
            verify_saved_claims(save, 10, 1, 60000, open_word=-5088)
            check((save[-48], save[47], save[3795], struct.unpack_from('<h', save, 3716)[0]),
                  (seat, 10, knowledge, target), 'seat and Code of Laws')
    promoted = (guest / 'promoted.net').read_bytes()
    next_turn = (guest / 'ca_b3600.net').read_bytes()
    for step, save in enumerate((promoted, next_turn, (guest / 'ca_b3580.net').read_bytes())):
        verify_saved_claims(save, 10, 1, 60000, open_word=-5088)
        check((save[28], save[47], save[3795]), (20 + step, 8, 19), 'promoted seat and retained technology')
    profile, frames = stream('join', 'tx', 6976)
    check(kinds(frames), [40, 4, 6, 9, 19], 'profile reply')
    check(profile_masks(checker, profile, next_turn), (21, 11, 8, 10, 0), 'no available seat')
    check(kinds(stream('join', 'rx', 256)[1]), [47, 18, 50], 'return query and cancellation')
    check(json.loads((trial / 'unavailable.json').read_bytes())['message'],
          'No civilizations are available.', 'return declined')
    check((trial / 'original/promoted.net').read_bytes(), promoted, 'original takeover input')
    for step, year in enumerate((3620, 3600)):
        save = (trial / f'original/ca_b{year}.net').read_bytes()
        verify_saved_claims(save, 2, 1, 60000)
        check((save[28], save[47], save[3795], save[58]), (20 + step, 2, 19, 6), 'Rome reclaimed on reload')
        start = unit_offset(save)
        for slot, x, kind in [(1, 8, 3), (3, 6, 3), (5, 4, 2)]:
            check(struct.unpack_from('<hh2xBBB', save, start + 32 * slot),
                  (x, 22, kind, 1, 0 if step else 3), 'fresh Roman army')


def verify_roman_script(root, validation):
    verify_roman_village(root, validation)
    trial = root / 'seat300'
    hashes = json.loads((validation / 'm6-windows-roman-script-2026-12-23.json').read_bytes())
    for name, digest in hashes.items():
        check(hashlib.sha256((root / name).read_bytes()).hexdigest(), digest, name)
    source = (root / 'seat299/return/fromdesk.net').read_bytes()
    check((trial / 'store/roman.net').read_bytes(), source, 'same village save')
    check((trial / 'original/script.net').read_bytes(), (trial / 'store/ca_b3560.net').read_bytes(),
          'script export')
    manual = root / 'seat301/store'
    check((manual / 'roman.net').read_bytes(), (trial / 'original/script.net').read_bytes(), 'same script result')
    for sample, status, count, acting in [
            (9, 'Ready', 0, True), (111, 'Running', 0, True), (114, 'Running', 1, False),
            (161, 'Running', 1, True), (162, 'Running', 2, False), (185, 'Completed', 2, True)]:
        state = json.loads((trial / f'seen-{sample}.json').read_bytes())
        play, task = state['play'], state['automation']
        suffix = '' if status == 'Ready' else f' ({count} submitted)'
        check((task['Status'], task['Detail']), (status, 'network-steps.lua' + suffix), 'script submissions')
        check((play['Turn'], play['CompletedRounds'], play['CanAct']), (21 + count, count, acting), 'control')
        check((play['Gold'], play['Research']['Progress']), (65 + count, 12 + count), 'script upkeep')
        check([entry['Unit']['MovesUsed'] for entry in play['Units']],
              [0, 0, 0] if count else [3, 3, 6], 'script army')
        check(state['turnTimer'].split()[-1], '0:18' if sample in (111, 114) else '1:00', 'no expiry')

    for folder, turn, gold, research, food, shields, spent in [
            ('store', 21, 65, 12, 24, 13, True), ('store', 23, 67, 14, 28, 17, False),
            ('original', 23, 68, 15, 30, 19, True), ('original', 24, 69, 17, 2, 0, False)]:
        year = -3600 + 20 * (turn - 21)
        save = (trial / folder / f'ca_b{-year}.net').read_bytes()
        check(struct.unpack_from('<hh', save, 28), (turn, year), 'Roman date')
        check(save[-1172:], source[-1172:], 'script multiplayer block')
        check(struct.unpack_from('<ihhh', save, 3708), (gold, 0, research, 12), 'Roman research')
        count = 8 if turn == 24 else 6
        check(struct.unpack_from('<HH', save, 58), (count, 2), 'units and cities')
        start = unit_offset(save)
        city = start + count * 32
        check((save[city + 9], *struct.unpack_from('<hh', save, city + 26)),
              (3 if turn == 24 else 2, food, shields), 'Rome growth and production')
        units = [struct.unpack_from('<hh2xBBB', save, start + i * 32) for i in range(count)]
        check([u for u in units if u[2] == 15], [(8, 22, 15, 1, 6 if spent else 0)], 'one Horsemen unit')
        if turn == 21:
            original = (root / 'seat299/return/ca_b3600.net').read_bytes()
            check([i for i in range(192) if save[start + i] != original[start + i]],
                  list(range(26, 192, 32)), 'matched reload except renewed IDs')
        if folder == 'original':
            desktop = (manual / f'ca_b{-year}.net').read_bytes()
            check(desktop[-1172:], save[-1172:], 'manual multiplayer block')
            check(desktop[28:32], save[28:32], 'manual date')
            check(desktop[58:62], save[58:62], 'manual army and cities')
            check(desktop[3708:3718], save[3708:3718], 'manual gold and research')
            check(unit_offset(desktop), start, 'manual unit offset')
            check([i for i in range(count * 32) if desktop[start + i] != save[start + i]],
                  list(range(26, count * 32, 32)), 'all units except renewed IDs')
            check([i for i in range(176) if desktop[city + i] != save[city + i]],
                  [84, 172], 'both cities except renewed IDs')
        if turn == 24:
            check(units[6:], [(57, 31, 2, 3, 3), (4, 22, 3, 1, 0)], 'new Warrior and Phalanx')


def verify_roman_village(root, validation):
    trial = root / 'seat299'
    hashes = json.loads((validation / 'm6-windows-roman-village-2026-12-23.json').read_bytes())
    for name, digest in hashes.items():
        check(hashlib.sha256((trial / name).read_bytes()).hexdigest(), digest, name)
    source = (root / 'Sandbox-AB/Results/mixed259/after262.net').read_bytes()
    for folder in ('original', 'store', 'fixed/store'):
        check((trial / folder / 'roman.net').read_bytes(), source, 'turn 19 input')
    check(struct.unpack_from('<ihhh', source, 3708), (61, 0, 8, 12), 'before resumed upkeep')

    def unit(save, slot):
        return struct.unpack_from('<hh2xBBB6xB', save, unit_offset(save) + 32 * slot)

    prior = (trial / 'original/pre21.net').read_bytes()
    check(struct.unpack_from('<hh', prior, 28), (21, -3600), 'autosave date')
    check([unit(prior, i)[0] for i in (2, 4)], [63, 61], 'before Viking movement')
    check([unit(prior, i)[4] for i in (1, 3)], [3, 3], 'before Roman refresh')
    for step in range(4):
        year = -3640 + step * 20
        name = f'ca_b{-year}.net'
        original = (trial / 'original' / name).read_bytes()
        verify_saved_claims(original, 2, 1, 60000)
        folders = ['original', 'store']
        if step in (1, 2):
            folders.append('fixed/store')
        for folder in folders:
            save = (trial / folder / name).read_bytes()
            mounted = folder != 'original' and step >= 2
            count = 5 + int(mounted)
            check(struct.unpack_from('<hh', save, 28), (19 + step, year), 'date')
            check(save[46:48], bytes([11, 2]), 'Roman solo')
            check(save[-1172:], original[-1172:], 'multiplayer block')
            check(struct.unpack_from('<ihhh', save, 3708), (62 + step, 0, 9 + step, 12), 'gold and research')
            check(struct.unpack_from('<HH', save, 58), (count, 2), 'army and cities')
            check(owned_cities(save, 1), [(4, 22, b'Rome')], 'capital')
            check(struct.unpack_from('<hh', save, unit_offset(save) + 32 * count + 26),
                  (18 + 2 * step, 6 + 3 * step - (step - 1 if mounted else 0)), 'food and shields')
            for slot, x in [(1, 8 if step >= 2 else 6), (3, 4)]:
                check(unit(save, slot), (x, 22, 3, 1, 0 if step else 3, 255), 'Roman Phalanx')
            check(save[3805] & 1, int(step >= 2 and not mounted), 'Writing')
            if mounted:
                check(unit(save, 5), (8, 22, 15, 1, 0, 255), 'one Horsemen unit')
            for slot in (0, 2, 4):
                if step == 3 and slot == 2:
                    check(unit(save, slot)[:2], (66, 32 if mounted else 30), 'different Viking paths')
                else:
                    check(unit(save, slot), unit(original, slot), 'matched Viking Warrior')
            if step < 3:
                check([unit(save, i)[0] for i in (2, 4)], [61 + step * 2, 59 + step * 2], 'Viking advance')


    exported = (trial / 'fixed/store/ca_b3600.net').read_bytes()
    check((trial / 'return/fromdesk.net').read_bytes(), exported, 'original reload input')
    for step, year in enumerate((3600, 3580)):
        returned = (trial / f'return/ca_b{year}.net').read_bytes()
        check(struct.unpack_from('<hh', returned, 28), (21 + step, -year), 'return date')
        check(returned[-1172:], exported[-1172:], 'return multiplayer block')
        check(struct.unpack_from('<ihhh', returned, 3708), (65 + step, 0, 12 + step, 12), 'resumed upkeep')
        check(struct.unpack_from('<HH', returned, 58), (6, 2), 'no duplicate village unit')
        start = unit_offset(returned)
        check(struct.unpack_from('<hh', returned, start + 192 + 26), (24 + step * 2, 13 + step * 2),
              'resumed production')
        for slot, x, kind, moves in [(1, 8, 3, 3), (3, 4, 3, 3), (5, 8, 15, 6)]:
            check(unit(returned, slot), (x, 22, kind, 1, 0 if step else moves, 255), 'return movement')
        if step:
            desktop = (trial / 'store/ca_b3580.net').read_bytes()
            check(unit_offset(desktop), start, 'same unit array offset')
            check([i for i in range(192) if desktop[start + i] != returned[start + i]],
                  list(range(26, 192, 32)), 'turn 22 unit records differ only in renewed IDs')

    for sample, turn, seconds, active in [
            (59, 19, '0:50', None), (63, 20, '0:49', None), (101, 20, '0:53', 1),
            (125, 20, '0:43', 3), (127, 20, '0:43', 1), (130, 21, '0:42', None)]:
        state = json.loads((trial / f'fixed/seen-{sample}.json').read_bytes())
        play = state['play']
        check((play['Turn'], play['CompletedRounds'], play['Gold']), (turn, turn - 19, turn + 43), 'one step')
        check(state['turnTimer'].split()[-1], seconds, 'before expiry')
        check(play['ActiveUnit'] and play['ActiveUnit']['Slot']['Value'], active, 'selected Phalanx')
        check(play['CanAct'], sample not in (63, 130), 'turn input boundary')
        if play['CanAct']:
            check((state['mode'], state['turnOptions']['EndOfTurn'], state['turnOptions']['ResumeMovement']),
                  ('MoveUnits', turn == 19, False), 'network wait')
        else:
            check(state['visiblePrompt'].startswith('Dictator Caesar'), True, 'announcement')
    for sample, seconds in [(454, '0:00'), (502, '1:00')]:
        state = json.loads((trial / f'seen-{sample}.json').read_bytes())
        play = state['play']
        check((state['turnTimer'].split()[-1], play['Turn'], play['CompletedRounds'], len(play['Units'])),
              (seconds, 22, 3, 3), 'timer rollover without duplicate reward')


def verify_roman_reload(root, validation):
    archive = root / 'Sandbox-AB/Results/mixed259'
    historical = json.loads((validation / 'm6-sandbox-mixed259-2026-12-22.json').read_bytes())
    verify_mixed_turns(archive, historical)
    trial = root / 'seat298'
    hashes = json.loads((validation / 'm6-windows-roman-reload-2026-12-23.json').read_bytes())
    for name, digest in hashes.items():
        check(hashlib.sha256((trial / name).read_bytes()).hexdigest(), digest, name)

    def preview(save, seat):
        # F06 Civ record. Compare the saved projection only for absent ships.
        flags, arrival, launch, population, *parts = struct.unpack_from('<B1x9h', save, 2278 + 1428 * seat + 0x400)
        check((flags, population, parts), (0, 0, [0] * 6), 'empty ship')
        return launch, arrival - launch

    for name, original, desktop in [('before261.net', 3, 1), ('after262.net', 3, 1), ('active264.net', 1, 3)]:
        mixed = (archive / name).read_bytes()
        check(preview(mixed, original)[1], 427, name + ' original preview')
        check(preview(mixed, desktop)[1], 0, name + ' historical desktop preview')
    for phase, moves in [('pending', 3), ('left', 3), ('host', 0)]:
        play = json.loads((archive / (phase + '261.json')).read_bytes())['play']
        check(play['Units'][0]['Unit']['MovesUsed'], moves, phase + ' historical movement')
    source = (archive / 'before261.net').read_bytes()
    for folder in ('original', 'store', 'fixed/store'):
        check((trial / folder / 'roman.net').read_bytes(), source, 'same original checkpoint')
    check(struct.unpack_from('<ihhh', source, 3708), (52, 0, 9, 9), 'pre-discovery Rome')
    # Original checkpoint on the pre-fix desktop. Turn announcements precede
    # the new countdown. The interim move precedes the next upkeep.
    for sample, turn, x, used, prompt in (
            (8, 11, 4, 3, 'Choose the next advance.'), (49, 11, 4, 3, 'In the Beginning'),
            (70, 11, 4, 3, 'Dictator Caesar'), (95, 11, 4, 3, None),
            (243, 12, 4, 0, 'Dictator Caesar'), (258, 12, 4, 0, None), (286, 12, 6, 9, None),
            (287, 13, 6, 0, 'Dictator Caesar'), (307, 13, 6, 0, None)):
        state = json.loads((trial / f'seen-{sample}.json').read_bytes())
        play = state['play']
        check((play['Turn'], play['Gold'], play['CompletedRounds'], play['CanAct']),
              (turn, turn + 42, turn - 11, prompt is None), 'local turn')
        check((state['visiblePrompt'] or '').startswith(prompt) if prompt else not state['visiblePrompt'],
              True, 'local prompt')
        if sample in (95, 243, 258, 307):
            check(state['turnTimer'].split()[-1], '0:00' if sample == 243 else '1:00', 'timer boundary')
        research = play['Research']
        check((research['Name'], research['Progress']), (None if sample == 8 else 'Code of Laws', turn - 11),
              'one research choice')
        check(sum(item['Id'] == 9 for item in research['Discovered']), 1, 'one discovery')
        unit, = play['Units']
        check((unit['Name'], unit['Unit']['Position'], unit['Unit']['MovesUsed']),
              ('Phalanx', {'X': x, 'Y': 22}, used), 'one Phalanx')
    prior = (trial / 'original/pre12.net').read_bytes()
    check(struct.unpack_from('<hh', prior, 28), (12, -3780), 'original autosave date')
    check(prior[unit_offset(prior) + 32 + 8], 3, 'autosave before movement refresh')
    for step, name in enumerate(('first', 'second', 'third')):
        turn, year = step + 11, -3800 + step * 20
        original = (trial / 'original' / (name + '.net')).read_bytes()
        verify_saved_claims(original, 2, 1, 60000)
        start = unit_offset(original)
        for folder in ('original', 'store', 'fixed/store'):
            save = original if folder == 'original' else (trial / folder / f'ca_b{-year}.net').read_bytes()
            check(struct.unpack_from('<hh', save, 28), (turn, year), 'date')
            check(save[46:48], bytes([11, 2]), 'Roman solo')
            check(save[-1172:], original[-1172:], 'multiplayer block')
            check(struct.unpack_from('<ihhh', save, 3708), (53 + step, 0, step, 12), 'Roman research')
            check(struct.unpack_from('<HH', save, 58), (2, 2), 'two units and two cities')
            check(owned_cities(save, 1), [(4, 22, b'Rome')], 'capital')
            check(struct.unpack_from('<hh', save, start + 64 + 26), [(20, 0), (2, 3), (4, 6)][step], 'food and shields')
            check(struct.unpack_from('<hh2xBBB', save, start + 32), (6 if step == 2 else 4, 22, 3, 1, 0 if step else 3),
                  'Roman Phalanx')
            check(preview(save, 1), (year, 0 if folder == 'store' else 427) if step else (-3820, 0),
                  'resumed turn skips score, subsequent turns update preview')
            check([i for i in range(64) if original[start + i] != save[start + i]],
                  [] if folder == 'original' else [26, 58], 'renewed unit IDs')
            if folder == 'fixed/store':
                # V04 can toggle SenateActive and sets diplo random in each process.
                check((save[3706] ^ original[3706]) & ~4, 0, 'Roman flags except senate')
                check(save[3707:3728] + save[3729:5134], original[3707:3728] + original[3729:5134],
                      'Roman record except independent draws')

    check((trial / 'return/fromdesk.net').read_bytes(), (trial / 'fixed/store/ca_b3780.net').read_bytes(),
          'desktop to original')
    check((trial / 'fixed/store/orig12.net').read_bytes(), (trial / 'original/second.net').read_bytes(),
          'original to desktop')
    own = (trial / 'original/own.net').read_bytes()
    verify_saved_claims(own, 2, 1, 60000)
    for name in ('original/own.net', 'return/back.net', 'fixed/store/back.net'):
        save = (trial / name).read_bytes()
        check(struct.unpack_from('<hh', save, 28), (12, -3780), 'unchanged reload date')
        check(struct.unpack_from('<ihhh', save, 3708), (55, 0, 2, 12), 'production on reload')
        check(struct.unpack_from('<HH', save, 58), (2, 2), 'no duplicate unit')
        check(struct.unpack_from('<hh2xBBB', save, unit_offset(save) + 32), (4, 22, 3, 1, 3), 'spent on reload')
        check(struct.unpack_from('<hh', save, unit_offset(save) + 64 + 26), (4, 6), 'reloaded food and shields')
        check(save[-1172:], own[-1172:], 'reloaded multiplayer block')
        check(preview(save, 1), (-3780, 427), 'retained preview')


def verify_mixed_turns(directory, hashes):
    def read(name):
        data = (directory / name).read_bytes()
        check(hashlib.sha256(data).hexdigest(), hashes[name], name)
        return data

    log = read('XDaemon.log').rsplit(b'XDaemon reset on', 1)[-1]
    check(re.findall(rb'internal receive buffer size = (\d+)', log), [b'32768'] * 2, 'host sockets')
    civs = 12 + 0x14a + 8 * 0xf2
    # Autosaves can precede arrival of the current Roman production update.
    for turn, name in enumerate(('wait', 'expiry', 'turn3', 'turn4'), 1):
        save = read('Ca_Auto.NET' if turn == 1 else f'turn{turn}.net')
        date = (turn, -4020 + turn * 20)
        check(struct.unpack_from('<hh', save, 28), date, 'original date')
        check(tuple(save[46:48]), (11, 10), 'alive and human seats')
        verify_saved_claims(save, 10, 1, 0 if turn == 1 else 60000)
        check(owned_cities(save, 1), [(4, 22, b'Rome')], 'Roman capital')
        check(owned_cities(save, 3), [(59, 31, b'Trondheim')] if turn == 4 else [], 'Viking capital')
        start = unit_offset(save)
        end = start + 32 * struct.unpack_from('<H', save, 58)[0]
        units = struct.iter_unpack('<hh2xBB24x', save[start:end])
        check([u for u in units if u[0] >= 0],
              [] if turn == 4 else [(59 if turn == 3 else 61, 31, 0, 3)], 'live settler')
        updates = (0, 0, 1, 3)[turn - 1]
        check(struct.unpack_from('<i', save, civs + 0x594 + 2)[0], 50 + updates, 'saved Roman gold')
        check(struct.unpack_from('<HH', save, end + 26), (2 * updates,) * 2, 'saved Rome stores')

        state = json.loads(read(name + '.json'))
        play = state['play']
        check((play['Turn'], play['Year']), date, name)
        check((play['Ruler'], play['Civilization'], play['CompletedRounds'], play['Gold']),
              ('Caesar', 'Romans', max(1, turn - 1), 49 + turn), name)
        check((play['Research']['Name'], play['Research']['Progress']),
              ('Ceremonial Burial' if turn >= 3 else None, turn - 1), name)
        check([(c['Name'], c['FoodBox'], c['ShieldBox']) for c in state['cities']['Records']],
              [('Rome', 2 * (turn - 1), 2 * (turn - 1))], name)

    for turn, (phase, gold, treaty) in enumerate((
            ('before', (55, 54), 1), ('after', (49, 62), 5), ('next', (50, 63), 5)), 7):
        save = read(phase + '260.net')
        check(struct.unpack_from('<hh', save, 28), (turn, -4020 + turn * 20), phase)
        check(tuple(save[46:48]), (11, 10), 'human diplomacy roster')
        verify_saved_claims(save, 10, 1, 60000)
        for seat, peer, balance in ((1, 3, gold[0]), (3, 1, gold[1])):
            row = civs + seat * 0x594
            check(struct.unpack_from('<i', save, row + 2)[0], balance, 'original gold ' + phase)
            check(struct.unpack_from('<I', save, row + 32 + 4 * peer)[0], treaty, 'treaty ' + phase)

    for phase, turn, stage, gold in (
            ('chat', 7, 'Closed', 56), ('granted', 7, 'Accepted', 56),
            ('gift', 7, 'AwaitOffer', 49), ('offer', 7, 'Review', 49),
            ('peace', 7, 'Compose', 49), ('after', 8, 'Closed', 50), ('next', 9, 'Closed', 51)):
        state = json.loads(read(phase + '260.json'))
        play, meeting = state['play'], state['meeting']
        check((play['Ruler'], play['Turn'], play['CompletedRounds'], play['Gold']),
              ('Caesar', turn, turn - 1, gold), phase)
        check((meeting['stage'], meeting['Balance']), (stage, gold), phase)
        check((state['chat']['Open'], state['chat']['contacts']), (phase == 'chat', 1), phase)
        if stage != 'Closed':
            check(state['turnTimer'].split()[-1], '0:00', phase)
        if phase == 'gift':
            check(meeting['Notice'], 'Offer accepted.', phase)

    save = read('before261.net')
    check(struct.unpack_from('<hh', save, 28), (11, -3800), 'production wait date')
    check(tuple(save[46:48]), (11, 10), 'pre-transfer seats')
    verify_saved_claims(save, 10, 1, 60000)
    check(owned_cities(save, 3), [(59, 31, b'Trondheim')], 'departing capital')
    for phase, turn, rounds, advance, progress in (
            ('before', 10, 9, 'Ceremonial Burial', 9), ('pending', 11, 10, None, 0),
            ('quit', 11, 10, None, 0), ('left', 11, 10, 'Code of Laws', 0),
            ('host', 12, 10, 'Code of Laws', 1), ('continued', 13, 11, 'Code of Laws', 2)):
        state = json.loads(read(phase + '261.json'))
        play = state['play']
        research = play['Research']
        check((play['Ruler'], play['Turn'], play['CompletedRounds'], play['Gold']),
              ('Caesar', turn, rounds, turn + 42), phase)
        check((research['Name'], research['Progress']), (advance, progress), phase)
        check(sum(a['Id'] == 9 for a in research['Discovered']), int(turn >= 11), phase)
        units = [row['Unit'] for row in play['Units']]
        check([(u['Type']['Value'], u['Position']['X'], u['Position']['Y']) for u in units],
              [(3, 4, 22)] if turn >= 11 else [], phase)
        if phase in ('pending', 'quit'):
            check(state['visiblePrompt'], 'Choose the next advance.', phase)
        elif phase == 'left':
            check(state['visiblePrompt'], 'Warlord Canute has left the game. The computer will play the Vikings.', phase)
        elif phase == 'host':
            check(state['message'], 'You are now hosting.', phase)

    for phase, turn, xs in (
            ('hot', 16, [4]), ('rejoin', 17, [6]), ('sync', 18, [6, 4]),
            ('after', 19, [6, 4]), ('move', 19, [8, 4]), ('temp', 19, [8, 4])):
        state = json.loads(read(phase + '262.json'))
        play = state['play']
        check((play['Ruler'], play['Turn'], play['CompletedRounds'], play['Gold']),
              ('Caesar', turn, turn - 2, turn + 42), phase)
        check(state['resynchronizationPending'], phase == 'sync', phase)
        units = [row['Unit'] for row in play['Units']]
        expected = [(3, x, 22) for x in xs]
        if phase in ('move', 'temp'):
            expected.append((4, 8, 22))
            check(state['turnTimer'].split()[-1], '0:31' if phase == 'move' else '0:30', phase)
        check([(u['Type']['Value'], u['Position']['X'], u['Position']['Y']) for u in units],
              expected, phase)

    for phase, turn, open_word in (('rejoin', 17, -5088), ('after', 19, 1)):
        save = read(phase + '262.net')
        check(struct.unpack_from('<hh', save, 28), (turn, -4020 + turn * 20), phase)
        check(tuple(save[46:48]), (11, 10), phase)
        verify_saved_claims(save, 10, 1, 60000, open_word=open_word)
        check(owned_cities(save, 1), [(4, 22, b'Rome')], phase)
        check(owned_cities(save, 3), [(59, 31, b'Trondheim')], phase)
        start = unit_offset(save)
        count, = struct.unpack_from('<H', save, 58)
        records = list(struct.iter_unpack('<hh2xBB24x', save[start:start + count * 32]))
        expected = [(59, 31, 2, 3), (6, 22, 3, 1), (61, 31, 2, 3)]
        if turn == 19:
            expected.extend([(4, 22, 3, 1), (59, 31, 2, 3)])
        check(records, expected, phase)
    log = read('exit262.log').rsplit(b'Attempting connection to IP address 127.0.0.2', 1)
    check(len(log), 2, 'return to promoted host')
    check(b'Sockets unloaded successfully' in log[1], True, 'original shutdown')

    for phase, turn, east in (('hut', 21, 63), ('expiry', 22, 65)):
        save = read(phase + '263.net')
        check(struct.unpack_from('<hh', save, 28), (turn, -4020 + turn * 20), phase)
        check(tuple(save[46:48]), (11, 2), 'original Caesar alone')
        verify_saved_claims(save, 2, 1, 60000)
        start = unit_offset(save)
        count, = struct.unpack_from('<H', save, 58)
        records = list(struct.iter_unpack('<hh2xBBB23x', save[start:start + count * 32]))
        check(records, [(59, 31, 2, 3, 3), (8, 22, 3, 1, 3), (east, 31, 2, 3, 3),
                        (4, 22, 3, 1, 3), (east - 2, 31, 2, 3, 3), (8, 22, 15, 1, 6)],
              'original village award and Viking AI ' + phase)

    profile = json.loads(read('profile264.json'))
    check(profile['controls']['network-profile']['enabled'], True, 'running profile')
    warriors = [(59, 31), (70, 28), (68, 34), (59, 31)]
    for phase, turn, seconds in (('join', 25, ''), ('vote', 26, '0:52'), ('timeout', 26, '0:52'),
                                 ('resume', 26, '0:36'), ('next', 27, '0:00'), ('active', 27, '0:00')):
        state = json.loads(read(phase + '264.json'))
        play, vote = state['play'], state['networkVote']
        check((play['Ruler'], play['Turn'], play['CompletedRounds'], play['Gold']),
              ('Canute', turn, int(turn == 27), 90 + 2 * (turn - 25)), phase)
        units = [row['Unit'] for row in play['Units']]
        check([(u['Type']['Value'], u['Position']['X'], u['Position']['Y']) for u in units],
              [(2, x, y) for x, y in warriors[:3 if turn == 25 else 4]], phase)
        notice = None if phase in ('join', 'vote') else 'Timer change rejected.'
        check((vote['TimerSeconds'], vote['VoteNotice']), (60, notice), phase)
        check(state['turnTimer'].split()[-1:], [seconds] if seconds else [], phase)
        if phase in ('join', 'next'):
            check(state['message'], 'Waiting for production…', phase)
        if phase == 'active':
            check(state['visiblePrompt'], 'Warlord Canute, it is your turn. Other players may move at the same time.', phase)

    for phase, turn, mask, gold in (('join', 25, 2, 90), ('vote', 26, 10, 90), ('active', 27, 10, 94)):
        save = read(phase + '264.net')
        check(struct.unpack_from('<hh', save, 28), (turn, -4020 + turn * 20), phase)
        check(tuple(save[46:48]), (11, mask), phase)
        verify_saved_claims(save, mask, 1, 60000)
        check(struct.unpack_from('<i', save, civs + 3 * 0x594 + 2)[0], gold, phase)
        if turn == 27:
            start = unit_offset(save)
            count, = struct.unpack_from('<H', save, 58)
            units = struct.iter_unpack('<hh2xBB24x', save[start:start + count * 32])
            check([(x, y) for x, y, kind, owner in units if owner == 3 and kind == 2], warriors, phase)

    save = read('rounds265.net')
    check(struct.unpack_from('<hh', save, 28), (29, -3440), 'third round after takeover')
    check(tuple(save[46:48]), (11, 10), 'continued human seats')
    verify_saved_claims(save, 10, 1, 60000)
    check(struct.unpack_from('<i', save, civs + 3 * 0x594 + 2)[0], 96, 'Viking autosave balance')
    for phase, seconds in (('rounds', '0:41'), ('temp', '0:40')):
        state = json.loads(read(phase + '265.json'))
        play = state['play']
        check((play['Ruler'], play['Turn'], play['CompletedRounds'], play['Gold']),
              ('Canute', 29, 3, 98), phase)
        check(state['turnTimer'].split()[-1], seconds, phase)
        check(state['networkVote']['VoteNotice'], 'Timer change rejected.', phase)


def verify_sequential(directory, entry):
    state = json.loads((directory / 'join.json').read_bytes())
    play = state['play']
    check((play['Turn'], play['Civilization'], play['Ruler'], play['Gold']),
          (4, 'Babylonians', 'Hammurabi', 43), 'client after gift')
    check([(c['Name'], c['Size']) for c in state['cities']['Records']],
          [('Babylon', 1)], 'client cities')
    civs = 12 + 0x14a + 8 * 0xf2
    check(len(entry['saves']), 3, 'original checkpoints')
    for turn, digest in enumerate(entry['saves'], 2):
        data = archived_save(directory, digest)
        check(struct.unpack_from('<hh', data, 28), (turn, -4020 + 20 * turn), 'original date')
        check(data[46:48], bytes([255, 6]), 'alive and human masks')
        gold = [struct.unpack_from('<i', data, civs + i * 0x594 + 2)[0] for i in (1, 2)]
        check(gold, {2: [52, 50], 3: [54, 50], 4: [63, 43]}[turn], 'original treasuries')
        check(owned_cities(data, 1), [(8, 14, b'Rome')], 'Roman capital')
        check(owned_cities(data, 2), [] if turn == 2 else [(30, 30, b'Babylon')], 'client founding')
        check(owned_cities(data, 6), [] if turn == 2 else [(49, 27, b'Athens')], 'AI founding')


def roman_roster(packet):
    check(struct.unpack_from('<i', packet, 16)[0], 2, 'lobby count')
    seats = []
    for offset in (20, 20 + 84):
        name = packet[offset + 36:offset + 68].split(b'\0')[0]
        host, active, civ = struct.unpack_from('<BB2xi', packet, offset + 76)
        seats.append((name, host, active, civ))
    return seats


def verify_roman_host(directory, fixed):
    trace = json.loads((directory / 'final.json').read_bytes())
    stream, = [r for r in trace['streams'] if r['file'].endswith('-tx.bin')]
    wire = (directory / stream['file']).read_bytes()
    rosters, cities, gold = [], [], []
    frames = stream['trace']['frames']
    check([f.get('kind') for f in frames if f.get('kind') in (19, 4, 7)], [19, 4, 4, 7],
          'host reply, rosters and initial world')
    for frame in frames:
        # The 12-byte TCP wrapper precedes the N02 application header.
        start = frame['offset'] + 12
        packet = wire[start:start + frame['payload']]
        kind = frame.get('kind')
        if kind == 19:
            check(packet[16 + 0x90:16 + 0x90 + 7], b'Player\0', 'advertised host')
        if kind == 4:
            rosters.append(roman_roster(packet))
        if kind == 7:
            check([s['size'] for s in frame['sections'] if s['id'] == 6], [0], 'initial city bytes')
        if kind not in (21, 92):
            continue
        position = 44
        for change in frame['changes']:
            position += 12
            if change['id'] == 6:
                cities.append((change['offset'], change['size']))
            if change['id'] == 3 and change['offset'] == 0x594:
                check((change['codec'], change['size']), ('raw', 4), 'Roman treasury word')
                gold.append(struct.unpack_from('<H', packet, position + 2)[0])
            position += change['encoded']
    check(rosters, [[(b'Player', 1, 1, first), (b'Titan', 0, 1, second)]
                    for first, second in [(-1, -1), (1, 3)]], 'host and guest assignments')
    if fixed:
        check(cities[:1], [(0, 88)], 'complete first city update')
    else:
        check(gold, [51, 52, 53], 'outgoing Roman treasury low words')
        check([(o, n) for o, n in cities if o < 224 and o + n > 208],
              [(208, 4)], 'pre-fix partial name update')


def verify_simultaneous(directory, entry):
    verify_roman_host(directory, False)
    state = json.loads((directory / 'join.json').read_bytes())
    play = state['play']
    check((play['Turn'], play['Ruler'], play['Gold']), (4, 'Caesar', 53), 'host after three turns')
    check([(c['Name'], c['Size']) for c in state['cities']['Records']], [('Rome', 1)], 'host city')
    for turn, digest in zip((2, 4), entry['saves'], strict=True):
        data = archived_save(directory, digest)
        check(struct.unpack_from('<hh', data, 28), (turn, -4020 + 20 * turn), 'original date')
        check(data[46:48], bytes([47, 10]), 'alive and human masks')
        # Frozen failure from increment 206, never a target spelling.
        check(owned_cities(data, 1), [(65, 9, b'Romeepolis')], 'stale original city suffix')
        check(owned_cities(data, 3), [(29, 19, b'Trondheim')], 'Viking capital')
        units = struct.unpack_from('<H', data, 12 + 0x2e)[0]
        start = unit_offset(data)
        records = struct.iter_unpack('<hh2xBB24x', data[start:start + 32 * units])
        settlers = sorted((owner, x, y) for x, y, kind, owner in records
                          if x >= 0 and kind == 0 and owner in (1, 3))
        check(settlers, [(1, 67, 9), (3, 31, 19)] if turn == 2 else [(1, 65, 9), (3, 33, 17)],
              'original human settlers')
        civs = 12 + 0x14a + 8 * 0xf2
        check([struct.unpack_from('<i', data, civs + i * 0x594 + 2)[0] for i in (1, 3)],
              [51 if turn == 2 else 52, 50], 'original treasury checkpoints')


def verify_fixed(directory, entry):
    verify_roman_host(directory, True)
    state = json.loads((directory / 'join.json').read_bytes())
    check((state['play']['Turn'], state['play']['Ruler']), (1, 'Caesar'), 'host founding turn')
    check([(c['Name'], c['Size']) for c in state['cities']['Records']], [('Rome', 1)], 'host city')
    digest, = entry['saves']
    data = archived_save(directory, digest)
    check(data[46:48], bytes([11, 10]), 'alive and human masks')
    check(struct.unpack_from('<HH', data, 12 + 0x2e), (2, 1), 'unit and city bounds')
    check(owned_cities(data, 1), [(4, 22, b'Rome')], 'original Roman capital')
    name = unit_offset(data) + 2 * 32 + 32
    check(data[name:name + 16], b'Rome' + bytes(12), 'entire original name field')


def profile_sections(checker, path):
    trace = json.loads(subprocess.check_output([checker, '--profile-trace', path]))
    join, = [f for f in trace['frames'] if f.get('kind') == 9]
    sections = {s['id']: s for s in join['sections']}
    check(len(sections), len(join['sections']), 'unique join sections')
    for id_, section in sections.items():
        check(section['sent'], section['computed'], f'join section {id_} checksum')
    return sections


def compare_profile_records(sections, save):
    start = 12 + 0x14a
    for id_, length in [(2, 8 * 0xf2), (3, 8 * 0x594)]:
        check(sections[id_]['size'], length, 'join record extent')
        check(sections[id_]['sha256'], hashlib.sha256(save[start:start + length]).hexdigest(),
              f'join section {id_} vs NET')
        start += length


def profile_masks(checker, path, save=None):
    sections = profile_sections(checker, path)
    if save is not None:
        compare_profile_records(sections, save)
    globals_, multiplayer = sections[1], sections[11]
    alive, human, claimed = globals_['alive'], globals_['human'], multiplayer['claimed']
    return globals_['turn'], alive, human, claimed, alive & ~(human | claimed) & 0xfe


def verify_saved_claims(data, claimed, simultaneous, timer, *, open_word=1):
    # These decoded F06 fixtures have neither an event block nor a trailing suffix.
    multiplayer = data[-1172:]
    check(struct.unpack_from('<i', multiplayer, 48)[0], timer, 'saved timer limit')
    check(struct.unpack_from('<h6xh', multiplayer, 308), (open_word, simultaneous), 'open and simultaneous')
    check(struct.unpack_from('<H', multiplayer, 0x470)[0], claimed, 'saved claimed mask')


def active_profile_rows(body):
    # PlayerList stores seven physical rows. Connection IDs need not be unique.
    count, = struct.unpack_from('<i', body)
    rows = []
    for slot in range(7):
        start = 4 + 84 * slot
        connection, name, host, active, civ = struct.unpack_from('<I32x32s8xBB2xi', body, start)
        if active:
            rows.append((slot, connection, name.split(b'\0')[0], host, civ))
    check(len(rows), count, 'active profile rows')
    return rows


def verify_pending_roman_departure(body, masks, *, observer=2):
    # A clear claim does not imply a vacant seat. Titan is still in the
    # roster and the original still maps Rome to the host slot.
    check(masks, (33, 11, 8, 8, 2), 'Roman human and claim bits cleared')
    check(active_profile_rows(body), [(0, 0, b'Titan', 1, 1), (1, 1, b'Player', 0, 3),
                                      (2, observer, b'M6Profile', 0, -1)], 'roster during quit')
    check(struct.unpack_from('<i4xi', body, 596), (0, 1), 'Roman and Viking slots')


def verify_viking_loss_save(before, saved):
    # Compare the two manual saves on either side of Quit and client loss.
    # Variable-length sections between cities and multiplayer can change.
    verify_saved_claims(before, 10, 1, 60000)
    verify_saved_claims(saved, 8, 1, 60000)
    check(tuple(before[46:48]), (11, 10), 'both humans before quit')
    check(tuple(saved[46:48]), (11, 8), 'Viking still human after loss')
    check(struct.unpack_from('<HH', before, 58), (9, 2), 'turn 33 entity extents')
    end = unit_offset(before) + 9 * 32 + 2 * 88
    check(saved[:47], before[:47], 'header through alive mask')
    check(saved[48:end], before[48:end], 'world through cities after loss')
    expected = bytearray(before[-1172:])
    struct.pack_into('<H', expected, 0x470, 8)
    check(saved[-1172:], expected, 'only Roman claim cleared in multiplayer block')


def viking_profile_reference(save, step):
    # F06. The turn 34 profile already had the first two Roman standing
    # goals saved on turn 35. Keep the other fourteen in the comparison.
    start = 12 + 0x14a + 8 * 0xf2 + 0x594 + 0x534
    empty = struct.pack('<hhbb', 0, 0, -1, 0) * 2
    goals = struct.pack('<hhbbhhbb', 10, 22, 5, 2, 9, 19, 5, 2)
    check(save[start:start + 12], empty if step < 2 else goals, 'saved Roman standing goals')
    return save[:start] + goals + save[start + 12:] if step == 1 else save


def verify_profiles(directory, manifest, checker, trial='profiles'):
    def frozen(path, digest):
        data = path.read_bytes()
        check(hashlib.sha256(data).hexdigest(), digest, path.name)
        return data

    def exchange(folder, entry, grant=1, *, broadcasts=None, updates=2, close_tx=None, images=None):
        tx = entry.get('tx', manifest['tx'] if grant == 1 else manifest['roster']['secondTx'])
        replies = [None, 40, 4, 6, 9, 19] + ([4] * updates if broadcasts is not None else [])
        if close_tx:
            tx = close_tx
        for direction, kinds in [('rx', replies), ('tx', [47, 18] if close_tx else [47, 18, 50])]:
            path = folder / f'profile-{direction}.bin'
            wire = frozen(path, entry['rx'] if direction == 'rx' else tx)
            result = json.loads(subprocess.check_output([checker, path]))
            check(result['byteEqual'] and result['oneByteAndCoalesced'], True, 'profile framing')
            frames = json.loads(subprocess.check_output([checker, '--trace', path]))['frames']
            check([f.get('kind') for f in frames], kinds, 'profile exchange')
            if direction == 'rx':
                check(struct.unpack_from('<H', wire, 12)[0], grant, 'profile grant')
                check([f['tag'] for f in frames[1:]], [grant << 16] * (len(replies) - 1), 'profile destinations')
                if broadcasts is not None:
                    for frame in frames[6:]:
                        offset = frame['offset'] + 28
                        broadcasts.append(wire[offset:offset + 624])
                start = frames[2]['offset'] + 12 + 16
                roster = wire[start:start + 624]
                if images is not None:
                    start = frames[4]['offset']
                    images.append(wire[start + 28:frames[5]['offset']])
        return roster

    def checkpoint(save, turn, *, roman_count=1):
        check(struct.unpack_from('<hh', save, 28), (turn, -4020 + 20 * turn), 'original date')
        check(tuple(save[46:48]), (11, 8), 'original alive and human masks')
        verify_saved_claims(save, 10, 1, 60000)
        roman = [(4, 22, b'Rome'), (14, 6, b'Veii'), (13, 39, b'Antium'), (8, 18, b'Cumae')]
        roman.append((21, 7, b'Neapolis'))
        check(owned_cities(save, 1), roman[:roman_count], 'Roman cities after loss')

    def post_query(entry, profile, prior, turn):
        folder = directory / profile
        exchange(folder, entry[profile])
        save = frozen(folder / 'Ca_Auto.NET', entry[prior])
        log = frozen(folder / 'XDaemon.log', entry[profile]['log'])
        before = (directory / prior / 'XDaemon.log').read_bytes()
        check(log.startswith(before), True, 'pre-query log')
        check(re.findall(rb'internal receive buffer size = (\d+)', log[len(before):]), [b'32768'], 'last query')
        check(profile_masks(checker, folder / 'profile-rx.bin', save), (turn, 11, 8, 10, 0), 'no free seat')

    def waiting_roster(path, body, grant, save, player=b'M6Profile'):
        rows = [(0, 0, b'Titan', 1, 3), (1, 1, player, 0, -1), (2, 1, b'Player', 0, -1)]
        slots = [(4, 2)] if grant == 1 else [(3, 2), (4, 2)]
        if grant == 3:
            slots.append((5, 3))
        check(active_profile_rows(body), rows + [(s, c, b'M6Profile', 0, -1) for s, c in slots], path.name)
        check(struct.unpack_from('<i', body, 596)[0], -1, 'Rome slot')
        check(profile_masks(checker, path / 'profile-rx.bin', save), (59, 11, 8, 10, 0), path.name)

    if trial == 'reload267':
        entry = manifest[trial]
        folder = directory / trial

        def read(name):
            return frozen(folder / name, entry[name])

        source = frozen(directory / 'progress266/Ca_Auto.NET', manifest['seatedLoss']['progress266']['save'])
        verify_saved_claims(source, 10, 1, 60000)
        check(struct.unpack_from('<hh', source, 28), (31, -3400), 'reload source')
        civs = 12 + 0x14a + 8 * 0xf2
        check([struct.unpack_from('<i', source, civs + i * 0x594 + 2)[0] for i in (1, 3)], [74, 102], 'source gold')
        check(active_profile_rows(exchange(folder, entry)),
              [(0, 0, b'Titan', 1, 1), (1, 1, b'M6Profile', 0, -1)], 'fresh roster')
        check(profile_masks(checker, folder / 'profile-rx.bin', read('Ca_Auto.NET')),
              (31, 11, 2, 2, 8), 'Vikings available after reload')
        log = read('XDaemon.log')
        after = read('after.log')
        check(after.startswith(log), True, 'reload log prefix')
        epoch = after.rsplit(b'XDaemon reset on', 1)[-1]
        check(re.findall(rb'internal receive buffer size = (\d+)', epoch), [b'32768'] * 3, 'reload sockets')
        check(re.findall(rb'Lost connection to ID (\d+)', epoch), [b'1'], 'only observer disconnected')
        check(b'Client Addr = 127.0.0.1' in after[len(log):], True, 'desktop connection')

        def vikings(data):
            count, = struct.unpack_from('<H', data, 58)
            start = unit_offset(data)
            records = struct.iter_unpack('<hh2xBB24x', data[start:start + count * 32])
            return [(slot, kind, x, y) for slot, (x, y, kind, owner) in enumerate(records) if owner == 3 and x >= 0]

        for name, turn, mask, roman, research in [
                ('Ca_Auto.NET', 31, 2, 75, (104, 21, 46)), ('choice.net', 32, 2, 76, (106, 22, 46)),
                ('joined.net', 33, 10, 77, (106, 22, 46)), ('manual.net', 33, 10, 77, (108, 0, 8))]:
            save = read(name)
            check(struct.unpack_from('<hh', save, 28), (turn, -4020 + 20 * turn), name)
            check(tuple(save[46:48]), (11, mask), name)
            verify_saved_claims(save, mask, 1, 60000)
            check(struct.unpack_from('<i', save, civs + 0x594 + 2)[0], roman, 'Roman gold')
            check(struct.unpack_from('<i2xhh', save, civs + 3 * 0x594 + 2), research, 'Viking gold and research')
            check(owned_cities(save, 3), [(59, 31, b'Trondheim')], name)
            if turn < 33:
                check(vikings(save), vikings(source), name)
            else:
                x = 58 if name == 'manual.net' else 56
                check(vikings(save), [(0, 2, 59, 31), (2, 2, 70, 24), (4, 2, 68, 38),
                                      (7, 2, x, 32), (8, 4, 56, 32)], name)

        for phase, control in [('joining', 'network-profile'), ('choice', 'network-confirm')]:
            check(json.loads(read(phase + '.json'))['controls'][control]['enabled'], True, phase)
        check(json.loads(read('waiting.json'))['message'].startswith('Joining a game in progress'), True, 'join')
        for phase, revision in [('joined', 13), ('moved', 173), ('temp', 174)]:
            state = json.loads(read(phase + '.json'))
            play = state['play']
            check((play['Ruler'], play['Civilization'], play['Turn'], play['CompletedRounds'], play['Gold']),
                  ('Canute', 'Vikings', 33, 0, 108), phase)
            check(play['Observation']['Revision'], revision, phase)
            check([a['Id'] for a in play['Research']['Discovered']].count(46), 1, 'Map Making')
            check(play['Research']['Advance'], None if phase == 'joined' else 8, phase)
            units = [u['Unit'] for u in play['Units']]
            check([(u['Slot']['Value'], u['Type']['Value'], u['Position']['X'], u['Position']['Y']) for u in units],
                  vikings(read('joined.net' if phase == 'joined' else 'manual.net')), phase)
            if phase != 'joined':
                check(state['turnTimer'].split()[-1], '0:50', phase)
        frozen(folder / 'ended.json', entry['moved.json'])
        frozen(folder / 'after.net', entry['joined.net'])
        images = []
        for name in ('held268', 'again268', 'profile272', 'later272'):
            path = directory / name
            snapshot = manifest[name]
            log = frozen(path / 'XDaemon.log', snapshot['log'])
            check(log.startswith(after), True, 'continuous host socket log')
            extra = log[len(after):]
            check(re.findall(rb'internal receive buffer size = (\d+)', extra), [b'32768'], name)
            check(re.findall(rb'Lost connection to ID (\d+)', extra), [b'2'], name)
            after = log
            frozen(path / 'Ca_Auto.NET', entry['joined.net'])
            body = exchange(path, snapshot, grant=2, images=images)
            masks = profile_masks(checker, path / 'profile-rx.bin', read('manual.net'))
            if name in ('profile272', 'later272'):
                verify_pending_roman_departure(body, masks)
                continue
            check(active_profile_rows(body), [(0, 0, b'Titan', 1, 1), (1, 1, b'Player', 0, 3),
                                              (2, 2, b'M6Profile', 0, -1)], name)
            check(struct.unpack_from('<i', body, 604)[0], 1, 'Viking slot')
            check(masks, (33, 11, 10, 10, 0), name)
        check(images[1], images[0], 'unchanged join image during movement wait')
        check(images[3], images[2], 'unchanged join image after quit')
        for name in ('before272', 'quit272', 'after272'):
            path = directory / name
            frozen(path / 'join.json', entry['moved.json'])
            frozen(path / 'join.json.tmp', entry['temp.json'])
            frozen(path / 'Ca_Auto.NET', entry['joined.net'])
            frozen(path / 'XDaemon.log', manifest['later272' if name == 'after272' else 'again268']['log'])
        loss = directory / 'loss273'
        saved = frozen(loss / 'manual.net', manifest['loss273']['save'])
        verify_viking_loss_save(read('manual.net'), saved)
        lost = frozen(loss / 'XDaemon.log', manifest['loss273']['log'])
        frozen(loss / 'saved.log', manifest['loss273']['log'])
        check(lost.startswith(after), True, 'loss follows pending quit')
        check(re.findall(rb'errors = (\d+)|Lost connection to ID (\d+)', lost[len(after):]),
              [(b'10053', b''), (b'', b'1')], 'only Viking connection lost')
        probe = directory / 'probe273'
        for path in (loss, probe):
            frozen(path / 'Ca_Auto.NET', entry['joined.net'])
        body = exchange(probe, manifest['probe273'], images=images)
        verify_pending_roman_departure(body, profile_masks(checker, probe / 'profile-rx.bin', saved), observer=1)
        check(images[4], images[3], 'join image after loss before cancellation')
        shutdown = frozen(probe / 'XDaemon.log', manifest['probe273']['log'])
        check(shutdown.startswith(lost), True, 'observer follows loss')
        suffix = shutdown[len(lost):]
        check(re.findall(rb'internal receive buffer size = (\d+)', suffix), [b'32768'], 'observer buffer')
        check(re.findall(rb'errors = (\d+)|Lost connection to ID (\d+)|Sockets unloaded (successfully)', suffix),
              [(b'0', b'', b''), (b'', b'1', b''), (b'', b'', b'successfully')], 'observer exit then shutdown')
        previous_log = shutdown
        current = entry['joined.net']
        backup = entry['choice.net']
        expected_units = vikings(saved) + [(9, 2, 59, 31)]
        for step, name in enumerate(('resume274', 'next274', 'third274', 'fourth274')):
            path = directory / name
            snapshot = manifest[name]
            log = frozen(path / 'XDaemon.log', snapshot['log'])
            check(log.startswith(previous_log), True, 'continuous Viking reload log')
            extra = log[len(previous_log):]
            check(re.findall(rb'internal receive buffer size = (\d+)', extra),
                  [b'32768'] * (2 if step == 0 else 1), name)
            check(re.findall(rb'Lost connection to ID (\d+)', extra), [b'1'], name)
            previous_log = log
            # F04 §9. Turn 36 keeps turn 34 as the backup.
            if (33 + step) % 8 < 4:
                backup = current
            frozen(path / 'Ca_Auto2.NET', backup)
            current = snapshot['save']
            data = frozen(path / 'Ca_Auto.NET', current)
            verify_saved_claims(data, 8, 1, 60000)
            check(data[-1172 + 0x464], 3 if step else 0, 'saved resume seat')
            check(struct.unpack_from('<hh', data, 28), (33 + step, -3360 + 20 * step), name)
            check(tuple(data[46:48]), (11, 8), 'Canute alone human')
            check(data[342:civs], saved[342:civs], 'Viking reload leaders')
            check(struct.unpack_from('<i', data, civs + 0x594 + 2)[0], 78 + step, 'Roman treasury')
            check(struct.unpack_from('<i2xhh', data, civs + 3 * 0x594 + 2),
                  (110 + 2 * step, 2 + 2 * step, 8), 'Viking treasury and Bronze Working')
            check(struct.unpack_from('<HH', data, 58), (10, 2), 'one new unit')
            check(vikings(data), expected_units, 'one new Warrior and no repeated move')
            check(owned_cities(data, 3), [(59, 31, b'Trondheim')], name)
            city = unit_offset(data) + 10 * 32 + 88
            check(struct.unpack_from('<hh', data, city + 26), (4 + 2 * step, step), 'Trondheim food and shields')
            body = exchange(path, snapshot)
            check(active_profile_rows(body), [(0, 0, b'Titan', 1, 3), (1, 1, b'M6Profile', 0, -1)], name)
            check(profile_masks(checker, path / 'profile-rx.bin', viking_profile_reference(data, step)),
                  (33 + step, 11, 8, 8, 2), name)
        return

    if trial == 'seatedLoss':
        previous = b''
        observer = (1, b'M6Profile', 0, -1)
        for index, name in enumerate(('loss266', 'later266', 'move266', 'progress266')):
            folder = directory / name
            entry = manifest[trial][name]
            log = frozen(folder / 'XDaemon.log', entry['log'])
            check(log.startswith(previous), True, 'prior socket log')
            previous = log
            epoch = log.rsplit(b'XDaemon reset on', 1)[-1]
            check(re.findall(rb'internal receive buffer size = (\d+)', epoch), [b'32768'] * (3 + index), name)
            check(re.findall(rb'FD_CLOSE on socket \d+, errors = (\d+)', epoch),
                  [b'10053'] + [b'0'] * (index + 1), 'client loss then observer exits')
            check(re.findall(rb'Lost connection to ID (\d+)', epoch), [b'1'] * (index + 2), name)
            body = exchange(folder, entry)
            second = observer if index else (1, b'Player', 0, 3)
            check(active_profile_rows(body), [(0, 0, b'Titan', 1, 1), (1, *second), (2, *observer)], name)
            check(struct.unpack_from('<i', body, 604)[0], -1 if index else 1, 'Viking slot')

            # The first query preceded cancellation. Its archived save followed it.
            save = frozen(folder / 'Ca_Auto.NET', entry['save'])
            advanced = name == 'progress266'
            turn = 31 if advanced else 30
            check(struct.unpack_from('<hh', save, 28), (turn, -4020 + 20 * turn), name)
            check(tuple(save[46:48]), (11, 2), 'Rome alone human')
            verify_saved_claims(save, 10, 1, 60000)
            base = 12 + 0x14a + 8 * 0xf2
            gold = [struct.unpack_from('<i', save, base + civ * 0x594 + 2)[0] for civ in (1, 3)]
            check(gold, [74, 102] if advanced else [73, 100], 'treasuries')
            units = [struct.unpack_from('<hh2xBB', save, unit_offset(save) + 32 * i) for i in (1, 2, 4, 7)]
            check(units, [(10, 22, 3, 1), (70, 26, 2, 3), (68, 36, 2, 3), (57, 31, 2, 3)] if advanced else
                  [(8, 22, 3, 1), (70, 28, 2, 3), (68, 34, 2, 3), (59, 31, 2, 3)], 'post-loss moves')
            records = bytearray(save)
            if advanced:
                # Only the Viking record changed between this autosave and the next profile.
                for offset, before, after in [(0x66, 4, 5), (0xe7, 0, 1), (0x54c, 0, 71),
                                              (0x54e, 0, 27), (0x550, 255, 5), (0x551, 0, 2)]:
                    position = base + 3 * 0x594 + offset
                    check(records[position], before, 'saved Viking field')
                    records[position] = after
            check(profile_masks(checker, folder / 'profile-rx.bin', records if index else None),
                  (turn if index else 29, 11, 2 if index else 10, 10, 0), name)
        return

    if trial == 'desktopCounts':
        entry = manifest[trial]
        folder, after = directory / 'updates255', directory / 'after255'
        save = frozen(folder / 'Ca_Auto.NET', manifest['late']['after241'])
        frozen(after / 'Ca_Auto.NET', manifest['late']['after241'])
        failed = json.loads(frozen(folder / 'failed.json', manifest['choices']))
        check(failed['message'], 'No civilizations are available.', 'seat refusal')
        previous = frozen(directory / 'updates254/XDaemon.log', manifest['updates']['log'])
        for path, key, accepts, losses in [(folder, 'log', 4, [3, 2, 2]), (after, 'afterLog', 1, [1, 1])]:
            log = frozen(path / 'XDaemon.log', entry[key])
            check(log.startswith(previous), True, 'prior socket log')
            extra = log[len(previous):]
            check(re.findall(rb'internal receive buffer size = (\d+)', extra), [b'32768'] * accepts, key)
            check([int(x) for x in re.findall(rb'Lost connection to ID (\d+)', extra)], losses, key)
            previous = log
        broadcasts, images, bodies = [], [], {}
        for name, grant in [('single', 2), ('pair', 3), ('fresh', 2), ('after', 1)]:
            path = after if name == 'after' else folder / name
            tx = manifest['updates'][{1: 'first', 2: 'second', 3: 'third'}[grant]]['tx']
            bodies[name] = exchange(path, dict(entry[name], tx=tx), grant, images=images,
                                    broadcasts=broadcasts if name == 'single' else None, updates=1)
            waiting_roster(path, bodies[name], grant, save, b'M6Profile' if grant == 1 else b'Player')
        check(broadcasts, [bodies['pair']], 'observer roster update')
        check(images, [images[0]] * 4, 'join images')
        return

    if trial == 'updates':
        entry = manifest[trial]
        folder = directory / 'updates254'
        save = frozen(folder / 'Ca_Auto.NET', manifest['late']['after241'])
        report = (directory / 'updates254.txt').read_text(encoding='utf-16')
        check(re.findall(r'Hash : ([0-9A-F]+)', report), [manifest['late']['after241'].upper()] * 2,
              'checkpoint before and after')
        check([line.strip() for line in report.splitlines() if line.strip() and not line.startswith('Hash')],
              ['second 7872', 'third 8576 7872', 'third-left 8576 7872', 'replacement 9280 8576',
               'replacement-left 9280 8576', 'second-left 9280'], 'waiting profile byte counts')
        previous = frozen(directory / 'cancel250/XDaemon.log', manifest['cancel']['log'])
        log = frozen(folder / 'XDaemon.log', entry['log'])
        check(log.startswith(previous), True, 'prior socket log')
        extra = log[len(previous):]
        check(re.findall(rb'internal receive buffer size = (\d+)', extra), [b'32768'] * 5, 'receive sizes')
        check(re.findall(rb'Lost connection to ID (\d+)', extra), [b'3', b'3', b'2', b'1', b'1'], 'loss order')
        rosters, first, second, images = {}, [], [], []
        for name, grant, broadcasts in [('first', 1, first), ('second', 2, second), ('third', 3, None),
                                        ('replacement', 3, None), ('after', 1, None)]:
            body = exchange(folder / name, entry[name], grant, broadcasts=broadcasts,
                            updates=4-grant, images=images)
            rosters[name] = body
            waiting_roster(folder / name, body, grant, save)
        check(images, [images[0]] * 5, 'join images')
        check(first, [rosters[n] for n in ('second', 'third', 'replacement')], 'first updates')
        check(second, first[1:], 'second updates')
        return

    if trial == 'cancel':
        entry = manifest[trial]
        folder = directory / 'cancel250'
        save = frozen(folder / 'Ca_Auto.NET', manifest['late']['after241'])
        previous = frozen(directory / 'overlap248/XDaemon.log', manifest['overlap']['log'])
        log = frozen(folder / 'XDaemon.log', entry['log'])
        check(log.startswith(previous), True, 'prior socket log')
        extra = log[len(previous):]
        check(re.findall(rb'internal receive buffer size = (\d+)', extra), [b'32768'] * 3, 'receive sizes')
        check(re.findall(rb'Lost connection to ID (\d+)', extra), [b'1'] * 3, 'loss order')
        images, rosters = [], []
        for name in ('before', 'desktop', 'after'):
            body = exchange(folder / name, entry[name], images=images)
            rosters.append(body)
            player = b'Player' if name == 'desktop' else b'M6Profile'
            check(active_profile_rows(body), [(0, 0, b'Titan', 1, 3), (1, 1, player, 0, -1),
                                              (2, 1, b'Player', 0, -1), (4, 2, b'M6Profile', 0, -1)], name)
            check(struct.unpack_from('<i', body, 596)[0], -1, 'Rome slot')
            check(profile_masks(checker, folder / name / 'profile-rx.bin', save), (59, 11, 8, 10, 0), name)
        check(images, [images[0]] * 3, 'unchanged join image')
        before, desktop, after = rosters
        check(after, before, 'restored roster')
        expected = bytearray(before)
        expected[88 + 4:88 + 14] = b'127.0.0.1\0'
        expected[88 + 36:88 + 43] = b'Player\0'
        check(desktop, expected, 'only slot one address and name through terminators')
        return

    if trial == 'overlap':
        entry = manifest[trial]
        folder = directory / 'overlap248'
        save = frozen(folder / 'Ca_Auto.NET', manifest['late']['after241'])
        previous = frozen(directory / 'left244/XDaemon.log', manifest['roster']['left244']['log'])
        log = frozen(folder / 'XDaemon.log', entry['log'])
        check(log.startswith(previous), True, 'prior socket log')
        extra = log[len(previous):]
        check(re.findall(rb'internal receive buffer size = (\d+)', extra), [b'32768'] * 4, 'receive sizes')
        check(re.findall(rb'Lost connection to ID (\d+)', extra), [b'2', b'2', b'1', b'1'], 'loss order')
        base = [(0, 0, b'Titan', 1, 3), (1, 1, b'M6Profile', 0, -1), (2, 1, b'Player', 0, -1)]
        broadcasts = []
        for name, grant, slots in [('watch', 1, []), ('close', 2, [3]), ('cancel', 2, [3, 4]), ('after', 1, [4])]:
            body = exchange(folder / name, entry[name], grant,
                            broadcasts=broadcasts if name == 'watch' else None,
                            close_tx=entry['closeTx'] if name == 'close' else None)
            check(active_profile_rows(body), base + [(slot, 2, b'M6Profile', 0, -1) for slot in slots], name)
            if grant == 2:
                check(body, broadcasts.pop(0), 'same PlayerList at both connections')
            check(struct.unpack_from('<i', body, 596)[0], -1, 'Rome slot')
            check(profile_masks(checker, folder / name / 'profile-rx.bin', save), (59, 11, 8, 10, 0), name)
        return

    if trial == 'roster':
        entry = manifest[trial]
        lan = directory / 'lan244'
        for label in ('same', 'distinct'):
            controls = json.loads(frozen(lan / f'{label}.json', entry['lan244'][label]))['controls']
            check(controls['network-connect']['enabled'], False, 'disabled LAN join')
        for label, digest, message in [('direct', manifest['profile'], 'Game profile'),
                                       ('failed', manifest['choices'], 'No civilizations are available.')]:
            check(json.loads(frozen(lan / f'{label}.json', digest))['message'], message, label)
        previous = frozen(directory / 'profile241/XDaemon.log', manifest['late']['profile241']['log'])
        for name, accepts, losses, client in [
                ('lan244', 1, [1], None), ('profile244', 1, [1], None),
                ('held244', 2, [2], b'Player'), ('named244', 2, [1, 2], b'Player244'),
                ('left244', 1, [1, 1], None)]:
            folder = directory / name
            save = frozen(folder / 'Ca_Auto.NET', manifest['late']['after241'])
            log = frozen(folder / 'XDaemon.log', entry[name]['log'])
            check(log.startswith(previous), True, 'socket log prefix')
            extra = log[len(previous):]
            previous = log
            check(re.findall(rb'internal receive buffer size = (\d+)', extra), [b'32768'] * accepts, name)
            check([int(x) for x in re.findall(rb'Lost connection to ID (\d+)', extra)], losses, name)
            if name == 'lan244':
                continue
            body = exchange(folder, entry[name], 2 if client else 1)
            expected = [(0, 0, b'Titan', 1, 3), (1, 1, client or b'M6Profile', 0, -1),
                        (2, 1, b'Player', 0, -1)]
            if client:
                expected.append((3, 2, b'M6Profile', 0, -1))
            check(active_profile_rows(body), expected, name)
            check(struct.unpack_from('<i', body, 592 + 4)[0], -1, 'Rome slot')
            check(profile_masks(checker, folder / 'profile-rx.bin', save), (59, 11, 8, 10, 0), name)
        return

    if trial == 'late':
        entry = manifest[trial]
        for name, turn, x in [('emissary241', 56, 65), ('before241', 58, 69),
                              ('zero241', 58, 69), ('after241', 59, None)]:
            folder = directory / name
            frozen(folder / 'XDaemon.log', manifest['settler']['profile236']['log'])
            save = frozen(folder / 'Ca_Auto.NET', entry['before241' if name == 'zero241' else name])
            checkpoint(save, turn, roman_count=5 if x is None else 4)
            units, cities = struct.unpack_from('<HH', save, 58)
            check((units, cities), (9, 9) if x is None else (10, 7), name)
            start = unit_offset(save)
            rows = struct.iter_unpack('<hh2xBB24x', save[start:start + 32 * units])
            vikings = [(a, b, kind) for a, b, kind, owner in rows if owner == 3 and a >= 0]
            expected = [(61, 31, 2), (57, 31, 3), (57, 31, 3)]
            towns = [(61, 31, b'xTrondheim'), (57, 31, b'Kaupang'), (65, 31, b'xUppsala')]
            if x is None:
                towns.append((69, 31, b'zHladir'))
            else:
                expected.append((x, 31, 0))
            check(vikings, expected, name)
            check(owned_cities(save, 3), towns, name)
        post_query(entry, 'profile241', 'after241', 59)
        return

    if trial == 'draft':
        for name, turn, romans in [('before239', 42, 3), ('after239', 43, 4)]:
            folder = directory / name
            frozen(folder / 'XDaemon.log', manifest['settler']['profile236']['log'])
            save = frozen(folder / 'Ca_Auto.NET', manifest[trial][name])
            checkpoint(save, turn, roman_count=romans)
            units, cities = struct.unpack_from('<HH', save, 58)
            check((units, cities), (7, 5) if turn == 42 else (6, 7), name)
            towns = [(61, 31, b'xTrondheim'), (57, 31, b'Kaupang')]
            if turn == 43:
                towns.append((65, 31, b'xUppsala'))
            check(owned_cities(save, 3), towns, name)
            start = unit_offset(save)
            rows = struct.iter_unpack('<hh2xBB24x', save[start:start + 32 * units])
            check([(owner, x, y) for x, y, kind, owner in rows if kind == 0 and x >= 0],
                  [(1, 6, 20), (3, 65, 31)] if turn == 42 else [], 'settlers of both civilizations')
        return

    if trial == 'settler':
        entry = manifest[trial]
        for name, turn, x in [('built236', 26, 61), ('before236', 29, 57), ('after236', 30, None)]:
            folder = directory / name
            frozen(folder / 'XDaemon.log', manifest['rename']['profile234']['log'])
            save = frozen(folder / 'Ca_Auto.NET', entry[name])
            checkpoint(save, turn, roman_count=2)
            units, cities = struct.unpack_from('<HH', save, 58)
            check((units, cities), (4, 4) if x is None else (5, 3), 'founding extents')
            start = unit_offset(save)
            rows = struct.iter_unpack('<hh2xBB24x', save[start:start + 32 * units])
            vikings = [(a, b, kind) for a, b, kind, owner in rows if owner == 3 and a >= 0]
            expected = [(61, 31, 2)]
            towns = [(61, 31, b'xTrondheim')]
            if x is None:
                towns.append((57, 31, b'Kaupang'))
            else:
                expected.append((x, 31, 0))
            check(vikings, expected, name)
            check(owned_cities(save, 3), towns, name)
        post_query(entry, 'profile236', 'after236', 30)
        return

    if trial == 'rename':
        entry = manifest['rename']
        prior_log = manifest['founding']['next233']['log']
        for turn, name in enumerate(('before234', 'idle234', 'late234', 'confirmed234'), 8):
            folder = directory / name
            frozen(folder / 'XDaemon.log', prior_log)
            save = frozen(folder / 'Ca_Auto.NET', entry[name])
            checkpoint(save, turn)
            expected = b'xTrondheim' if name == 'confirmed234' else b'Trondheim'
            check(owned_cities(save, 3), [(61, 31, expected)], name)
            check(struct.unpack_from('<HH', save, 58), (2 if turn == 11 else 1, 2), 'rename extents')
        post_query(entry, 'profile234', 'confirmed234', 11)
        reload = manifest['reload275']
        folder = directory / 'reload275'
        for turn in range(8, 12):
            log = frozen(folder / f'turn{turn}.log', reload['log'])
            epoch = log.rsplit(b'XDaemon reset on', 1)[-1]
            check(re.findall(rb'internal receive buffer size = (\d+)', epoch), [b'32768'], 'listener only')
            save = frozen(folder / f'turn{turn}.net', reload['saves'][str(turn)])
            check(struct.unpack_from('<hh', save, 28), (turn, -4020 + 20 * turn), 'reload date')
            check(tuple(save[46:48]), (11, 8), 'reload roster')
            verify_saved_claims(save, 8, 1, 60000)
            check(save[-1172 + 0x464], 0 if turn == 8 else 3, 'reload seat')
            check(owned_cities(save, 3), [(61, 31, b'Trondheim')], 'unmodified Viking capital')
            check(owned_cities(save, 1), [(4, 22, b'Rome')], 'AI capital')
            slots, cities = struct.unpack_from('<HH', save, 58)
            start = unit_offset(save)
            capital = start + 32 * slots + 88
            rows = struct.iter_unpack('<hh2xBB24x', save[start:capital - 88])
            vikings = [(x, y, kind) for x, y, kind, owner in rows if owner == 3 and x >= 0]
            check(vikings, [] if turn < 10 else [(61, 31, 2)], 'Trondheim Warrior')
            check((cities, save[capital + 8]), (2, 3), 'second city belongs to Vikings')
            food, shields = struct.unpack_from('<hh', save, capital + 26)
            gold, = struct.unpack_from('<i', save, 2280 + 1428 * 3)
            check(struct.unpack_from('<i', save, 2280 + 1428)[0], 30 + turn, 'AI Roman gold')
            verify_viking_upkeep(turn, food, shields, gold)
        return

    if trial == 'founding':
        for name, turn, units, cities in [('production233', 6, 2, 1), ('movement233', 6, 2, 1),
                                          ('naming233', 6, 2, 2), ('expired233', 6, 1, 2), ('next233', 7, 1, 2)]:
            folder, entry = directory / name, manifest['founding'][name]
            exchange(folder, entry)
            sections = profile_sections(checker, folder / 'profile-rx.bin')
            g, mp = sections[1], sections[11]
            records = sections[3]['civilizations']
            check([(r['cityCount'], r['totalCitySize']) for r in records],
                  [(0, 0), (1, 1), (0, 0), (cities - 1, turn - 6)] + [(0, 0)] * 4, name)
            check((g['turn'], g['unitSlots'], g['citySlots']), (turn, units, cities), name)
            check((g['alive'], g['human'], mp['claimed']), (11, 8, 10), 'retained Roman claim')
            if name in ('movement233', 'next233'):
                save = archived_save(folder, entry['save'])
                compare_profile_records(sections, save)
                checkpoint(save, turn)
                check(struct.unpack_from('<HH', save, 58), (units, cities), 'saved extents')
                check(owned_cities(save, 3), [] if turn == 6 else [(61, 31, b'Trondheim')], 'Viking capital')
                start = unit_offset(save)
                rows = struct.iter_unpack('<hh2xBB24x', save[start:start + 32 * units])
                check([(x, y, kind) for x, y, kind, owner in rows if owner == 3 and x >= 0],
                      [(61, 31, 0)] if turn == 6 else [], 'Viking settler')
                log = frozen(folder / 'XDaemon.log', entry['log'])
                count = 2 if turn == 6 else 5
                check(re.findall(rb'internal receive buffer size = (\d+)', log)[-count:],
                      [b'32768'] * count, 'original profile sockets')
        return

    check([p['turn'] for p in manifest['profiles']], [4, 5], 'profile turns')
    for entry in manifest['profiles']:
        folder = directory / entry['folder']
        exchange(folder, entry)
        save = archived_save(directory / entry['saveFolder'], entry['save'])
        check(profile_masks(checker, folder / 'profile-rx.bin', save), (entry['turn'], 11, 8, 10, 0), 'no free seat')
        checkpoint(save, entry['turn'])
    folder = directory / 'profile229'
    log = frozen(folder / 'XDaemon.log', manifest['log'])
    check(re.findall(rb'internal receive buffer size = (\d+)', log)[-2:], [b'32768'] * 2, 'sockets')
    for name, message in [('profile', 'Game profile'), ('choices', 'No civilizations are available.')]:
        state = json.loads(frozen(folder / f'{name}.json', manifest[name]))
        check(state['message'], message, 'separate desktop attempt')


def recovery_rosters(wire, frames, early):
    lists, locks = [], []
    for frame in frames:
        start = frame['offset'] + 28
        if frame.get('kind') == 4:
            body = wire[start:start + 624]
            rows = active_profile_rows(body)
            lists.append(([(slot, connection, civ) for slot, connection, _, _, civ in rows],
                          struct.unpack_from('<ii', body, 592 + 2 * 4)))
        elif frame.get('kind') == 42:
            locks.append(struct.unpack_from('<I', wire, start)[0])
    host, spare = (0, 0, 1), (2, 1, -1)
    check(struct.unpack_from('<H', wire, 12)[0], 1 if early else 2, 'replacement connection')
    check(locks, [14, 10, 2] if early else [6], 'replacement claims')
    check(lists, [
        ([host, (1, 1, 2), spare], (1, 0)),
        ([host, (1, 1, 3), spare], (1, 1)),
        ([host, spare], (1, -1)),
    ] if early else [
        ([host, (1, 2, -1), spare], (1, -1)),
        ([host, (1, 2, 2), spare], (1, -1)),
    ], 'active rows and Babylonian/French mappings')


def verify_recovery(directory, manifest, checker):
    for name, ruler, turn, mask in [('early', 'Louis XIV', 5, 2), ('late', 'Hammurabi', 7, 6)]:
        entry = manifest[name]
        folder = directory / name
        desktop(folder, entry, checker)
        stream, = folder.glob('tcp-*-rx.bin')
        frames = json.loads(subprocess.check_output([checker, '--trace', stream]))['frames']
        recovery_rosters(stream.read_bytes(), frames, name == 'early')
        check(profile_masks(checker, stream), (4, 255, 6, 6, 248) if name == 'early'
              else (6, 255, 2, 2, 252), 'running join availability')
        play = json.loads((folder / 'join.json').read_bytes())['play']
        check((play['Ruler'], play['Turn'], play['CanAct']),
              (ruler, 6 if name == 'early' else 7, False), 'waiting client')
        data = archived_save(folder, entry['saveSha256'])
        check(struct.unpack_from('<hh', data, 28), (turn, -4020 + 20 * turn), 'host checkpoint')
        check(data[46:48], bytes([255, mask]), 'original roster after loss')
        verify_saved_claims(data, mask, 0, 0)
        check(owned_cities(data, 2), [(30, 30, b'Babylon')], 'recovered city')
        if name == 'late':
            start = unit_offset(data)
            units = struct.unpack_from('<H', data, 12 + 0x2e)[0]
            records = struct.iter_unpack('<hh2xBbB23x', data[start:start + 32 * units])
            check([(i, x, y, spent) for i, (x, y, kind, owner, spent) in enumerate(records)
                   if x >= 0 and kind == owner == 2],
                  [(2, 30, 30, 3), (9, 30, 28, 3)], 'original Babylonian warriors')
            tx, = folder.glob('tcp-*-tx.bin')
            wire = tx.read_bytes()
            check(struct.unpack_from('<i8x6i', wire, 1472 + 16), (90, 2, -1, 9, 0, 30, 28),
                  'second Warrior move')
            check(struct.unpack_from('<i8xi', wire, 2048 + 16), (162, 2), 'Babylonian end turn')
            babylon = 12 + 0x14a + 8 * 0xf2 + 2 * 0x594
            check(struct.unpack_from('<H20xB', data, babylon),
                  (struct.unpack_from('<H', wire, 851)[0], wire[885]), 'saved Babylonian flags and diplomacy')
            expected = [(30, 28), (30, 30)]
            check(sorted((u['Unit']['Position']['X'], u['Unit']['Position']['Y'])
                         for u in play['Units'] if u['Unit']['Type']['Value'] == 2),
                  expected, 'rejoined warriors')


def verify_rome(data, turn, human_mask):
    check(struct.unpack_from('<hh', data, 12 + 0x10), (turn, -4020 + 20 * turn), 'turn and year')
    check(struct.unpack_from('<BB', data, 12 + 0x22), (0xbf, human_mask), 'alive and human masks')
    check(owned_cities(data, 1), [(18, 40, b'Rome')], 'Roman city records')


def verify_campaign_events(data):
    # F06 §8. This fixture ends in two fixed records and exactly two strings.
    # Presence tokens need not match across processes.
    strings = b'Flood warning\0Scenario People 2\0'
    start = len(data) - len(strings) - 2 * 444 - 8
    check(start >= 0 and data[start:start + 8] == b'EVNT\x02\0\0\0', True, 'campaign event count')
    notice, award = start + 8, start + 8 + 444
    check(struct.unpack_from('<II', data, notice), (0x20, 0x2041), 'consumed launch text')
    check(struct.unpack_from('<II', data, award), (4, 0x2048), 'consumed JustOnce ChangeMoney')
    check(struct.unpack_from('<i', data, award + 44)[0], -1, 'every turn')
    check(struct.unpack_from('<ii', data, award + 376), (2, 17), 'recipient and amount')
    for record, field in [(notice, 56), (award, 372)]:
        check(struct.unpack_from('<I', data, record + field)[0] != 0, True, 'campaign string presence')
    check(data[award + 444:], strings, 'campaign string order')
    return start


def verify_spanish_transfer(directory, entry):
    trace = json.loads((directory / 'final.json').read_bytes())
    link, = trace['turnSignals']
    check([(s['kind'], s['direction']) for s in link['signals'] if s['kind'] in (14, 15, 16)],
          [(14, 'rx'), (16, 'tx'), (15, 'rx')], 'LAN transfer from original')
    naming, pending, named, third = [json.loads((directory / f'{step}.json').read_bytes())
                                     for step in ('turn1-naming', 'turn1-pending', 'turn1-named', 'third')]
    check(pending['message'], 'You are now hosting.', 'promotion')
    check(pending['command'], naming['command'], 'same pending command and interaction')
    check(named['command']['Correlation'], naming['command']['Correlation'], 'same founding command')
    check(named['command']['Interaction']['Spec']['Prompt'], 'City: river', 'city report')
    for state, turn, provisional in [(naming, 1, True), (pending, 1, True), (named, 1, False), (third, 3, False)]:
        play = state['play']
        check((play['Turn'], play['Ruler'], play['Civilization'], play['Observation']['Observer']['Value']),
              (turn, 'Isabella', 'Spanish', 4), 'Spanish seat')
        check([(u['Unit']['Token']['Value'], u['Unit']['Position']) for u in play['Units']],
              [(4, {'X': 44, 'Y': 18})] if provisional else [], 'Spanish founder')
        check([(c['Name'], c['Size']) for c in state['cities']['Records']],
              [('Madrid' if provisional else 'river', 1)], 'Spanish city')
        if provisional:
            check((state['founding'], state['visiblePrompt']), (True, 'Name the new city'), 'pending city')
    check((third['founding'], third['play']['CanAct']), (False, True), 'settled input after transfer')
    before, after = entry['saves']
    for digest, turn, humans, name in [(before, 1, 0x18, b'Madrid'), (after, 3, 0x10, b'river')]:
        data = archived_save(directory, digest)
        check(struct.unpack_from('<hh', data, 28), (turn, -4020 + 20 * turn), 'transfer date')
        check(data[46:48], bytes([255, humans]), 'transfer seats')
        check(owned_cities(data, 4), [(44, 18, name)], 'one Spanish city')
        units = struct.unpack_from('<H', data, 12 + 0x2e)[0]
        start = unit_offset(data)
        records = struct.iter_unpack('<hh2xBB24x', data[start:start + 32 * units])
        check([(x, y) for x, y, kind, owner in records if owner == 4 and kind == 0 and x >= 0],
              [(44, 18)] if turn == 1 else [], 'saved Spanish founder')


def campaign_path(directory, trace, direction='rx'):
    stream, = [r for r in trace['streams'] if r['file'].endswith(f'-{direction}.bin')]
    wire = (directory / stream['file']).read_bytes()
    # The three Rivers captures use different paths but agree on the two
    # identity sections. Compare only the original host's compressed join
    # across its two runs. The reverse direction has different globals/events.
    join, = [f for f in stream['trace']['frames'] if f.get('kind') == 9]
    check([(s['id'], s['computed']) for s in join['sections'] if s['id'] in (7, 2)],
          [(7, 2493007741), (2, 2262223362)], 'campaign leaders and civilization names')
    if direction == 'rx':
        start = join['offset'] + 12
        compressed = wire[start + 44:start + join['payload']]
        check(hashlib.sha256(compressed).hexdigest(),
              '4ce5f4d34a10547aecba32ddb5e9ca9033def1a16d5dcb05c0d24058f18ebd4a',
              'original Rivers join payload across directory choices')
    path, = [f for f in stream['trace']['frames'] if f.get('kind') == 6]
    offset = path['offset'] + 12
    packet = wire[offset:offset + 540]
    check(packet[16:32], b'\x01\0Network-1.NET\0', 'loaded NET')
    return packet[278:].split(b'\0')[0]


def campaign_word_record(encoded, size):
    """Independent N02 word expansion for the bounded differences in 220."""
    result = bytearray()
    pos = 0
    while pos < len(encoded):
        if len(encoded) - pos < 3:
            raise ValueError('short campaign token')
        code, = struct.unpack_from('<H', encoded, pos)
        pos += 2
        count = code & 0x7fff
        if code == 32767 or count > size - len(result):
            raise ValueError('invalid campaign token extent')
        if code < 32767:
            result.extend(encoded[pos:pos + 1] * count)
            pos += 1
        else:
            if pos + count > len(encoded):
                raise ValueError('short campaign literal')
            result.extend(encoded[pos:pos + count])
            pos += count
    check(len(result), size, 'campaign difference size')
    return result


def campaign_differences(wire, frames, sections):
    # The desktop replay already checked these offsets against the wire checker.
    for frame in frames:
        if frame.get('kind') not in (21, 92):
            continue
        pos = frame['offset'] + 12 + 44
        for change in frame['changes']:
            pos += 12
            data = wire[pos:pos + change['encoded']]
            pos += change['encoded']
            section = change['id']
            if section not in sections:
                continue
            size, offset = change['size'], change['offset']
            if change['codec'] == 'word':
                data = campaign_word_record(data, size)
            else:
                check(change['codec'], 'raw', 'campaign difference codec')
            check(len(data), size, 'campaign difference length')
            target = sections[section]
            if offset > len(target):
                raise ValueError(f'gap in campaign section {section}')
            target[offset:offset + size] = data


def campaign_save_sections(save):
    # F06 §2, five unit slots, no cities, two stored leaders. Omit wire padding.
    check(struct.unpack_from('<HH', save, 58), (5, 0), 'campaign entity extents')
    pos = 12 + 0x14a
    sections = {}

    def take(key, length):
        nonlocal pos
        sections[key] = save[pos:pos + length]
        pos += length

    take(2, 8 * 0xf2)
    take(3, 8 * 0x594)
    take(12, 14)
    _, _, area, _, _, cw, ch = struct.unpack('<7H', sections[12])
    for layer in range(15, 22):
        take(layer, area)
    take(22, 6 * area)
    take(13, cw * ch)
    take(14, cw * ch)
    take(4, 0x400)
    take(5, 5 * 32)
    pos += 63 + 4 + 2 * 48  # tribe cursors, map cursor and stored leaders
    take(8, 1200)
    pos += 106 + 80  # window layout and map views
    take(9, 100)
    take(10, 338)
    take(11, 1172)
    check(pos, verify_campaign_events(save), 'campaign suffix position')
    return sections


def verify_rivers_differences(directory, trace, source, guest, original, checker):
    rx, = [s for s in trace['streams'] if s['file'].endswith('-rx.bin')]
    tx, = [s for s in trace['streams'] if s['file'].endswith('-tx.bin')]
    incoming = (directory / rx['file']).read_bytes()
    frames = rx['trace']['frames']
    client = campaign_save_sections(guest)
    host = campaign_save_sections(original)
    sections = {key: bytearray() for key in client}
    profile = profile_sections(checker, directory / rx['file'])
    compare_profile_records(profile, source)

    def compare(saved, seat):
        for key, expected in saved.items():
            received = sections[key][:len(expected)]
            if key == 11:
                check((received[0x464], expected[0x464]), (0, seat), 'local resume seat')
                received[0x464] = seat
            check(received, expected, f'campaign section {key} for seat {seat}')

    # Before the guest submits, only the local name projection and resume seat differ.
    campaign_differences(incoming, (f for f in frames if f['offset'] < 56192), sections)
    for key in (2, 3):
        check(hashlib.sha256(sections[key]).hexdigest(), profile[key]['sha256'], 'profile vs initial differences')
    check(sum(a != b for a, b in zip(sections[2], client[2], strict=True)), 103, 'guest name bytes')
    compare({k: v for k, v in client.items() if k != 2}, 2)
    sent, = [f for f in tx['trace']['frames'] if f.get('kind') == 21]
    check(sent['offset'], 704, 'guest submission')
    campaign_differences((directory / tx['file']).read_bytes(), [sent], sections)
    check(sections[2], client[2], 'guest names on submission')
    spent = bytearray(client[5])
    check(spent[40], 0, 'guest movement before submission')
    spent[40] = 6
    check(sections[5][:160], spent, 'only guest movement spent')

    # Include the host's name corrections and stop before the transfer.
    campaign_differences(incoming, (f for f in frames if 56192 <= f['offset'] < 57088), sections)
    compare(host, 1)

    # N01 §12. A pre-quit claim change precedes the new resume seat.
    tail = [f for f in frames if f['offset'] >= 57088]
    check([f['kind'] for f in tail], [44, 106, 42, 21, 116, 14, 15, 21, 22, 4], 'departure order')
    campaign_differences(incoming, tail[:6], sections)
    check(struct.unpack_from('<B11xH', sections[11], 0x464), (0, 4), 'claim before ServerQuit')
    campaign_differences(incoming, tail[6:], sections)
    check(struct.unpack_from('<B11xH', sections[11], 0x464), (2, 4), 'resume after ServerQuit')
    check(sections[5][8:160:32], bytes([6, 6, 0, 0, 6]), 'spent movement before StartCivilization')


def verify_rivers(directory, entry, checker):
    trace = json.loads((directory / 'final.json').read_bytes())
    check(campaign_path(directory, trace), b'', 'no advertised scenario directory')
    stream, = [r for r in trace['streams'] if r['file'].endswith('-rx.bin')]
    units, = [f for f in stream['trace']['frames'] if f.get('kind') == 27]
    wire = (directory / stream['file']).read_bytes()
    check(wire[units['offset'] + 12 + 44 + 18], 0, 'original type zero Attack role')
    signals = trace['turnSignals'][0]['signals']
    check([(s['kind'], s['direction']) for s in signals if s['kind'] in (162, 14, 16, 15)],
          [(162, 'tx'), (14, 'rx'), (16, 'tx'), (15, 'rx')], 'campaign transfer')
    for name, turn, active in [('join', 2, False), ('second', 2, True), ('third', 3, False),
                               ('promoted', 3, True), ('fourth', 4, True)]:
        state = json.loads((directory / f'{name}.json').read_bytes())
        play = state['play']
        check((play['Ruler'], play['Civilization'], play['Gold'], play['Turn'], play['CanAct']),
              ('Scenario Leader 2', 'Scenario People 2', 67, turn, active), name)
        if name == 'promoted':
            check(state['message'], 'You are now hosting.', 'campaign promotion')
    # Record the observed disagreement, not a target for future game behavior.
    source, guest, original, promoted = entry['saves']
    verify_rivers_differences(directory, trace, archived_save(directory, source), archived_save(directory, guest),
                              archived_save(directory, original), checker)
    for digest, turn, humans, ruler in [(source, 2, 2, b'Leader'), (guest, 2, 6, b'Caesar'),
                                        (original, 3, 6, b'Leader'), (promoted, 4, 4, b'Xerxes')]:
        data = archived_save(directory, digest)
        verify_campaign_events(data)
        check(struct.unpack_from('<hh', data, 28), (turn, 99 + 5 * turn), 'campaign calendar')
        check(data[46:48], bytes([7, humans]), 'campaign seats')
        check(data[586:610].split(b'\0')[0], ruler, 'seat one observation')
        # Frozen 220 observations only. A later restart may select another tribe.
        first = 12 + 0x14a + 8 * 0xf2 + 0x594
        check(struct.unpack_from('<ih', data, first + 2),
              (0, 18) if digest == promoted else (50, 0), 'seat one treasury and tribe')
        start = unit_offset(data)
        count, = struct.unpack_from('<H', data, 58)
        rows = struct.iter_unpack('<hh2xBB24x', data[start:start + 32 * count])
        check([(x, y, kind) for x, y, kind, seat in rows if seat == 1 and x >= 0],
              [(26, 10, 0)] if digest == promoted else [(53, 29, 0)] * 2, 'seat one active units')
        check(struct.unpack_from('<i', data, 12 + 0x14a + 8 * 0xf2 + 2 * 0x594 + 2)[0],
              67, 'campaign award across transfer')


def verify_client_checkpoint(data, name):
    # Frozen original observations. V01 need not select the same replacement on another run.
    turn, tribe, x, spent = {
        'source': (2, 0, 24, 0), 'loaded': (2, 0, 24, 0), 'east': (2, 0, 26, 3),
        'third': (3, 8, 26, 0), 'fourth': (4, 0, 26, 0), 'returned': (7, 0, 26, 6)
    }[name]
    end = verify_campaign_events(data)
    check(struct.unpack_from('<hh', data, 28), (turn, 99 + 5 * turn), 'campaign date')
    mask = 6 if name in ('source', 'returned') else 4
    check(tuple(data[46:48]), (7, mask), 'campaign seats')
    # The event suffix checked above immediately follows this fixture's multiplayer block.
    verify_saved_claims(data[:end], mask, 0, 0)
    names = [data[i:i + 24].split(b'\0')[0] for i in (586, 610, 828, 852)]
    check(names, [b'Leader', f'tribes {tribe}'.encode(), b'Scenario Leader 2', b'Scenario People 2'],
          'campaign ruler and people')
    civs = 12 + 0x14a + 8 * 0xf2
    check(struct.unpack_from('<ih', data, civs + 0x594 + 2), (50 if turn == 2 else 0, tribe), 'seat one')
    check(struct.unpack_from('<ih', data, civs + 2 * 0x594 + 2), (67, 1), 'custom seat')
    count, cities = struct.unpack_from('<HH', data, 58)
    check(cities, 0, 'campaign cities')
    start = unit_offset(data)
    rows = list(struct.iter_unpack('<hh2xBBB23x', data[start:start + 32 * count]))
    if name in ('fourth', 'returned'):
        check(rows[0], (45, 19, 0, 1, 6 if name == 'fourth' else 0), 'seat one movement')
    check([(slot, row) for slot, row in enumerate(rows) if row[3] == 2 and row[0] >= 0],
          [(1, (x, 10, 0, 2, spent))], 'seat two eastward move')
    first = {2: [(53, 29, 0)] * 2, 3: [(16, 32, 0), (16, 28, 15)], 4: [(45, 19, 0)], 7: [(45, 19, 0)]}
    check([(ux, uy, kind) for ux, uy, kind, owner, _ in rows if owner == 1 and ux >= 0],
          first[turn], 'seat one units')


def verify_client_campaign(directory, validation, checker):
    entry = json.loads((validation / 'm6-windows-client-save-2026-12-22.json').read_bytes())
    prior = json.loads((validation / 'm6-windows-campaign-2026-12-22.json').read_bytes())
    desktop(directory / 'wire', entry, checker)
    trace = json.loads((directory / 'wire/final.json').read_bytes())
    timeline, = trace['timelines']
    check([event['elapsedMs'] for event in timeline['events']], [0, 4, 8, 70494], 'direct join timing')
    for filename in ('timeout.json', 'XDaemon.log', 'campaign.txt', 'RULES.TXT', 'EVENTS.TXT'):
        digest = entry[filename] if filename in entry else prior[Path(filename).stem.lower()]
        check(hashlib.sha256((directory / filename).read_bytes()).hexdigest(), digest, filename)
    check(json.loads((directory / 'timeout.json').read_bytes())['message'],
          'Connection ID received. Still waiting for a server answer after 60 seconds.', 'guest timeout')
    log = (directory / 'XDaemon.log').read_bytes()
    check(accepted_socket(log.rsplit(b'XDaemon reset on,', 1)[-1]), (2392, 65536), 'original accepted socket')
    for name in ('source', 'loaded', 'east', 'third', 'fourth'):
        verify_client_checkpoint(archived_save(directory, entry['saves'][name]), name)


def verify_campaign_save(data, installed, handoff, after_ai=False, settle=False):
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


def verify_task_state(state, phase):
    play = state['play']
    check((play['Observation']['Observer']['Value'], play['Ruler'], play['Civilization'],
           play['Gold'], play['Units'][0]['Unit']['Position']),
          (2, 'Scenario Leader 2', 'Scenario People 2', 67, {'X': 24, 'Y': 10}), phase)
    turn, rounds, can_act, status = {
        'ready': (2, 0, True, 'Ready'),
        'paused': (3, 1, False, 'Paused'),
        'departure': (3, 1, False, 'Paused'),
        'promoted': (3, 1, True, 'Paused'),
        'submitted': (4, 2, False, 'Running'),
        'completed': (4, 2, True, 'Completed'),
        'stopped': (2, 1, False, 'Stopped'),
    }[phase]
    stopped = status == 'Stopped'
    check((play['Turn'], play['CompletedRounds'], play['CanAct'], play['Stopped']),
          (turn, rounds, can_act, stopped), phase)
    detail = 'network-steps.lua' + (f' ({rounds} submitted)' if rounds else '')
    active = status in ('Paused', 'Running')
    check(state['automation'], dict(Status=status, Paused=status == 'Paused',
                                    Detail='Network session ended' if stopped else detail,
                                    CanStart=not active and not stopped, CanPause=active, CanCancel=active), phase)
    if phase in ('departure', 'promoted'):
        check(state['message'], 'You are now hosting.', phase)
    if stopped:
        check(state['message'], 'Lost connection to the host.', phase)


def verify_installed_task_input(original, installed):
    # 220 kind 6. Substitute the directory up to and including its NUL.
    # Even the bytes after the new terminator must remain as recorded.
    frame = 1152
    check(struct.unpack_from('<II', original, frame + 16), (6, 540), 'recorded ServerPath')
    start = frame + 12 + 278
    check(original[start], 0, 'empty recorded directory')
    path = b'\\SCENARIO\\Rivers\0'
    check(installed, original[:start] + path + original[start + len(path):], 'only installed directory changed')


def verify_installed_submission(wire, report, save):
    client = campaign_save_sections(save)
    sections = {2: bytearray(), 5: bytearray()}
    rx, = (row for row in report['streams'] if row['file'].endswith('-rx.bin'))
    tx, = (row for row in report['streams'] if row['file'].endswith('-tx.bin'))
    initial = (f for f in rx['trace']['frames'] if f['offset'] < 56192)
    campaign_differences((wire / rx['file']).read_bytes(), initial, sections)
    check(sections[5][:160], client[5], 'installed units before submission')
    sent, = (f for f in tx['trace']['frames'] if f.get('kind') == 21)
    check([(c['id'], c['offset'], c['size']) for c in sent['changes']],
          [(2, 1212, 20), (2, 1452, 20), (2, 1696, 20), (5, 40, 4)], 'installed submission')
    campaign_differences((wire / tx['file']).read_bytes(), [sent], sections)
    check(sections[2], client[2], 'installed names on submission')
    spent = bytearray(client[5])
    check(spent[40], 0, 'installed movement before submission')
    spent[40] = 6
    check(sections[5][:160], spent, 'only installed guest movement spent')


def verify_campaign_restart(data, source, turn, tribe, x, y):
    events = campaign_event_content(data)
    check(events, campaign_event_content(source), 'consumed events after restart')
    verify_saved_claims(data[:-len(events)], 4, 0, 0)
    check(struct.unpack_from('<hh', data, 28), (turn, 99 + 5 * turn), 'restart date')
    check(data[46:48], bytes([7, 4]), 'restart seats')
    check(struct.unpack_from('<HH', data, 58), (4, 0), 'restart unit and city extents')
    civs = 342 + 8 * 0xf2
    check(data[826:civs], source[826:civs], 'human and inactive leaders')
    check(data[610:634].split(b'\0')[0], f'tribes {tribe}'.encode(), 'replacement name')
    check(struct.unpack_from('<ih', data, civs + 0x594 + 2), (0, tribe), 'replacement treasury and tribe')
    check(struct.unpack_from('<ih', data, civs + 2 * 0x594 + 2), (67, 1), 'human treasury and tribe')
    start = unit_offset(data)
    check(struct.unpack_from('<hh2xBBB', data, start), (x, y, 0, 1, 6), 'replacement unit')
    check(struct.unpack_from('<hh2xBBB', data, start + 32), (24, 10, 0, 2, 0), 'human unit')
    for slot in (2, 3):
        check(struct.unpack_from('<h', data, start + 32 * slot)[0] < 0, True, 'unused unit')


def verify_rivers_host(directory, validation, checker, *, roster=False):
    manifest = json.loads((validation / 'm6-windows-campaign-task-2026-12-22.json').read_bytes())
    entry = manifest['rivers279' if roster else 'rivers277']
    if roster:
        check(entry['tx.bin'], manifest['return278']['tx'], 'unsaved client recording')
    else:
        entry['tx.bin'] = manifest['installed270']['connections'][0]['tx']['sha256']

    def read(name):
        data = (directory / name).read_bytes()
        check(hashlib.sha256(data).hexdigest(), entry[name], name)
        return data

    def trace(name):
        path = directory / name
        report = json.loads(subprocess.check_output([checker, path]))
        check(report['byteEqual'] and report['oneByteAndCoalesced'], True, name)
        return json.loads(subprocess.check_output([checker, '--state-trace', path]))['frames']

    rx, tx = read('rx.bin'), read('tx.bin')
    incoming, outgoing = trace('rx.bin'), trace('tx.bin')
    check(len(incoming), 96 if roster else 93, 'original frame count')
    check([f['kind'] for f in outgoing], [47, 18, 48, 46, 43, 44, 21, 162, 43, 43, 16], 'recorded client')
    tail = [14, 15, 21, 22, 4] if roster else [14, 15]
    check([f['kind'] for f in incoming[-len(tail):]], tail, 'original transfer')
    if roster:
        check(active_profile_rows(rx[incoming[-1]['offset'] + 28:]), [(0, 0, b'Player', 1, 2)], 'successor')
    epoch = read('XDaemon.log').split(b'XDaemon reset on')[-2]
    check(re.findall(rb'internal receive buffer size = (\d+)', epoch), [b'32768'] * 2, 'original sockets')
    check(b'Sockets unloaded successfully' in epoch, True, 'host shutdown')

    class Recording:
        def __init__(self):
            self.input = io.BytesIO(rx)
            self.output = io.BytesIO()

        def settimeout(self, seconds):
            pass

        def recv(self, size):
            return self.input.read(min(size, 7))

        def sendall(self, data):
            self.output.write(data)

    peer = Recording()
    steps = io.StringIO()
    replay_rivers_client.exchange(peer, tx, io.BytesIO(), io.BytesIO(), steps, through_roster=roster)
    check(peer.output.getvalue(), tx, 'fragmented replay')
    check(steps.getvalue().splitlines(), read('steps.txt').decode().splitlines(), 'reply boundaries')

    sections = {2: bytearray(), 5: bytearray()}
    boundary = next(i for i, f in enumerate(incoming) if f['offset'] == 56256)
    campaign_differences(rx, incoming[:boundary], sections)
    names = [sections[2][i * 242 + 2:i * 242 + 26].split(b'\0')[0] for i in (5, 6, 7)]
    check(names, [f'Scenario Leader {i}'.encode() for i in (5, 6, 7)], 'initial inactive names')
    check(sections[5][40], 0, 'initial movement')
    campaign_differences(tx, outgoing, sections)
    check(sections[5][40], 6, 'submitted movement')
    submitted = bytes(sections[2])
    campaign_differences(rx, incoming[boundary:-3] if roster else incoming[boundary:], sections)
    if roster:
        check([submitted[i * 242 + 2:i * 242 + 26].split(b'\0')[0] for i in (5, 6, 7)], names, 'unchanged guest names')
        check([sections[2][i * 242 + 2:i * 242 + 9] for i in (5, 6, 7)], [b'Leader\0'] * 3, 'host leader changes')
    else:
        check(sections[2], submitted, 'no subsequent leader correction')
    source = read('Network-1.NET')
    verify_campaign_events(source)
    for name in (('Le_Auto.NET',) if roster else ('Le_Auto.NET', 'le_a114.net')):
        save = read(name)
        records = campaign_save_sections(save)
        check(records[2], sections[2], 'original saved names')
        check(records[5], sections[5][:160], 'five original unit slots')
        check(struct.unpack_from('<hh', save, 28), (3, 114), 'original date')
        check(save[46:48], bytes([7, 6]), 'two human players')
        check(struct.unpack_from('<i', save, 2280 + 1428 * 2)[0], 67, 'single campaign award')


def verify_rivers_returns(root, validation, checker):
    manifest = json.loads((validation / 'm6-windows-campaign-task-2026-12-22.json').read_bytes())
    guest = root / 'Sandbox-AB/Results/rivers279'
    verify_rivers_host(guest, validation, checker, roster=True)
    # Both desktops emitted the same eleven messages, including exactly one
    # end-turn and one transfer acknowledgement. Only 280 became the host.
    for name, original in [('return278', 'rivers277'), ('return280', 'rivers279')]:
        folder = root / name
        # The promoted desktop also recorded incoming connections in 281–282.
        rx, = (p for p in (folder / 'wire').glob('tcp-*-rx.bin')
               if hashlib.sha256(p.read_bytes()).hexdigest() == manifest[original]['rx.bin'])
        tx = rx.with_name(rx.name.removesuffix('rx.bin') + 'tx.bin')
        check(tx.read_bytes(), (guest / 'tx.bin').read_bytes(), 'exact unsaved replies')
        frames = json.loads(subprocess.check_output([checker, '--state-trace', tx]))['frames']
        change, = [frame for frame in frames if frame['kind'] == 21]
        check([(c['id'], c['offset'], c['size']) for c in change['changes']], [(5, 40, 4)], 'movement only')
        states = []
        for index, digest in enumerate(manifest[name]['states'], 1):
            data = (folder / 'phases' / f'{index:03}.json').read_bytes()
            check(hashlib.sha256(data).hexdigest(), digest, f'{name} observation {index}')
            states.append(json.loads(data))
        verify_task_state(states[0], 'ready')
        check(states[4]['visiblePrompt'], 'Leader Leader has left the game. The computer will play the tribes 0.',
              'departure before second submission')
        promoted = name == 'return280'
        check(len(states), 11 if promoted else 7, 'sampled phases')
        for index, state in enumerate(states[1:-1], 2):
            play = state['play']
            count = 0 if index == 2 else 1 if index < 8 else 2
            turn = 2 if index < 4 else 3 if index < 9 else 4
            check((play['Turn'], play['CompletedRounds'], play['Stopped']), (turn, count, False), 'task progress')
            check((state['automation']['Status'], state['automation']['Detail']),
                  ('Running', f'network-steps.lua ({count} submitted)'), 'unpaused script')
            if index >= 5:
                check(state['message'], 'You are now hosting.' if promoted else 'Waiting for the new host…',
                      'transfer authority')
        if promoted:
            verify_task_state(states[-1], 'completed')
            check(states[-1]['message'], 'You are now hosting.', 'successor')
            save = archived_save(folder / 'store/scenarios/Rivers', manifest[name]['save'])
            verify_campaign_save(save, installed=True, handoff=True, after_ai=True)
            check(campaign_event_content(save), campaign_event_content((guest / 'Le_Auto.NET').read_bytes()),
                  'consumed campaign events through promotion')
        else:
            end = states[-1]
            check((end['play']['Stopped'], end['play']['CanAct'], end['play']['CompletedRounds'],
                   end['automation']['Status'], end['message']),
                  (True, False, 1, 'Stopped', 'Host transfer failed.'), 'incomplete transfer')


def verify_successor_advertisement(body, game_name=b'Titan'):
    # N02 Appendix A. A game can retain its name when its host changes.
    check(len(body), 292, 'ServerAnswer extent')
    game, host = struct.unpack_from('<32s32s', body, 0x70)
    check((game.split(b'\0')[0], host.split(b'\0')[0]), (game_name, b'Player'), 'game and successor')
    check(body[0xbc:0x10c].split(b'\0')[0], b'Authored campaign', 'scenario name')
    check(struct.unpack_from('<5h', body, 0x118), (4, 80, 50, 0, 3), 'running scenario')


def verify_successor_selection(root, validation, checker):
    manifest = json.loads((validation / 'm6-windows-campaign-task-2026-12-22.json').read_bytes())
    expected = manifest['successor281']
    host = root / 'return280'
    save = archived_save(host / 'store/scenarios/Rivers', manifest['return280']['save'])
    client = (root / 'Sandbox-AB/Results/client281/client.bin').read_bytes()
    check(hashlib.sha256(client).hexdigest(), expected['client'], 'original registration and selection')
    check((root / 'seat282/client.bin').read_bytes(), client, 'unchanged original input')
    for label, folder, request, kinds in [
            ('profile', 'profile281', 'profile-tx.bin', [47, 18, 50]),
            ('response', 'seat282', 'client.bin', [47, 18, 48])]:
        tx, = (p for p in (host / 'wire').glob('tcp-*-tx.bin')
               if hashlib.sha256(p.read_bytes()).hexdigest() == expected[label])
        rx = tx.with_name(tx.name.removesuffix('tx.bin') + 'rx.bin')
        check(rx.read_bytes(), (root / folder / request).read_bytes(), 'host received exact request')
        incoming = json.loads(subprocess.check_output([checker, '--trace', rx]))['frames']
        check([f['kind'] for f in incoming], kinds, 'client messages')
        data = tx.read_bytes()
        frames = json.loads(subprocess.check_output([checker, '--trace', tx]))['frames']
        tail = [38, 42] if label == 'response' else []
        check([f.get('kind') for f in frames], [None, 40, 4, 6, 9, 19] + tail, 'host messages')
        check(active_profile_rows(data[frames[2]['offset'] + 28:]),
              [(0, 0, b'Player', 1, 2), (1, 1, b'M6Profile', 0, -1)], 'running roster')
        start = frames[5]['offset'] + 28
        verify_successor_advertisement(data[start:start + 292], b'rTitan')
        if label == 'profile':
            check((root / folder / 'profile-rx.bin').read_bytes(), data, 'recorded profile')
            check((root / 'Sandbox-AB/Input/client281/profile-rx.bin').read_bytes(), data, 'guest input')
            check(profile_masks(checker, tx, save), (4, 7, 4, 4, 2), 'only seat one available')
        else:
            check(struct.unpack_from('<ii', client, incoming[-1]['offset'] + 28), (0, 1), 'lock seat one')
            check((root / folder / 'reply.bin').read_bytes(), data[:7168], 'second profile')
            check((root / folder / 'next.bin').read_bytes(), data[7168:7232], 'received acceptance')
            check(struct.unpack_from('<i', data, frames[-1]['offset'] + 28), (6,), 'both seats locked')


def verify_rivers_pool(pool, save):
    # F02/F06. The two 452-byte nodes precede both strings in this desktop
    # image. References are one-based pool offsets, unlike NET presence tokens.
    content = campaign_event_content(save)
    check(len(pool), 50000, 'event pool size')
    check(struct.unpack_from('<II', pool, 444), (453, 0), 'notice links')
    check(struct.unpack_from('<II', pool, 896), (0, 1), 'award links')
    for start, field, reference in [(0, 56, 905), (452, 372, 919)]:
        check(struct.unpack_from('<I', pool, start + field), (reference,), 'scenario string offset')
        node = bytearray(pool[start:start + 444])
        node[field:field + 4] = bytes(4)
        pos = 8 if start == 0 else 452
        check(node, content[pos:pos + 444], 'consumed scenario event')
    check(pool[904:936], content[896:], 'scenario strings')


def verify_rivers_admission(root, validation, checker):
    manifest = json.loads((validation / 'm6-windows-campaign-task-2026-12-22.json').read_bytes())
    expected = manifest['admission285']
    host = root / 'return280'
    save = archived_save(host / 'store/scenarios/Rivers', manifest['return280']['save'])
    guest = root / 'Sandbox-AB'

    def recording(path, label, kinds):
        data = path.read_bytes()
        check(hashlib.sha256(data).hexdigest(), expected[label], label)
        trace = json.loads(subprocess.check_output([checker, '--state-trace', path]))['frames']
        check([f.get('kind') for f in trace], kinds, label)
        return data, trace

    acceptance = (guest / 'Input/client283/response.bin').read_bytes()
    check(hashlib.sha256(acceptance).hexdigest(), manifest['successor281']['response'], '282 response')
    steps = [47, 18, 48, 46]
    player, _ = recording(guest / 'Results/client283/original.bin', 'player', steps)
    check(struct.unpack_from('<4i', player, 284), (1, 16, 0, 0), 'original PlayerInfo')
    check((root / 'seat284/original.bin').read_bytes(), player, 'desktop replay input')
    world, frames = recording(root / 'seat284/rx.bin', 'world', [
        None, 40, 4, 6, 9, 19, 38, 42, 101, 51, 4, 21, 21, 10, 7, 37,
        23, 24, 25, 26, 27, 28, 29, 30, 33, 34, 35, 36, 40, 22, 156, 102])
    tx, = (p for p in (host / 'wire').glob('tcp-*-tx.bin') if p.read_bytes() == world)
    check(tx.with_name(tx.name.removesuffix('tx.bin') + 'rx.bin').read_bytes(), player, 'host received PlayerInfo')
    check([i for i, (a, b) in enumerate(zip(world, acceptance)) if a != b],
          [f['offset'] + 24 for f in frames[1:8]], 'only sequence bytes changed through LockData')
    check(active_profile_rows(world[frames[10]['offset'] + 28:]),
          [(0, 0, b'Player', 1, 2), (1, 1, b'M6Profile', 0, 1)], 'admitted roster')
    check(profile_masks(checker, tx, save), (4, 7, 4, 4, 2), 'profile before admission')

    sections = rivers_world_sections(world, frames[14])
    check(sections[1][:330], save[12:342], 'saved globals')
    check(sections[2], save[342:2278], 'saved leaders')
    check(sections[3], save[2278:13702], 'saved civilizations')
    units = unit_offset(save)
    check(sections[5], save[units:units + 128], 'four saved unit slots')
    events = verify_campaign_events(save)
    multiplayer = bytearray(save[events - 1172:events])
    check((multiplayer[1124], multiplayer[1136]), (2, 4), 'saved resume and claims')
    multiplayer[1124], multiplayer[1136] = 0, 6
    check(sections[11], multiplayer, 'resume cleared and both seats locked')
    verify_rivers_pool(sections[23], save)
    check((guest / 'Input/client285/response.bin').read_bytes(), world, 'guest world input')
    recording(guest / 'Results/client285/renamed.bin', 'cancel', [47, 18, 50])
    joined, _ = recording(guest / 'Results/client285/original.bin', 'join', steps + [43, 43])
    check(joined[284:576], player[284:], 'same PlayerInfo body and padding')


def rivers_world_sections(world, full):
    check(full['kind'], 7, 'full Rivers world')
    start = full['offset'] + 56
    raw = campaign_word_record(world[start:start + full['payload'] - 44], 95684)
    sections = {}
    pos = 0
    for index in range(24):
        size, _, key = struct.unpack_from('<3I', raw, pos)
        check(key, index, 'full section order')
        sections[key] = raw[pos + 20:pos + 20 + size]
        pos += 20 + size
    check(pos, len(raw), 'full image extent')
    return sections


def verify_rivers_first_input(sections, save):
    check(struct.unpack_from('<hh', save, 28), (5, 124), 'first playable date')
    check(save[46:48], bytes([7, 6]), 'original human seats')
    check(struct.unpack_from('<HH', save, 58), (4, 0), 'original slots')
    check(sections[1][16:20], save[28:32], 'published date')
    check(sections[1][34:36], save[46:48], 'published seats')
    check(sections[2], save[342:2278], 'original leaders')
    check(sections[3], save[2278:13702], 'original civilizations')
    check(struct.unpack_from('<ih', sections[3], 1428 + 2), (0, 14), 'returning tribe')
    check(struct.unpack_from('<ih', sections[3], 2856 + 2), (67, 1), 'successor treasury and tribe')
    units = unit_offset(save)
    check(sections[5], save[units:units + 128], 'original units before movement')
    check(struct.unpack_from('<hh3xBB', sections[5]), (5, 13, 1, 0), 'fresh unit at origin')
    events = verify_campaign_events(save)
    saved = save[events - 1172:events]
    check([(i, a, b) for i, (a, b) in enumerate(zip(sections[11], saved)) if a != b],
          [(1124, 0, 1)], 'original resume seat')
    verify_rivers_pool(sections[23], save)


def verify_rivers_first_turn(root, validation, checker):
    manifest = json.loads((validation / 'm6-windows-campaign-task-2026-12-22.json').read_bytes())
    expected = manifest['firstTurn287']
    folder = root / 'seat286'
    sandbox = root / 'Sandbox-AB'
    guest = sandbox / 'Results/client287'

    def read(path, label):
        data = path.read_bytes()
        check(hashlib.sha256(data).hexdigest(), expected[label], label)
        return data

    for label, turn, year, rounds, can_act in [('before', 4, 119, 2, True), ('after', 5, 124, 3, False)]:
        state = json.loads(read(folder / (label + '.json'), label))
        play = state['play']
        check((play['Turn'], play['Year'], play['CompletedRounds'], play['CanAct'], play['Gold']),
              (turn, year, rounds, can_act, 67), label)
        check((play['Stopped'], state['automation']['Status'], state['automation']['Detail']),
              (False, 'Completed', 'network-steps.lua (2 submitted)'), 'no further scripted submission')

    world = read(folder / 'rx.bin', 'host')
    wire = root / 'return280/wire'
    tx, = (p for p in wire.glob('tcp-*-tx.bin') if p.read_bytes() == world)
    request = (sandbox / 'Results/client285/original.bin').read_bytes()
    check(hashlib.sha256(request).hexdigest(), manifest['admission285']['join'], '285 client')
    check((folder / 'tx.bin').read_bytes(), request, 'all recorded requests')
    check(tx.with_name(tx.name.removesuffix('tx.bin') + 'rx.bin').read_bytes(), request, 'desktop received requests')
    check((sandbox / 'Input/client287/response.bin').read_bytes(), world, 'unmodified successor recording')
    frames = json.loads(subprocess.check_output([checker, '--state-trace', tx]))['frames']
    check([f.get('kind') for f in frames], [
        None, 40, 4, 6, 9, 19, 38, 42, 101, 51, 4, 10, 7, 37, 23, 24, 25, 26, 27, 28, 29, 30, 33, 34,
        35, 36, 40, 22, 156, 102, 44, 21, 21, 105, 21, 105, 22, 106, 44, 43], 'successor through heartbeat')
    check([struct.unpack_from('<i', world, f['offset'] + 28)[0] for f in frames if f.get('kind') == 105],
          [0, 1], 'barbarians then returning player')
    sections = rivers_world_sections(world, frames[12])
    campaign_differences(world, frames[13:], sections)
    player = read(guest / 'original.bin', 'client')
    replies = json.loads(subprocess.check_output([checker, '--state-trace', guest / 'original.bin']))['frames']
    check([f['kind'] for f in replies], [47, 18, 48, 46, 43, 44, 43, 92, 21, 21, 92, 90] +
          [114] * 6 + [21, 117, 162], 'original input through timeout')
    campaign_differences(player, replies[:9], sections)
    verify_rivers_first_input(sections, read(guest / 'Le_Auto.NET', 'save'))
    campaign_differences(player, replies[9:11], sections)
    check(struct.unpack_from('<hh3xBB', sections[5]), (5, 13, 1, 3), 'spent movement before host relocation')
    check(struct.unpack_from('<6i', player, replies[11]['offset'] + 28), (1, -1, 0, 0, 7, 13), 'one east request')
    log = read(guest / 'XDaemon.log', 'log').split(b'XDaemon reset on')[-2]
    check(b'internal receive buffer size = 32768' in log and b'FD_CONNECT on socket 3936, errors = 0' in log,
          True, 'guest connection')


def verify_rivers_move(root, validation, checker):
    manifest = json.loads((validation / 'm6-windows-campaign-task-2026-12-22.json').read_bytes())
    for name, digest in manifest['move290'].items():
        check(hashlib.sha256((root / name).read_bytes()).hexdigest(), digest, name)

    host = root / 'seat288'
    sandbox = root / 'Sandbox-AB'
    guest = sandbox / 'Results/client290'

    def trace(path):
        return path.read_bytes(), json.loads(subprocess.check_output([checker, '--state-trace', path]))['frames']

    world, frames = trace(host / 'rx.bin')
    request, sent = trace(host / 'tx.bin')
    earlier = (sandbox / 'Results/client287/original.bin').read_bytes()
    check(hashlib.sha256(earlier).hexdigest(), manifest['firstTurn287']['client'], '287 client')
    check(request, earlier[:2048], 'through first move only')
    tx, = (p for p in (root / 'return280/wire').glob('tcp-*-tx.bin') if p.read_bytes() == world)
    check(tx.with_name(tx.name.removesuffix('tx.bin') + 'rx.bin').read_bytes(), request, 'desktop input')
    for run in (289, 290):
        check((sandbox / f'Input/client{run}/response.bin').read_bytes(), world, 'same recorded host')
    check([f.get('kind') for f in frames], [
        None, 19, 4, 40, 6, 9, 42, 38, 42, 40, 4, 10, 7, 37, 22, 40, 51, 23, 24, 25, 26, 27, 28, 29, 30,
        33, 34, 35, 36, 156, 44, 21, 105, 21, 21, 105, 21, 105, 22, 43, 44, 92, 91], 'reload and one reply')
    check([(c['id'], c['offset'], c['size']) for c in frames[-2]['changes']],
          [(5, 0, 4), (11, 308, 4), (22, 3132, 12)], 'stack update')
    player, replies = trace(guest / 'original.bin')
    prefix = [47, 18, 48, 46, 43, 44, 92, 21, 21, 92, 90] + [114] * 6
    _, failed = trace(sandbox / 'Results/client289/original.bin')
    check([f['kind'] for f in failed], prefix + [21, 117, 162], 'missing second heartbeat control')
    check([f['kind'] for f in replies], prefix + [89, 21, 117, 21, 21, 117, 21, 162], 'original through skip')
    for wire, inputs in [(request, sent), (player, replies[:11])]:
        move, = (f for f in inputs if f['kind'] == 90)
        check(struct.unpack_from('<6i', wire, move['offset'] + 28), (1, -1, 0, 0, 7, 13), 'east once')
        sections = rivers_world_sections(world, frames[12])
        campaign_differences(world, frames[13:-2], sections)
        if wire == player:
            campaign_differences(wire, inputs[:8], sections)
            verify_rivers_first_input(sections, (guest / 'Le_Auto.NET').read_bytes())
            inputs = inputs[8:]
        campaign_differences(wire, inputs, sections)
        check(struct.unpack_from('<hh3xBB', sections[5]), (5, 13, 1, 3), 'spent before relocation')
        campaign_differences(world, frames[-2:], sections)
        check(struct.unpack_from('<hh3xBB', sections[5]), (7, 13, 1, 3), 'host relocation')
        if wire == player:
            campaign_differences(player, replies[11:19], sections)
            save = (guest / 'le_a124.net').read_bytes()
            start = unit_offset(save)
            check(sections[5], save[start:start + 128], 'all original unit records after move')
            verify_rivers_pool(sections[23], save)
    after = (host / 'after.net').read_bytes()
    check(struct.unpack_from('<hh3xBB', after, unit_offset(after)), (7, 13, 1, 6), 'after disconnect')
    check((save[46:48], after[46:48]), (bytes([7, 6]), bytes([7, 4])), 'distinct human masks')
    check(campaign_event_content(save), campaign_event_content(after), 'scenario events')


def rivers_dispatch(sections, wire, batches):
    # N02 chooses priority before ordinary among messages already queued.
    # This models two arrival schedules. The captures do not log dequeue times.
    for batch in batches:
        ordered = sorted(batch, key=lambda frame: not 42 <= frame['kind'] <= 102)
        campaign_differences(wire, ordered, sections)


def verify_rivers_returned_turn(root, validation, checker):
    manifest = json.loads((validation / 'm6-windows-campaign-task-2026-12-22.json').read_bytes())
    client = root / 'Sandbox-AB/Results/client290/original.bin'
    request = client.read_bytes()
    check(hashlib.sha256(request).hexdigest(), manifest['move290']['Sandbox-AB/Results/client290/original.bin'],
          '290 complete input')
    sent = json.loads(subprocess.check_output([checker, '--state-trace', client]))['frames']
    check([f['offset'] for f in (sent[6], sent[9], sent[12], sent[-1])], [704, 1728, 1984, 3200], 'write cuts')
    check([f['kind'] for f in sent[6:11]], [92, 21, 21, 92, 90], 'overlapping recovery and movement')
    check([f['kind'] for f in sent].count(162), 1, 'one finish')
    check(struct.unpack_from('<i', request, sent[-1]['offset'] + 28), (1,), 'seat one finish')
    streams = []
    for run in (291, 292):
        folder = root / f'seat{run}'
        world = (folder / 'rx.bin').read_bytes()
        save = (folder / 'returned.net').read_bytes()
        hashes = manifest['returnedTurn'][str(run)]
        check([hashlib.sha256(data).hexdigest() for data in (world, save)], hashes, 'response and save')
        check((folder / 'tx.bin').read_bytes(), request, 'whole guest stream')
        tx, = (p for p in (root / 'return280/wire').glob('tcp-*-tx.bin') if p.read_bytes() == world)
        check(tx.with_name(tx.name.removesuffix('tx.bin') + 'rx.bin').read_bytes(), request, 'desktop received')
        frames = json.loads(subprocess.check_output([checker, '--state-trace', tx]))['frames'][:47]
        check([f.get('kind') for f in frames[39:]], [43, 92, 91, 21, 21, 21, 105, 21], 'one relocation and return')
        check([struct.unpack_from('<i', world, f['offset'] + 28)[0] for f in frames if f.get('kind') == 105],
              [2, 0, 1, 2], 'seat order')
        streams.append(world[:39616])
        sections = rivers_world_sections(world, frames[12])
        campaign_differences(world, frames[13:40], sections)
        batches = [sent[6:12]] if run == 291 else [sent[6:9], sent[9:12]]
        rivers_dispatch(sections, request, batches)
        campaign_differences(world, frames[40:42], sections)
        campaign_differences(request, sent[12:], sections)
        campaign_differences(world, frames[42:], sections)
        start = unit_offset(save)
        check(struct.unpack_from('<hhH1xBB', save, start), (7, 13, 0 if run == 291 else 64, 1, 6), 'movement')
        check(struct.unpack_from('<hh', save, 28), (5, 124), 'returned date')
        check(save[46:48], bytes([7, 6]), 'both players connected')
        check(sections[5], save[start:start + 128], 'dispatch model and saved units')
        check(sections[2], save[342:2278], 'leaders')
        check(sections[3], save[2278:13702], 'civilizations')
        verify_rivers_pool(sections[23], save)
    check([i for i, (a, b) in enumerate(zip(*streams)) if a != b], [39574], 'only final civilization delta differs')


def verify_original_rivers_burst(root, validation, checker):
    manifest = json.loads((validation / 'm6-windows-campaign-task-2026-12-22.json').read_bytes())
    folder = root / 'Sandbox-AB/Results/rivers293'
    for name, digest in manifest['rivers293'].items():
        check(hashlib.sha256((folder / name).read_bytes()).hexdigest(), digest, name)
    log = (folder / 'XDaemon.log').read_bytes().split(b'XDaemon reset on')[-1]
    check(re.findall(rb'internal receive buffer size = (\d+)', log), [b'32768'] * 2, 'original sockets')
    check(b'Lost connection to ID 1' in log, True, 'observer disconnect')
    world = (folder / 'rx.bin').read_bytes()
    request = (folder / 'tx.bin').read_bytes()
    check(hashlib.sha256(request).hexdigest(), manifest['move290']['Sandbox-AB/Results/client290/original.bin'],
          '290 client input')
    host = (root / 'seat291/returned.net').read_bytes()
    check(hashlib.sha256(host).hexdigest(), manifest['returnedTurn']['291'][1], 'desktop burst save')
    frames, sent = [json.loads(subprocess.check_output([checker, '--state-trace', folder / name]))['frames']
                    for name in ('rx.bin', 'tx.bin')]
    check([struct.unpack_from('<i', world, f['offset'] + 28)[0] for f in frames if f.get('kind') == 105],
          [2, 0, 1, 2], 'original seat order')
    check([f['kind'] for f in frames[80:]], [43, 92, 91, 21, 92, 21, 105, 21, 106, 42, 21, 116, 14],
          'original relocation through quit request')
    check([(c['id'], c['offset'], c['size']) for c in frames[81]['changes']],
          [(5, 0, 4), (22, 3132, 12)], 'original relocation records')
    check([f['offset'] for f in sent[6:13]], [704, 1408, 1600, 1728, 1856, 1920, 1984], 'burst boundaries')
    check([line for line in (folder / 'steps.txt').read_text().splitlines() if line.startswith('sent')],
          [f'sent through {n}' for n in (192, 256, 576, 640, 704, 1984, 3264)], 'client writes')

    sections = {k: bytearray() for k in (2, 3, 5, 11)}
    campaign_differences(world, frames[:81], sections)
    check(struct.unpack_from('<hhH1xBB', sections[5]), (5, 13, 64, 1, 0), 'before guest turn')
    check(struct.unpack_from('<hh', sections[11], 308), (1, 0), 'original open and retirement settings')
    rivers_dispatch(sections, request, [sent[6:12]])
    check(struct.unpack_from('<hh', sections[11], 308), (-5088, 0), 'client open and retirement settings')
    check(struct.unpack_from('<hh', host, verify_campaign_events(host) - 1172 + 308),
          (1, 0), 'historical desktop normalization')
    campaign_differences(world, frames[81:83], sections)
    campaign_differences(request, sent[12:], sections)
    campaign_differences(world, frames[83:88], sections)
    for name in ('Sc_Auto.NET', 'sc_a124.net'):
        save = (folder / name).read_bytes()
        start = unit_offset(save)
        check(struct.unpack_from('<hh', save, 28), (5, 124), 'original returned date')
        check(save[46:48], bytes([7, 6]), 'both seats')
        check(struct.unpack_from('<hhH1xBB', save, start), (7, 13, 0, 1, 6), 'original cleared Moved')
        check(save[start:start + 128], host[unit_offset(host):unit_offset(host) + 128], 'same four units')
        check(save[start:start + 128], sections[5][:128], 'burst dispatch model')
        check(save[342:2278], sections[2], 'original leaders')
        check(save[2278:13702], sections[3], 'original civilizations')
        events = verify_campaign_events(save)
        check([(i, a, b) for i, (a, b) in enumerate(zip(sections[11], save[events - 1172:events])) if a != b],
              [(1124, 0, 2)], 'resume seat')
        check(campaign_event_content(save), campaign_event_content(host), 'consumed events')


def verify_rivers_open_word(root, validation, checker):
    manifest = json.loads((validation / 'm6-windows-campaign-task-2026-12-22.json').read_bytes())
    trial = root / 'seat294'
    original = root / 'Sandbox-AB/Results/rivers293'
    request = (trial / 'tx.bin').read_bytes()
    check(hashlib.sha256(request).hexdigest(), manifest['rivers293']['tx.bin'], 'same original burst input')
    wire = (trial / 'rx.bin').read_bytes()
    save = (trial / 'returned.net').read_bytes()
    check([hashlib.sha256(data).hexdigest() for data in (wire, save)], manifest['open294'], 'updated desktop')
    tx, = (trial / 'wire').glob('tcp-*-tx.bin')
    check(tx.read_bytes(), wire, 'desktop output')
    check(tx.with_name(tx.name.removesuffix('tx.bin') + 'rx.bin').read_bytes(), request, 'desktop input')
    reference = (original / 'sc_a124.net').read_bytes()
    check(hashlib.sha256(reference).hexdigest(), manifest['rivers293']['sc_a124.net'], 'original save')
    frames = json.loads(subprocess.check_output([checker, '--state-trace', tx]))['frames']
    check([struct.unpack_from('<i', wire, f['offset'] + 28)[0] for f in frames if f.get('kind') == 105],
          [2, 0, 1, 2], 'updated host grants')
    ack, = (i for i, f in enumerate(frames) if f.get('kind') == 91)
    check(frames[ack - 1]['kind'], 92, 'priority before acknowledgement')
    check([(c['id'], c['offset'], c['size']) for c in frames[ack - 1]['changes']],
          [(5, 0, 4), (22, 3132, 12)], 'same relocation as original')
    original_wire = (original / 'rx.bin').read_bytes()
    check(hashlib.sha256(original_wire).hexdigest(), manifest['rivers293']['rx.bin'], 'original host response')
    check(frames[ack - 1]['payload'], 84, 'relocation length')
    start = frames[ack - 1]['offset'] + 28
    check(wire[start:start + 68], original_wire[56512 + 28:56512 + 96], 'relocation body')
    for data in (reference, save):
        check(struct.unpack_from('<hh', data, verify_campaign_events(data) - 1172 + 308), (-5088, 0),
              'retained open and retirement words')
        check(struct.unpack_from('<hh', data, 28), (5, 124), 'returned turn')
        check(data[46:48], bytes([7, 6]), 'both seats')
    check(save[unit_offset(save):unit_offset(save) + 128], reference[unit_offset(reference):unit_offset(reference) + 128],
          'same four units as original')
    check(campaign_event_content(save), campaign_event_content(reference), 'same events')
    check(save[342:2278], reference[342:2278], 'same CivNames records')
    check([(i, a, b) for i, (a, b) in enumerate(zip(reference[2278:13702], save[2278:13702])) if a != b],
          [(2878, 35, 56)], 'observed seat two diplomacy random byte')

    def multiplayer(data):
        end = verify_campaign_events(data)
        return data[end - 1172:end]

    check([(i, a, b) for i, (a, b) in enumerate(zip(multiplayer(reference), multiplayer(save))) if a != b],
          [(36, 1, 0)], 'remaining seat two introduction difference')
    boundaries = [12, 342, 2278, 13702, 41455, 41551, 42751, 42857, 42937, 43037, 43375, 44547, 45475]
    check([sum(a != b for a, b in zip(reference[i:j], save[i:j])) for i, j in zip(boundaries, boundaries[1:])],
          [2, 0, 1, 0, 76, 0, 27, 5, 0, 0, 1, 6], 'F06 block differences')
    check((len(reference), len(save), sum(a != b for a, b in zip(reference, save))),
          (45475, 45475, 118), 'whole save comparison')


def verify_rivers_introduction(root, validation, checker):
    manifest = json.loads((validation / 'm6-windows-campaign-task-2026-12-22.json').read_bytes())
    desktop = root / 'seat295'
    trial = desktop / 'accepted'
    original = root / 'Sandbox-AB/Results/rivers293'
    wire, save, intro, turn = [p.read_bytes() for p in
                               (trial / 'rx.bin', trial / 'returned.net', desktop / 'intro.json', desktop / 'turn.json')]
    check([hashlib.sha256(data).hexdigest() for data in (wire, save, intro, turn)], manifest['intro295'], 'trial')
    for index, (data, text) in enumerate(((intro, 'In the Beginning\n\nLeader Scenario Leader 2, you lead the Scenario People 2.'),
                                          (turn, 'Leader Scenario Leader 2, it is your turn.')), 1):
        state = json.loads(data)
        check(state['command']['Interaction']['Id']['Value'], index, 'interaction order')
        check(state['visiblePrompt'], text, 'seat two prompt')
    request = (trial / 'tx.bin').read_bytes()
    check(hashlib.sha256(request).hexdigest(), manifest['rivers293']['tx.bin'], 'original client stream')
    tx, = (p for p in (desktop / 'wire').glob('tcp-*-tx.bin') if p.read_bytes() == wire)
    check(tx.with_name(tx.name.removesuffix('tx.bin') + 'rx.bin').read_bytes(), request, 'accepted connection')
    reference = (original / 'sc_a124.net').read_bytes()
    check(hashlib.sha256(reference).hexdigest(), manifest['rivers293']['sc_a124.net'], 'original save')
    previous = (root / 'seat294/returned.net').read_bytes()
    check(hashlib.sha256(previous).hexdigest(), manifest['open294'][1], 'previous desktop save')
    check(len(save), len(reference), 'save size')
    check([i for i, (a, b) in enumerate(zip(previous, save)) if a != b], [5156, 43411], 'desktop changes')
    end = verify_campaign_events(save)
    check(end, verify_campaign_events(reference), 'event offset')
    check(save[end - 1172:end], reference[end - 1172:end], 'full multiplayer block')
    check(struct.unpack_from('<h', save, end - 1172 + 36)[0], 1, 'introduced seat two')

    def bodies(path):
        stream = path.read_bytes()
        frames = json.loads(subprocess.check_output([checker, '--state-trace', path]))['frames']
        grants = [i for i, f in enumerate(frames) if f.get('kind') == 105]
        check([struct.unpack_from('<i', stream, frames[i]['offset'] + 28)[0] for i in grants],
              [2, 0, 1, 2], 'turn grants')
        update, = (i for i, f in enumerate(frames) if any(
            (r['id'], r['offset'], r['size']) == (11, 36, 4) for r in f.get('changes', [])))
        check(update, grants[0] + 1, 'introduction after first grant')
        ack, = (i for i, f in enumerate(frames) if f.get('kind') == 91)
        result = []
        for i, kind, size in ((update, 21, 60), (ack - 1, 92, 84)):
            frame = frames[i]
            check((frame['kind'], frame['payload']), (kind, size), 'update and relocation')
            result.append(stream[frame['offset'] + 28:frame['offset'] + 12 + size])
        return result

    original_tx = original / 'rx.bin'
    check(hashlib.sha256(original_tx.read_bytes()).hexdigest(), manifest['rivers293']['rx.bin'], 'original host')
    check(bodies(tx), bodies(original_tx), 'introduction and relocation bodies')
    verify_introduction_reload(desktop, save, manifest['reload295'])


def verify_introduction_reload(desktop, source, hashes):
    snapshots = [(desktop / f'turn{turn}.net').read_bytes() for turn in range(5, 9)]
    check([hashlib.sha256(data).hexdigest() for data in snapshots], hashes, 'original reload and three turns')
    manual = snapshots[0]
    check(manual[342:13702], source[342:13702], 'original reload CivNames and civilizations')
    start = unit_offset(source)
    check([i for i in range(128) if manual[start + i] != source[start + i]], [26, 58], 'renewed unit IDs')
    before = verify_campaign_events(source) - 1172
    after = verify_campaign_events(manual) - 1172
    check([i for i in range(1172) if manual[after + i] != source[before + i]], [308, 309, 1136],
          'open game and claimed seats on reload')
    for turn, data in enumerate(snapshots, 5):
        end = verify_campaign_events(data)
        mp = data[end - 1172:end]
        check(struct.unpack_from('<hh', mp, 34), (1, 1), 'both introduction words')
        check(struct.unpack_from('<h', mp, 308)[0], 1, 'original solo reload open word')
        check(mp[1136], 4, 'claimed seat two')
        check(struct.unpack_from('<hh', data, 28), (turn, 99 + turn * 5), 'reload date')
        check(data[46:48], bytes([7, 4]), 'sole human seat two')
        check(struct.unpack_from('<ih', data, 2280 + 2 * 1428), (67, 1), 'human treasury and tribe')
        check(struct.unpack_from('<hh2xBBB', data, unit_offset(data) + 32), (24, 10, 0, 2, 0), 'human unit')
        check(campaign_event_content(data), campaign_event_content(source), 'consumed events on reload')
    verify_campaign_restart(snapshots[1], manual, 6, 6, 39, 25)
    verify_campaign_restart(snapshots[2], manual, 7, 2, 15, 35)
    # At AD 139 the original showed "Leader Leader" and wrote Le_Auto.NET.
    previous, last = snapshots[-2:]
    check(struct.unpack_from('<ih', last, 2280 + 1428), (0, 1), 'replacement also uses tribe one')
    check(struct.unpack_from('<hh2xBBB', last, unit_offset(last)), (25, 41, 0, 1, 6), 'third replacement')
    check(last[610:634].split(b'\0')[0], b'tribes 2', 'retained seat one tribe name')
    check(last[828:852].split(b'\0')[0], b'Leader', 'changed human ruler')
    check(last[852:1068], previous[852:1068], 'retained human civilization and titles')


def verify_rivers_shared_tribe(root, validation, checker):
    manifest = json.loads((validation / 'm6-windows-campaign-task-2026-12-22.json').read_bytes())
    trial = root / 'seat296'
    for name, digest in manifest['shared296'].items():
        check(hashlib.sha256((trial / name).read_bytes()).hexdigest(), digest, name)
    source = (trial / 'store/scenarios/Rivers/shared.net').read_bytes()
    check(hashlib.sha256(source).hexdigest(), manifest['reload295'][-1], 'AD 139 input')
    check(json.loads((trial / 'attempt.json').read_bytes())['message'],
          'Connection ID received. Still waiting for a server answer after 60 seconds.', 'live join')
    check('1/7 players' in json.loads((trial / 'reverse.json').read_bytes())['message'], True, 'reverse roster')
    for role, socket, outcome in [('host', 3456, b'Lost connection to ID 1'), ('client', 2892, b'FD_CONNECT'),
                                  ('updated/retry', 1492, b'Lost connection to ID 1'),
                                  ('updated/reverse', 3556, b'FD_CONNECT on socket 3556, errors = 0')]:
        log = (trial / (role + '.log')).read_bytes()
        marker = f'Socket {socket} internal receive buffer size = 65536'.encode()
        check(outcome in log.rpartition(marker)[2] and marker in log, True, role + ' socket')

    directory = trial / 'initial'
    streams = list(directory.glob('tcp-*.bin'))
    check(len(streams), 5, 'two failed trials and control')
    digests = manifest['sharedStreams296']

    def find(role, direction):
        path, = (p for p in streams if p.name.endswith(direction + '.bin')
                 and hashlib.sha256(p.read_bytes()).hexdigest() == digests[role])
        return path

    def kinds(path):
        trace = json.loads(subprocess.check_output([checker, '--state-trace', path]))
        check(trace['unframed'], 0, 'complete stream')
        return [f.get('kind') for f in trace['frames']]

    first, reverse = find('grant', 'rx'), find('grant', 'tx')
    check(len(first.read_bytes()), 64, 'grant only')
    attempt = find('attempt', 'tx')
    check(attempt.name, first.name.replace('-rx.', '-tx.'), 'live client connection')
    check(reverse.with_name(reverse.name.replace('-tx.', '-rx.')).exists(), False, 'no original client response')
    check(kinds(attempt), [47, 18, 50], 'registration, query and leave')
    timeline, = (p for p in directory.glob('timeline-*.tsv') if first.name in p.read_text())
    rows = [line.split('\t') for line in timeline.read_text().splitlines()]
    check([(int(t) - int(rows[0][0]), path, int(size)) for t, path, size in rows],
          [(0, first.name, 64), (9, attempt.name, 128), (12, attempt.name, 64), (75889, attempt.name, 64)],
          'live client timing')
    host, guest = find('host', 'tx'), find('guest', 'rx')
    check(host.name, guest.name.replace('-rx.', '-tx.'), 'control connection')
    check(guest.read_bytes()[:192], attempt.read_bytes()[:192], 'same client startup')
    for path, suffix in [(host, 'rx'), (guest, 'tx')]:
        peer, = (trial / 'peer/initial').glob(f'tcp-*-{suffix}.bin')
        check(path.read_bytes(), peer.read_bytes(), 'opposite control streams')
    check(kinds(host)[:3], [None, 19, 4], 'control server answer and list')
    check(kinds(guest)[:4], [47, 18, 48, 46], 'control claim and player info')
    for name, ruler, gold in [('play.json', 'River Two', 67), ('peer/play.json', 'Leader', 0)]:
        play = json.loads((trial / name).read_bytes())['play']
        check((play['Turn'], play['Civilization'], play['Ruler'], play['Gold']), (8, 'tribes 1', ruler, gold), name)
    for name, mask, ruler in [('original.net', 4, b'Leader'), ('desktop.net', 6, b'River Two'),
                              ('updated/store/scenarios/Rivers/le_a139.net', 4, b'Leader'),
                              ('updated/back296.net', 4, b'Leader')]:
        data = (trial / name).read_bytes()
        check(struct.unpack_from('<hh', data, 28), (8, 139), 'date')
        check(data[46:48], bytes([7, mask]), 'alive and human masks')
        check(campaign_event_content(data), campaign_event_content(source), 'consumed events')
        for seat in (1, 2):
            check(struct.unpack_from('<ih', data, 2280 + 1428 * seat), (67 if seat == 2 else 0, 1), 'gold and tribe')
            names = 342 + 242 * seat
            check([data[names + i:names + i + 24].split(b'\0')[0] for i in (2, 26, 50)],
                  [ruler if seat == 2 else b'Leader', b'tribes 1', b'Example'], 'resolved names')
    check((trial / 'original.net').read_bytes()[828:838], b'Leader\0wo\0', 'original ruler field tail')
    updated = trial / 'updated'
    prompt = json.loads((updated / 'prompt.json').read_bytes())
    check(prompt['visiblePrompt'], 'Leader Leader, it is your turn.', 'local choice alone')
    leave, = (f for f in (updated / 'wire').glob('tcp-*-rx.bin') if f.stat().st_size == 256)
    check(leave.read_bytes(), attempt.read_bytes(), 'guest left without PlayerInfo')
    retry, = (f for f in (updated / 'wire').glob('tcp-*-tx.bin') if f.stat().st_size == 256)
    grant, = (f for f in (updated / 'wire').glob('tcp-*-tx.bin') if f.stat().st_size == 64)
    check(grant.read_bytes(), first.read_bytes(), 'reverse retry grant')
    check(grant.with_name(grant.name.replace('-tx.', '-rx.')).exists(), False, 'reverse retry silent')
    check('1/7 players' in json.loads((updated / 'reverse.json').read_bytes())['message'], True, 'retry roster')
    corrected = (updated / 'store/scenarios/Rivers/le_a139.net').read_bytes()
    returned = (updated / 'back296.net').read_bytes()
    check(corrected[828:838], b'Leader\0\0\0\0', 'desktop ruler field tail')
    check(returned[828:838], b'Leader\0wo\0', 'returned ruler field tail')
    check(sum(a != b for a, b in zip(corrected, returned, strict=True)), 53, 'return differences')
    check(retry.read_bytes(), attempt.read_bytes(), 'live retry')
    check(retry.with_name(retry.name.replace('-tx.', '-rx.')).read_bytes(), first.read_bytes(), 'retry grant')
    check(json.loads((updated / 'attempt.json').read_bytes())['message'],
          'Connection ID received. Still waiting for a server answer after 60 seconds.', 'retry timeout')

    peer = trial / 'peer'
    for path, suffix, expected in [(host, 'rx', [14, 15]), (guest, 'tx', [16])]:
        complete, = (peer / 'wire').glob(f'tcp-*-{suffix}.bin')
        check(complete.read_bytes().startswith(path.read_bytes()), True, 'control prefix')
        check(complete.read_bytes(), (trial / 'wire' / path.name).read_bytes(), 'control stream')
        check([k for k in kinds(complete) if k in (14, 15, 16)], expected, 'promotion')
    for name, turn, status, count in [('promotion', 8, 'Ready', 0), ('step-10-Running', 10, 'Running', 1),
                                      ('step-11-Running', 11, 'Running', 2), ('step-11-Completed', 11, 'Completed', 2)]:
        state = json.loads((peer / (name + '.json')).read_bytes())
        check(state['message'], 'You are now hosting.', 'promoted guest')
        check((state['play']['Turn'], state['play']['CanAct']), (turn, status == 'Completed'), name)
        detail = 'network-steps.lua' + (f' ({count} submitted)' if count else '')
        check((state['automation']['Status'], state['automation']['Detail']), (status, detail), name)
    final = (peer / 'store/scenarios/Rivers/le_a154.net').read_bytes()
    check(struct.unpack_from('<hh', final, 28), (11, 154), 'promoted save')
    check(final[46:48], bytes([3, 2]), 'surviving human')
    check(campaign_event_content(final), campaign_event_content(source), 'events after promotion')


def verify_rivers_survivor(root, validation):
    manifest = json.loads((validation / 'm6-windows-campaign-task-2026-12-22.json').read_bytes())
    trial = root / 'seat297'
    for name, digest in manifest['survivor297'].items():
        check(hashlib.sha256((trial / name).read_bytes()).hexdigest(), digest, name)
    folder = trial / 'store/scenarios/Rivers'
    source = (folder / 'after.net').read_bytes()
    check(hashlib.sha256(source).hexdigest(), manifest['shared296']['peer/store/scenarios/Rivers/le_a154.net'],
          'post-promotion input')
    check(json.loads((trial / 'rejected.json').read_bytes())['message'],
          'Choose a classic network save with at least two surviving civilizations.', 'pre-fix rejection')
    check(json.loads((trial / 'attempt.json').read_bytes())['message'],
          'Connection ID received. Still waiting for a server answer after 60 seconds.', 'live running join')
    log = (trial / 'host.log').read_bytes()
    marker = b'Socket 2956 internal receive buffer size = 65536'
    check(marker in log and b'Lost connection to ID 1' in log.rpartition(marker)[2], True, 'running host')
    for suffix, role in [('rx', 'grant'), ('tx', 'attempt')]:
        path, = (trial / 'wire').glob(f'tcp-*-{suffix}.bin')
        check(hashlib.sha256(path.read_bytes()).hexdigest(), manifest['sharedStreams296'][role], 'running ' + role)

    fixed = trial / 'fixed'
    grant, = (fixed / 'wire').glob('tcp-*.bin')
    check(grant.name.endswith('-tx.bin'), True, 'reverse grant direction')
    check(hashlib.sha256(grant.read_bytes()).hexdigest(), manifest['sharedStreams296']['grant'], 'reverse grant')
    reverse = (fixed / 'client.log').read_bytes()
    marker = b'(154007) Socket 2668 internal receive buffer size = 65536'
    check(marker in reverse and b'(154017) FD_CONNECT on socket 2668, errors = 0' in reverse.partition(marker)[2],
          True, 'reverse running connection')
    prompt = json.loads((fixed / 'prompt.json').read_bytes())
    check(prompt['visiblePrompt'], 'Leader Leader, it is your turn.', 'survivor turn')
    before, east = [(folder / name).read_bytes() for name in ('le_a154.net', 'east.net')]
    desktop = fixed / 'store/scenarios/Rivers'
    check((desktop / 'after.net').read_bytes(), source, 'same input')
    local, moved = [(desktop / name).read_bytes() for name in ('le_a154.net', 'east.net')]
    check(before[586:596], b'Leader\0ne\0', 'original survivor ruler tail')
    check(before[828:838], b'Leader\0wo\0', 'original eliminated ruler tail')
    start = unit_offset(source)
    for save in (source, before, east, local, moved):
        check(struct.unpack_from('<hh', save, 28), (11, 154), 'resume date')
        check(save[46:48], bytes([3, 2]), 'barbarians and one human')
        check(struct.unpack_from('<HH', save, 58), (4, 0), 'unit slots and cities')
        check(unit_offset(save), start, 'unit table')
        check(campaign_event_content(save), campaign_event_content(source), 'consumed events')
    check(struct.unpack_from('<hh', before, start), (25, 41), 'survivor position')
    expected = bytearray(before[start:start + 128])
    expected[0], expected[4], expected[8], expected[11] = 27, 64, 3, 1
    check(east[start:start + 128], expected, 'one eastward move across four unit slots')
    for original, control in [(before, local), (east, moved)]:
        end = verify_campaign_events(original)
        check(verify_campaign_events(control), end, 'same suffix position')
        check(control[end - 1172:end], original[end - 1172:end], 'entire multiplayer block')
        check([i for i in range(128) if original[start + i] != control[start + i]], [26], 'unit ID byte only')

    def changes(left, right):
        return [(i, a, b) for i, (a, b) in enumerate(zip(left, right, strict=True)) if a != b]

    # F06 §2. Second map view center X, after layout and before scenario parameters.
    center = end - 1172 - 338 - 100 - 80 + 14
    check(len(changes(before, east)), 10, 'original changed bytes')
    check(changes(local, moved), changes(before, east) + [(center, 25, 27)], 'move plus desktop view change')

    returned = (fixed / 'round.net').read_bytes()
    check([i for i, _, _ in changes(east, returned)], [835, 836, start + 26, center - 10, center],
          'original return differs only in name tail, unit ID and view centers')
    check(returned[end - 1172:end], moved[end - 1172:end], 'returned multiplayer block')
    for turn in range(12, 15):
        year = 154 + 5 * (turn - 11)
        continued = (fixed / f'le_a{year}.net').read_bytes()
        check(struct.unpack_from('<hh', continued, 28), (turn, year), 'original continuation')
        check(continued[46:48], bytes([3, 2]), 'survivor masks')
        check(struct.unpack_from('<i', continued, 2280 + 1428)[0], 0, 'survivor treasury')
        check(struct.unpack_from('<hh3xBB', continued, start), (27, 41, 1, 0), 'same unit, refreshed movement')
        check(campaign_event_content(continued), campaign_event_content(source), 'no repeated award')
    check((desktop / 'resume.net').read_bytes(), (fixed / 'le_a159.net').read_bytes(), 'script input')
    for turn, status in [(13, 'Running'), (14, 'Running'), (14, 'Completed')]:
        state = json.loads((fixed / f'run-{turn}-{status}.json').read_bytes())
        check((state['play']['Turn'], state['play']['CanAct']), (turn, status == 'Completed'), 'script turn')
        check((state['automation']['Status'], state['automation']['Detail']),
              (status, f'network-steps.lua ({turn - 12} submitted)'), 'script submissions')
    scripted = (desktop / 'le_a169.net').read_bytes()
    check(struct.unpack_from('<hh', scripted, 28), (14, 169), 'scripted date')
    check(scripted[46:48], continued[46:48], 'scripted masks')
    check(campaign_event_content(scripted), campaign_event_content(continued), 'scripted events')
    check(scripted[end - 1172:end], continued[end - 1172:end], 'AD 169 multiplayer block')
    check([i for i, _, _ in changes(continued[start:start + 128], scripted[start:start + 128])], [26],
          'AD 169 unit ID byte only')
    civs = slice(2278, 2278 + 8 * 1428)
    check(changes(continued[civs], scripted[civs]), [(1428 + 0x16, 90, 16)], 'independent diplomacy draws')


def verify_campaign_profile(directory, validation, checker):
    manifest = json.loads((validation / 'm6-windows-campaign-task-2026-12-22.json').read_bytes())
    request = json.loads((validation / 'm6-sandbox-profiles-2026-12-22.json').read_bytes())['tx']
    host = directory / 'installed270'
    save = archived_save(host / 'store/scenarios/Rivers', manifest['installed270']['saves'][-1])
    original = manifest['installed270']['connections'][0]['rx']['sha256']
    incoming = (path.read_bytes() for path in (host / 'wire').glob('tcp-*-rx.bin'))
    source, = [data for data in incoming if hashlib.sha256(data).hexdigest() == original]
    check(struct.unpack_from('<II', source, 64 + 16), (19, 308), 'initial ServerAnswer')
    names = struct.unpack_from('<32s32s', source, 64 + 28 + 0x70)
    check([name.split(b'\0')[0] for name in names], [b'Titan', b'Titan'], 'initial game and host')
    expected = manifest['profile276']
    replies = {}
    for path in (host / 'wire').glob('tcp-*-tx.bin'):
        digest = hashlib.sha256(path.read_bytes()).hexdigest()
        if digest in (expected['rx'], expected['repeat']):
            replies[digest] = path
    previous = None
    for name, digest in [('profile276', expected['rx']), ('profile276b', expected['repeat'])]:
        folder = directory / name
        reply = replies[digest]

        def capture(direction, peer, kinds):
            path = folder / f'profile-{direction}.bin'
            data = path.read_bytes()
            check(hashlib.sha256(data).hexdigest(), request if direction == 'tx' else digest, direction)
            check(peer.read_bytes(), data, 'both endpoints')
            result = json.loads(subprocess.check_output([checker, path]))
            check(result['byteEqual'] and result['oneByteAndCoalesced'], True, 'campaign profile framing')
            frames = json.loads(subprocess.check_output([checker, '--trace', path]))['frames']
            check([f.get('kind') for f in frames], kinds, 'campaign profile messages')
            return path, data, frames

        capture('tx', reply.with_name(reply.name.removesuffix('tx.bin') + 'rx.bin'), [47, 18, 50])
        path, data, frames = capture('rx', reply, [None, 40, 4, 6, 9, 19])
        normalized = bytearray(data)
        for frame in frames[1:]:
            struct.pack_into('<I', normalized, frame['offset'] + 24, 0)
        if previous is not None:
            check(normalized, previous, 'same reply except message sequences')
        previous = normalized
        check(profile_masks(checker, path, save), (4, 7, 4, 4, 2), 'seat one available')
        bodies = {f['kind']: data[f['offset'] + 28:frames[i + 1]['offset']]
                  for i, f in enumerate(frames) if f.get('kind') in (4, 6)}
        check(active_profile_rows(bodies[4]), [(0, 0, b'Player', 1, 2), (1, 1, b'M6Profile', 0, -1)],
              'successor and unassigned observer')
        kind, filename, scenario = struct.unpack_from('<h260s262s', bodies[6])
        check((kind, filename.split(b'\0')[0], scenario.split(b'\0')[0]),
              (1, b'Network-1.NET', b'\\SCENARIO\\Rivers'), 'installed scenario path')
        verify_successor_advertisement(data[frames[-1]['offset'] + 28:])


def verify_campaign_tasks(directory, validation, checker):
    manifest = json.loads((validation / 'm6-windows-campaign-task-2026-12-22.json').read_bytes())
    original = json.loads((validation / 'm6-sandbox-rivers-2026-12-22.json').read_bytes())
    check(manifest['task230']['connections'][0]['rx'], original['connections'][0]['rx'], '220 input')
    full = {}
    for name in ('task230', 'lost230', 'installed270'):
        installed = name == 'installed270'
        handoff = name != 'lost230'
        folder, entry = directory / name, manifest[name]
        wire = folder / 'wire'
        desktop(wire, entry, checker)
        for direction in ('rx', 'tx'):
            path, = wire.glob(f'tcp-*-{direction}.bin')
            data = path.read_bytes()
            if installed:
                if direction == 'rx':
                    verify_installed_task_input(full[direction], data)
            elif handoff:
                full[direction] = data
            else:
                check(full[direction].startswith(data), True, direction + ' prefix before loss')
        report = json.loads((wire / 'final.json').read_bytes())
        trace, = report['turnSignals']
        signals = trace['signals']
        transfer = [('rx', 14), ('tx', 16), ('rx', 15)] if handoff else []
        check([(x['direction'], x['kind']) for x in signals if x['kind'] in (162, 14, 16, 15)],
              [('tx', 162)] + transfer, 'submission and transfer')
        end = next(x for x in signals if x['kind'] == 162)
        check((end['civilization'], end['fromHost']), (2, False), 'turn sender')
        phases = ('ready', 'paused', 'departure', 'promoted', 'submitted', 'completed') if handoff else ('ready', 'stopped')
        for phase in phases:
            raw = (folder / (phase + '.json')).read_bytes()
            check(hashlib.sha256(raw).hexdigest(), entry['states'][phase], phase)
            verify_task_state(json.loads(raw), phase)
        if handoff:
            store = folder / 'store'
            if installed:
                store = store / 'scenarios' / 'Rivers'
                initial, before, after = entry['saves']
                save = archived_save(store, initial)
                verify_campaign_save(save, installed=True, handoff=False)
                verify_installed_submission(wire, report, save)
            else:
                before, after = entry['saves']
            for digest in (before, after):
                verify_campaign_save(archived_save(store, digest), installed=installed,
                                     handoff=True, after_ai=digest == after)
            if installed:
                source = archived_save(store, before)
                # Sampled V01 choices belong to these recordings only.
                verify_campaign_restart(archived_save(store, after), source, 4, 6, 23, 19)
                original = directory / 'original271'
                reload_hash, *turns = manifest['original271']['saves']
                loaded = archived_save(original, reload_hash)
                verify_campaign_save(loaded, installed=True, handoff=True)
                end = 342 + 8 * (0xf2 + 0x594)
                check(loaded[342:end], source[342:end], 'reloaded leaders and civilizations')
                check(campaign_event_content(loaded), campaign_event_content(source), 'reloaded events')
                observations = [(4, 9, 44, 20), (5, 12, 18, 46), (6, 5, 37, 19)]
                for digest, sample in zip(turns, observations, strict=True):
                    verify_campaign_restart(archived_save(original, digest), source, *sample)


def verify_return_player(state, seat, rounds):
    play, task = state['play'], state['automation']
    identity = {1: ('Leader', 'tribes 0', 0, 45, 19), 2: ('Scenario Leader 2', 'Scenario People 2', 67, 26, 10)}
    position = play['Units'][0]['Unit']['Position']
    check(play['Observation']['Observer']['Value'], seat, 'observer')
    check((play['Ruler'], play['Civilization'], play['Gold'], position['X'], position['Y']),
          identity[seat], 'return identity')
    check((play['Turn'], play['CompletedRounds'], play['Stopped']), (4 + rounds, rounds, False), 'return turn')
    # The guest ends turn six manually after its script finishes.
    status = ('Ready', 'Running', 'Completed' if seat == 2 else 'Running', 'Completed')[rounds]
    can_act = (seat, rounds) in ((2, 0), (2, 2), (1, 3))
    check((play['CanAct'], task['CanStart']), (can_act, can_act), 'return controls')
    detail = 'network-steps.lua' + (f' ({min(rounds, 2)} submitted)' if rounds else '')
    check((task['Status'], task['Detail']), (status, detail), 'return task')


def verify_timed_rounds(signals):
    phases = [('tx', 139), ('rx', 140), ('tx', 141), ('tx', 142)]
    starts = [('tx', 109), ('rx', 109)]
    # In this capture the guest started its clock first in the last phase.
    check([(s['direction'], s['kind']) for s in signals if s['kind'] in (139, 140, 141, 142, 143, 109)],
          (phases + starts + [('rx', 143)]) * 3 + phases + starts[::-1], 'timed phase sequence')


def verify_timed_founding(directory, validation, checker):
    hashes = json.loads((validation / 'm6-windows-timed-founding-2026-12-22.json').read_bytes())
    original = json.loads((validation / 'm6-sandbox-profiles-2026-12-22.json').read_bytes())

    def observation(root, name):
        raw = (root / (name + '.json')).read_bytes()
        check(hashlib.sha256(raw).hexdigest(), hashes[root.name][name], name)
        return json.loads(raw)

    for run in ('237', '238', '240'):
        edited = run == '240'
        start = 42 if edited else 29
        source = original['draft']['before239'] if edited else original['settler']['before236']
        archived_save(directory / ('host' + run) / 'store', source)
        phases = ['resume', 'pending', 'late', 'next']
        if run == '237':
            phases.extend(['expired', 'stalled', 'accepted'])
        for role, ruler in [('host', 'Canute'), ('guest', 'Caesar')]:
            root = directory / (role + run)
            trace = observation(root, 'frozen/final')
            links = connection_summaries(trace)
            desktop(root / 'frozen', {'connections': links}, checker)
            if role == 'host':
                host = links
                signals = trace['turnSignals'][-1]['signals']
                steps = [(s['direction'], s['kind']) for s in signals if 139 <= s['kind'] <= 143]
                phase = [('tx', 139), ('rx', 140), ('tx', 141), ('tx', 142)]
                check(steps[:14], (phase + [('rx', 143)]) * 2 + phase, 'first three phases')
            else:
                check(links, [{'rx': link['tx'], 'tx': link['rx']} for link in host], 'paired streams')
            for name in phases:
                state = observation(root, name)
                play = state['play']
                turn = start + {'resume': 0, 'next': 2}.get(name, 1)
                waiting = role == 'guest' and name in ('expired', 'stalled', 'accepted')
                rounds = 2 if waiting else turn - start
                check((play['Ruler'], play['Turn'], play['CompletedRounds']), (ruler, turn, rounds), name)
                check(state['turnTimer'].endswith('0:00'), name in ('expired', 'stalled', 'accepted', 'next'), name)
                check(state['founding'], role == 'host' and turn == start + 1, 'private founding')
                if role == 'guest':
                    if waiting:
                        check(state['message'], 'Waiting for production…', name)
                    continue
                cities = [(c['Name'], c['Position']['X'], c['Position']['Y']) for c in state['cities']['Records']]
                towns = [('xTrondheim', 61, 31)]
                if edited or name != 'resume':
                    towns.append(('Kaupang', 57, 31))
                if edited and name != 'resume':
                    towns.append(('xUppsala' if name == 'next' else 'Uppsala', 65, 31))
                check(cities, towns, name)
                settlers = [u['MovesLeft'] for u in play['Units'] if u['Settler']]
                check(settlers, [] if name in ('accepted', 'next') else [0 if name == 'resume' else 3], name)
                if turn == start + 1 and name != 'accepted':
                    check(state['visiblePrompt'], 'Name the new city', name)
            if edited:
                save = archived_save(root / 'store', hashes[root.name]['save'])
                check(struct.unpack_from('<hh', save, 28), (44, -3140), 'post-expiry turn')
                verify_saved_claims(save, 10, 1, 60000)
                check(save[-1172 + 0x464], 3 if role == 'host' else 1, 'local seat')
                check(owned_cities(save, 3), [(61, 31, b'xTrondheim'), (57, 31, b'Kaupang'),
                                              (65, 31, b'xUppsala')], 'edited name on both peers')
                check(struct.unpack_from('<HH', save, 58), (9, 6), 'saved extents')
                offset = unit_offset(save)
                rows = struct.iter_unpack('<hh2xBB24x', save[offset:offset + 9 * 32])
                check([(x, y, kind) for x, y, kind, owner in rows if owner == 3 and x >= 0],
                      [(61, 31, 2), (57, 31, 3)], 'surviving Viking units')


def verify_viking_upkeep(turn, food, shields, gold):
    # Original reload 275 and cleanroom host 235 share the local seat only.
    expected = {8: (6, 6, 53), 9: (8, 8, 54), 10: (10, 0, 55), 11: (12, 2, 56)}
    check((food, shields, gold), expected[turn], f'Viking upkeep on turn {turn}')


def verify_timed_rename(directory, validation, checker):
    entry = json.loads((validation / 'm6-windows-timed-rename-2026-12-22.json').read_bytes())
    original = json.loads((validation / 'm6-sandbox-profiles-2026-12-22.json').read_bytes())
    source = archived_save(directory / 'host235/store', original['rename']['before234'])
    check(struct.unpack_from('<hh', source, 28), (8, -3860), 'original turn')
    civs = 12 + 0x14a + 8 * 0xf2
    check([struct.unpack_from('<i', source, civs + i * 0x594 + 2)[0] for i in (1, 3)], [37, 52], 'input gold')
    check(struct.unpack_from('<HH', source, 58), (1, 2), 'original extents')
    check(owned_cities(source, 3), [(61, 31, b'Trondheim')], 'original name')
    check(struct.unpack_from('<hh', source, unit_offset(source) + 32 + 88 + 26), (4, 4), 'original city stocks')
    verify_saved_claims(source, 10, 1, 60000)
    host = entry['host']
    for folder, seat in [('host235', 3), ('guest235', 1)]:
        root = directory / folder
        desktop(root / 'frozen', host if seat == 3 else dict(rx=host['tx'], tx=host['rx']), checker)
        if seat == 3:
            trace, = json.loads((root / 'frozen/final.json').read_bytes())['turnSignals']
            verify_timed_rounds(trace['signals'])
        states = {'unconfirmed': 9, 'expired': 10, 'submitted': 11, 'saved': 11}
        if seat == 3:
            states['first'] = 8
        for phase, turn in states.items():
            raw = (root / (phase + '.json')).read_bytes()
            check(hashlib.sha256(raw).hexdigest(), entry[folder]['states'][phase], phase)
            state = json.loads(raw)
            play = state['play']
            active = phase not in ('expired', 'submitted')
            check((play['Observation']['Observer']['Value'], play['Turn'], play['CompletedRounds'],
                   play['CanAct'], state['turnTimer'].endswith('0:00')), (seat, turn, turn - 8, active, not active), phase)
            check(state['cityOpen'], seat == 3 and turn < 10, 'city closure')
            city, = state['cities']['Records']
            if seat == 3:
                check(city['Name'], 'xTrondheim' if turn == 11 else 'Trondheim', phase)
                verify_viking_upkeep(turn, city['FoodBox'], city['ShieldBox'], play['Gold'])
            else:
                check(city['Name'], 'Rome', 'guest city')
                check(play['Gold'], {9: 38, 10: 39, 11: 40}[turn], 'Roman treasury')
        save = archived_save(root / 'store', entry[folder]['save'])
        check(struct.unpack_from('<hh', save, 28), (11, -3800), 'saved date')
        check(tuple(save[46:48]), (11, 10), 'restored seats')
        verify_saved_claims(save, 10, 1, 60000)
        check(save[-1172 + 0x464], seat, 'local resume seat')
        check([struct.unpack_from('<i', save, civs + i * 0x594 + 2)[0] for i in (1, 3)], [40, 56], 'peer gold')
        check(owned_cities(save, 1), [(4, 22, b'Rome')], 'Roman capital')
        check(owned_cities(save, 3), [(61, 31, b'xTrondheim')], 'confirmed name on both peers')


def verify_campaign_return(directory, validation, checker):
    entry = json.loads((validation / 'm6-windows-campaign-return-2026-12-22.json').read_bytes())
    original = json.loads((validation / 'm6-windows-client-save-2026-12-22.json').read_bytes())
    resources = json.loads((validation / 'm6-windows-campaign-2026-12-22.json').read_bytes())
    host = entry['host']
    for seat, name in enumerate(('resume231', 'join231'), 1):
        folder = directory / name
        scenario = folder / 'store/scenarios/Riv229'
        for filename in ('campaign.txt', 'RULES.TXT', 'EVENTS.TXT'):
            digest = original[filename] if filename in original else resources[Path(filename).stem.lower()]
            check(hashlib.sha256((scenario / filename).read_bytes()).hexdigest(), digest, filename)
        verify_client_checkpoint(archived_save(scenario, original['saves']['fourth']), 'fourth')
        if seat == 1:
            verify_client_checkpoint(archived_save(scenario, entry['save']), 'returned')
        desktop(folder / 'frozen', host if seat == 1 else dict(rx=host['tx'], tx=host['rx']), checker)
        for rounds, phase in enumerate(('initial', 'handover', 'guestDone', 'bothDone')):
            raw = (folder / (phase + '.json')).read_bytes()
            check(hashlib.sha256(raw).hexdigest(), entry[name][phase], phase)
            verify_return_player(json.loads(raw), seat, rounds)
    trace, = json.loads((directory / 'resume231/frozen/final.json').read_bytes())['turnSignals']
    check([(x['direction'], x['kind'], x['civilization']) for x in trace['signals'] if x['kind'] in (105, 162)],
          [('tx', 105, 2), ('rx', 162, 2), ('tx', 105, 0), ('tx', 105, 1)] * 3, 'return turn order')


def campaign_city_record(data, turn, mask, gold, food, spent):
    verify_saved_claims(data[:verify_campaign_events(data)], mask, 0, 0)
    check(struct.unpack_from('<hh', data, 28), (turn, 99 + turn * 5), 'campaign date')
    check(tuple(data[46:48]), (7, mask), 'campaign seats')
    names = [data[i:i + 24].split(b'\0')[0] for i in (586, 610, 828, 852)]
    check(names, [b'Leader', b'tribes 2', b'Scenario Leader 2', b'Scenario People 2'], 'campaign rulers')
    civs = 12 + 0x14a + 8 * 0xf2
    check([struct.unpack_from('<ih', data, civs + i * 0x594 + 2) for i in (1, 2)],
          [(gold, 2), (67, 1)], 'gold and tribes')
    check(struct.unpack_from('<HH', data, 58), (4, 1), 'slot counts')
    start = unit_offset(data)
    rows = struct.iter_unpack('<hh2xBBB23x', data[start:start + 128])
    check([row for row in rows if row[0] >= 0], [(11, 13, 0, 1, spent[0]), (26, 10, 0, 2, spent[1])],
          'movement on both seats')
    check(owned_cities(data, 1), [(11, 13, b'')], 'unnamed city')
    city = data[start + 128:start + 216]
    check(struct.unpack_from('<hh', city, 26), (food, food * 2), 'food and shields')
    check(city[0x34:0x39], b'\x02\0\0\0\0', 'Palace only')
    check(struct.unpack_from('<hhh', city, 0x4a), (1, 1, 2) if food else (0, 0, 0), 'science, tax and trade')
    return city


def river_packets(data):
    offset = 0
    while offset < len(data):
        if len(data) - offset < 64:
            raise ValueError('Short river frame')
        length, _, size, _, kind = struct.unpack_from('<5I', data, offset)
        if length < 64 or length % 64 or offset + length > len(data):
            raise ValueError('Invalid river frame length')
        yield kind, data[offset + 28:offset + 12 + size]
        offset += length


def river_frames(data):
    moves = []
    bodies = []
    for kind, body in river_packets(data):
        if kind in (89, 90, 91, 92, 114, 117):
            bodies.append((kind, body))
        if kind == 90:
            check(len(body), 28, 'move body')
            moves.append(struct.unpack_from('<6i', body))
    return bodies, moves


def verify_river_moves(data):
    bodies, moves = river_frames(data)
    check(moves, [(2, -1, 1, 0, 23, 11), (2, -1, 1, 0, 22, 10)], 'two northwest requests')
    return bodies


def river_unit(data, mask, moved):
    verify_saved_claims(data[:verify_campaign_events(data)], mask, 0, 0)
    check(struct.unpack_from('<hh', data, 28), (9, 144), 'river date')
    check(tuple(data[46:48]), (7, mask), 'river seats')
    check(struct.unpack_from('<HH', data, 58), (4, 1), 'river slots')
    check([data[i:i+24].split(b'\0')[0] for i in (586, 610, 828, 852)],
          [b'Leader', b'tribes 2', b'Scenario Leader 2', b'Scenario People 2'], 'river names')
    civs = 12 + 0x14a + 8 * 0xf2
    check([struct.unpack_from('<ih', data, civs + i * 0x594 + 2) for i in (1, 2)],
          [(4, 2), (67, 1)], 'river gold and tribes')
    tiles = civs + 8 * 0x594 + 14 + 7 * 2000
    for x, y in [(24, 12), (23, 11), (22, 10)]:
        check(data[tiles + 6 * (40 * y + x // 2)] & 128, 128, 'river tile')
    start = unit_offset(data)
    ids = [struct.unpack_from('<I', data, start + i * 32 + 26)[0] for i in range(4)]
    check(ids, [11, 6, 0, 0] if mask == 4 else [1, 2, 0, 0], 'unit lifetimes')
    row = data[start + 32:start + 64]
    check(struct.unpack_from('<hh2xBBB2xB', row),
          (22, 10, 0, 2, 2, 6) if moved else (24, 12, 0, 2, 0, 4), 'river position and cost')
    return row[:26] + row[30:]


def verify_river(directory, validation, checker):
    entry = json.loads((validation / 'm6-windows-river-2026-12-22.json').read_bytes())
    source = archived_save(directory / 'original256', entry['source'])
    river_unit(source, 4, False)
    original = river_unit(archived_save(directory / 'original256', entry['moved']), 4, True)
    comparisons = {}
    for trial, sample in entry['trials'].items():
        host = sample['host']
        for role in ('host', 'guest'):
            folder = directory / (role + trial)
            scenario = folder / 'store/scenarios/Riv229'
            check((scenario / 'turn9.NET').read_bytes(), source, 'same input')
            for name, digest in entry['resources'].items():
                check(hashlib.sha256((scenario / name).read_bytes()).hexdigest(), digest, name)
            desktop(folder / 'frozen', host if role == 'host' else dict(rx=host['tx'], tx=host['rx']), checker)
        guest = directory / ('guest' + trial)
        path, = (guest / 'frozen').glob('tcp-*-tx.bin')
        requests = verify_river_moves(path.read_bytes())
        path, = (guest / 'frozen').glob('tcp-*-rx.bin')
        replies, moves = river_frames(path.read_bytes())
        check(moves, [], 'no host move requests')
        check([kind for kind, _ in replies], [92, 91] * 2, 'two host replies')
        save = archived_save(guest / 'store/scenarios/Riv229', sample['save'])
        check(river_unit(save, 6, True), original, 'moved unit')
        cursor = unit_offset(save) + 4 * 32 + 88 + 63
        check(struct.unpack_from('<hh', save, cursor), (22, 10) if trial == '256' else (24, 12), 'map cursor')
        comparisons[trial] = requests, replies, save[:cursor] + save[cursor + 4:]
        for phase in ('before', 'moved'):
            raw = (guest / (phase + '.json')).read_bytes()
            check(hashlib.sha256(raw).hexdigest(), sample[phase], phase)
            state = json.loads(raw)
            play = state['play']
            check((play['Turn'], play['CanAct'], play['Gold'], play['CompletedRounds']), (9, True, 67, 0), phase)
            unit, = play['Units']
            check((unit['Unit']['MovesUsed'], unit['MovesLeft']), (0, 6) if phase == 'before' else (2, 4), phase)
            check(state['automation']['Status'], 'Ready' if phase == 'before' else sample['status'], phase)
        if trial == '256b':
            check(state['automation']['Detail'].splitlines(), ['River move 1', 'River move 2'], 'Lua log')
    check(comparisons['256b'], comparisons['256'], 'movement bodies and complete guest save except cursor')
    verify_river_transfer(directory, entry, checker)
    verify_river_audience(directory, entry, checker)


def river_relations(data):
    end = verify_campaign_events(data)
    check(struct.unpack_from('<hh', data, end - 1172 + 0x138), (0, 0), 'starts and chat options')
    civs = 12 + 0x14a + 8 * 0xf2
    rows = [civs + i * 0x594 for i in (1, 2)]
    gold = tuple(struct.unpack_from('<i', data, row + 2)[0] for row in rows)
    treaties = tuple(struct.unpack_from('<I', data, row + 32 + 4 * peer)[0]
                     for row, peer in zip(rows, (2, 1)))
    return gold, treaties


def verify_river_audience(root, entry, checker):
    guest = root / 'guest256b'
    client = root / 'join257'
    scenario = guest / 'store/scenarios/Riv229'
    sample = entry['trials']['256b']
    handoff = sample['handoff']
    case = entry['audience']
    for key in ('source', 'turn10'):
        check(river_relations(archived_save(root / 'original256', entry[key]))[1], (0, 0), 'original contact')
    for digest in (sample['save'], handoff['guest']['save']):
        check(river_relations(archived_save(scenario, digest)), ((4, 67), (1, 1)), 'mutual contact')
    gifted = archived_save(scenario, case['save'])
    verify_saved_claims(gifted[:verify_campaign_events(gifted)], 6, 0, 0)
    check(river_relations(gifted), ((54, 17), (0x804005, 0x804005)), 'one gift and mutual peace')
    for phase, digest in case['observations'].items():
        raw = (guest / (phase + '258.json')).read_bytes()
        check(hashlib.sha256(raw).hexdigest(), digest, phase)
        state = json.loads(raw)
        play = state['play']
        check((play['Turn'], play['CompletedRounds'], play['Ruler']), (10, 1, 'Scenario Leader 2'), phase)
        check(play['Gold'], 17 if phase in ('gift', 'chat', 'after') else 67, phase)
        check(state['chat'], dict(Open=False, Unread=0, contacts=0), phase)
        if phase == 'foreign':
            check(state['choices']['17']['enabled'], True, 'contact available')
        elif phase == 'chat':
            check(state['message'], 'No other human civilization is in contact.', 'no human recipient')
        elif phase in ('proposal', 'peace', 'offer', 'gift'):
            audience = state['audience']
            check((audience['Actor'], audience['Nation']), ('Scenario People 2', 'tribes 2'), phase)
            check(audience['Agreement'], 'No treaty' if phase == 'proposal' else 'Peace', phase)
    previous = {k: entry['join'][k] for k in ('rx', 'tx')}
    fresh = dict(rx=case['response'], tx=previous['tx'])
    # One continuous host timeline. The joining desktop created two independent
    # timelines which the recorder lists by filename, here in reverse order.
    host_links = [handoff['hostLink'], previous, fresh]
    desktop(guest / 'contact258', {'connections': [dict(rx=c['tx'], tx=c['rx']) for c in host_links]}, checker)
    desktop(client / 'contact258', {'connections': [fresh, previous]}, checker)
    path, = [p for p in (client / 'contact258').glob('*-rx.bin')
             if hashlib.sha256(p.read_bytes()).hexdigest() == fresh['rx']['sha256']]
    check(profile_masks(checker, path, gifted), (10, 7, 4, 6, 0), 'post-gift join')
    raw = (client / 'after258.json').read_bytes()
    check(hashlib.sha256(raw).hexdigest(), case['refusal'], 'second refusal')
    check(json.loads(raw)['message'], 'No civilizations are available.', 'post-gift seat refusal')
    verify_original_gift_reload(root / 'original269', entry['original269'], gifted)


def campaign_event_content(data):
    # F06 presence tokens belong to the producing process. Verify both
    # nonzero tokens before comparing every other event and string byte.
    block = bytearray(data[verify_campaign_events(data):])
    for offset in (8 + 56, 8 + 444 + 372):
        block[offset:offset + 4] = bytes(4)
    return block


def verify_original_gift_reload(folder, hashes, gifted):
    check(len(hashes), 4, 'original reload and three turns')
    source_events = campaign_event_content(gifted)
    names = 12 + 0x14a
    civs = names + 8 * 0xf2
    for step, digest in enumerate(hashes):
        data = archived_save(folder, digest)
        check(campaign_event_content(data), source_events, 'consumed campaign events')
        verify_saved_claims(data[:-len(source_events)], 4, 0, 0)
        check(struct.unpack_from('<hh', data, 28), (10 + step, 149 + 5 * step), 'original continuation date')
        check(tuple(data[46:48]), (7, 4), 'seat two alone human')
        check(data[names:civs], gifted[names:civs], 'scenario leader records')
        if not step:
            check(data[civs:civs + 8 * 0x594], gifted[civs:civs + 8 * 0x594], 'reloaded civilizations')
        treaty = 5 if step else 0x804005
        check(river_relations(data), ((54 + step, 17), (treaty, treaty)), 'gift balance and mutual peace')
        check(struct.unpack_from('<HH', data, 58), (4, 1), 'original entity extents')
        start = unit_offset(data)
        check(struct.unpack_from('<hh2xBBB2xB', data, start + 32),
              (22, 10, 0, 2, 0, 255 if step else 6), 'scripted destination then Space')
        check(owned_cities(data, 1), [(11, 13, b'')], 'AI city')
        check(struct.unpack_from('<hh', data, start + 4 * 32 + 26), (5 + step, 10 + 2 * step), 'AI production')


def transfer_suffix(before, after, host, skip):
    check(after.startswith(before), True, 'frozen movement prefix')
    kinds = [k for k, _ in river_packets(after[len(before):]) if k not in (21, 43, 44, 105)]
    expected = [7, 37, 7, 37, 14, 15, 22, 4] if host else ([117] if skip else []) + [162, 16]
    check(kinds, expected, 'resynchronization and handoff')


def river_checkpoint(data, human, claimed, spent, direction, gold):
    verify_saved_claims(data[:verify_campaign_events(data)], claimed, 0, 0)
    check(struct.unpack_from('<hh', data, 28), (10, 149), 'transfer date')
    check(tuple(data[46:48]), (7, human), 'transfer seats')
    check(struct.unpack_from('<HH', data, 58), (4, 1), 'transfer slots')
    civs = 12 + 0x14a + 8 * 0xf2
    check([struct.unpack_from('<ih', data, civs + i * 0x594 + 2) for i in (1, 2)],
          [(gold, 2), (67, 1)], 'transfer treasury and tribes')
    start = unit_offset(data)
    check(struct.unpack_from('<hh2xBBB2xB', data, start + 32),
          (22, 10, 0, 2, spent, direction), 'river successor')
    check(owned_cities(data, 1), [(11, 13, b'')], 'transfer city')
    city = data[start + 128:start + 216]
    check(struct.unpack_from('<hh', city, 26), (5, 10), 'one production step')
    return city


def verify_river_transfer(root, entry, checker):
    original = archived_save(root / 'original256', entry['turn10'])
    city = river_checkpoint(original, 4, 4, 0, 255, 5)
    for trial, sample in entry['trials'].items():
        transfer = sample['handoff']
        link = transfer['hostLink']
        for role in ('host', 'guest'):
            host = role == 'host'
            folder = root / (role + trial)
            capture = folder / 'handoff257'
            desktop(capture, link if host else dict(rx=link['tx'], tx=link['rx']), checker)
            previous, = (folder / 'frozen').glob('*tx.bin')
            current, = capture.glob('*tx.bin')
            transfer_suffix(previous.read_bytes(), current.read_bytes(), host, trial == '256')
            save = archived_save(folder / 'store/scenarios/Riv229', transfer[role]['save'])
            check(river_checkpoint(save, 6 if host else 4, 6, 6 if host else 0,
                                   255 if trial == '256' else 6, 4), city, 'original AD 149 city')
            for phase in ('sync', 'transfer', 'input'):
                raw = (folder / (phase + '257.json')).read_bytes()
                check(hashlib.sha256(raw).hexdigest(), transfer[role][phase], phase)
                state = json.loads(raw)
                play = state['play']
                check((play['Turn'], play['CompletedRounds'], play['Stopped']),
                      (10, 1, host and phase != 'sync'), phase)
                check(state['automation']['Status'], 'Ready' if host else sample['status'], 'task state')
                if phase != 'transfer':
                    check(play['CanAct'], host == (phase == 'sync'), 'turn authority')
                if phase == 'transfer':
                    check(state['message'], 'Host transfer sent.' if host else 'You are now hosting.', phase)
    join = root / 'join257'
    desktop(join / 'handoff257', entry['join'], checker)
    path, = (join / 'handoff257').glob('*rx.bin')
    promoted = archived_save(root / 'guest256b/store/scenarios/Riv229',
                             entry['trials']['256b']['handoff']['guest']['save'])
    check(profile_masks(checker, path, promoted), (10, 7, 4, 6, 0), 'claimed after promotion')
    raw = (join / 'failed.json').read_bytes()
    check(hashlib.sha256(raw).hexdigest(), entry['join']['failed'], 'join observation')
    check(json.loads(raw)['message'], 'No civilizations are available.', 'no free seat')


def verify_campaign_city(directory, validation, checker):
    entry = json.loads((validation / 'm6-windows-campaign-city-2026-12-22.json').read_bytes())
    records = {}
    for turn in range(5, 9):
        save = archived_save(directory / 'original251', entry['original'][f'turn{turn}.NET'])
        records[turn] = campaign_city_record(save, turn, 4, turn - 5, turn - 5, (6, 0))
    resources = json.loads((validation / 'm6-windows-campaign-2026-12-22.json').read_bytes())
    client = json.loads((validation / 'm6-windows-client-save-2026-12-22.json').read_bytes())
    rules = (directory / 'direct229/RULES.TXT').read_bytes()
    check(hashlib.sha256(rules).hexdigest(), resources['rules'], 'original campaign rules')
    palace = b'improvements 1,10,1,nil'
    check(rules.count(palace), 1, 'Palace upkeep row')
    for trial, capture, cost in [(251, entry, 1), (252, entry['zeroUpkeep'], 0)]:
        expected = rules if cost else rules.replace(palace, b'improvements 1,10,0,nil')
        for role in ('host', 'guest'):
            scenario = directory / f'{role}{trial}' / 'store/scenarios/Riv229'
            check((scenario / 'RULES.TXT').read_bytes(), expected, 'only Palace upkeep may differ')
            for file, digest in [('EVENTS.TXT', resources['events']), ('campaign.txt', client['campaign.txt'])]:
                check(hashlib.sha256((scenario / file).read_bytes()).hexdigest(), digest, file)
            archived_save(scenario, entry['original']['turn7.NET'])
        verify_city_pair(directory, checker, capture, trial, records, cost)


def verify_city_pair(directory, checker, entry, trial, records, cost):
    host = entry['host']
    for local in (True, False):
        name = ('host' if local else 'guest') + str(trial)
        folder = directory / name
        scenario = folder / 'store/scenarios/Riv229'
        desktop(folder / 'frozen', host if local else dict(rx=host['tx'], tx=host['rx']), checker)
        for i, phase in enumerate(('restored', 'guestTurn', 'upkeep', 'finished')):
            raw = (folder / (phase + '.json')).read_bytes()
            check(hashlib.sha256(raw).hexdigest(), entry[name][phase], phase)
            state = json.loads(raw)
            play, task = state['play'], state['automation']
            # The first resumed client input skips upkeep. The next earns one tax and pays the Palace.
            gold = 2 if i < 2 else 2 + 1 - cost
            identity = ('Scenario Leader 2', 'Scenario People 2', 67) if local else ('Leader', 'tribes 2', gold)
            check((play['Ruler'], play['Civilization'], play['Gold']), identity, phase)
            rounds = min(i, 2) if local else max(0, i - 1)
            active = local == (i in (0, 3))
            check((play['Turn'], play['CompletedRounds'], play['CanAct'], task['CanStart']),
                  (min(7 + i, 9), rounds, active, active), phase)
            status = ('Ready', 'Running', 'Running', 'Completed')[i] if local else 'Ready'
            detail = 'network-steps.lua' + (f' ({rounds} submitted)' if local and i else '')
            check((task['Status'], task['Detail']), (status, detail), phase)
            food = 2 if i < 2 else 3
            check([(c['Name'], c['Size'], c['FoodBox'], c['ShieldBox']) for c in state['cities']['Records']],
                  [] if local else [('', 1, food, 2 * food)], phase)
        for turn in ([9] if local else [8, 9]):
            filename = 'sc_a144.net' if local else f'le_a{99 + turn * 5}.net'
            save = archived_save(scenario, entry[name][filename])
            gold = 2 if turn == 8 else 2 + 1 - cost
            city = campaign_city_record(save, turn, 6, gold, turn - 6, (6, 0) if local else (0, 6))
            check(city, records[turn - 1], 'city at equivalent production step')
    trace, = json.loads((directory / f'host{trial}/frozen/final.json').read_bytes())['turnSignals']
    check([(x['direction'], x['kind'], x['civilization']) for x in trace['signals'] if x['kind'] in (105, 162)],
          [('tx', 105, 2)] + [('tx', 105, 0), ('tx', 105, 1), ('rx', 162, 1), ('tx', 105, 2)] * 2,
          'campaign guest turn grants and finishes')


def verify_campaign_takeover(data, admitted):
    # Frozen V01 replacement, destination and treasury, specific to this run.
    mask, turn, x, spent, order, gold = (6, 10, 69, 3, -1, 25) if admitted else (4, 9, 71, 6, 27, 0)
    verify_saved_claims(data[:verify_campaign_events(data)], mask, 0, 0)
    check(struct.unpack_from('<hh', data, 28), (turn, 99 + turn * 5), 'takeover date')
    check(tuple(data[46:48]), (7, mask), 'takeover seats')
    civs = 12 + 0x14a + 8 * 0xf2
    check(struct.unpack_from('<ih', data, civs + 0x594 + 2), (gold, 9), 'replacement tribe')
    check(struct.unpack_from('<ih', data, civs + 2 * 0x594 + 2), (67, 1), 'promoted tribe')
    start = unit_offset(data)
    check(struct.unpack_from('<hh2xBBB6xb2xhh', data, start),
          (x, 13, 0, 1, spent, order, 69, 13), 'inherited go-to')
    check(struct.unpack_from('<hh2xBB', data, start + 32), (26, 10, 0, 2), 'promoted unit')


def verify_campaign_transfer(directory, validation, checker):
    entry = json.loads((validation / 'm6-windows-campaign-transfer-2026-12-22.json').read_bytes())
    links = entry['connections']
    reverse = [dict(rx=c['tx'], tx=c['rx']) for c in links]
    desktop(directory / 'resume231/frozen232', reverse[0], checker)
    desktop(directory / 'join231/frozen232', entry, checker)
    desktop(directory / 'back232/frozen232', dict(connections=reverse[1:]), checker)
    trace = json.loads((directory / 'join231/frozen232/final.json').read_bytes())
    transfer, sync = trace['turnSignals']
    check([(x['direction'], x['kind']) for x in transfer['signals'] if x['kind'] in (162, 14, 16, 15)],
          [('tx', 162)] * 4 + [('rx', 14), ('tx', 16), ('rx', 15)], '231 and 232 submissions and handoff')
    check([(x['direction'], x['kind']) for x in sync['signals'] if x['kind'] in (101, 156, 102)],
          [('tx', 101), ('tx', 156), ('tx', 102)], 'host resync')
    profiles = {hashlib.sha256(p.read_bytes()).hexdigest(): profile_masks(checker, p)
                for p in (directory / 'back232/frozen232').glob('tcp-*-rx.bin')}
    check([profiles[c['tx']['sha256']] for c in links[1:]],
          [(8, 7, 4, 6, 0), (9, 7, 4, 4, 2)], 'available before and after restart')

    def snapshot(name, phase):
        raw = (directory / name / (phase + '.json')).read_bytes()
        check(hashlib.sha256(raw).hexdigest(), entry[name][phase], phase)
        return json.loads(raw)

    for phase, promoted in [('beforeTransfer', False), ('afterTransfer', True)]:
        old = snapshot('resume231', phase)['play']
        check((old['Turn'], old['CanAct'], old['Stopped']), (8, not promoted, promoted), 'old host')
        state = snapshot('join231', phase)
        task = state['automation']
        check((state['play']['CanAct'], task['Status'], task['Paused'], task['Detail']),
              (promoted, 'Paused', True, 'network-steps.lua (1 submitted)'), phase)
    for phase, turn, can_act in [('resumed', 9, True), ('sync', 9, True), ('admitted', 10, False)]:
        state = snapshot('join231', phase)
        play, task = state['play'], state['automation']
        check((play['Turn'], play['Observation']['Observer']['Value'], play['Gold'], play['CanAct'],
               task['Status'], task['Detail']), (turn, 2, 67, can_act, 'Completed', 'network-steps.lua (2 submitted)'), phase)
    check(snapshot('back232', 'noSeat')['message'], 'No civilizations are available.', 'first choice')
    check(snapshot('back232', 'available')['message'], 'Select a civilization and confirm your choice.', 'retry')
    for phase, admitted in [('sync', False), ('admitted', True)]:
        play = snapshot('back232', phase)['play']
        unit = play['Units'][0]['Unit']
        check((play['Civilization'], play['CanAct'], play['Turn'], play['Gold'], unit['Position']['X'],
               unit['MovesUsed'], unit['Orders']), ('tribes 9', admitted, 10, 25, 69, 3, -1) if admitted
              else ('tribes 9', admitted, 9, 0, 71, 6, 27), phase)
        folder, key = ('back232', 'le_a149.net') if admitted else ('join231', 'sc_a144.net')
        verify_campaign_takeover(archived_save(directory / folder / 'store/scenarios/Riv229', entry[key]), admitted)


def verify_campaign_resume(directory, validation):
    trial = directory / 'campaign-original'
    entry = json.loads((validation / 'm6-windows-campaign-2026-12-22.json').read_bytes())
    previous = json.loads((validation / 'm6-windows-2026-12-21.json').read_bytes())
    scenario = trial / 'SCENARIO' / 'Rivers'
    for name in ('rules', 'events'):
        check(hashlib.sha256((scenario / f'{name.upper()}.TXT').read_bytes()).hexdigest(), entry[name], name)
    saved = (scenario / 'Network-1.NET').read_bytes()
    check(hashlib.sha256(saved).hexdigest(), previous['sessions']['campaign-host']['saveSha256'], 'campaign source')
    for data, turn, humans, enemies in [(saved, 2, 2, 3),
                                       (archived_save(trial / 'checkpoints', entry['second']), 2, 4, 1),
                                       (archived_save(trial / 'checkpoints', entry['third']), 3, 4, 1)]:
        verify_campaign_events(data)
        check(struct.unpack_from('<hh', data, 28), (turn, 99 + 5 * turn), 'campaign calendar')
        check((data[46], data[47], data[49]), (7, humans, enemies), 'campaign seats')
        check(struct.unpack_from('<i', data, 12 + 0x14a + 8 * 0xf2 + 2 * 0x594 + 2)[0], 67,
              'campaign award after load')


def verify_campaign_wire(directory, direction):
    trace = json.loads((directory / 'final.json').read_bytes())
    stream, = [r for r in trace['streams'] if r['file'].endswith(f'-{direction}.bin')]
    wire = (directory / stream['file']).read_bytes()
    publications = []
    for frame in stream['trace']['frames']:
        kind = frame.get('kind')
        if kind in (7, 9):
            pool, = [s for s in frame['sections'] if s['id'] == 23]
            publications.append((kind, pool['size'], pool['sent'], pool['computed']))
        elif kind == 37:
            publications.append((kind, *struct.unpack_from('<ii', wire, frame['offset'] + 12 + 16)))
    # N02 full images carry the preceding checksum, even after a new event pass.
    initial = 3519517376
    check(publications, [(9, 50000, initial, initial), (7, 50000, initial, initial), (37, 1, 2),
                         (7, 50000, initial, initial + 0x2000), (37, 1, 2)], 'campaign event publications')


def verify_departure(before, after):
    for data, turn, humans in [(before, 1, 6), (after, 2, 2)]:
        check(struct.unpack_from('<hh', data, 28), (turn, -4020 + 20 * turn), 'departure date')
        check(struct.unpack_from('<BB', data, 46), (7, humans), 'departure roster')


def verify_simultaneous_task(directory, saved, resumed):
    for label, turn, paused, submissions in [('paused', 1, True, 1), ('promoted', 1, True, 1),
                                             ('continued', 3, False, 2)]:
        state = json.loads((directory / f'{label}.json').read_bytes())
        play, task = state['play'], state['automation']
        check((play['Turn'], play['Observation']['Observer']['Value'], play['Ruler'], play['Civilization']),
              (turn, 2, 'Hammurabi', 'Babylonians'), label)
        check((task['Status'], task['Paused'], task['Detail']),
              ('Paused' if paused else 'Completed', paused, f'network-steps.lua ({submissions} submitted)'), label)
        check([(u['Unit']['Token']['Value'], u['Unit']['Position']) for u in play['Units']],
              [(2, {'X': 24, 'Y': 10})], 'settler across transfer')
        if label == 'promoted':
            check(state['message'], 'You are now hosting.', label)
        if label == 'continued':
            check(play['CanAct'], True, 'local input after script completion')
    for data, turn, year, opponents in [(saved, 3, -3960, 6), (resumed, 5, -3920, 3)]:
        check(struct.unpack_from('<hh', data, 28), (turn, year), 'simultaneous date')
        check(struct.unpack_from('<4B', data, 46), (0x1f, 4, 0x1f, opponents), 'simultaneous roster')
    check(owned_cities(saved, 2), [], 'pre-founding save')
    check(owned_cities(resumed, 2), [(24, 10, b'Babylon')], 'original autosave')


def linux_captures(root, manifest_path, checker):
    manifest = json.loads(manifest_path.read_bytes())
    for trial, entry in manifest.items():
        desktop(root / trial, entry, checker)
        for name, digest in entry['files'].items():
            check(hashlib.sha256((root / trial / name).read_bytes()).hexdigest(), digest, name)


def verify_founding_task(folder):
    def snapshot(name):
        return json.loads((folder / (name + '.json')).read_bytes())

    initial = snapshot('draft')['command']
    for label in ('draft', 'edited', 'lost', 'offered', 'queued', 'requested', 'replied',
                  'founded', 'complete', 'transfer', 'sent'):
        state = snapshot(label)
        script = state['automation']
        status = 'Completed' if label in ('complete', 'transfer', 'sent') else 'Running'
        check((script['Status'], script['Detail']), (status, 'found355.lua (1 submitted)'), label)
        turn = 2 if label in ('founded', 'complete', 'transfer', 'sent') else 1
        check(state['play']['Turn'], turn, label)
        if turn == 1:
            command = state['command']
            check(command['Correlation'], initial['Correlation'], 'same pending command')
            if label == 'replied':
                check(state['prompt'], 'City: haven', 'single answer')
                check(command['Interaction']['Id'] != initial['Interaction']['Id'], True, 'new notice')
            else:
                check(command['Interaction']['Id'], initial['Interaction']['Id'], 'same naming interaction')
                check((state['prompt'], state['textInput']['enabled']), ('Name the new city', True), label)
    check(snapshot('lost')['message'], 'i disconnected.', 'original loss')
    check(snapshot('complete')['play']['CanAct'], True, 'input returned')
    check(snapshot('sent')['message'], 'Host transfer sent.', 'transfer after script completion')
    original, returned = snapshot('final')['turnSignals']
    check([s['kind'] for s in original['signals']], [22, 156, 139, 140, 141, 142], 'departure')
    check([s['kind'] for s in returned['signals']], [101, 22, 156, 102, 139, 140, 141, 142, 143, 14, 16, 15, 22],
          'running return, movement and promotion')

    def city(name, turn, mask):
        data = (folder / name).read_bytes()
        check((struct.unpack_from('<h', data, 28)[0], data[47]), (turn, mask), name)
        units, cities = struct.unpack_from('<hh', data, 58)
        check(cities, 1, 'one city')
        offset = unit_offset(data) + 32 * units
        row = data[offset:offset + 88]
        check((struct.unpack_from('<hh', row), row[8], row[32:48].split(b'\0')[0]),
              ((51, 31), 1, b'haven'), name)
        return row

    host = city('ui/host/Network-1.NET', 2, 6)
    check(city('guest.NET', 2, 6), host, 'scripted host and original guest city')
    successor = city('successor.NET', 3, 4)
    check([(i, a, b) for i, (a, b) in enumerate(zip(host, successor)) if a != b],
          [(5, 0, 64), (26, 2, 6), (28, 0, 15)], 'successor city changes')


def verify_founding_loss(root, trial):
    folder = root / trial
    allocated = trial == 'lxpending'

    def snapshot(label):
        return json.loads((folder / (label + '.json')).read_bytes())

    check((folder / 'input.NET').read_bytes(), (root / 'lxreceipt/guest.NET').read_bytes(), 'original reload')
    if allocated:
        check(snapshot('ready')['play']['Units'][0]['MovesLeft'], 0, 'spent settler')
        check(snapshot('started')['automation']['Detail'], 'player_step_command_rejected:unit_not_selectable',
              'spent settler refused')
    pending = snapshot('pending')
    task = pending['automation']
    check((task['Status'], task['Detail'], pending['play']['Turn']), ('Running', 'found355.lua (1 submitted)', 3),
          'pending founding')
    if allocated:
        edited = snapshot('edited')
        check(edited['command']['Correlation'], pending['command']['Correlation'], 'same founding')
        check((edited['prompt'], edited['textInput']['enabled']), ('Name the new city', True), 'editable name')
    else:
        held = snapshot('held')
        check(held['command']['Correlation'], pending['command']['Correlation'], 'same allocation')
        check((held['command']['Status'], held['prompt']), (1, None), 'waiting for allocation')
    lost = snapshot('lost')
    check((lost['kind'], lost['play']['Stopped'], lost['play']['CanAct'], lost.get('prompt'), lost.get('textInput')),
          ('network-disconnected', True, False, None, None), 'lost host during founding')
    check(lost['automation'], dict(Status='Stopped', Detail='Network session ended', CanStart=False,
                                   CanPause=False, CanCancel=False, Paused=False), 'retired automation')
    check(snapshot('after')['kind'], 'new-game-setup', 'return to setup')
    link, = snapshot('final')['turnSignals']
    for direction, expected in [('tx', [(59, (71, 5, 2))]), ('rx', [(60, (1, 2, 0))] if allocated else [])]:
        packets = river_packets((folder / f"{link['link']}-{direction}.bin").read_bytes())
        check([(n, struct.unpack_from('<3i', body)) for n, body in packets if n in (55, 56, 59, 60)],
              expected, 'allocation without a final answer')


def verify_founding_handoff(root):
    folder = root / 'lxhandoff'

    def snapshot(label):
        return json.loads((folder / (label + '.json')).read_bytes())

    check((folder / 'input.NET').read_bytes(), (root / 'lxreceipt/guest.NET').read_bytes(), 'same original save')
    pending = snapshot('pending')['command']
    for label in ('pending', 'edited', 'quit', 'answered', 'report', 'left', 'promoted', 'play4'):
        state = snapshot(label)
        script = state['automation']
        status = 'Completed' if label in ('promoted', 'play4') else 'Running'
        check((script['Status'], script['Detail']), (status, 'found355.lua (1 submitted)'), label)
        if label in ('pending', 'edited', 'quit', 'answered'):
            check(state['command']['Correlation'], pending['Correlation'], 'single city request')
            if label != 'answered':
                check(state['command']['Interaction']['Id'], pending['Interaction']['Id'], 'name through quit')
    check(snapshot('answered')['prompt'], 'City: reed', 'guest answer')
    check(snapshot('left')['message'], 'You are now hosting.', 'guest promotion')
    check(snapshot('play4')['play']['CanAct'], True, 'continued input')
    link, = snapshot('final')['turnSignals']
    for direction, expected in [('tx', [143, 59, 55, 143, 16]), ('rx', [60, 56, 14, 15])]:
        packets = river_packets((folder / f"{link['link']}-{direction}.bin").read_bytes())
        check([n for n, _ in packets if n in (14, 15, 16, 55, 56, 59, 60, 143)], expected,
              'found once before transfer')
    for name, turn in [('b3.NET', 3), ('ui/join/Network-2.NET', 4)]:
        data = (folder / name).read_bytes()
        check((struct.unpack_from('<h', data, 28)[0], data[47]), (turn, 4), name)
        units, cities = struct.unpack_from('<hh', data, 58)
        offset = unit_offset(data) + units * 32
        check([(struct.unpack_from('<hh', data, k), data[k + 8], data[k + 32:k + 48].split(b'\0')[0])
               for k in range(offset, offset + cities * 88, 88)],
              [((51, 31), 1, b'haven'), ((71, 5), 2, b'reed')], 'two retained cities')


def verify_linux_naming(root, validation, checker):
    linux_captures(root, validation / 'm6-linux-naming-2026-12-24.json', checker)
    verify_founding_task(root / 'lxreceipt')
    verify_founding_handoff(root)
    for trial in ('lxpending', 'lxallocation'):
        verify_founding_loss(root, trial)
    first = root / 'lxname'

    def snapshot(folder, name):
        return json.loads((folder / (name + '.json')).read_bytes())

    original = snapshot(first, 'draft')
    for name in ('draft', 'lost', 'queued', 'requested'):
        state = snapshot(first, name)
        check(state['command']['Interaction']['Id'], original['command']['Interaction']['Id'], name)
        check((state['prompt'], state['textInput']['enabled']), ('Name the new city', True), name)
    check(snapshot(first, 'lost')['message'], 'i disconnected.', 'loss during naming')
    city, = snapshot(first, 'founded')['cities']['Records']
    check((city['Name'], city['Position']), ('haven', dict(X=62, Y=34)), 'Roman draft committed')
    check(snapshot(first, 'reclaimed')['play']['CanAct'], True, 'interactive host after return')

    def cities(path, turn, humans, count):
        data = path.read_bytes()
        check((struct.unpack_from('<h', data, 28)[0], data[47]), (turn, humans), path.name)
        units, end = struct.unpack_from('<hh', data, 58)
        check(end, count, 'city bound')
        start = 41260 + units * 32  # F06, this map only
        records = [data[start + j * 88:start + (j + 1) * 88] for j in range(end)]
        check([(struct.unpack_from('<hh', r), r[8], r[32:48].split(b'\0')[0]) for r in records],
              [((62, 34), 1, b'haven'), ((16, 14), 2, b'')][:count], path.name)
        return records

    source = first / 'ui/host/Network-1.NET'
    host = cities(source, 2, 6, 1)
    early, = cities(first / 'received.NET', 2, 6, 1)
    roman, = cities(first / 'guest.NET', 2, 6, 1)
    check([roman], host, 'Roman record after joining')
    check([(i, a, b) for i, (a, b) in enumerate(zip(early, roman)) if a != b],
          [(26, 0, 2)], 'only food changed from original autosave to manual save')
    cities(first / 'successor.NET', 3, 4, 2)
    cities(first / 'turn4.NET', 4, 4, 2)
    cities(root / 'lxquick/successor.NET', 4, 4, 2)
    cities(root / 'lxplain/guest.NET', 4, 6, 2)
    cities(root / 'lxplain/ui/host/Network-1.NET', 4, 6, 2)

    fixed = root / 'lxtail'
    for name in ('guest.NET', 'auto.NET', 'ui/host/Network-1.NET'):
        _, second = cities(fixed / name, 4, 6, 2)
        tail = b'\0abylon' if name != 'ui/host/Network-1.NET' else b''
        check(second[32:48], tail.ljust(16, bytes(1)), name)
    saved, resumed = root / 'lxbytes', root / 'lxreload'
    before = cities(saved / 'guest.NET', 4, 6, 2)
    check(before[1][32:48], b'\0abylon'.ljust(16, bytes(1)), 'received city field')
    for name in ('auto.NET', 'ui/host/Network-1.NET'):
        check(cities(saved / name, 4, 6, 2), before, name)
    check((resumed / 'ui/resume.net').read_bytes(), (saved / 'guest.NET').read_bytes(), 'original save input')
    after = cities(resumed / 'guest.NET', 4, 6, 2)
    check(cities(resumed / 'ui/host/Network-1.NET', 4, 6, 2), after, 'reloaded city records')
    check(after[1], before[1], 'Babylonian city after reload')
    check([(i, a, b) for i, (a, b) in enumerate(zip(before[0], after[0])) if a != b],
          [(26, 8, 10), (28, 9, 0)], 'observed Roman startup changes')
    for folder, expected in ((saved, (-200, -200, 0, 1)), (resumed, (62, 34, 2, 1))):
        for name in ('guest.NET', 'ui/host/Network-1.NET'):
            data = (folder / name).read_bytes()
            check(struct.unpack_from('<h', data, 58)[0], 1, 'one unit slot')
            check(struct.unpack_from('<hh2xBB', data, 41260), expected, 'Roman production on entry')
    joined, = snapshot(resumed, 'final')['turnSignals']
    check([s['kind'] for s in joined['signals']], [22, 156, 139, 140, 141, 142], 'reloaded startup')
    # Independent original LAN peers using the same input, no desktop in play.
    pair = root / 'lxpair'
    hashes = json.loads((validation / 'm6-linux-original-pair-2026-12-24.json').read_bytes())
    for name, digest in hashes.items():
        check(hashlib.sha256((pair / name).read_bytes()).hexdigest(), digest, name)
    check((pair / 'input.NET').read_bytes(), source.read_bytes(), 'unchanged original-only input')
    early = (pair / 'host.NET').read_bytes()
    check(struct.unpack_from('<hh', early, 28), (3, -3960), 'early original host')
    check(early[41412:41428], b'Babylon'.ljust(16, bytes(1)), 'default before guest publication')
    original_pair = cities(pair / 'guest4.NET', 4, 6, 2)
    check(cities(pair / 'host4.NET', 4, 6, 2), original_pair, 'original peers agree after movement')
    for name, turn in [('guest.NET', 3), ('auto.NET', 4), ('host4.NET', 4)]:
        check(cities(pair / name, turn, 6, 2)[1][32:48], before[1][32:48], 'original blank and retained suffix')
    check(original_pair[0], before[0], 'matching Roman record')
    check([(i, a, b) for i, (a, b) in enumerate(zip(original_pair[1], before[1])) if a != b],
          [(62, 7, 0), (63, 0, 11), (64, 11, 3)] + [(i, 0, 255) for i in range(70, 74)],
          'original versus lxbytes demand and inactive partners')
    fresh = root / 'lxzero'
    current = cities(fresh / 'guest.NET', 4, 6, 2)
    for name in ('auto.NET', 'ui/host/Network-1.NET'):
        check(cities(fresh / name, 4, 6, 2), current, name)
    check(current[0], original_pair[0], 'unchanged Roman record')
    check([(i, a, b) for i, (a, b) in enumerate(zip(original_pair[1], current[1])) if a != b],
          [(62, 7, 0), (63, 0, 11), (64, 11, 3)], 'only demand differs from original')
    for folder in (first, root / 'lxquick', root / 'lxplain', fixed, saved, fresh):
        transfer = folder.name in ('lxname', 'lxquick')
        if folder != first:
            check((folder / 'ui/resume.net').read_bytes(), source.read_bytes(), 'same turn two input')
        check(snapshot(folder, 'sync')['resynchronizationPending'], True, 'queued resync')
        check(snapshot(folder, 'active3')['resynchronizationPending'], False, 'cleared resync')
        report = snapshot(folder, 'final')
        links = report['turnSignals']
        check(len(links), 2 if folder == first else 1, 'number of connections')
        phases = [139, 140, 141, 142, 143]
        if folder == first:
            check([s['kind'] for s in links[0]['signals']], [22, 156] + phases[:-1], 'first guest dropped')
        expected = ([101, 22, 156, 102] if folder == first else [22, 156]) + phases * 2
        expected += [14, 16, 15, 22] if transfer else phases[:-1]
        check([s['kind'] for s in links[-1]['signals']], expected, folder.name)

        # Record the historical blank submitted by the original and the
        # subsequent cleanroom tail clear independently of the visible draft.
        link = links[-1]['link']
        for direction, kind, offset in [('rx', 59, 116), ('tx', 60, 120)]:
            path = folder / (link + '-' + direction + '.bin')
            wire = path.read_bytes()
            frames = next(row['trace']['frames'] for row in report['streams'] if row['file'] == path.name)
            payload, = [body for number, body in river_packets(wire) if number == kind]
            if direction == 'rx':
                check(struct.unpack_from('<3i', payload), (16, 14, 2), 'Babylonian founding request')
            else:
                check(struct.unpack_from('<2i', payload), (1, 2), 'new city slot and bound')
                check(payload[60:76], b'Babylon'.ljust(16, bytes(1)), 'default name returned to guest')
                if folder == fresh:
                    check(payload[96:102], bytes(6), 'inactive partners on creation')
            check(sum(f.get('kind') == kind - 4 for f in frames), 1, 'one settler deletion and reply')
            if direction == 'tx' and folder in (fixed, saved, fresh):
                result = next(i for i, f in enumerate(frames) if f.get('kind') == 60)
                check([c for f in frames[result + 1:] for c in f.get('changes', [])
                       if c['id'] == 6 and c['offset'] < 136 and c['offset'] + c['size'] > 120],
                      [], 'no name echo after initial city allocation')
                continue
            frame, = [f for f in frames if any(c['id'] == 6 and c['offset'] == offset and c['size'] == 8
                                               for c in f.get('changes', []))]
            check(frame['kind'], 21, 'city difference')
            if direction == 'rx':
                check(wire[frame['offset'] + 124:frame['offset'] + 128], b'\0aby', 'guest name prefix')


def verify_linux_loss(root, validation, checker):
    linux_captures(root, validation / 'm6-linux-loss-2026-12-24.json', checker)
    late = root / 'lxstop'
    for name in ('unavailable', 'retry'):
        state = json.loads((late / (name + '.json')).read_bytes())
        check((state['kind'], state['message']), ('new-game-setup', 'No civilizations are available.'), name)
    check(sorted(profile_masks(checker, path) for path in late.glob('tcp-*-rx.bin')),
          [(2, 3, 2, 2, 0), (3, 3, 2, 2, 0)], 'only the original host remains alive')
    check(len(list(late.glob('tcp-*-tx.bin'))), 2, 'same desktop retried once')
    for path in late.glob('tcp-*-tx.bin'):
        check([kind for kind, _ in river_packets(path.read_bytes())], [47, 18, 50], 'no seat claimed')

    folder = root / 'lxabort'
    rx, = folder.glob('tcp-*-rx.bin')
    check(profile_masks(checker, rx), (2, 7, 0, 0, 6), 'both seats offered in the lobby')
    profile, = [body for kind, body in river_packets(rx.read_bytes()) if kind == 6]
    check(profile[262:].split(b'\0')[0].lower(), rb'\scenario\rivers', 'installed campaign')

    def snapshot(name):
        return json.loads((folder / (name + '.json')).read_bytes())

    for name, status, rounds in [('joined', 'Ready', 0), ('active', 'Ready', 0), ('running', 'Running', 1),
                                 ('paused', 'Paused', 1), ('ended', 'Stopped', 1)]:
        state = snapshot(name)
        play, task = state['play'], state['automation']
        check((play['Turn'], play['Observation']['Observer']['Value'], play['Gold'], play['CompletedRounds']),
              (2, 2, 67, rounds), name)
        check((play['CanAct'], play['Stopped'], task['Status'], task['Paused']),
              (name == 'active', name == 'ended', status, status == 'Paused'), name)
        if name in ('running', 'paused'):
            check(task['Detail'], 'Submitted turn 2', name)
    ended = snapshot('ended')
    check((ended['kind'], ended['message']), ('network-disconnected', 'Lost connection to the host.'), 'loss')
    check(ended['automation'], dict(Status='Stopped', Detail='Network session ended', CanStart=False,
                                    CanPause=False, CanCancel=False, Paused=False), 'released controller')
    back = snapshot('back')
    check((back['kind'], back['controls']['network']['enabled']), ('new-game-setup', True), 'return to setup')
    trace, = snapshot('final')['turnSignals']
    check([(s['direction'], s['kind']) for s in trace['signals']],
          [('rx', 22), ('rx', 156), ('rx', 139), ('tx', 140), ('rx', 141), ('rx', 142), ('tx', 143)],
          'one movement completion without handoff')
    tx, = folder.glob('tcp-*-tx.bin')
    check([body for kind, body in river_packets(tx.read_bytes()) if kind == 143],
          [struct.pack('<7i', 2, 0, 0, 0, 0, 0, 0)], 'seat two only')


def verify_linux_solo(root, validation, checker):
    from PIL import Image

    verify_linux_wait(root, validation, checker)
    manifest = json.loads((validation / 'm6-linux-solo-2026-12-24.json').read_bytes())
    for name, digest in manifest.items():
        check(hashlib.sha256((root / name).read_bytes()).hexdigest(), digest, name)

    folder = root / 'lxsolo'
    check(list(folder.glob('tcp-*.bin')), [], 'no captured guest link')
    check('Owned native window:' in (folder / 'launcher.log').read_text(), False, 'no desktop launch')
    check((folder / 'ready').exists(), False, 'desktop launch gate remained closed')
    samples = [int(line) for line in (folder / 'display.log').read_text().splitlines() if line.isdigit()]
    check(samples, list(map(int, (folder / 'samples.log').read_text().splitlines())), 'capture timestamps')
    check([s - samples[0] for s in samples], [0, 6, 16, 36, 71, 81], 'elapsed wall seconds')
    actions = list(map(int, (folder / 'actions.log').read_text().splitlines()))
    check(samples + actions, sorted(set(samples + actions)), 'save and manual play after deadline')

    check((folder / 'clock70.png').read_bytes(), (root / 'lxwait/expired.png').read_bytes(),
          'same original host frame past the deadline')
    # Compare the original caption to the visually inspected Roman Map (00:59)
    # in 318. Ignore the blinking map selection and differences in PNG encoding.
    for path in [root / 'lxwait/expired.png', *sorted(folder.glob('clock*.png')),
                 folder / 'turn34.png', folder / 'late34.png']:
        with Image.open(path) as frame:
            check(frame.size, (2800, 1172), path.name)
            pixels = frame.crop((1120, 0, 1440, 62)).convert('RGB').tobytes()
            check(hashlib.sha256(pixels).hexdigest(),
                  '6db7a3e5c64f9e4ba1246bd37ae987d68c30bab20f686c726817f136017f00c5', path.name)

    for path, turn, claims in [(root / 'east.net', 31, 10), (folder / 'before.NET', 33, 2),
                               (folder / 'manual.NET', 33, 2), (folder / 'next.NET', 34, 2)]:
        data = path.read_bytes()
        verify_saved_claims(data, claims, 1, 60000)
        check((struct.unpack_from('<hh', data, 28), data[47]), ((turn, -3400 + 20 * (turn - 31)), 2), path.name)
    check((folder / 'deadline.NET').read_bytes(), (folder / 'before.NET').read_bytes(), 'unchanged autosave')

    # LAN control with two originals. These are game-owned saves and
    # observed captions, not a capture of the traffic between originals.
    twins = root / 'lxtwins'
    hashes = json.loads((validation / 'm6-linux-twins-2026-12-24.json').read_bytes())
    for name, digest in hashes.items():
        check(hashlib.sha256((twins / name).read_bytes()).hexdigest(), digest, name)
    check((twins / 'input.NET').read_bytes(), (root / 'east.net').read_bytes(), 'common input')
    seconds = list(map(int, (twins / 'times.log').read_text().splitlines()))
    check(len(seconds), 4, 'number of timed observations')
    check(seconds == sorted(set(seconds)) and seconds[-1] - seconds[0] >= 80, True,
          'continued observation beyond the 60 second limit')
    for name, turn, mask in [('solo', 32, 2), ('join', 33, 10), ('manual', 33, 10), ('next', 34, 10)]:
        data = (twins / (name + '.NET')).read_bytes()
        played = name in ('manual', 'next')
        verify_saved_claims(data, mask, 1, 60000, open_word=-5140 if played else 1)
        check(struct.unpack_from('<i2xhh', data, 12 + 0x14a + 8 * 0xf2 + 3 * 0x594 + 2),
              (112, 0, 8) if played else (110, 34, 46), 'Viking gold and research')
        if name != 'solo':
            x = 65 if played else 63
            check([struct.unpack_from('<hh2xBB', data, 41260 + i * 32) for i in (7, 8)],
                  [(x, 43, 2, 3), (x, 43, 4, 3)], 'saved stack')
        check((struct.unpack_from('<hh', data, 28), data[47]), ((turn, -3400 + 20 * (turn - 31)), mask), name)
    for tag in ('0', '10', '45', '80'):
        check((twins / f'host{tag}.NET').read_bytes(), (twins / 'join.NET').read_bytes(),
              'turn-33 autosave retained')
        for role, digest in [('host', '6db7a3e5c64f9e4ba1246bd37ae987d68c30bab20f686c726817f136017f00c5'),
                             ('guest', '0a6745245548c462ab18b6d18f4bb14d3bccc32a5b03a69a987d79fbe9f6db22')]:
            with Image.open(twins / f'{role}{tag}.png') as frame:
                pixels = frame.crop((1120, 0, 1440, 62)).convert('RGB').tobytes()
                check(hashlib.sha256(pixels).hexdigest(), digest, f'{role} clock at {tag}')


def verify_linux_wait(root, validation, checker):
    linux_captures(root, validation / 'm6-linux-wait-2026-12-24.json', checker)
    folder = root / 'lxwait'

    def snapshot(name):
        return json.loads((folder / (name + '.json')).read_bytes())

    check(snapshot('arrived')['message'], 'Waiting for production…', 'initial wait')
    check(snapshot('active')['turnTimer'] != '', True, 'active clock')
    for name, clock in [('ended', ''), ('expired', 'Time remaining  0:00')]:
        state = snapshot(name)
        play = state['play']
        check((play['Turn'], play['CompletedRounds'], play['CanAct']), (33, 1, False), name)
        check((state['message'], state['turnTimer']), ('Waiting for other players…', clock), name)
    trace, = json.loads((folder / 'final.json').read_bytes())['turnSignals']

    def times(direction, kind):
        return [s['elapsedMs'] for s in trace['signals'] if (s['direction'], s['kind']) == (direction, kind)]

    end, = times('tx', 143)
    check(times('tx', 110), [], 'no guest timer stop')
    check(end < times('rx', 109)[1] < times('rx', 110)[0] - 60000, True, 'host restarted after completion')
    check(len(times('rx', 139)), 2, 'one new production grant')
    check(times('rx', 139)[1] > times('rx', 111)[0], True, 'new production after original save')
    check(snapshot('recovered')['play']['Turn'], 34, 'turn prompt')
    play = snapshot('playable')['play']
    check((play['Turn'], play['CanAct'], play['Gold'], play['Research']['Advance'], play['CompletedRounds']),
          (34, True, 114, 8, 1), 'turn 34 input')


def verify_linux_research(root, validation, checker):
    linux_captures(root, validation / 'm6-linux-research-2026-12-24.json', checker)
    for name, target in [('lxrome', (64, 42)), ('lxeast', (65, 43)), ('lxfull', (65, 43)), ('lxexpiry', (65, 43)),
                         ('lxlimit', (65, 43)), ('lxinherit', (67, 43)), ('lxstudy', None)]:
        verify_viking_research(root / name, target)
    partial, = json.loads((root / 'lxbronze/final.json').read_bytes())['turnSignals']
    check([s['kind'] for s in partial['signals']], [101], 'stopped during admission')


def verify_viking_research(folder, target):

    def observation(stage):
        return json.loads((folder / (stage + '.json')).read_bytes())

    def vikings(data):
        return struct.unpack_from('<i2xhh', data, 12 + 0x14a + 8 * 0xf2 + 3 * 0x594 + 2)

    first, second = ('solo', 'selection') if folder.name == 'lxexpiry' else ('initial', 'choice')
    last = 'research' if folder.name in ('lxfull', 'lxexpiry') else 'joined'
    for name, turn, gold, progress in [(first, 31, 108, 32), (second, 32, 110, 34), (last, 33, 110, 34)]:
        data = (folder / (name + '.NET')).read_bytes()
        check((struct.unpack_from('<h', data, 28)[0], data[47]), (turn, 10 if turn == 33 else 2), name)
        check(vikings(data), (gold, progress, 46), name)
    check(observation('arrived')['play']['Turn'], 32, 'running join')
    if folder.name == 'lxstudy':
        original = observation('research')['command']['Interaction']['Id']
        for stage in ('research', 'confirmed', 'before'):
            state = observation(stage)
            check((state['command']['Interaction']['Id'], state['prompt'], state['play']['Research']['Advance']),
                  (original, 'Choose the next advance.', None), stage)
        for stage, turn, gold, rounds in [('chosen', 33, 112, 0), ('active', 33, 114, 0), ('playable', 34, 116, 1)]:
            play = observation(stage)['play']
            check((play['Turn'], play['Gold'], play['CompletedRounds'], play['Research']['Advance'], play['CanAct']),
                  (turn, gold, rounds, 8, stage != 'chosen'), stage)
            check([item['Id'] for item in play['Research']['Discovered']], [1, 9, 46], 'one discovery')
        check(observation('notice')['message'], 'You are now hosting.', 'promotion after research')
        link, = observation('final')['turnSignals']
        signals = link['signals']
        check([(s['direction'], s['kind']) for s in signals],
              [('rx', n) for n in (101, 22, 156, 102, 109, 139)] +
              [('tx', 140), ('rx', 141), ('rx', 142), ('rx', 14), ('tx', 16), ('rx', 15), ('rx', 22)],
              'production completed before transfer, no movement completion')
        check(signals[6]['elapsedMs'] - signals[5]['elapsedMs'] > 40000, True, 'research held')
        for path, turn, gold, progress in [('promoted.NET', 33, 114, 2), ('ui/join/Network-3.NET', 34, 116, 4)]:
            data = (folder / path).read_bytes()
            check((struct.unpack_from('<h', data, 28)[0], data[47], vikings(data)),
                  (turn, 8, (gold, progress, 8)), path)
        return
    if folder.name == 'lxfull':
        prompts = [json.loads(line.split(' ', 1)[1])[2] for line in (folder / 'clock.log').read_text().splitlines()]
        check('Choose the next advance.' in prompts, True, 'research decision')
    else:
        check(observation('joined')['prompt'], 'Choose the next advance.', 'research decision')
    choice = observation('active')
    check([item['Id'] for item in choice['play']['Research']['Discovered']], [1, 9, 46], 'Map Making')
    check(observation('warrior')['play']['ActiveUnit']['Slot']['Value'], 7, 'selected Warrior')
    promoted = folder.name == 'lxinherit'
    origin = (65, 43) if promoted else (63, 43)
    archer = (65, 43) if folder.name == 'lxexpiry' else origin
    for name, x, y in [('warrior', *origin), ('moved', *target), ('ended', *target)]:
        play = observation(name)['play']
        check((play['Gold'], play['Research']['Advance'], play['CompletedRounds']),
              (112, 8, int(name == 'ended')), name)
        positions = {u['Slot']['Value']: (u['Position']['X'], u['Position']['Y'])
                     for u in (entry['Unit'] for entry in play['Units'])}
        check((positions[7], positions[8]), ((x, y), archer), name)
    expected = 'Waiting for other players…' if promoted else 'Waiting for production…'
    check(observation('ended')['message'], expected, 'completion wait')
    trace, = json.loads((folder / 'final.json').read_bytes())['turnSignals']

    def times(direction, kind):
        return [s['elapsedMs'] for s in trace['signals'] if (s['direction'], s['kind']) == (direction, kind)]

    check(len(times('tx', 143)), 1, 'one Viking completion')
    if folder.name != 'lxrome':
        host_start = times('rx', 109)[-1]
        check(times('tx', 143)[0] < host_start, True, 'guest finished before Caesar acknowledged')
    if promoted:
        check([(s['direction'], s['kind']) for s in trace['signals']][-6:],
              [('tx', 143), ('rx', 109), ('rx', 14), ('tx', 16), ('rx', 15), ('rx', 22)], 'transfer after End')
        check(observation('promoted')['message'], 'You are now hosting.', 'Viking successor')
        for stage, turn, gold, rounds, active in [('promoted', 33, 112, 1, False), ('again', 33, 114, 1, True),
                                                  ('playable', 34, 116, 2, True)]:
            play = observation(stage)['play']
            check((play['Turn'], play['Gold'], play['CompletedRounds'], play['CanAct'], play['Research']['Advance']),
                  (turn, gold, rounds, active, 8), stage)
        data = (folder / 'ui/join/Network-3.NET').read_bytes()
        check((struct.unpack_from('<h', data, 28)[0], data[47], vikings(data)), (34, 8, (116, 4, 8)), 'successor')
        for slot, position, kind in [(7, target, 2), (8, archer, 4)]:
            check(struct.unpack_from('<hhxxBB', data, unit_offset(data) + slot * 32),
                  (*position, kind, 3), 'retained Viking position')
    if folder.name in ('lxfull', 'lxlimit'):
        check(observation('expired')['play']['Turn'], 33, 'before original save')
        check(times('rx', 110)[0] - host_start > 60000, folder.name == 'lxlimit', 'save relative to host deadline')
        check(times('tx', 110), [], 'no guest timer stop')
        if folder.name == 'lxlimit':
            check(observation('expired')['turnTimer'], 'Time remaining  0:00', 'guest deadline')
            check(observation('recovered')['play']['Turn'], 34, 'turn update after manual input')
        data = (folder / 'manual.net').read_bytes()
        check(vikings(data), (112, 0, 8), 'published Bronze Working')
        check(struct.unpack_from('<hhxxBB', data, unit_offset(data) + 7 * 32), (65, 43, 2, 3), 'published Warrior')
        check(struct.unpack_from('<hhxxBB', data, unit_offset(data) + 8 * 32), (63, 43, 4, 3), 'published Archer')


def verify_linux_tasks(root, validation, checker):
    linux_captures(root, validation / 'm6-linux-tasks-2026-12-24.json', checker)
    host, guest = root / 'lxhold', root / 'lxconsole'

    def task(folder, name, turn, rounds, status, detail):
        snapshot = json.loads((folder / (name + '.json')).read_bytes())
        player, script = snapshot['play'], snapshot['automation']
        check((player['Turn'], player['CompletedRounds']), (turn, rounds), name)
        check((script['Status'], script['Detail'], script['Paused']), (status, detail, status == 'Paused'), name)
        return snapshot

    task(guest, 'console', 3, 1, 'Ready', 'network-handoff.lua')
    task(guest, 'script', 4, 2, 'Running', 'Submitted turn 3')
    task(guest, 'pause', 4, 2, 'Paused', 'Submitted turn 3')
    check(json.loads((guest / 'reconnected/eliminated.json').read_bytes())['message'],
          'No civilizations are available.', 'lost civilization')
    after = (guest / 'after.NET').read_bytes()
    check((struct.unpack_from('<h', after, 28)[0], after[46:48]), (5, bytes([3, 2])), 'original elimination')

    def messages(folder, kind):
        return sorted([[body for number, body in river_packets(path.read_bytes()) if number == kind]
                       for path in folder.glob('tcp-*-tx.bin')])

    completion = struct.pack('<7i', 2, 0, 0, 0, 0, 0, 0)
    check(messages(guest, 143), [[completion, completion]], 'console and script on simultaneous guest')
    check(messages(guest / 'reconnected', 143), [[]], 'no command on fresh connection')
    first = 'Submitted turn 1'
    task(host, 'submitted', 1, 0, 'Running', first)
    for name in ('pause', 'departure'):
        task(host, name, 1, 0, 'Paused', first)
    for name in ('solo', 'connecting', 'returned', 'saved'):
        check(task(host, name, 2, 1, 'Paused', first)['play']['CanAct'], True, name)
    for name, turn in [('resumed', 2), ('console', 3), ('manual', 4), ('next', 5)]:
        check(task(host, name, turn, turn - 1, 'Completed', first + '\nSubmitted turn 2')['play']['CanAct'],
              False, name)
    check(messages(host, 105), [[struct.pack('<i', actor) for actor in actors]
                               for actors in ([1, 2], [2, 0, 1, 2, 0, 1, 2])], 'sequential actor notices')
    events = campaign_event_content((root / 'lxfresh/first.NET').read_bytes())
    for save, turn, mask in [('ui/host/scenarios/rivers/Network-1.NET', 2, 2), ('guest.NET', 3, 6)]:
        data = (host / save).read_bytes()
        check((struct.unpack_from('<h', data, 28)[0], data[47]), (turn, mask), save)
        check(campaign_event_content(data), events, 'retained events across return')
        check(struct.unpack_from('<i', data, 12 + 0x14a + 8 * 0xf2 + 2 * 0x594 + 2)[0], 67, save)

    abrupt = root / 'lxbreak'
    task(abrupt, 'submitted', 1, 0, 'Running', first)
    task(abrupt, 'pause', 1, 0, 'Paused', first)
    check(task(abrupt, 'lost', 2, 1, 'Paused', first)['message'], 'i disconnected.', 'original loss')
    for name in ('solo', 'returned', 'saved'):
        check(task(abrupt, name, 2, 1, 'Paused', first)['play']['CanAct'], True, name)
    for name, turn in [('resumed', 2), ('waiting', 2), ('third', 3), ('transfer', 3)]:
        state = task(abrupt, name, turn, turn - 1, 'Completed', first + '\nSubmitted turn 2')
        check(state['play']['CanAct'], name == 'third', name)
    check(state['message'], 'Host transfer sent.', 'returning guest promoted')
    initial, returned = json.loads((abrupt / 'final.json').read_bytes())['turnSignals']
    check([s['kind'] for s in initial['signals']], [22, 156, 105, 105, 22], 'lost link')
    check([s['kind'] for s in returned['signals']],
          [101, 22, 156, 102, 105, 22, 162, 105, 105, 14, 16, 15, 22], 'return and transfer')
    check(messages(abrupt, 105), [[struct.pack('<i', actor) for actor in actors]
                                 for actors in ([1, 2], [2, 0, 1])], 'actors across abrupt loss')
    for save, turn, mask in [('ui/host/scenarios/rivers/Network-1.NET', 2, 2), ('guest.NET', 2, 6),
                             ('successor.NET', 3, 4), ('next.NET', 4, 4)]:
        data = (abrupt / save).read_bytes()
        check(struct.unpack_from('<hh', data, 28), (turn, 99 + 5 * turn), save)
        check(tuple(data[46:48]), (7, mask), save)
        check(campaign_event_content(data), events, 'consumed events across abrupt loss and transfer')
        check(struct.unpack_from('<i', data, 12 + 0x14a + 8 * 0xf2 + 2 * 0x594 + 2)[0], 67, save)

    def flood_save(path, turn, mask, due=2, trigger=4, income=0):
        data = path.read_bytes()
        check((struct.unpack_from('<h', data, 28)[0], data[47]), (turn, mask), path.name)
        title = {2: b'Second', 3: b'Third'}[due]
        strings = b'Flood warning\0' + title + b' flood\0Scenario People 2\0'
        start = len(data) - len(strings) - 2 * 444 - 8
        check(data[start:start + 8], b'EVNT\x02\0\0\0', 'two flood events')
        award = start + 452
        check(struct.unpack_from('<II', data, award), (trigger, 0x49 if turn < due else 0x2049), 'one-shot award')
        check(struct.unpack_from('<i', data, award + 44)[0], due, 'scheduled turn')
        check(struct.unpack_from('<ii', data, award + 376), (2, 17), 'recipient and amount')
        check(data[award + 444:], strings, 'event text')
        check(struct.unpack_from('<i', data, 12 + 0x14a + 8 * 0xf2 + 2 * 0x594 + 2)[0],
              50 if turn < due else 67 + income, 'seat two treasury')

    verify_rivers_founding(root / 'lxsettle', task, flood_save)
    verify_guest_settlement(root, task, flood_save)
    verify_guest_rounds(root, checker, task, flood_save)
    verify_random_flood(root, task)
    verify_step_flood(root / 'lxstepflood', task, flood_save)
    verify_step_return(root / 'lxstepreturn', task, flood_save)
    verify_lan_return(root / 'lxlantask', task, flood_save)
    verify_lan_expiry(root / 'lxlanopen', task, flood_save)
    verify_lan_naming(root / 'lxlanname', task, flood_save)
    verify_lan_naming(root / 'lxlancancel', task, flood_save, cancel=True)
    verify_mixed_offer(root / 'lxreply', task)
    verify_deadline_return(root / 'lxcutclock', task, flood_save)
    for run in ('lxserial', 'lxhandover'):
        verify_sequential_deadline(root / run, task, flood_save)
    scripted = verify_timed_settlement(root / 'lxdeadline', task, flood_save)
    manual = verify_timed_settlement(root / 'lxmanual', task, flood_save)
    check(manual, scripted, 'identical manual and step founding message bodies')

    # The successor received an unconsumed turn-three award on turn two.
    folder = root / 'lxunspent'
    task(folder, 'saved', 2, 1, 'Paused', first)
    done = task(folder, 'transfer', 2, 1, 'Stopped', 'Network session ended')
    check((done['play']['Stopped'], done['message']), (True, 'Host transfer sent.'), 'departing player')
    link, = json.loads((folder / 'final.json').read_bytes())['turnSignals']
    check([s['kind'] for s in link['signals']][-4:], [14, 16, 15, 22], 'original promotion')
    sent = [n for n, _ in river_packets((folder / (link['link'] + '-tx.bin')).read_bytes())]
    check(sent[sent.index(14) - 2:sent.index(14)], [7, 37], 'event pool before handoff')
    check(sent.count(106), 0, 'no event notification from the departing host')
    flood_save(folder / 'ui/host/scenarios/rivers/Network-1.NET', 2, 6, 3)
    flood_save(folder / 'successor.NET', 2, 4, 3)
    flood_save(folder / 'award.NET', 3, 4, 3)
    flood_save(folder / 'next.NET', 4, 4, 3)

    # Reverse roles on exactly the same AD 109 save. The Lua task starts
    # on the new host after the original has completed its departure.
    reverse = root / 'lxinheritance'
    check((reverse / 'input.NET').read_bytes(), (folder / 'ui/host/scenarios/rivers/Network-1.NET').read_bytes(),
          'unchanged input to the original host')
    link, = json.loads((reverse / 'final.json').read_bytes())['turnSignals']
    check([s['kind'] for s in link['signals']], [22, 156, 105, 14, 16, 15, 22], 'cleanroom promotion')
    promoted = task(reverse, 'promoted', 2, 0, 'Ready', 'network-handoff.lua')
    check((promoted['message'], promoted['play']['Gold']), ('You are now hosting.', 50), 'before award')
    event = task(reverse, 'event', 3, 1, 'Running', 'Submitted turn 2')
    check((event['prompt'], event['play']['Gold']), ('Third flood', 67), 'award on promoted desktop')
    finished = task(reverse, 'finished', 4, 2, 'Completed', 'Submitted turn 2\nSubmitted turn 3')
    check((finished['play']['CanAct'], finished['play']['Gold']), (True, 67), 'input after task')
    result = reverse / 'ui/join/scenarios/rivers/Network-2.NET'
    flood_save(result, 4, 4, 3)

    def third_flood(path):
        # Three F06 string presence tokens for the two texts and receiver.
        data = path.read_bytes()
        block = bytearray(data[data.rindex(b'EVNT'):])
        for offset in (8 + 56, 452 + 56, 452 + 372):
            check(any(block[offset:offset + 4]), True, 'live string')
            block[offset:offset + 4] = bytes(4)
        return block

    check(third_flood(result), third_flood(folder / 'next.NET'), 'same event pool on both successors')

    # Same turn-two event, varying the admission time and host build.
    flood_save(root / 'lxevent/before.NET', 1, 6)
    for name in ('lxevent', 'lxcontrol', 'lxgate', 'lxagain'):
        folder = root / name
        opened = task(folder, 'open', 2, 1, 'Paused', first)
        stages = ('lost',) if name == 'lxcontrol' else ('lost', 'queued')
        for stage in stages:
            state = task(folder, stage, 2, 1, 'Paused', first)
            check(state['prompt'], 'Second flood', stage)
            check(state['command']['Interaction']['Id'], opened['command']['Interaction']['Id'], stage)
        if name == 'lxcontrol':
            check(task(folder, 'queued', 2, 1, 'Paused', first)['prompt'], None, 'join after event')
        task(folder, 'saved', 2, 1, 'Paused', first)
        task(folder, 'resumed', 2, 1, 'Completed', first + '\nSubmitted turn 2')
        old, new = json.loads((folder / 'final.json').read_bytes())['turnSignals']
        notice, = [b for n, b in river_packets((folder / (old['link'] + '-tx.bin')).read_bytes()) if n == 106]
        check(notice, struct.pack('<7i', 79, 1, 0, 0, 0, 0, 13) + b'Second flood\0', 'event popup')
        sent = [n for n, _ in river_packets((folder / (new['link'] + '-tx.bin')).read_bytes())]
        received = [n for n, _ in river_packets((folder / (new['link'] + '-rx.bin')).read_bytes())]
        prefix = [7, 37] if name == 'lxevent' else []
        if name != 'lxcontrol':
            prefix += [21, 105, 21, 21, 105, 21]
        check(sent[sent.index(42) + 1:sent.index(101)], prefix, 'before HoldForJoin')
        check([n for n in sent[sent.index(101):sent.index(156)] if n in (10, 7, 37)],
              [10, 7, 37], 'map before image and relink')
        flood_save(folder / 'ui/host/scenarios/rivers/Network-1.NET', 2, 2)
        if name == 'lxevent':
            check(received, [47, 48, 46], 'stalled before first guest response in play')
        else:
            check(received[:4], [47, 48, 46, 43], 'guest replied after admission')
            flood_save(folder / 'guest.NET', 2, 6)
        if name in ('lxgate', 'lxagain'):
            updates = [n for n in sent[sent.index(156):sent.index(14)] if n in (7, 37)]
            check(updates, [7, 37] * (2 if name == 'lxagain' else 1), 'resync and departure images')
            if name == 'lxagain':
                sync = task(folder, 'sync', 3, 2, 'Completed', first + '\nSubmitted turn 2')
                check(sync['message'], 'Sent current world to players.', 'manual resynchronization')
            check([s['kind'] for s in new['signals']][-4:], [14, 16, 15, 22], 'returning successor')
            task(folder, 'transfer', 3, 2, 'Completed', first + '\nSubmitted turn 2')
            flood_save(folder / 'successor.NET', 3, 4)
            flood_save(folder / 'next.NET', 4, 4)


def verify_deadline_return(folder, task, flood_save):
    first, second = json.loads((folder / 'final.json').read_bytes())['turnSignals']
    check([s['kind'] for s in first['signals']], [22, 156, 105, 109], 'guest lost during host movement')
    check([s['kind'] for s in second['signals']],
          [101, 22, 156, 102] + [105, 22, 109, 162, 105, 105, 109] * 2 + [14, 16, 15, 22],
          'release, two guest turns and original takeover')
    check(second['signals'][0]['elapsedMs'] - first['signals'][-1]['elapsedMs'] >= 60000, True,
          'no admission before the deadline')
    for link, expected in [(first, [144]), (second, [135] + [151] * 7 + [148, 101, 10, 7, 37, 156, 102])]:
        sent = river_packets((folder / (link['link'] + '-tx.bin')).read_bytes())
        kinds = [k for k, _ in sent]
        if link is first:
            kinds = kinds[kinds.index(109):]
        else:
            kinds = kinds[:kinds.index(102) + 1]
        check([k for k in kinds if k in (144, 135, 151, 148, 101, 10, 7, 37, 156, 102)], expected,
              'founding interrupted then completed before image')
    detail = 'found355.lua (1 submitted)'
    draft = task(folder, 'draft', 1, 0, 'Running', detail)['command']
    for name, seconds in [('lost', 49), ('queued', 33), ('exp535', 1)]:
        state = task(folder, name, 1, 0, 'Running', detail)
        check((state['prompt'], state['turnTimer']), ('Name the new city', f'Time remaining  0:{seconds:02}'), name)
        check(state['command']['Correlation'], draft['Correlation'], 'same command')
        check(state['command']['Interaction']['Id'], draft['Interaction']['Id'], 'same question')
    expired = task(folder, 'exp545', 1, 0, 'Running', detail)
    check((expired['turnTimer'], expired['prompt'], expired['message']),
          ('Time remaining  0:00', None, 'Waiting for world transfer…'), 'admission at zero')
    check(task(folder, 'arrival', 1, 0, 'Running', detail)['prompt'], 'i has joined the game.', 'released')
    check(task(folder, 'flood', 2, 1, 'Running', detail)['prompt'], 'Second flood', 'one-shot event')
    check(task(folder, 'wait2', 2, 1, 'Completed', detail)['turnTimer'], '', 'stopped during wait')
    check(task(folder, 'transfer', 3, 2, 'Completed', detail)['message'], 'Host transfer sent.', 'handoff')
    for name, turn, mask in [('guest1.NET', 1, 6), ('guest2.NET', 2, 6), ('host2.NET', 2, 6),
                             ('ui/host/scenarios/rivers/Network-1.NET', 3, 6),
                             ('successor.NET', 3, 4), ('next.NET', 4, 4)]:
        path = folder / name
        flood_save(path, turn, mask)
        data = path.read_bytes()
        check(owned_cities(data, 1), [(16, 12, b'reed')], name)
        check(struct.unpack_from('<i264xh', data, data.index(b'EVNT') - 1172 + 48), (60000, 0), 'sequential minute')


def verify_sequential_deadline(folder, task, flood_save):
    link, = json.loads((folder / 'final.json').read_bytes())['turnSignals']
    rounds = [105, 109, 105, 22, 109, 162, 105]
    check([s['kind'] for s in link['signals']], [22, 156] + rounds * 3 + [105, 109, 14, 16, 15, 22],
          'three sequential rounds and original promotion')
    signals = link['signals']
    original = folder.name == 'lxserial'
    if original:
        check(signals[7]['elapsedMs'] - signals[6]['elapsedMs'], 50483, 'original first movement wait')
        incoming = (folder / (link['link'] + '-rx.bin')).read_bytes()
        kinds = [k for k, _ in river_packets(incoming)]
        check(44 in kinds[kinds.index(109):kinds.index(162)], True, 'heartbeat reply before completion')
    detail = 'found355.lua (1 submitted)'
    before, expired = ('exp166', 'exp176') if original else ('exp136', 'exp147')
    for name, seconds, prompt in [(before, 1, 'Name the new city'), (expired, 0, None)]:
        state = task(folder, name, 1, 0, 'Running', detail)
        check((state['turnTimer'], state['prompt']), (f'Time remaining  0:0{seconds}', prompt), name)
    check(task(folder, 'flood', 2, 1, 'Running', detail)['prompt'], 'Second flood', 'turn two')
    for turn in range(2, 5):
        task(folder, f'saved{turn}', turn, turn - 1, 'Completed', detail)
    for turn in (2, 3):
        wait = task(folder, f'wait{turn}', turn, turn - 1, 'Completed', detail)
        check(wait['turnTimer'], 'Time remaining  0:27' if original else '', 'stopped local clock')
        other = task(folder, f'other{turn}', turn, turn - 1, 'Completed', detail)
        check(other['turnTimer'], 'Time remaining  0:28', 'guest movement')
        notice = task(folder, f'turn{turn + 1}', turn + 1, turn, 'Completed', detail)
        check(notice['turnTimer'], 'Time remaining  0:25' if original else 'Time remaining  0:28',
              'local notice sample')
    sent = task(folder, 'transfer', 4, 3, 'Completed', detail)
    check((sent['message'], sent['turnTimer']), ('Host transfer sent.', ''), 'departed host')
    saves = [(f'guest{i}.NET', i, 6) for i in (1, 2, 3)] + [(f'host{i}.NET', i, 6) for i in (2, 3)]
    for name, turn, mask in saves + [('ui/host/scenarios/rivers/Network-1.NET', 4, 6),
                                     ('successor.NET', 4, 4), ('next.NET', 5, 4)]:
        path = folder / name
        flood_save(path, turn, mask)
        data = path.read_bytes()
        check(owned_cities(data, 1), [(16, 12, b'reed')], name)
        check(struct.unpack_from('<i264xh', data, data.index(b'EVNT') - 1172 + 48), (30000, 0), 'sequential clock')


def verify_mixed_offer(folder, task):
    detail = 'found355.lua (1 submitted)'
    check(task(folder, 'city', 1, 0, 'Running', detail)['prompt'], 'City: reed', 'founding')
    check(task(folder, 'event', 2, 1, 'Running', detail)['prompt'], 'Second flood', 'award')
    for label, stage, gold in [('offer', 'Requesting', 50), ('timeout', 'Closed', 50),
                               ('accepted', 'Accepted', 50), ('offered', 'AwaitResponse', 50),
                               ('outcome', 'AwaitOffer', 39), ('review', 'Review', 39),
                               ('treaty', 'Compose', 39), ('settled', 'Closed', 39)]:
        meeting = task(folder, label, 2, 1, 'Completed', detail)['meeting']
        check((meeting['stage'], meeting['Balance']), (stage, gold), label)
        if label == 'timeout':
            check(meeting['Notice'], 'No reply.', 'unanswered audience')

    link, = json.loads((folder / 'final.json').read_bytes())['turnSignals']
    check([s['kind'] for s in link['signals']][-4:], [14, 16, 15, 22], 'promotion')

    def messages(direction):
        return [(n, b) for n, b in river_packets((folder / (link['link'] + '-' + direction + '.bin')).read_bytes())
                if n in (104, 128, 129, 130, 131, 134)]

    def chat(line):
        return 104, struct.pack('<7i', 1, 2, 0, 0, 0, 0, len(line) + 1) + line + b'\0'

    ceasefire = struct.pack('<7i', 6, 2, 1, 1, 6, 12, 0)
    check(messages('rx'), [(128, bytes(28)), (128, struct.pack('<i24x', 1)), (131, b''),
                           (130, ceasefire), (134, ceasefire)], 'original replies')
    check(messages('tx'), [chat(b'Leader Scenario Leader 1 reed'), chat(b'gift'),
                           (130, struct.pack('<7i', 8, 1, 2, 9, 9, 12, 11)), (131, b''), (129, b'')],
          'chat, gift, ceasefire acceptance and close')
    for name, turn, mask, gold in [('h2.NET', 2, 6, 39), ('g2.NET', 2, 6, 39),
                                   ('successor.NET', 2, 4, 39), ('next.NET', 3, 4, 40)]:
        data = (folder / name).read_bytes()
        check((struct.unpack_from('<h', data, 28)[0], data[47]), (turn, mask), name)
        for seat, balance in ((1, gold), (2, 78)):
            row = 12 + 0x14a + 8 * 0xf2 + seat * 0x594
            check(struct.unpack_from('<i', data, row + 2)[0], balance, name)
            check(struct.unpack_from('<I', data, row + 32 + 4 * (3 - seat))[0], 0x403, name)


def verify_random_flood(root, task):
    detail = 'found355.lua (1 submitted)'

    def verify_save(path, turn, mask, consumed, gold):
        data = path.read_bytes()
        check((struct.unpack_from('<h', data, 28)[0], data[47]), (turn, mask), path.name)
        strings = b'Flood warning\0Lucky flood\0Scenario People 2\0'
        offset = len(data) - len(strings) - 2 * 444 - 8
        check(data[offset:offset+8], b'EVNT\x02\0\0\0', path.name)
        award = offset + 452
        check(struct.unpack_from('<II', data, award), (64, 0x2049 if consumed else 0x49), path.name)
        check(struct.unpack_from('<ii', data, award+44), (0, 2), 'random denominator')
        check(struct.unpack_from('<ii', data, award+376), (2, 17), 'award')
        check(data[award+444:], strings, 'event text')
        check(struct.unpack_from('<i', data, 12 + 0x14a + 8 * 0xf2 + 2 * 0x594 + 2)[0], gold, path.name)

    def check_link(folder, direction):
        link, = json.loads((folder / 'final.json').read_bytes())['turnSignals']
        packets = river_packets((folder / (link['link'] + '-' + direction + '.bin')).read_bytes())
        payload = struct.pack('<7i', 79, 1, 0, 0, 0, 0, 12) + b'Lucky flood\0'
        check([b for n, b in packets if n == 106 and b[:4] == payload[:4]], [payload], 'one popup')
        check([s['kind'] for s in link['signals']][-4:], [14, 16, 15, 22], 'transfer')

    host = root / 'lxroll'
    check_link(host, 'tx')
    task(host, 'draft', 1, 0, 'Running', detail)
    check(task(host, 'founded', 1, 0, 'Running', detail)['prompt'], 'City: reed', 'founding')
    task(host, 'transfer', 2, 1, 'Completed', detail)
    for save in ('before.NET', 'guest1.NET'):
        verify_save(host / save, 1, 6, True, 67)
    verify_save(host / 'ui/host/scenarios/rivers/Network-1.NET', 2, 6, True, 67)
    for turn in range(2, 6):
        verify_save(host / f'sole{turn}.NET', turn, 4, True, 67)

    # Historical failure: one original popup, a stale guest flag and
    # a second local award after transfer. Keep the two saves distinct.
    guest = root / 'lxthrow'
    check_link(guest, 'rx')
    task(guest, 'edited', 1, 0, 'Running', detail)
    verify_save(guest / 'input.NET', 1, 6, False, 50)
    for turn in range(2, 6):
        gold = 67 if turn == 5 else 50
        verify_save(guest / f'host{turn}.NET', turn, 6, turn == 5, gold)
        verify_save(guest / f'guest{turn}.NET', turn, 6, False, gold)
    verify_save(guest / 'post.NET', 5, 4, False, 67)
    check(task(guest, 'again', 6, 5, 'Completed', detail)['prompt'], 'Lucky flood', 'duplicate')
    verify_save(guest / 'post7.NET', 7, 4, True, 84)

    fixed = root / 'lxlucky'
    check((fixed / 'input.NET').read_bytes(), (guest / 'input.NET').read_bytes(), 'same starting save')
    check_link(fixed, 'rx')
    check(task(fixed, 'win', 2, 1, 'Running', detail)['prompt'], 'Lucky flood', 'host result')
    task(fixed, 'active2', 2, 1, 'Completed', detail)
    check(task(fixed, 'resume', 2, 1, 'Completed', detail)['play']['CanAct'], True, 'promoted input')
    for name in ('host2.NET', 'guest2.NET'):
        verify_save(fixed / name, 2, 6, True, 67)
    verify_save(fixed / 'post.NET', 2, 4, True, 67)
    for turn in range(3, 8):
        task(fixed, f'next{turn}', turn, turn-1, 'Completed', detail)
        verify_save(fixed / f'post{turn}.NET', turn, 4, True, 67)


def verify_step_flood(folder, task, flood_save):
    first = 'network-steps.lua (1 submitted)'
    second = 'network-steps.lua (2 submitted)'
    check(task(folder, 'flood', 2, 1, 'Running', first)['prompt'], 'Second flood', 'original event')
    for name in ('paused', 'beforequit', 'departure', 'promoted', 'active2'):
        snapshot = task(folder, name, 2, 1, 'Paused', first)
        check(snapshot['play']['Gold'], 67, 'paused award')
    check(snapshot['play']['CanAct'], True, 'successor awaiting local input')
    task(folder, 'resumed', 3, 2, 'Running', second)
    task(folder, 'complete', 3, 2, 'Completed', second)
    trace, = json.loads((folder / 'final.json').read_bytes())['turnSignals']
    check([s['kind'] for s in trace['signals'] if s['direction'] == 'tx'], [162, 16],
          'one remote end and transfer acknowledgement')
    check([s['kind'] for s in trace['signals']][-4:], [14, 16, 15, 22], 'transfer')
    for name, turn, mask in [('input.NET', 1, 6), ('host2.NET', 2, 6), ('post.NET', 2, 4), ('post3.NET', 3, 4)]:
        flood_save(folder / name, turn, mask)
    check((folder / 'daemon.log').read_bytes().count(b'connect failure, error 10051'), 2,
          'failed original Internet returns')


def verify_step_return(folder, task, flood_save):
    second = folder / 'second'
    one = 'network-steps.lua (1 submitted)'
    two = 'network-steps.lua (2 submitted)'
    check(task(folder, 'paused', 2, 1, 'Paused', one)['play']['Gold'], 50, 'before award')
    for name in ('beforequit', 'departure', 'active2', 'admitted'):
        check(task(folder, name, 2, 1, 'Paused', one)['play']['Gold'], 67, 'award while paused')
    task(folder, 'resumed', 3, 2, 'Running', two)
    task(folder, 'complete', 3, 2, 'Completed', two)
    check(task(folder, 'sent', 3, 2, 'Completed', two)['message'], 'Host transfer sent.', 'second transfer')
    task(second, 'joined', 2, 0, 'Ready', 'network-steps.lua')
    task(second, 'active3', 3, 0, 'Ready', 'network-steps.lua')
    task(second, 'paused', 3, 1, 'Paused', one)
    check(task(second, 'promoted', 4, 1, 'Paused', one)['message'], 'You are now hosting.', 'second promotion')
    task(second, 'active4', 4, 1, 'Paused', one)
    task(second, 'resumed', 5, 2, 'Running', two)
    task(second, 'complete', 5, 2, 'Completed', two)
    original, host = json.loads((folder / 'final.json').read_bytes())['turnSignals']
    guest, = json.loads((second / 'final.json').read_bytes())['turnSignals']
    for trace in (original, guest):
        check([s['kind'] for s in trace['signals'] if s['direction'] == 'tx'], [162, 16], 'one remote end')
        check([s['kind'] for s in trace['signals']][-4:], [14, 16, 15, 22], 'orderly transfer')
    for trace in (host, guest):
        check([s['kind'] for s in trace['signals']][:4], [101, 22, 156, 102], 'running join')
    for name, turn, mask in [('input.NET', 1, 6), ('post.NET', 2, 4),
                             ('a3.NET', 3, 6), ('b3.NET', 3, 6), ('b4.NET', 4, 2), ('b5.NET', 5, 2)]:
        flood_save(folder / name, turn, mask)


def verify_lan_return(folder, task, flood_save):
    one = 'network-steps.lua (1 submitted)'
    two = 'network-steps.lua (2 submitted)'
    check(task(folder, 'flood', 2, 1, 'Running', one)['prompt'], 'Second flood', 'original event')
    check(task(folder, 'paused', 2, 1, 'Paused', one)['play']['Gold'], 50, 'before award')
    for name in ('beforequit', 'departure', 'active2', 'admitted'):
        snapshot = task(folder, name, 2, 1, 'Paused', one)
        check(snapshot['play']['Gold'], 67, 'paused award')
        if name == 'departure':
            check(snapshot['prompt'], 'The leader of the Scenario People 1 has left the game. '
                  'The computer will play the Scenario People 1.', 'unnamed ruler')
    check(task(folder, 'resumed', 3, 2, 'Running', two)['prompt'], 'Titan has joined the game.', 'original return')
    task(folder, 'complete', 3, 2, 'Completed', two)
    check(task(folder, 'sent', 3, 2, 'Completed', two)['message'], 'Host transfer sent.', 'return transfer')
    check((folder / 'post.NET').read_bytes()[586], 0, 'empty ruler after promotion')
    flood_save(folder / 'post.NET', 2, 4)
    verify_lan_steps(folder, flood_save, blank=True)


def verify_lan_expiry(folder, task, flood_save):
    one = 'network-steps.lua (1 submitted)'
    two = 'network-steps.lua (2 submitted)'
    turn = 'Leader Scenario Leader 2, it is your turn.'
    event = task(folder, 'flood', 2, 1, 'Running', one)
    held = task(folder, 'beforequit', 2, 1, 'Running', one)
    check((held['prompt'], held['play']['Gold']), ('Second flood', 50), 'held popup')
    check(held['command']['Correlation'], event['command']['Correlation'], 'same popup')
    expired = task(folder, 'still', 2, 1, 'Running', one)
    check((expired['prompt'], expired['play']['Gold']), (None, 67), 'award after expiry')
    check(task(folder, 'quit', 2, 1, 'Running', one)['message'], 'You are now hosting.', 'promotion')
    for name in ('returning', 'selected', 'preclaim'):
        check(task(folder, name, 2, 1, 'Running', one)['prompt'], turn, 'return during turn notice')
    for name in ('waiting', 'afterend'):
        check(task(folder, name, 3, 2, 'Running', two)['prompt'], 'Titan has joined the game.', 'arrival')
    check(task(folder, 'third', 3, 2, 'Running', two)['prompt'], turn, 'third turn')
    task(folder, 'complete', 3, 2, 'Completed', two)
    check(task(folder, 'sent', 3, 2, 'Completed', two)['message'], 'Host transfer sent.', 'transfer back')
    verify_lan_steps(folder, flood_save, blank=False)


def verify_lan_steps(folder, flood_save, blank):
    guest, host = json.loads((folder / 'final.json').read_bytes())['turnSignals']
    for trace, direction in ((guest, 'tx'), (host, 'rx')):
        signals = trace['signals']
        check([s['kind'] for s in signals if s['direction'] == direction], [162, 16], 'one guest end and ack')
        check([s['kind'] for s in signals][-4:], [14, 16, 15, 22], 'orderly transfer')
    check([s['kind'] for s in host['signals'][:4]], [101, 22, 156, 102], 'running join')
    for name, turn, mask in [('input.NET', 1, 6), ('host2.NET', 2, 6),
                             ('room3.NET', 3, 6), ('orig3.NET', 3, 6), ('sole4.NET', 4, 2), ('sole5.NET', 5, 2)]:
        flood_save(folder / name, turn, mask)
        if turn >= 2:
            check((folder / name).read_bytes()[586] == 0, blank, 'seat-one ruler through both transfers')


def verify_lan_naming(folder, task, flood_save, cancel=False):
    detail = 'found355.lua (1 submitted)'
    edited = task(folder, 'edited', 1, 0, 'Running', detail)
    initial = edited['command']
    stages = ('waiting',) if cancel else ('claim', 'joining', 'admitted', 'held')
    for name in ('quit', 'returning', 'selected', *stages):
        state = task(folder, name, 1, 0, 'Running', detail)
        check(state['message'], 'You are now hosting.', name)
        check(state['command']['Correlation'], initial['Correlation'], 'same founding command')
        check(state['command']['Interaction']['Id'], initial['Interaction']['Id'], 'same private editor')
        check((state['prompt'], state['textInput']['enabled']), ('Name the new city', True), name)
    city = 'pine' if cancel else 'reed'
    if cancel:
        # The one-shot fixture asserts that a city was founded. It must not retry.
        detail = 'Lua-CSharp: [string "automation"]:182: assertion failed!'
        ready = task(folder, 'ready1', 1, 0, 'Failed', detail)
        check(ready['play']['CanAct'], True, 'cancel returned control')
        check(ready['play']['ActiveUnit'], edited['play']['ActiveUnit'], 'same settler')
        flood_save(folder / 'cancel.NET', 1, 4)
        check(owned_cities((folder / 'cancel.NET').read_bytes(), 2), [], 'released allocation')
        retry = task(folder, 'retry', 1, 0, 'Failed', detail)['command']
        check(retry['Correlation'] != initial['Correlation'], True, 'new manual command')
        initial = retry
    status = 'Failed' if cancel else 'Running'
    report = task(folder, 'confirmed', 1, 0, status, detail)
    check(report['command']['Correlation'], initial['Correlation'], 'same command on confirmation')
    check(report['prompt'], 'City: ' + city, 'city report')
    flood = task(folder, 'afterretry' if cancel else 'flood', 2, 1, status, detail)
    check(flood['prompt'], 'Second flood', 'award')
    check(task(folder, 'notice', 2, 1, status, detail)['prompt'], 'Titan has joined the game.', 'arrival')
    if not cancel:
        status = 'Completed'
        task(folder, 'complete', 2, 1, status, detail)
        check(task(folder, 'sync', 2, 1, status, detail)['message'], 'Sent current world to players.', 'sync')
    check(task(folder, 'sent', 2, 1, status, detail)['message'], 'Host transfer sent.', 'transfer back')

    guest, host = json.loads((folder / 'final.json').read_bytes())['turnSignals']
    sync = [] if cancel else [7, 37]
    for link, direction, expected in (
            (guest, 'tx', [59, 16]), (guest, 'rx', [37, 60, 14, 15]),
            (host, 'rx', [162, 16]), (host, 'tx', [101, 7, 37, 102, 7, 37, *sync, 7, 37, 14, 15])):
        data = (folder / (link['link'] + '-' + direction + '.bin')).read_bytes()
        check([k for k, _ in river_packets(data) if k in (7, 14, 15, 16, 37, 55, 56, 57, 58, 59, 60, 101, 102, 162)],
              expected, 'allocation, join and transfers')
    flood_save(folder / 'input.NET', 1, 6)
    host_save = (folder / 'host2.NET').read_bytes()
    saves = [('orig2.NET', 2), ('host2.NET', 2), ('sole3.NET', 3), ('sole4.NET', 4)]
    if not cancel:
        saves.append(('sole5.NET', 5))
    for name, turn in saves:
        data = (folder / name).read_bytes()
        flood_save(folder / name, turn, 6 if turn == 2 else 2, income=max(0, turn - 3))
        check(owned_cities(data, 2), [(40, 4, city.encode())], 'one guest settlement')
        check(data[27716:39716] == host_save[27716:39716], True, 'all map tiles')
        if turn == 3:
            check(data[41380:41468], host_save[41380:41468], 'city on return to original')


def verify_timed_settlement(folder, task, flood_save):
    trace, = json.loads((folder / 'final.json').read_bytes())['turnSignals']
    check([s['kind'] for s in trace['signals']],
          [22, 156] + [139, 140, 141, 142, 109, 109, 143] * 4 + [14, 16, 15, 22],
          'four simultaneous rounds and original promotion')
    scripted = folder.name == 'lxdeadline'
    if scripted:
        rejected = 'player_step_command_rejected:unit_not_selectable'
        initial = task(folder, 'submitted', 1, 0, 'Failed', rejected)
        check(initial['play']['Units'][0]['MovesLeft'], 0, 'no movement on entry')
        check(task(folder, 'flood', 2, 1, 'Failed', rejected)['prompt'], 'Second flood', 'event after expiry')
        samples = ('exp177', 'exp187')
        timer = 'Time remaining  0:26'  # Captured before the stopped clock fix.
    else:
        for name in ('wait1', 'wait2', 'released'):
            wait = task(folder, name, 1, 0, 'Ready', 'found355.lua')
            check((wait['turnTimer'], wait['message']), ('Time remaining  0:00', 'Waiting for other players…'), name)
        check(task(folder, 'enter', 2, 1, 'Ready', 'found355.lua')['prompt'], 'Second flood', 'guest completion')
        samples = ('exp225', 'exp236')
        timer = ''
    leader = b'Scenario Leader 2' if scripted else b''
    incoming = (folder / (trace['link'] + '-rx.bin')).read_bytes()
    info, = [body for kind, body in river_packets(incoming) if kind == 46]
    check(info[16:40].split(b'\0')[0], leader, 'name from original')
    signals = trace['signals']
    for i in range(4):
        first, last, done = signals[6 + 7 * i:9 + 7 * i]
        check(sorted([first['direction'], last['direction']]), ['rx', 'tx'], 'both clocks started')
        elapsed = done['elapsedMs'] - last['elapsedMs']
        check((done['direction'], elapsed > 30000), ('rx', not scripted), 'guest completion after later start')
    detail = 'found355.lua (1 submitted)' if scripted else 'found355.lua'
    running, completed = ('Running', 'Completed') if scripted else ('Ready', 'Ready')
    draft = task(folder, 'draft', 3, 2, running, detail)
    for name, seconds, prompt in [(samples[0], 1, 'Name the new city'), (samples[1], 0, None)]:
        state = task(folder, name, 3, 2, running, detail)
        check((state['turnTimer'], state['prompt']), (f'Time remaining  0:0{seconds}', prompt), name)
        if seconds or scripted:
            check(state['command']['Correlation'], draft['command']['Correlation'], 'same founding command')
    check(task(folder, 'outcome', 4, 3, running, detail)['prompt'], 'Choose the next advance.', 'private research')
    task(folder, 'saved4', 4, 3, completed, detail)
    sent = task(folder, 'stopped', 4, 4, completed, detail)
    check((sent['play']['Stopped'], sent['message'], sent['turnTimer']),
          (True, 'Host transfer sent.', timer), 'outgoing host clock')
    for name, turn, mask in [('guest3.NET', 3, 6), ('guest4.NET', 4, 6),
                             ('ui/host/scenarios/rivers/Network-1.NET', 4, 6),
                             ('successor.NET', 4, 4), ('next.NET', 5, 4)]:
        path = folder / name
        flood_save(path, turn, mask)
        data = path.read_bytes()
        offset = data.index(b'EVNT') - 1172
        check(struct.unpack_from('<i264xh', data, offset + 48), (30000, 1), '30 second simultaneous')
        check(owned_cities(data, 1), [] if turn == 3 else [(16, 12, b'reed')], name)
        check(data[828:852].split(b'\0')[0], leader, 'saved guest ruler')
    packets = [(k, b) for k, b in river_packets((folder / (trace['link'] + '-tx.bin')).read_bytes())
               if k not in (43, 44)]
    kinds = [k for k, _ in packets]
    check(kinds.count(144), 1, 'one founding sequence')
    start = kinds.index(144)
    expected = [144, 21, 21, 21, 135] + [151] * 7 + [148, 21]
    check(kinds[start:start + len(expected)], expected, 'founding and publication')
    return packets[start:start + len(expected)]


def verify_guest_rounds(root, checker, task, flood_save):
    folder = root / 'lxrounds'
    returning = folder / 'reconnected'
    check((folder / 'input.NET').read_bytes() == (root / 'lxinterval/input.NET').read_bytes(),
          True, 'same interval input')
    link, = json.loads((folder / 'final.json').read_bytes())['turnSignals']
    check([s['kind'] for s in link['signals']], [22, 156, 105, 22] + [162, 105, 105, 105, 22] * 3,
          'three sequential transitions before loss')
    for turn in (2, 3, 4):
        view = task(folder, 'saved' if turn == 2 else f'saved{turn}', turn, turn - 1, 'Completed',
                    'found355.lua (1 submitted)')
        check(view['play']['CanAct'], True, 'original host continues')
        for role in ('host', 'guest'):
            flood_save(folder / f'{role}{turn}.NET', turn, 6, trigger=8)
    verify_retained_claim(checker, returning, [(4, 7, 2, 6, 0), (4, 7, 6, 6, 0), (5, 7, 2, 6, 0), (6, 7, 2, 6, 0)])
    for name, turn in [('wait', 4), ('solo', 5), ('six', 6)]:
        verify_original_claim(folder / (name + '.NET'), turn)
    lost = root / 'lxlose6'
    check((lost / 'input.NET').read_bytes() == (folder / 'six.NET').read_bytes(), True, 'same abrupt input')
    verify_returned_seat(lost, task, 6, [('saved', 'ui/join/scenarios/rivers/Network-2.NET', 6, 6)])
    outbound, = lost.glob('tcp-*-tx.bin')
    check([k for k, _ in river_packets(outbound.read_bytes()) if k not in (21, 43, 44)], [47, 18, 48, 46],
          'no completion or Quit before abrupt loss')
    verify_retained_claim(checker, lost / 'reconnected', [(6, 7, 2, 6, 0), (6, 7, 6, 6, 0), (7, 7, 2, 6, 0)])
    verify_original_claim(lost / 'seven.NET', 7)
    restart = root / 'lxreloadseat'
    check((restart / 'input.NET').read_bytes() == (folder / 'six.NET').read_bytes(), True, 'unchanged autosave')
    profile, = restart.glob('tcp-*-rx.bin')
    check(profile_masks(checker, profile), (6, 7, 0, 0, 6), 'released claims on original reload')
    trace, = json.loads((restart / 'final.json').read_bytes())['turnSignals']
    check([m['kind'] for m in trace['signals']], [22, 156, 105, 105, 22, 14, 16, 15, 22], 'reloaded promotion')
    verify_returned_seat(restart, task, 6, [('saved', 'guest6.NET', 6, 6), ('post', 'post6.NET', 6, 4),
                                            ('saved7', 'post7.NET', 7, 4),
                                            ('saved8', 'ui/join/scenarios/rivers/Network-2.NET', 8, 4)])

    quit_game = root / 'lxquitseat'
    check((quit_game / 'input.NET').read_bytes() == (folder / 'six.NET').read_bytes(), True, 'same turn-six input')
    for direction, expected in [('tx', [106, 52, 162, 45]), ('rx', [42, 116, 53, 42])]:
        stream, = quit_game.glob(f'tcp-*-{direction}.bin')
        tail = [(k, b) for k, b in river_packets(stream.read_bytes()) if k not in (21, 43, 44)][-4:]
        check([k for k, _ in tail], expected, 'confirmed Quit')
        check(tail[-1][1][:4], struct.pack('<I', 2), 'leaving seat or remaining claim')
    verify_returned_seat(quit_game, task, 6, [('saved', 'ui/join/scenarios/rivers/Network-2.NET', 6, 6)])
    live = quit_game / 'reconnected'
    profile, = live.glob('tcp-*-rx.bin')
    check(profile_masks(checker, profile), (7, 7, 2, 2, 4), 'released claim without restart')
    choice = json.loads((live / 'choice.json').read_bytes())
    check(choice['controls']['network-confirm']['enabled'], True, 'guest can reclaim')
    trace, = json.loads((live / 'final.json').read_bytes())['turnSignals']
    check([m['kind'] for m in trace['signals']], [101, 22, 156, 102, 105, 22, 14, 16, 15, 22],
          'running join, release and promotion')
    for name, key, expected in [('research', 'prompt', 'Choose the next advance.'),
                                ('promoted', 'message', 'You are now hosting.')]:
        check(task(live, name, 7, 0, 'Ready', 'found355.lua')[key], expected, name)
    verify_returned_seat(live, task, 7, [('saved', 'guest7.NET', 7, 6), ('post', 'post7.NET', 7, 4),
                                         ('saved8', 'ui/join/scenarios/rivers/Network-2.NET', 8, 4)])


def verify_retained_claim(checker, returning, expected):
    for attempt in range(1, len(expected) + 1):
        suffix = '' if attempt == 1 else str(attempt)
        choice = json.loads((returning / ('choice' + suffix + '.json')).read_bytes())
        check(choice['message'], 'No civilizations are available.', 'claimed living seat')
    check(sorted(profile_masks(checker, path) for path in returning.glob('tcp-*-rx.bin')), expected, 'running claims')
    for path in returning.glob('tcp-*-tx.bin'):
        check([k for k, _ in river_packets(path.read_bytes())], [47, 18, 50], 'no attempt to override claim')


def verify_original_claim(path, turn):
    data = path.read_bytes()
    claimed = struct.unpack_from('<H', data, data.index(b'EVNT') - 1172 + 0x470)[0]
    check((struct.unpack_from('<h', data, 28)[0], data[46], data[47], claimed), (turn, 7, 2, 6), path.name)
    check(owned_cities(data, 2), [(40, 4, b'delta')], 'guest still alive')


def verify_returned_seat(restart, task, initial, saves):
    for name, save, turn, mask in saves:
        state = task(restart, name, turn, turn - initial, 'Ready', 'found355.lua')
        check((state['play']['CanAct'], state['play']['Gold']), (True, 68), name)
        data = (restart / save).read_bytes()
        check((struct.unpack_from('<h', data, 28)[0], data[47]), (turn, mask), save)
        check(owned_cities(data, 2), [(40, 4, b'delta')], 'settlement survives restart')
        check(struct.unpack_from('<II', data, data.index(b'EVNT') + 452), (8, 0x2049), 'consumed interval')


def verify_guest_settlement(root, task, flood_save):
    detail = 'found355.lua (1 submitted)'
    for name in ('lxbranch', 'lxtrace', 'lxinterval', 'lxretain'):
        folder = root / name
        expected = bytearray((root / 'lxsettle/before.NET').read_bytes())
        trigger = 8 if name in ('lxinterval', 'lxretain') else 4
        struct.pack_into('<I', expected, expected.index(b'EVNT') + 452, trigger)
        check((folder / 'input.NET').read_bytes() == expected, True, 'unconsumed Rivers input')
        link, = json.loads((folder / 'final.json').read_bytes())['turnSignals']
        check([s['kind'] for s in link['signals']], [22, 156, 105, 22, 162, 105, 105, 105, 22, 14, 16, 15, 22],
              'guest founding and original departure')
        packets = [k for k, _ in river_packets((folder / (link['link'] + '-rx.bin')).read_bytes())]
        check([k for k in packets if k in (7, 37, 60, 106, 105, 14)], [37, 105, 60, 106, 105, 105, 105, 106, 14],
              'allocation, event and departure without a replacement pool')
        check(task(folder, 'submitted', 1, 0, 'Running', detail)['prompt'], 'Name the new city', name)
        check(task(folder, 'replied', 1, 0, 'Running', detail)['prompt'], 'City: delta', name)
        flood = task(folder, 'flood', 2, 1, 'Running', detail)
        check((flood['prompt'], flood['play']['Gold']), ('Second flood', 50), 'before original award')
        check(task(folder, 'award', 2, 1, 'Running', detail)['play']['Gold'], 67, 'published money')
        task(folder, 'saved', 2, 1, 'Completed', detail)
        check(task(folder, 'promoted', 2, 1, 'Completed', detail)['message'], 'You are now hosting.', name)
        if trigger == 8:
            retained = name == 'lxretain'
            resume = task(folder, 'resume', 2, 1, 'Completed', detail)
            check(resume['menu']['save'][-1]['enabled'], retained, 'save at promotion')
            check(task(folder, 'next', 3, 1 + int(retained), 'Completed', detail)['play']['Turn'], 3, 'turn notice')
            after = json.loads((folder / 'play3.json').read_bytes())['play']
            check((after['Turn'], after['CanAct']), (3, True) if retained else (4, False), 'input after notice')
            if retained:
                flood_save(folder / 'post.NET', 2, 4, trigger=8)
                flood_save(folder / 'third.NET', 3, 4, trigger=8)
        host = (folder / 'manual.NET').read_bytes()
        guest = (folder / 'guest2.NET').read_bytes()
        if name == 'lxretain':
            check(host[586], 0, 'manual save with empty ruler')
        check(host[27716:39716] == guest[27716:39716], True, 'all map tiles')
        check(host[41292:41468] == guest[41292:41468], True, 'both cities')
        flood_save(folder / 'manual.NET', 2, 6, trigger=trigger)
        for path, turn, mask in [('guest2.NET', 2, 6), ('ui/join/scenarios/rivers/Network-2.NET', 4, 4)]:
            data = (folder / path).read_bytes()
            check(owned_cities(data, 2), [(40, 4, b'delta')], 'one guest settlement')
            if name == 'lxbranch':
                check(struct.unpack_from('<I', data, data.index(b'EVNT') + 456)[0], 0x49, 'old pending flag')
            else:
                flood_save(folder / path, turn, mask, trigger=trigger)


def verify_rivers_founding(folder, task, flood_save):
    detail = 'found355.lua (1 submitted)'
    started = task(folder, 'submitted', 1, 0, 'Running', detail)
    check(started['prompt'], 'Name the new city', 'scripted scenario founding')
    opened = task(folder, 'open', 2, 1, 'Running', detail)
    for name in ('lost', 'queued'):
        state = task(folder, name, 2, 1, 'Running', detail)
        check(state['prompt'], 'Second flood', name)
        check(state['command']['Interaction']['Id'], opened['command']['Interaction']['Id'], 'retained event')
    task(folder, 'saved', 2, 1, 'Completed', detail)
    check(task(folder, 'sync', 3, 2, 'Completed', detail)['message'], 'Sent current world to players.', 'sync')
    check(task(folder, 'transfer', 3, 2, 'Completed', detail)['message'], 'Host transfer sent.', 'handoff')
    old, new = json.loads((folder / 'final.json').read_bytes())['turnSignals']
    sent = [n for n, _ in river_packets((folder / (new['link'] + '-tx.bin')).read_bytes())]
    check([n for n in sent if n in (10, 7, 37, 14, 15)], [10, 7, 37, 7, 37, 7, 37, 14, 15],
          'admission, resynchronization, transfer')
    check([s['kind'] for s in new['signals']][-4:], [14, 16, 15, 22], 'original promotion')
    check(sum(n == 106 for n, _ in river_packets((folder / (old['link'] + '-tx.bin')).read_bytes())),
          1, 'one initial event popup')

    # F06 Rivers geometry, 80 by 50 with 40 stored tiles per row.
    tiles = 27716

    def radius(limit):
        return {(16 + x, 12 + y) for x in range(-limit, limit + 1) for y in range(-limit, limit + 1)
                if (x + y) % 2 == 0 and abs(x) + abs(y) <= limit + 1}

    claims, suppressed = radius(3), radius(5)
    check((len(claims), len(suppressed)), (21, 45), 'city radius')
    for name, turn, humans in [('before.NET', 1, 6), ('ui/host/scenarios/rivers/Network-1.NET', 2, 2),
                               ('guest.NET', 2, 6), ('successor.NET', 3, 4), ('next.NET', 4, 4)]:
        path = folder / name
        flood_save(path, turn, humans)
        data = path.read_bytes()
        check(owned_cities(data, 1), [(16, 12, b'haven')], 'single scenario city')
        check({(i % 40 * 2 + i // 40 % 2, i // 40) for i in range(2000) if data[tiles + 6 * i + 2] >> 5 == 1},
              claims, 'all inner claims')
        check(all(data[tiles + 6 * (40 * y + x // 2) + 5] & 8 == 0 for x, y in suppressed),
              True, 'all 45 fertility values suppressed')
    host = (folder / 'ui/host/scenarios/rivers/Network-1.NET').read_bytes()
    guest = (folder / 'guest.NET').read_bytes()
    check(guest[tiles:tiles + 12000], host[tiles:tiles + 12000], 'all map tiles after return')
    check(guest[41324:41412], host[41324:41412], 'same city after return')


def verify_timed_drag(root):
    for name, award, offsets, durations in [
            ('lxdrag', 16, [0, 48, 48, 48, 48], [308, 18]),
            ('lxpan', 4, [0, 48, 96, 96, 0], [10759, 653]),
            ('lxpanreturn', 15, [0, 48, 96, 96, 0], [10801, 652])]:
        trial = root / name

        def read(stage):
            return json.loads((trial / (stage + '.json')).read_bytes())

        check((trial / 'ui/resume.net').read_bytes() == (root / 'lxlate/ui/resume.net').read_bytes(),
              True, name + ' village input')
        for stage, turn, pending in [('sync', 18, True), ('active19', 19, False), ('turn20', 20, False)]:
            view = read(stage)
            check((view['play']['Turn'], view['resynchronizationPending']), (turn, pending), stage)
        views = [read(stage) for stage in ('beforeDrag', 'drag', 'held', 'released', 'again')]
        check([v['camera']['X'] - views[0]['camera']['X'] for v in views], offsets, name)
        check(all(v['play']['Turn'] == 19 and v['play']['CanAct'] for v in views), True, 'active drag')
        check(views[2]['play']['Observation']['Revision'] > views[1]['play']['Observation']['Revision'],
              True, 'tick during drag')
        link, *returns = read('final')['turnSignals']
        signals = link['signals']
        drag = [s for s in signals if s['kind'] in (93, 94)]
        check([(s['direction'], s['kind']) for s in drag], [('tx', 93), ('tx', 94)] * 2, name)
        check([end['elapsedMs'] - start['elapsedMs'] for start, end in zip(drag[::2], drag[1::2])],
              durations, 'drag durations')
        expired = read('expired')
        if name == 'lxpanreturn':
            replacement, = returns
            check([s['kind'] for s in replacement['signals']],
                  [139, 141, 142, 109, 101, 22, 156, 102, 139, 140, 141, 142, 109, 109, 143, 14, 16, 15, 22],
                  'return over expiry and promotion')
            for seconds in (31, 30, 29):
                view = read(f'at{seconds}')
                check((view['play']['Turn'], view['play']['CanAct'], view['turnTimer']),
                      (19, True, f'Time remaining  0:{seconds}'), 'disconnected countdown')
            check((expired['play']['CanAct'], expired['turnTimer'], expired['message']),
                  (False, 'Time remaining  0:00', read('lost')['message']), 'solo expiry')
            # Preserve the observed pre-fix stale caption at the 140 barrier.
            production = read('production')
            check((production['play']['Turn'], production['message'], production['turnTimer']),
                  (21, 'Waiting for production…', 'Time remaining  0:26'), 'old production wait')
            check(read('ack')['turnTimer'], 'Time remaining  1:00', 'new local turn')
            check((read('afterEnter')['message'], read('afterEnter')['turnTimer']),
                  ('Host transfer sent.', ''), 'original takes over')
            for save, turn, humans in [('h20.NET', 20, 2), ('ui/host/Network-1.NET', 21, 6),
                                       ('guest.NET', 21, 6), ('successor.NET', 21, 4)]:
                data = (trial / save).read_bytes()
                check((struct.unpack_from('<h', data, 28)[0], data[47]), (turn, humans), save)
                for slot, kind, above, below, identity in [(0, 3, 3, -1, 1), (3, award, -1, 0, 10)]:
                    check(struct.unpack_from('<hhxxBB14xhhIxx', data, unit_offset(data) + slot * 32),
                          (85, 67, kind, 1, above, below, identity), save)
            continue
        check(returns, [], name)
        check((expired['play']['CanAct'], expired['turnTimer'], expired['message']),
              (False, 'Time remaining  0:00', 'Waiting for other players…'), name)
        host = (trial / 'h19.NET').read_bytes()
        check((struct.unpack_from('<h', host, 28)[0], host[47]), (19, 6), name)
        for slot, unit in [(0, (85, 67, 3, 1, 3, -1, 1)), (3, (85, 67, award, 1, -1, 0, 10))]:
            start = unit_offset(host) + slot * 32
            check(struct.unpack_from('<hhxxBB14xhhIxx', host, start), unit, name)
            if name == 'lxpan':
                guest = (trial / 'guest.NET').read_bytes()
                other = unit_offset(guest) + slot * 32
                check(guest[other:other+32], host[start:start+32], 'mixed unit records')

        if name != 'lxpan':
            continue
        check([s['kind'] for s in signals if drag[0]['elapsedMs'] < s['elapsedMs'] < drag[1]['elapsedMs']],
              [109], 'clock during capture')
        for seconds in (31, 30, 29):
            view = read(f'at{seconds}')
            check((view['play']['Turn'], view['play']['CanAct'], view['turnTimer']),
                  (19, True, f'Time remaining  0:{seconds}'), 'turn 19 countdown')
        check(read('sent')['message'], 'Host transfer sent.', 'transfer after expiry')
        successor = (trial / 'successor.NET').read_bytes()
        check((struct.unpack_from('<h', successor, 28)[0], successor[47]), (20, 4), 'original successor')


def verify_village_return(trial):
    def read(stage):
        return json.loads((trial / (stage + '.json')).read_bytes())

    first, replacement = read('final')['turnSignals']
    check(first['signals'][-1]['kind'], 109, 'original timer before loss')
    check([s['kind'] for s in replacement['signals']],
          [101, 22, 156, 102, 139, 140, 141, 142, 109, 109, 143,
           139, 140, 141, 142, 109, 109, 143, 14, 16, 15, 22], 'early return and transfer')
    check(read('active19')['play']['Gold'], 50, 'before village')
    for stage, seconds in [('at31', 31), ('played', 30), ('at29', 29), ('joined', 10), ('expired', 0)]:
        view = read(stage)
        play = view['play']
        check((play['Turn'], play['Gold'], play['CanAct'], view['turnTimer']),
              (19, 100, seconds > 0, f'Time remaining  0:{seconds:02d}'), stage)
    check(read('history2')['turnTimer'], '', 'report after host end')
    production = read('production')
    check((production['play']['Turn'], production['message'], production['turnTimer']),
          (21, 'Waiting for production…', ''), 'production after host end')
    check(read('ack')['turnTimer'], 'Time remaining  1:00', 'local clock initialized')
    check((read('promotion')['message'], read('promotion')['turnTimer']),
          ('Host transfer sent.', ''), 'successor active')
    for save, turn, humans in [('h19.NET', 19, 2), ('h20.NET', 20, 6), ('guest20.NET', 20, 6),
                               ('ui/host/Network-1.NET', 21, 6), ('guest21.NET', 21, 6),
                               ('promoted.NET', 21, 4), ('successor.NET', 22, 4)]:
        data = (trial / save).read_bytes()
        check((struct.unpack_from('<h', data, 28)[0], data[47]), (turn, humans), save)
        check(struct.unpack_from('<i', data, 12 + 0x14a + 8 * 0xf2 + 0x594 + 2)[0], 100, save)
        check(struct.unpack_from('<hhxxBB14xhhIxx', data, unit_offset(data)),
              (85, 67, 3, 1, -1, -1, 1), save)


def verify_picker_stall(trial, *, fixed):
    def read(stage):
        return json.loads((trial / (stage + '.json')).read_bytes())

    check(read('blocked'), read('frozen'), 'locked staging retains the published view')
    check(read('blocked')['turnTimer'], 'Time remaining  0:32', 'start of hold')
    recovered = read('recovered')
    check((recovered['play']['Turn'], bool(recovered['savePicker'])), (19, True), 'save picker after move')
    if fixed:
        late = read('late')
        check((late['turnTimer'], bool(late['savePicker'])), ('Time remaining  0:10', True),
              'live clock behind save picker')
        expired = read('expired')
        check((expired['play']['Turn'], expired['play']['CanAct'], expired['savePicker'], expired['message']),
              (19, False, None, 'Waiting for other players…'), 'expired destination')
    else:
        check(read('check'), recovered, 'historical stall with picker open')
    check(read('turn20')['play']['Turn'], 20, 'next human turn')
    check(read('sent')['message'], 'Host transfer sent.', 'transfer after lock')
    for save, turn, humans in [('ui/host/Network-1.NET', 20, 6), ('guest20.NET', 20, 6),
                               ('promoted.NET', 20, 4), ('next.NET', 21, 4)]:
        data = (trial / save).read_bytes()
        check((struct.unpack_from('<h', data, 28)[0], data[47]), (turn, humans), save)
        check(struct.unpack_from('<hhxxBB', data, unit_offset(data)), (85, 67, 3, 1), save)


def verify_linux_returns(root, validation, checker):
    linux_captures(root, validation / 'm6-linux-returns-2026-12-24.json', checker)
    verify_timed_drag(root)
    verify_village_return(root / 'lxpanearly')
    verify_picker_stall(root / 'lxblocked', fixed=False)
    verify_picker_stall(root / 'lxpickerfixed', fixed=True)
    for name in ('lxtransfer', 'lxlate'):
        trial = root / name
        check(json.loads((trial / 'sync.json').read_bytes())['resynchronizationPending'], True, 'queued resync')
        check(json.loads((trial / 'sent.json').read_bytes())['message'], 'Host transfer sent.', 'successor')
        if name == 'lxlate':
            check((trial / 'ui/resume.net').read_bytes(), (root / 'lxtransfer/ui/resume.net').read_bytes(),
                  'same village input')
            check(json.loads((trial / 'active.json').read_bytes())['resynchronizationPending'], False, 'resync')
            link, = json.loads((trial / 'final.json').read_bytes())['turnSignals']
            check([s['kind'] for s in link['signals']],
                  [109, 101, 22, 156, 102, 139, 140, 141, 142, 109, 109, 143, 14, 16, 15, 22],
                  'running join and transfer')
            timers = (trial / 'samples.log').read_text().splitlines()
        else:
            timers = [json.loads(line.split(' ', 1)[1])[3] for line in (trial / 'clock.log').read_text().splitlines()]
        indices = [timers.index(f'Time remaining  0:{t}') for t in (31, 30, 29)]
        check(indices, sorted(indices), 'countdown across 30')

    for name, slot_id, kind, guest, promoted, following_turn in [
            ('lxtransfer', 1, 4, 8, 'fr_b3640.net', 'fr_b3620.net'),
            ('lxlate', 3, 15, 4, 'successor.NET', 'next.NET')]:
        for save, turn, mask, y in [('ui/host/Network-1.NET', 19, guest | 2, 67),
                                     (promoted, 19, guest, 67), (following_turn, 20, guest, 65)]:
            data = (root / name / save).read_bytes()
            check((struct.unpack_from('<h', data, 28)[0], data[47]), (turn, mask), save)
            start = unit_offset(data)
            count = struct.unpack_from('<H', data, 58)[0]
            stack = [(slot, unit, token, previous, following)
                     for slot, (x, row, unit, owner, previous, following, token) in enumerate(
                         struct.iter_unpack('<hhxxBB14xhhIxx', data[start:start+32*count]))
                     if (x, row, owner) == (85, y, 1)]
            links = [(slot_id, -1), (-1, 0)] if turn == 19 else [(-1, slot_id), (0, -1)]
            check(stack, [(0, 3, 1, *links[0]), (slot_id, kind, 10, *links[1])], save)

    for name in ('lxv33', 'lxtech'):
        def read(stage):
            return json.loads((root / name / (stage + '.json')).read_bytes())['play']

        def positions(play):
            return {u['Slot']['Value']: (u['Position']['X'], u['Position']['Y'])
                    for u in (entry['Unit'] for entry in play['Units'])}

        before = read('active')
        after = read('moved')
        ended = read('ended')
        check((before['Turn'], before['ActiveUnit']['Slot']['Value']), (33, 7), name)
        original = positions(before)
        check((original[7], original[8]), ((62, 40), (62, 40)), name)
        check(positions(after), original | {7: (64, 40)}, name)
        check(positions(ended), positions(after), name)
        check((ended['CanAct'], ended['CompletedRounds']), (False, 1), name)
        signals, = json.loads((root / name / 'final.json').read_bytes())['turnSignals']
        ends = [s for s in signals['signals'] if (s['direction'], s['kind']) == ('tx', 143)]
        check(len(ends), 1, name)
        if name == 'lxtech':
            production = [s['elapsedMs'] for s in signals['signals'] if (s['direction'], s['kind']) == ('rx', 139)]
            check(production[1] - ends[0]['elapsedMs'] > 60000, True, 'host delay beyond one minute')
            check(read('recovered')['Turn'], 34, 'host advanced without another End')
    for file, x in [('joined.NET', 62), ('manual.net', 64)]:
        data = (root / 'lxtech' / file).read_bytes()
        check(struct.unpack_from('<i2xhh', data, 12 + 0x14a + 8 * 0xf2 + 3 * 0x594 + 2),
              (106, 35, 46), 'Map Making unchanged')
        check(struct.unpack_from('<hhxxBB', data, unit_offset(data) + 32 * 7), (x, 40, 2, 3), file)
        check(struct.unpack_from('<hhxxBB', data, unit_offset(data) + 32 * 8), (62, 40, 4, 3), file)


def verify_linux_rivers(root, validation, checker):
    linux_captures(root, validation / 'm6-linux-rivers-2026-12-24.json', checker)
    fresh = root / 'lxfresh'
    returned = fresh / 'reconnected'
    original = root / 'lxorig'
    pause = root / 'lxpause'
    resumed = root / 'lxreturn'
    events = campaign_event_content((fresh / 'first.NET').read_bytes())
    for path, turn, mask in [
        (fresh / 'first.NET', 1, 6), (fresh / 'guest.NET', 1, 6), (fresh / 'returned.NET', 3, 6),
        (fresh / 'successor.NET', 4, 4), (returned / 'reclaimed.NET', 6, 6),
        (returned / 'ui/join/scenarios/rivers/Network-1.NET', 7, 2),
        (original / 'promoted.NET', 3, 4), (original / 'turn4.NET', 4, 4),
        (pause / 'ui/join/scenarios/rivers/Network-2.NET', 4, 4),
        (resumed / 'le_a134.net', 7, 2)
    ]:
        data = path.read_bytes()
        check(campaign_event_content(data), events, 'two consumed events')
        check(struct.unpack_from('<hh', data, 28), (turn, -4000 if turn == 1 else 99 + 5 * turn), path.name)
        eliminated = path.name == 'le_a134.net'
        check(tuple(data[46:48]), (3 if eliminated else 7, mask), 'living and human masks')
        check(struct.unpack_from('<i', data, 12 + 0x14a + 8 * 0xf2 + 2 * 0x594 + 2)[0],
              0 if eliminated else 67, 'recipient treasury')
    check((resumed / 'ui/host/scenarios/rivers/resume.net').read_bytes(),
          (original / 'turn4.NET').read_bytes(), 'promoted save rehosted unchanged')

    def snapshot(folder, name, turn, status, can_act):
        state = json.loads((folder / (name + '.json')).read_bytes())
        play, task = state['play'], state['automation']
        seat = 1 if folder in (fresh, returned) else 2
        check((play['Turn'], play['Observation']['Observer']['Value'], play['CanAct']), (turn, seat, can_act), name)
        check((task['Status'], task['Paused']), (status, status == 'Paused'), name)
        return task['Detail']

    for folder, turn in [(original, 2), (resumed, 4), (returned, 6)]:
        check(snapshot(folder, 'script', turn, 'Completed', False), 'Turn submitted', 'script')
        if folder != returned:
            snapshot(folder, 'manual', turn + 1, 'Completed', False)
    snapshot(returned, 'reclaimed', 6, 'Ready', True)
    snapshot(returned, 'saved', 7, 'Completed', True)
    for name in ('paused', 'handoff', 'resumed', 'promoted'):
        check(snapshot(pause, name, 3 if name == 'promoted' else 2, 'Paused', name in ('resumed', 'promoted')),
              'Submitted turn 2', name)
    check(snapshot(pause, 'saved', 4, 'Completed', True), 'Submitted turn 2\nSubmitted turn 3', 'resume once')

    def bodies(folder, direction, kind):
        return [body for path in folder.glob(f'tcp-*-{direction}.bin')
                for number, body in river_packets(path.read_bytes()) if number == kind]

    # Compare the complete classic argument block. Per-sender sequence numbers differ.
    completion = struct.pack('<7i', 2, 0, 0, 0, 0, 0, 0)
    check(bodies(original, 'tx', 143), [completion, completion], 'script and manual completions')
    check(bodies(pause, 'tx', 143), [completion], 'completion before promotion')
    for folder, direction in [(fresh, 'tx'), (returned, 'rx'), (original, 'rx'), (pause, 'rx'), (resumed, 'tx')]:
        trace = json.loads((folder / 'final.json').read_bytes())
        check([(s['direction'], s['kind']) for link in trace['turnSignals'] for s in link['signals']
               if s['kind'] in (14, 16, 15)],
              [(direction, 14), ('rx' if direction == 'tx' else 'tx', 16), (direction, 15)], folder.name)
        for packet in bodies(folder, direction, 6):
            check(packet[262:].split(b'\0')[0].lower(), rb'\scenario\rivers', 'installed campaign')


def verify_roman_name(root):
    def packets(folder, direction, kind):
        return [body for path in folder.glob(f'tcp-*-{direction}.bin')
                for number, body in river_packets(path.read_bytes()) if number == kind]

    trial = root / 'lxguestpan'
    for relative, seat in [('.', 3), ('second', 2)]:
        guest = trial / relative
        control = root / 'lxsteps' / relative
        profile, = packets(guest, 'tx', 46)
        check(struct.unpack_from('<i', profile)[0], seat, 'guest profile seat')
        check(packets(control, 'tx', 46), [profile], 'same outgoing PlayerInfo')
        for folder, name in [(guest, b'\0aesar'), (control, b'Caesar')]:
            check(any(b'Caesar' in body for body in packets(folder, 'rx', 9)), True, 'initial name')
            check([name in body for body in packets(folder, 'rx', 21) if b'aesar' in body],
                  [True], 'original name publication')
    for path, expected in [('input.NET', b'Caesar'), ('host33.NET', b'\0aesar'),
                           ('host34.NET', b'\0aesar'), ('v34.NET', bytes(6)), ('b34.NET', bytes(6))]:
        check((trial / path).read_bytes()[586:592], expected, path)


def verify_guest_pan(root):
    trial = root / 'lxguestpan'

    def read(folder, name):
        return json.loads((folder / (name + '.json')).read_bytes())

    check((trial / 'input.NET').read_bytes() == (root / 'east.net').read_bytes(), True, 'Roman clock input')
    views = [read(trial, stage + '32') for stage in ('beforeDrag', 'drag', 'held', 'released', 'again')]
    check([v['camera']['X'] - views[0]['camera']['X'] for v in views],
          [0, 48, 96, 96, 0], 'guest capture, release and recapture')
    check(all(v['play']['Turn'] == 32 and v['play']['CanAct'] for v in views), True, 'guest turn')
    check(views[0]['turnTimer'] != views[2]['turnTimer'], True, 'guest clock advanced')
    for folder, civ, advance in [(trial, 'Vikings', 8), (trial / 'second', 'Babylonians', 1)]:
        for turn in (31, 32, 33, 34):
            view = read(folder, 'active' if turn == 31 else f'play{turn}')
            play = view['play']
            check((play['Turn'], play['Civilization'], play['CanAct']), (turn, civ, True), folder.name)
            if turn > 31:
                check(play['Research']['Advance'], advance, 'local research')
        original, replacement = read(folder, 'final')['turnSignals']
        signals = original['signals']
        check([s['kind'] for s in signals if s['kind'] != 109],
              [22, 156] + [139, 140, 141, 142, 143] * 4 + [14, 16, 15, 22], 'guest barriers and transfer')
        check([s['kind'] for s in replacement['signals']], [139, 140, 141, 142, 109, 109, 143,
                                                            139, 140, 141, 142, 109, 109], 'rejoined rounds')
        if folder == trial:
            finish = [s for s in signals if s['kind'] == 143][2]
            tick = signals[signals.index(finish) - 1]
            check((tick['kind'], finish['civilization'], finish['elapsedMs'] - tick['elapsedMs']),
                  (109, 3, 61665), 'Viking expiry')
        balances = [read(folder, name)['play']['Gold'] for name in ('play34', 'post', 'final35')]
        check(balances, [112, 114, 116] if folder == trial else [53, 53, 54], 'resumed upkeep')
        final = read(folder, 'final35')
        check((final['play']['Turn'], final['play']['CanAct'], final['resynchronizationPending']),
              (35, True, False), 'after host change')
    for seconds in ('31', '30', '29', '02', '01'):
        view = read(trial, 'at' + seconds)
        check((view['play']['Turn'], view['play']['CanAct'], view['turnTimer']),
              (33, True, 'Time remaining  0:' + seconds), 'guest deadline')
    zero = read(trial, 'at00')
    check((zero['play']['Turn'], zero['turnTimer'], zero['message']),
          (34, 'Time remaining  0:00', 'Waiting for production…'), 'after expiry')
    check(read(trial, 'sync')['resynchronizationPending'], True, 'new host queued resync')
    for left, right, turn, mask, differences in [
            ('v34.NET', 'b34.NET', 34, 14, [39, 40, 41, 41875, 41877, 44871]),
            ('vpost.NET', 'bpost.NET', 34, 12, [39, 40, 41, 41875, 41877, 44823]),
            ('ui/join/Network-3.NET', 'second/ui/join/Network-2.NET', 35, 12, [40, 41, 41875, 41877, 44823])]:
        v, b = ((trial / path).read_bytes() for path in (left, right))
        check((struct.unpack_from('<h', v, 28)[0], v[47], len(v)), (turn, mask, len(b)), left)
        check([i for i, pair in enumerate(zip(v, b)) if pair[0] != pair[1]], differences, right)


def verify_guest_end(root):
    trial = root / 'lxendhold'

    def read(folder, name):
        return json.loads((folder / (name + '.json')).read_bytes())

    check((trial / 'input.NET').read_bytes() == (root / 'east.net').read_bytes(), True, 'same Roman game')
    check((trial / 'host33.NET').read_bytes() == (trial / 'still.NET').read_bytes(), True, 'unchanged autosave')
    check(read(trial, 'moved'), read(trial, 'frozen'), 'published view held while ending turn')
    for stage, x, left in [('warrior', 62, 3), ('moved', 64, 2), ('ended', 64, 0)]:
        play = read(trial, stage)['play']
        unit, = [u for u in play['Units'] if u['Unit']['Slot']['Value'] == 7]
        check((play['Turn'], unit['Unit']['Position'], unit['MovesLeft']), (33, {'X': x, 'Y': 40}, left), stage)
    for folder, civ in [(trial, 3), (trial / 'second', 2)]:
        late = read(folder, 'late')
        check((late['play']['Turn'], late['play']['CanAct'], late['message']),
              (33, False, 'Waiting for other players…'), 'wait for original')
        signals = read(folder, 'final')['turnSignals'][0]['signals']
        ends = [s for s in signals if s['kind'] == 143]
        production = [s for s in signals if s['kind'] == 139]
        check([s['civilization'] for s in ends[:3]], [civ] * 3, 'one completion per turn')
        for index in (0, 2):
            elapsed = production[index + 1]['elapsedMs'] - ends[index]['elapsedMs']
            check(elapsed > 60000, True, 'host wait beyond the nominal minute')
        check([s['kind'] for s in signals if s['kind'] != 109],
              [22, 156] + [139, 140, 141, 142, 143] * 4 + [14, 16, 15, 22], 'original through handover')
        resumed = read(folder, 'final')['turnSignals'][1]['signals']
        check([s['kind'] for s in resumed if s['kind'] != 109],
              [139, 140, 141, 142, 143, 139, 140, 141, 142], 'reconnected through production')
        final = read(folder, 'final35')
        check((final['play']['Turn'], final['play']['CanAct'], final['resynchronizationPending']),
              (35, True, False), 'play after resync')
    check(read(trial, 'sync')['resynchronizationPending'], True, 'successor requested sync')
    for name, turn, mask in [('host34.NET', 34, 14), ('v34.NET', 34, 14), ('b34.NET', 34, 14),
                             ('vpost.NET', 34, 12), ('bpost.NET', 34, 12),
                             ('ui/join/Network-3.NET', 35, 12), ('second/ui/join/Network-2.NET', 35, 12)]:
        data = (trial / name).read_bytes()
        check((struct.unpack_from('<h', data, 28)[0], data[47]), (turn, mask), name)
        check(struct.unpack_from('<hhxxBB', data, unit_offset(data) + 7 * 32), (64, 40, 2, 3), name)
    check((trial / 'rome33.png').read_bytes() == (trial / 'rome33late.png').read_bytes(), True, 'same host display')


def verify_original_loss(trial):
    for folder, civ, status in [(trial, 3, 'Paused'), (trial / 'second', 2, 'Running')]:
        def read(stage):
            return json.loads((folder / (stage + '.json')).read_bytes())

        last = read('last')
        check((last['play']['Turn'], last['automation']['Status'], last['automation']['Detail']),
              (31, status, 'network-steps.lua (1 submitted)'), 'before original loss')
        ended = read('ended')
        check((ended['kind'], ended['message'], ended['play']['Stopped'], ended['play']['CanAct']),
              ('network-disconnected', 'Lost connection to the host.', True, False), 'abrupt original loss')
        check(ended['automation'], dict(Status='Stopped', Detail='Network session ended', CanStart=False,
                                        CanPause=False, CanCancel=False, Paused=False), 'controller released')
        check(read('back')['controls']['network']['enabled'], True, 'back to Multiplayer')
        check(read('menu')['controls']['network-join']['enabled'], True, 'join available')
        for stage, turn, state, detail in [('ready', 1, 'Ready', 'network-steps.lua'),
                                           ('done', 3, 'Completed', 'network-steps.lua (2 submitted)')]:
            view = read(stage)
            check((view['play']['Turn'], view['play']['CanAct'], view['automation']['Status'],
                   view['automation']['Detail']), (turn, True, state, detail), 'fresh local controller')
        # Each session creates its own timeline file. Identify by mode, not the filename.
        traces = read('final')['turnSignals']
        check(len(traces), 2, 'original and fresh session')
        original, = [t for t in traces if any(s['kind'] == 139 for s in t['signals'])]
        signals = original['signals']
        check([s['kind'] for s in signals if s['kind'] != 109], [22, 156, 139, 140, 141, 142, 143],
              'one movement completion and no handover')
        check(signals[-1]['civilization'], civ, 'departing seat')
        fresh, = [t for t in traces if t is not original]
        check([s['direction'] for s in fresh['signals'] if s['kind'] == 162],
              ['rx' if folder == trial else 'tx'] * 2, 'new guest ends')


def verify_loss_reload(trial, *, roman_return=False):
    stages = [('checkpoint', 31, 0), ('play', 31, 0), ('done', 33, 2)]
    if not roman_return:
        stages.append(('post', 34, 3))
    links = []
    # The original hosted both seats. A new session on the former Viking
    # guest loaded its checkpoint after the original process disappeared.
    for folder, seat, ruler, status in [(trial, 3, 'Gunnhild', 'Paused'),
                                        (trial / 'second', 2, 'Ishtari', 'Running')]:
        def read(stage):
            return json.loads((folder / (stage + '.json')).read_bytes())

        old = read('paused' if seat == 3 else 'started')['automation']
        check((old['Status'], old['Detail']), (status, 'network-steps.lua (1 submitted)'), 'old script')
        loss = read('loss')
        check((loss['kind'], loss['play']['Stopped'], loss['play']['CanAct'], loss['automation']['Status']),
              ('network-disconnected', True, False, 'Stopped'), 'loss before reload')
        before = read('checkpoint')['play']
        restored = read('play')['play']
        for key in ('Year', 'Units', 'Civilization', 'Government', 'Rates'):
            check(restored[key], before[key], 'reclaimed ' + key)
        for name, turn, rounds in stages:
            view = read(name)
            play, task = view['play'], view['automation']
            check((play['Ruler'], play['Turn'], play['CompletedRounds'], play['CanAct']),
                  (ruler, turn, rounds, True), 'recovered player ' + name)
            expected = ('Completed', 'network-steps.lua (2 submitted)') if rounds else ('Ready', 'network-steps.lua')
            check((task['Status'], task['Detail']), expected, 'new script ' + name)

        # Distinguish the two timelines by their barriers, independent of file order.
        report = read('final')
        traces = sorted(report['turnSignals'], key=lambda t: sum(s['kind'] == 143 for s in t['signals']))
        original, *returning, recovered = traces
        links.append(recovered['link'])
        movement = [139, 140, 141, 142, 143]
        extra = [] if roman_return else movement[:-1]
        schedules = [(original, movement, 'tx', seat),
                     (recovered, movement * 3 + extra, 'rx' if seat == 3 else 'tx', 2)]
        if roman_return and seat == 3:
            roman, = returning
            schedules.append((roman, movement * 2 + movement[:-1], 'rx', 1))
            verify_reloaded_rome(folder, report, roman)
        else:
            check(returning, [], 'no additional connection')
        for trace, sequence, direction, civ in schedules:
            signals = trace['signals']
            check([s['kind'] for s in signals if s['kind'] != 109], [22, 156] + sequence, 'movement barriers')
            check([(s['direction'], s['civilization']) for s in signals if s['kind'] == 143],
                  [(direction, civ)] * sequence.count(143), 'movement submissions')

    for tx, rx in [('tx', 'rx'), ('rx', 'tx')]:
        check((trial / f'{links[0]}-{tx}.bin').read_bytes() ==
              (trial / 'second' / f'{links[1]}-{rx}.bin').read_bytes(), True, 'reloaded desktop streams')

    # N03 simultaneous host resume runs local upkeep again without advancing
    # the calendar. Babylon is a resumed client and skips that first upkeep.
    base = 12 + 0x14a + 8 * 0xf2
    humans = 14 if roman_return else 12
    for names, turn, mask, expected in [
            (('load.net', 'babylon.NET'), 31, 14, [(50, 0, -1), (106, 30, 46)]),
            (('host31.NET', 'guest31.NET'), 31, humans, [(50, 0, -1), (108, 0, 8)]),
            (('ui/join/Network-3.NET', 'second/ui/join/Network-2.NET'), 33, humans, [(52, 4, 8), (112, 4, 8)])]:
        records = []
        for name in names:
            data = (trial / name).read_bytes()
            check((struct.unpack_from('<h', data, 28)[0], data[47]), (turn, mask), name)
            check([struct.unpack_from('<i2xhh', data, base + seat * 0x594 + 2) for seat in (2, 3)],
                  expected, 'gold, research progress and advance ' + name)
            check(unit_offset(data), 41260, 'east map')
            records.append(data[41260:41812])
        check(records[0], records[1], 'paired unit and city tables ' + str(turn))


def verify_reloaded_rome(folder, report, roman):
    # The original autosaves before all production and AI movement
    # publications. Apply the updates actually sent before each 142.
    base = 12 + 0x14a + 8 * 0xf2
    initial = (folder / 'orig31.NET').read_bytes()
    units = unit_offset(initial)
    sections = {3: bytearray(initial[base:base + 8 * 0x594]),
                5: bytearray(initial[units:units + 9 * 32])}
    name = roman['link'] + '-tx.bin'
    frames = next(row for row in report['streams'] if row['file'] == name)['trace']['frames']
    wire = (folder / name).read_bytes()
    turn = 31
    for frame in frames:
        campaign_differences(wire, [frame], sections)
        if frame.get('kind') != 142:
            continue
        save = (folder / f'orig{turn}.NET').read_bytes()
        check((struct.unpack_from('<h', save, 28)[0], save[47]), (turn, 14), 'rejoined Rome')
        delta = turn - 31
        check([struct.unpack_from('<i2xhh', save, base + seat * 0x594 + 2) for seat in (2, 3)],
              [[(50, 0, -1), (106, 30, 46)], [(50, 0, -1), (108, 0, 8)],
               [(51, 2, 8), (112, 4, 8)]][delta], 'earlier Roman autosave balances and research')
        check(struct.unpack_from('<hh', save, unit_offset(save) + 3 * 32),
              [(13, 7), (13, 7), (15, 7)][delta], 'AI unit at Roman autosave')
        check([struct.unpack_from('<i2xhh', sections[3], i * 0x594 + 2) for i in (2, 3)],
              [(50 + delta, 2 * delta, 8 if delta else -1), (108 + 2 * delta, 2 * delta, 8)],
              'research and balances sent to Rome')
        check(struct.unpack_from('<hh', sections[5], 3 * 32), [(13, 7), (15, 7), (14, 8)][delta],
              'AI unit sent to Rome')
        turn += 1
    check(turn, 34, 'three movement starts through 33')


def verify_linux_trio(root, validation, checker):
    linux_captures(root, validation / 'm6-linux-trio-2026-12-24.json', checker)
    verify_guest_pan(root)
    verify_guest_end(root)
    verify_original_loss(root / 'lxtriodrop')
    verify_loss_reload(root / 'lxrecover381')
    verify_loss_reload(root / 'lxrecover382', roman_return=True)
    verify_lan_trio(root / 'lxlantrio', fixed=False)
    verify_lan_trio(root / 'lxlanfixed', fixed=True)
    verify_last_step_transfer(root / 'lxlanlast')
    verify_roman_name(root)
    for trial in ('lxtrio', 'lxyield', 'lxsteps'):
        verify_trio_transfer(root, trial)


def verify_last_step_transfer(first):
    second = first / 'second'
    rounds = [139, 140, 141, 142, 143] * 2 + [14, 16, 15, 22]

    def read(folder, name):
        return json.loads((folder / (name + '.json')).read_bytes())

    records = []
    for folder in (first, second):
        report = read(folder, 'final')
        original, resumed = report['turnSignals']
        for trace, prefix in ((original, [22, 156]), (resumed, [])):
            check([s['kind'] for s in trace['signals'] if s['kind'] != 109], prefix + rounds,
                  'two movement completions and one transfer')
        for name, turn, count in [('step', 31, 1), ('quit', 32, 2), ('third', 33, 3), ('complete', 33, 3)]:
            state = read(folder, name)
            check(state['play']['Turn'], turn, name)
            check(state['automation']['Status'], 'Completed' if name == 'complete' else 'Running', name)
            check(state['automation']['Detail'], f'network-steps.lua ({count} submitted)', name)
        if folder == first:
            tx = resumed['link'] + '-tx.bin'
            frames = next(s for s in report['streams'] if s['file'] == tx)['trace']['frames']
            check([f['kind'] for f in frames if f.get('kind') in (7, 14, 15, 22)], [7, 14, 15, 22],
                  'queued resynchronization precedes second transfer')
        records.append((folder / 'turn33.NET').read_bytes()[41260:41812])
    check(records[0], records[1], 'both desktop entity tables')
    check(read(first, 'sync')['resynchronizationPending'], True, 'queued sync')
    check(read(first, 'sent')['resynchronizationPending'], False, 'released sync')
    survivor = read(second, 'done34')
    check((survivor['play']['CanAct'], survivor['automation']['Status'], survivor['resynchronizationPending']),
          (True, 'Completed', False), 'survivor after transfer')
    for name, turn, mask in [('orig31', 31, 14), ('orig32', 32, 14), ('turn33', 33, 12),
                             ('second/turn33', 33, 12), ('second/alone33', 33, 4), ('second/alone34', 34, 4)]:
        data = (first / (name + '.NET')).read_bytes()
        check((struct.unpack_from('<h', data, 28)[0], data[47]), (turn, mask), name)


def verify_roman_updates(folder, report, link, last):
    # Rome's autosave can precede publication of Babylon's production
    # and the AI's move. Compare the wire at the next movement barrier.
    name = link['link'] + '-tx.bin'
    frames = next(row for row in report['streams'] if row['file'] == name)['trace']['frames']
    wire = (folder / name).read_bytes()
    sections = {3: bytearray(8 * 0x594), 5: bytearray(9 * 32)}
    calendar = 31
    joined = False
    for frame in frames:
        kind = frame.get('kind')
        if kind == 102:
            joined = True
        if not joined:
            continue
        if kind == 139:
            calendar += 1
        if kind == 142:
            gold = struct.unpack_from('<i', sections[3], 2 * 0x594 + 2)[0]
            unit = struct.unpack_from('<hh', sections[5], 3 * 32)
            check((gold, unit), (calendar + 19, (15, 7) if calendar == 32 else (14, 8)), 'Rome movement image')
            original = (folder / f'orig{calendar}.NET').read_bytes()
            offset = 12 + 0x14a + 8 * 0xf2 + 2 * 0x594 + 2
            check(struct.unpack_from('<i', original, offset)[0], gold - 1, 'Roman autosave before increment')
            if calendar == last:
                desktop = (folder / f'turn{calendar}.NET').read_bytes()
                check(struct.unpack_from('<i', desktop, offset)[0], gold, 'desktop after production')
                check(struct.unpack_from('<hh', desktop, unit_offset(desktop) + 3 * 32), unit, 'desktop after move')
        campaign_differences(wire, [frame], sections)
    check(calendar, last, 'last simultaneous turn with three humans')
    for turn, expected in ((33, (15, 7)), (34, (14, 8))):
        data = (folder / f'orig{turn}.NET').read_bytes()
        check(struct.unpack_from('<hh', data, unit_offset(data) + 3 * 32), expected, 'Roman unit autosave')


def verify_lan_trio(first, fixed):
    second = first / 'second'
    turn = 33 if fixed else 34
    transfer = [14, 16, 15, 22]
    movement = [139, 140, 141, 142, 143]
    check((first / 'input.NET').read_bytes(), (first.parent / 'east.net').read_bytes(), 'same LAN input')

    def kinds(trace):
        return [s['kind'] for s in trace['signals'] if s['kind'] != 109]

    def task(folder, label, calendar, status, count):
        state = json.loads((folder / (label + '.json')).read_bytes())
        script = state['automation']
        check((state['play']['Turn'], script['Status']), (calendar, status), label)
        if status == 'Failed':
            check(script['Detail'].endswith('Unexpected second turn'), True, 'old calendar assertion')
        else:
            check(script['Detail'], f'network-steps.lua ({count} submitted)', label)
        return state

    def save(folder, name, calendar, mask):
        data = (folder / f'{name}{calendar}.NET').read_bytes()
        check((struct.unpack_from('<h', data, 28)[0], data[47]), (calendar, mask), name)
        return data

    links = []
    records = []
    for folder, civ in ((first, 3), (second, 2)):
        report = json.loads((folder / 'final.json').read_bytes())
        original, resumed, roman = report['turnSignals']
        check(kinds(original), [22, 156] + movement + transfer, 'original departure')
        check(original['signals'][-5]['civilization'], civ, 'original guest')
        check(kinds(resumed), movement[:4] + [101, 156, 102, 143] + movement * (turn - 31) + transfer,
              'running join and one completion per movement')
        links.append(resumed['link'])
        if folder == first:
            prefix = ([139] if fixed else []) + [141, 142, 101, 22, 156, 102]
            check(kinds(roman), prefix + movement * (turn - 31) + transfer, 'Rome joins Vikings')
            verify_roman_updates(folder, report, roman, turn)
        else:
            check(kinds(roman), movement * (3 if fixed else 1) + transfer, 'Rome reconnects to Babylon')
        for phase in ('quit', 'claimed'):
            task(folder, phase, 31, 'Paused' if folder == first else 'Running', 1)
        if fixed:
            task(folder, 'held', 32, 'Running', 2)
            task(folder, 'step', 32, 'Running', 3)
        else:
            task(folder, 'failed', 31, 'Failed', None)
            task(folder, 'fresh', 32, 'Running', 1)
            task(folder, 'step33', 33, 'Running', 2)
            save(folder, 'turn', 31, 12)
            save(folder, 'turn', 32, 14)
        done = task(folder, 'complete', turn, 'Completed', 3 if fixed else 2)
        check(done['play']['CanAct'], True, 'input after completion')
        records.append(save(folder, 'turn', turn, 14)[41260:41812])
    check(records[0], records[1], 'desktop units and cities')
    for tx, rx in [('tx', 'rx'), ('rx', 'tx')]:
        check((first / f'{links[0]}-{tx}.bin').read_bytes() == (second / f'{links[1]}-{rx}.bin').read_bytes(),
              True, 'replacement streams')
    for calendar in range(31, turn + 1):
        save(first, 'orig', calendar, 14)
    if fixed:
        task(second, 'start33', 33, 'Running', 1)
        task(second, 'again33', 33, 'Running', 2)
        task(second, 'step34', 34, 'Running', 3)
        task(second, 'complete35', 35, 'Completed', 3)
        save(second, 'turn', 35, 6)
        save(first, 'orig', 34, 6)
        save(first, 'orig', 35, 6)
    else:
        save(second, 'again', 34, 6)
    last = 35 if fixed else 34
    finished = task(second, 'finished', last, 'Completed', 3 if fixed else 2)
    check(finished['message'], 'Host transfer sent.', 'back to Rome')
    save(first, 'sole', last, 2)
    save(first, 'sole', last + 1, 2)


def verify_trio_transfer(root, trial):
    steps = trial == 'lxsteps'
    first = root / trial
    second = first / 'second'

    def snapshot(folder, name):
        return json.loads((folder / (name + '.json')).read_bytes())

    check((first / 'input.NET').read_bytes(), (root / 'east.net').read_bytes(), 'same clock input')
    links = []
    transfer = [14, 16, 15, 22]
    for folder, civ, name, gold, advance in [(first, 3, 'Vikings', 114, 8), (second, 2, 'Babylonians', 53, 1)]:
        original, successor = snapshot(folder, 'final')['turnSignals']
        check([s['kind'] for s in original['signals']],
              [22, 156, 139, 140, 141, 142, 109, 109, 109, 143] + transfer, 'original movement and exit')
        check(original['signals'][-5]['civilization'], civ, 'seat before transfer')
        check([s['kind'] for s in successor['signals']], [139, 140, 141, 142, 109, 109, 143] * (3 if steps else 4) + transfer,
              'movement barriers and transfer to Babylon')
        links.append(successor['link'])
        if steps:
            continue
        state = snapshot(folder, 'final34')['play']
        check((state['Turn'], state['Civilization'], state['Gold'], state['Research']['Advance'], state['CanAct']),
              (34, name, gold, advance, True), 'playable after timed wait')
    for tx, rx in [('tx', 'rx'), ('rx', 'tx')]:
        check((first / f'{links[0]}-{tx}.bin').read_bytes(), (second / f'{links[1]}-{rx}.bin').read_bytes(),
              'identical replacement stream')
    if steps:
        verify_step_transfer(root, first, second, snapshot)
        return
    signals = snapshot(first, 'final')['turnSignals'][1]['signals']
    check(signals[21]['elapsedMs'] - signals[20]['elapsedMs'] > 60000, True, 'idle after third completion')
    if trial == 'lxtrio':
        check(snapshot(first, 'idle48')['turnTimer'], 'Time remaining  0:00', 'expiry')
    check(snapshot(first, 'sync')['resynchronizationPending'], True, 'resync requested')
    check(snapshot(first, 'play32')['resynchronizationPending'], False, 'resync completed')
    check(snapshot(first, 'sent')['message'], 'Host transfer sent.', 'second transfer')
    check(snapshot(second, 'ended34')['play']['Turn'], 35, 'second successor reached research')
    check(snapshot(second, 'ended34')['prompt'], 'Choose the next advance.', 'last observed prompt')

    for name, turn, mask in [('original', 31, 14), ('vikings', 31, 12), ('babylon', 31, 12),
                             ('v34', 34, 12), ('b34', 34, 12), ('bsolo', 34, 4)]:
        data = (first / (name + '.NET')).read_bytes()
        check((struct.unpack_from('<h', data, 28)[0], data[47]), (turn, mask), name)
    v, b = [(first / name).read_bytes() for name in ('v34.NET', 'b34.NET')]
    check(unit_offset(v), 41260, 'east map')
    check(v[41260:41812], b[41260:41812], 'all nine unit and three city records')
    differences = [(40, 3, 2), (41, 3, 2), (41875, 65, 19), (41877, 41, 31), (44823, 3, 2)]
    if trial == 'lxtrio':
        # Historical C02 discrepancy at (18,32), W01 tile 1289.
        differences.insert(2, (35455, 247, 39))
    else:
        for direction, request in [('rx', 1), ('tx', 0)]:
            packets = river_packets((first / f'{links[0]}-{direction}.bin').read_bytes())
            owners = [struct.unpack_from('<6i', body) for kind, body in packets if kind == 148]
            check([a for a in owners if a[:2] == (18, 32)], [(18, 32, 2, request, 0, 0)],
                  'single worked tile request and relay')
        check((v[35455], b[35455]), (39, 39), 'shared Babylonian owner')
        state = snapshot(second, 'play35')['play']
        check((state['Turn'], state['CanAct'], state['Research']['Advance']), (35, True, 8),
              'research completed after second transfer')
        data = (first / 'b35.NET').read_bytes()
        check((struct.unpack_from('<h', data, 28)[0], data[47]), (35, 4), 'solo save')
    check(len(v), len(b), 'same image size')
    check([(i, a, c) for i, (a, c) in enumerate(zip(v, b)) if a != c], differences, 'local fields and tile')


def verify_step_transfer(root, first, second, snapshot):
    def task(folder, label, turn, status, count):
        state = snapshot(folder, label)
        script = state['automation']
        check((state['play']['Turn'], script['Status'], script['Detail'], script['Paused']),
              (turn, status, f'network-steps.lua ({count} submitted)', status == 'Paused'), label)
        return state

    def completions(folder, index):
        link = snapshot(folder, 'final')['turnSignals'][index]['link']
        packets = river_packets((folder / (link + '-tx.bin')).read_bytes())
        return [body for kind, body in packets if kind == 143]

    for folder, civ, name, label in [(first, 3, 'Vikings', 'promoted'), (second, 2, 'Babylonians', 'rejoined')]:
        manual = root / 'lxyield' / folder.relative_to(first)
        expected = [struct.pack('<6i4x', civ, 0, 0, 0, 0, 0)]
        check(completions(manual, 0), expected, 'manual movement completion')
        check(completions(folder, 0), expected, 'scripted movement completion')
        for phase in ('paused', 'left', label):
            task(folder, phase, 31, 'Paused', 1)
        task(folder, 'play32', 32, 'Paused', 1)
        state = task(folder, 'play33', 33, 'Completed', 2)
        check((state['play']['Civilization'], state['play']['CanAct']), (name, True), 'same player after transfer')
    check(completions(second, 1), completions(root / 'lxyield/second', 1)[:3], 'three reconnected completions')
    check(snapshot(first, 'sent')['message'], 'Host transfer sent.', 'second transfer')
    task(second, 'restart', 33, 'Paused', 1)
    check(task(second, 'solo', 33, 'Paused', 1)['message'], 'You are now hosting.', 'second promotion')
    task(second, 'play34', 34, 'Paused', 1)
    check(task(second, 'running34', 35, 'Running', 2)['prompt'], 'Choose the next advance.', 'waiting for player')
    state = task(second, 'play35', 35, 'Completed', 2)['play']
    check((state['CanAct'], state['Research']['Advance']), (True, 46), 'Map Making after scrolling')
    v, b, solo = [(first / name).read_bytes() for name in ('v33.NET', 'b33.NET', 'b35.NET')]
    for data, turn, mask in [(v, 33, 12), (b, 33, 12), (solo, 35, 4)]:
        check((struct.unpack_from('<h', data, 28)[0], data[47]), (turn, mask), 'step save')
    check(len(v), len(b), 'step save lengths')
    check([i for i, pair in enumerate(zip(v, b)) if pair[0] != pair[1]],
          [39, 40, 41, 41875, 41877, 44823], 'local seat and cursor fields')


def verify_linux_clocks(root, validation, checker):
    verify_linux_trio(root, validation, checker)
    linux_captures(root, validation / 'm6-linux-clock-2026-12-24.json', checker)

    def state(name, turn, rounds):
        snapshot = json.loads((root / (name + '.json')).read_bytes())
        play = snapshot['play']
        check((play['Turn'], play['CompletedRounds']), (turn, rounds), name)
        return snapshot

    def position(snapshot, slot):
        unit, = (row['Unit'] for row in snapshot['play']['Units'] if row['Unit']['Slot']['Value'] == slot)
        return unit['Token']['Value'], unit['Position']['X'], unit['Position']['Y']

    def signals(name):
        report = json.loads((root / name / 'final.json').read_bytes())
        # Each connection has its own clock. Only the first German visit sent QuitRequest.
        for link in report['turnSignals']:
            if name != 'lx32c' or any(row['file'] == link['link'] + '-tx.bin' and
                                      any(f.get('kind') == 45 for f in row['trace']['frames'])
                                      for row in report['streams']):
                return link['signals']
        raise ValueError('Missing original connection')

    def times(events, direction, kind):
        return [e['elapsedMs'] for e in events if (e['direction'], e['kind']) == (direction, kind)]

    host = state('lx19/after-move', 19, 1)
    check((position(host, 0), host['resynchronizationPending']), ((1, 85, 67), False), 'Roman move')
    events = signals('lx19')
    check(times(events, 'rx', 143)[1] - times(events, 'tx', 109)[1] > 60000, True, 'late German completion')
    for name, outgoing in [('lx19', 'tx'), ('lx33', 'rx')]:
        check([(e['direction'], e['kind']) for e in signals(name) if e['kind'] in (14, 16, 15)],
              [(outgoing, 14), ('rx' if outgoing == 'tx' else 'tx', 16), (outgoing, 15)], name)
    state('lx19/turn22', 22, 1)
    check(state('lx33/turn35', 35, 2)['message'], 'You are now hosting.', 'German promotion')
    events = signals('lx32c')
    ends = times(events, 'tx', 143)
    check(len(ends), 4, 'one completion per movement phase including departure')
    check(times(events, 'rx', 139)[1] - ends[0] > 60000, True, 'turn 33 wait')
    check(ends[1] - times(events, 'tx', 109)[1] >= 60000, True, 'turn 34 expiry')
    check(position(state('lx32c/before', 33, 0), 7), (8, 61, 37), 'before east')
    check(position(state('lx32c/after', 33, 1), 7), (8, 63, 37), 'after east')
    check(state('lx32c/expired', 34, 2)['turnTimer'], 'Time remaining  0:00', 'expired')
    state('lx32c/turn36', 36, 3)
    released = state('lx32c/reclaim', 36, 1)
    check((released['play']['CanAct'], position(released, 7)), (False, (8, 63, 37)), 'released seat')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('archive', type=Path)
    parser.add_argument('--checker', required=True, type=Path)
    corpus = parser.add_mutually_exclusive_group()
    corpus.add_argument('--linux-clocks', action='store_true', help='Check mixed turns 19 and 33 and both transfers')
    corpus.add_argument('--linux-naming', action='store_true', help='Check original guest return, founding and handoff')
    corpus.add_argument('--linux-loss', action='store_true', help='Check Rivers late joins and abrupt original host loss')
    corpus.add_argument('--linux-solo', action='store_true', help='Compare the original-only clock to the mixed turn 33 wait (Pillow)')
    corpus.add_argument('--linux-wait', action='store_true', help='Check initial and post-movement waits with a live clock restart')
    corpus.add_argument('--linux-research', action='store_true', help='Check live Viking research and simultaneous movement')
    corpus.add_argument('--linux-tasks', action='store_true', help='Check both live consoles and the paused host return')
    corpus.add_argument('--linux-returns', action='store_true', help='Replay the Roman village transfer and Viking stack move')
    corpus.add_argument('--linux-rivers', action='store_true', help='Check live campaign saves, returns and player tasks')
    corpus.add_argument('--windows', action='store_true', help='Check the native December 21 Windows archive')
    corpus.add_argument('--hyperv', action='store_true', help='Check the six offline Hyper-V probes in 309')
    corpus.add_argument('--windows-campaign', action='store_true', help='Check the original campaign continuation')
    corpus.add_argument('--rivers-returns', action='store_true', help='Check interrupted and complete Rivers transfers')
    corpus.add_argument('--rivers-selection', action='store_true', help='Check the original seat request after promotion')
    corpus.add_argument('--rivers-admission', action='store_true', help='Check the recorded Rivers hot join world')
    corpus.add_argument('--rivers-open-word', action='store_true', help='Compare corrected desktop with original host')
    corpus.add_argument('--rivers-introduction', action='store_true', help='Compare introduction and multiplayer save block')
    corpus.add_argument('--rivers-shared-tribe', action='store_true', help='Check AD 139 mixed attempts and shared names')
    corpus.add_argument('--rivers-survivor', action='store_true', help='Check the promoted AD 154 campaign reload')
    corpus.add_argument('--original-rivers-burst', action='store_true', help='Compare original and desktop burst saves')
    corpus.add_argument('--rivers-returned-turn', action='store_true', help='Compare recorded Rivers turn timings')
    corpus.add_argument('--rivers-move', action='store_true', help='Check Rivers relocation and original save')
    corpus.add_argument('--rivers-first-turn', action='store_true', help='Check first original input after Rivers hot join')
    corpus.add_argument('--rivers-host', action='store_true', help='Check original host with installed270 client bytes')
    corpus.add_argument('--campaign-profile', action='store_true', help='Check installed Rivers profiles after promotion')
    corpus.add_argument('--campaign-task', action='store_true', help='Check recorded Lua promotion and loss trials')
    corpus.add_argument('--campaign-return', action='store_true', help='Check two Lua players resuming original AD 119')
    corpus.add_argument('--campaign-city', action='store_true', help='Check original AI city and resumed guest upkeep')
    corpus.add_argument('--campaign-river', action='store_true', help='Check original and resumed guest river moves')
    corpus.add_argument('--campaign-transfer', action='store_true', help='Check paused migration and replacement admission')
    corpus.add_argument('--timed-founding', action='store_true', help='Check founding across simultaneous expiry')
    corpus.add_argument('--timed-rename', action='store_true', help='Check simultaneous city edits after original reload')
    corpus.add_argument('--windows-client-save', action='store_true', help='Check original play from the corrected client NET')
    corpus.add_argument('--sandbox', action='store_true', help='Check the December 22 Windows Sandbox probes')
    corpus.add_argument('--sandbox-sequential', action='store_true', help='Check the original-host Sandbox game')
    corpus.add_argument('--sandbox-recovery', action='store_true', help='Check both post-loss Sandbox joins')
    corpus.add_argument('--sandbox-simultaneous', action='store_true', help='Replay the pre-fix original client game')
    corpus.add_argument('--sandbox-fixed', action='store_true', help='Check the corrected original client save')
    corpus.add_argument('--sandbox-transfer', action='store_true', help='Check LAN transfer to the original client')
    corpus.add_argument('--sandbox-rejoin', action='store_true', help='Check the return transfer during Spanish founding')
    corpus.add_argument('--sandbox-viking', action='store_true', help='Check Viking rejoin and eastward move')
    corpus.add_argument('--sandbox-canute', action='store_true', help='Include transfer back to Canute')
    corpus.add_argument('--sandbox-worker', action='store_true', help='Verify recovery after failed Lua startup')
    corpus.add_argument('--windows-duel', action='store_true', help='Check native connection and Sandbox combat')
    corpus.add_argument('--sandbox-counter', action='store_true', help='Check the cleanroom Viking attack')
    corpus.add_argument('--sandbox-rivers', action='store_true', help='Replay mixed campaign transfer')
    corpus.add_argument('--sandbox-installed', action='store_true', help='Replay both installed path rejections')
    corpus.add_argument('--sandbox-rounds', action='store_true', help='Replay the stalled simultaneous timer vote')
    corpus.add_argument('--sandbox-mixed-turns', action='store_true', help='Check three original-host simultaneous turns')
    corpus.add_argument('--roman-skip', action='store_true', help='Check Roman orders before and after a single Warrior skip')
    corpus.add_argument('--roman-cursor', action='store_true', help='Compare saved cursor, Roman activation and post-skip input')
    corpus.add_argument('--roman-wait', action='store_true', help='Check local input after a peer finishes and the original Go To timing')
    corpus.add_argument('--roman-transfer', action='store_true', help='Check turn 18 resync, Viking takeover and original Roman reload')
    corpus.add_argument('--roman-script', action='store_true', help='Check the scripted Roman turns and original growth after reload')
    corpus.add_argument('--roman-village', action='store_true', help='Compare Roman turn 19 through 22 after resynchronization')
    corpus.add_argument('--roman-reload', action='store_true', help='Compare the simultaneous Roman turn eleven controls')
    corpus.add_argument('--sandbox-profiles', dest='profile_trial', action='store_const', const='profiles',
                        help='Check running profiles after simultaneous loss')
    corpus.add_argument('--sandbox-founding', dest='profile_trial', action='store_const', const='founding',
                        help='Check original profiles through Viking founding')
    corpus.add_argument('--sandbox-rename', dest='profile_trial', action='store_const', const='rename',
                        help='Check original name edits across timed simultaneous turns')
    corpus.add_argument('--sandbox-settler', dest='profile_trial', action='store_const', const='settler',
                        help='Check unobserved original founding and the subsequent seat query')
    corpus.add_argument('--sandbox-draft', dest='profile_trial', action='store_const', const='draft',
                        help='Check edited founding text and concurrent Roman expansion')
    corpus.add_argument('--sandbox-late-founding', dest='profile_trial', action='store_const', const='late',
                        help='Check late founding across turn expiry and the subsequent seat query')
    corpus.add_argument('--sandbox-loss-reload', dest='profile_trial', action='store_const', const='reload267',
                        help='verify the Viking seat after original reload, running join and movement')
    corpus.add_argument('--sandbox-seated-loss', dest='profile_trial', action='store_const', const='seatedLoss',
                        help='verify assigned player loss, connection reuse and original host continuation')
    corpus.add_argument('--sandbox-desktop-counts', dest='profile_trial', action='store_const', const='desktopCounts',
                        help='verify observer rosters around the live desktop choice failure')
    corpus.add_argument('--sandbox-updates', dest='profile_trial', action='store_const', const='updates',
                        help='compare original waiting profiles across cancellation and reuse')
    corpus.add_argument('--sandbox-cancel', dest='profile_trial', action='store_const', const='cancel',
                        help='Check the live original host response to the 249 desktop cancellation stream')
    corpus.add_argument('--sandbox-overlap', dest='profile_trial', action='store_const', const='overlap',
                        help='Check overlapping unassigned joins with TCP close and explicit cancellation')
    corpus.add_argument('--sandbox-roster', dest='profile_trial', action='store_const', const='roster',
                        help='Check simultaneous running profiles with and without a second live joiner')
    args = parser.parse_args()
    if args.linux_naming:
        verify_linux_naming(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified the queued original guest return, founding, resync, two transfers and city records across reload')
        return
    if args.linux_loss:
        verify_linux_loss(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified two unavailable seat responses and stopped automation after original host loss')
        return
    if args.linux_solo:
        verify_linux_solo(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified turn-33 waits with a desktop guest, an original guest and no guest')
        return
    if args.linux_wait:
        verify_linux_wait(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified simultaneous wait text, timer restart and return to input')
        return
    if args.linux_research:
        verify_linux_research(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified Viking research, stack separation, movement completion and promotion')
        return
    if args.linux_tasks:
        verify_linux_tasks(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified both consoles, guest elimination, paused returns and campaign transfer')
        return
    if args.linux_returns:
        verify_linux_returns(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified the Roman village transfer and Viking movement wait')
        return
    if args.linux_rivers:
        verify_linux_rivers(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified Linux mixed campaign awards, transfers, returns and task continuity')
        return
    if args.linux_clocks:
        verify_linux_clocks(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified Linux simultaneous clock controls, both promotions and the released return')
        return
    if args.roman_skip:
        verify_roman_skip(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified the Roman Warrior skip, first automatic arrival and historical second stop')
        return
    if args.roman_cursor:
        verify_roman_cursor(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified the restored cursor, both Roman checkpoints and the historical post-skip stop')
        return
    if args.roman_wait:
        verify_roman_wait(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified the local wait, turn 19 transfer, Map Making and historical Go To timing')
        return
    if args.roman_transfer:
        verify_roman_transfer(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified resync, Viking transfer, declined return and original Roman reload')
        return
    if args.roman_script:
        verify_roman_script(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation')
        print('Verified two Roman script submissions, original return and paired growth and production')
        return
    if args.roman_village:
        verify_roman_village(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation')
        print('Verified Roman network wait, movement, village outcomes and timer rollover')
        return
    if args.roman_reload:
        verify_roman_reload(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation')
        print('Verified Roman production, movement, empty ship previews and three turn twelve reloads')
        return
    if args.sandbox_mixed_turns:
        path = Path(__file__).resolve().parents[1] / 'docs/validation/m6-sandbox-mixed259-2026-12-22.json'
        verify_mixed_turns(args.archive, json.loads(path.read_bytes()))
        print('Verified 16 original saves, 32 desktop observations and original shutdown through turn 29')
        return
    if args.profile_trial:
        path = Path(__file__).resolve().parents[1] / 'docs/validation/m6-sandbox-profiles-2026-12-22.json'
        verify_profiles(args.archive, json.loads(path.read_bytes()), args.checker, args.profile_trial)
        print('Verified original simultaneous trial', args.profile_trial)
        return
    if args.sandbox_rounds:
        path = Path(__file__).resolve().parents[1] / 'docs/validation/m6-sandbox-rounds-2026-12-22.json'
        entry = json.loads(path.read_bytes())
        desktop(args.archive, entry, args.checker)
        check(len(entry['saves']), 4, 'original checkpoint count')
        for turn, digest in enumerate(entry['saves'], 1):
            saved = archived_save(args.archive, digest)
            check(struct.unpack_from('<hh', saved, 28), (turn, -4000 + 20 * (turn - 1)), 'date')
            check(tuple(saved[46:50]), (11, 10 if turn == 1 else 8, 11, 1), 'roster after loss')
            verify_saved_claims(saved, 10, 1, 0 if turn == 1 else 60000)
            check(owned_cities(saved, 1), [(4, 22, b'Rome')], 'Roman capital')
        for name, revision in [('vote', 15), ('published', 142), ('pending', 143)]:
            state = json.loads((args.archive / f'{name}.json').read_bytes())
            play = state['play']
            check((play['Turn'], play['Ruler'], play['Civilization'], play['Observation']['Revision']),
                  (1, 'Caesar', 'Romans', revision), name)
            check(state['message'], 'Timer change approved.', name)
            if name != 'vote':
                check(state['turnTimer'], 'Time remaining  0:19', name)
        print('Verified original-host timer vote and stalled observation pair')
        return
    if args.sandbox_installed:
        for name, direction, expected in [('installed', 'rx', rb'\SCENARIO\Rivers'), ('bare', 'tx', b'Rivers')]:
            path = Path(__file__).resolve().parents[1] / f'docs/validation/m6-sandbox-{name}-2026-12-22.json'
            directory = args.archive / name
            desktop(directory, json.loads(path.read_bytes()), args.checker)
            trace = json.loads((directory / 'final.json').read_bytes())
            check(campaign_path(directory, trace, direction), expected, 'campaign directory')
            other, = [s for s in trace['streams'] if not s['file'].endswith(f'-{direction}.bin')]
            check([f.get('kind') for f in other['trace']['frames']], [47, 18, 50], 'join then cancel')
        state = json.loads((args.archive / 'installed/rejected.json').read_bytes())
        check(state['message'], r'Scenario data unavailable for \SCENARIO\Rivers.', 'pre-fix rejection')
        return
    if args.sandbox_rivers:
        path = Path(__file__).resolve().parents[1] / 'docs/validation/m6-sandbox-rivers-2026-12-22.json'
        entry = json.loads(path.read_bytes())
        desktop(args.archive, entry, args.checker)
        verify_rivers(args.archive, entry, args.checker)
        return
    if args.sandbox_counter:
        path = Path(__file__).resolve().parents[1] / 'docs/validation/m6-sandbox-counter-2026-12-22.json'
        entry = json.loads(path.read_bytes())
        desktop(args.archive, entry, args.checker)
        verify_viking_attack(args.archive, entry)
        return
    if args.windows_duel:
        path = Path(__file__).resolve().parents[1] / 'docs/validation/m6-sandbox-duel-2026-12-22.json'
        entry = json.loads(path.read_bytes())
        physical = entry['physical']
        native = args.archive / 'duel-host'
        desktop(native, physical, args.checker)
        log = (native / 'XDaemon.log').read_bytes()
        socket = physical['socket']
        check(f"Socket {socket} internal receive buffer size = {physical['receiveBytes']}".encode() in log,
              True, 'original client receive capacity')
        check(f'FD_CONNECT on socket {socket}, errors = 0'.encode() in log, True, 'connected socket')
        sandbox = args.archive / 'Sandbox-AB/Results/duel'
        desktop(sandbox, entry, args.checker)
        verify_duel(sandbox, entry)
        return
    if args.sandbox_worker:
        path = Path(__file__).resolve().parents[1] / 'docs/validation/m6-sandbox-worker-tcp-2026-12-22.json'
        entry = json.loads(path.read_bytes())
        desktop(args.archive, entry, args.checker)
        verify_worker_failure(args.archive, entry)
        return
    if args.sandbox_viking or args.sandbox_canute:
        path = Path(__file__).resolve().parents[1] / 'docs/validation/m6-sandbox-viking-2026-12-22.json'
        entry = json.loads(path.read_bytes())
        if args.sandbox_canute:
            entry['connections'][1] = entry['afterTransfer']['connection']
        desktop(args.archive, entry, args.checker)
        verify_viking_return(args.archive, entry, args.sandbox_canute)
        return
    if args.sandbox_rejoin:
        path = Path(__file__).resolve().parents[1] / 'docs/validation/m6-sandbox-rejoin-2026-12-22.json'
        entry = json.loads(path.read_bytes())
        desktop(args.archive, entry, args.checker)
        verify_spanish_transfer(args.archive, entry)
        return
    if args.timed_founding:
        verify_timed_founding(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified paired naming stall and expiry recovery')
        return
    if args.timed_rename:
        verify_timed_rename(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified timed city edits and both resumed saves')
        return
    if args.campaign_transfer:
        verify_campaign_transfer(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified paused migration, campaign restart and running admission')
        return
    if args.campaign_river:
        verify_river(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified original and resumed river movement')
        return
    if args.campaign_city:
        verify_campaign_city(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified original AI city and both resumed Palace upkeep trials')
        return
    if args.campaign_return:
        verify_campaign_return(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified original campaign return and two task completions')
        return
    if args.rivers_survivor:
        verify_rivers_survivor(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation')
        print('Verified AD 154 survivor reload and movement after desktop promotion')
        return
    if args.rivers_shared_tribe:
        verify_rivers_shared_tribe(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified native admission failures and retries, AD 139 save return and desktop promotion to AD 154')
        return
    if args.rivers_introduction:
        verify_rivers_introduction(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified introduction order, original update, relocation and multiplayer block')
        return
    if args.rivers_open_word:
        verify_rivers_open_word(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified preserved open-game word and original relocation records')
        return
    if args.original_rivers_burst:
        verify_original_rivers_burst(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified original host burst and matching desktop unit records')
        return
    if args.rivers_returned_turn:
        verify_rivers_returned_turn(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified both historical turn returns and timing-dependent Moved flag')
        return
    if args.rivers_move:
        verify_rivers_move(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified Rivers relocation, acknowledgement and original AD 124 save')
        return
    if args.rivers_first_turn:
        verify_rivers_first_turn(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified the original AD 124 autosave and eastward request before timeout')
        return
    if args.rivers_admission:
        verify_rivers_admission(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified the recorded PlayerInfo, successor world and original hot join replies')
        return
    if args.rivers_selection:
        verify_successor_selection(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified the promoted profile, original seat selection and desktop acceptance')
        return
    if args.rivers_returns:
        verify_rivers_returns(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified the stopped task, original host roster and completed successor task')
        return
    if args.rivers_host:
        verify_rivers_host(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified live original Rivers host and recorded client through transfer confirmation')
        return
    if args.campaign_profile:
        verify_campaign_profile(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified both post-promotion Rivers profiles and cancellation streams')
        return
    if args.campaign_task:
        verify_campaign_tasks(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified campaign task promotion and loss')
        return
    if args.windows_client_save:
        verify_client_campaign(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation', args.checker)
        print('Verified the stalled join and five campaign saves')
        return
    if args.windows_campaign:
        verify_campaign_resume(args.archive, Path(__file__).resolve().parents[1] / 'docs/validation')
        return
    if args.sandbox_transfer:
        for name in ('transfer', 'selection'):
            path = Path(__file__).resolve().parents[1] / f'docs/validation/m6-sandbox-{name}-2026-12-22.json'
            desktop(args.archive / f'lan-{name}', json.loads(path.read_bytes()), args.checker)
        trace = json.loads((args.archive / 'lan-transfer/final.json').read_bytes())
        link, = trace['turnSignals']
        check([(s['kind'], s['direction']) for s in link['signals'] if s['kind'] in (14, 15, 16)],
              [(14, 'tx'), (16, 'rx'), (15, 'tx')], 'LAN transfer to original')
        return
    if args.sandbox_fixed:
        path = Path(__file__).resolve().parents[1] / 'docs/validation/m6-sandbox-fixed-2026-12-22.json'
        entry = json.loads(path.read_bytes())
        desktop(args.archive, entry, args.checker)
        verify_fixed(args.archive, entry)
        return
    if args.sandbox_simultaneous:
        path = Path(__file__).resolve().parents[1] / 'docs/validation/m6-sandbox-simultaneous-2026-12-22.json'
        entry = json.loads(path.read_bytes())
        desktop(args.archive, entry, args.checker)
        verify_simultaneous(args.archive, entry)
        return
    if args.sandbox_recovery:
        path = Path(__file__).resolve().parents[1] / 'docs/validation/m6-sandbox-recovery-2026-12-22.json'
        verify_recovery(args.archive, json.loads(path.read_bytes()), args.checker)
        return
    if args.sandbox_sequential:
        path = Path(__file__).resolve().parents[1] / 'docs/validation/m6-sandbox-sequential-2026-12-22.json'
        entry = json.loads(path.read_bytes())
        desktop(args.archive, entry, args.checker)
        verify_sequential(args.archive, entry)
        return
    if args.hyperv:
        path = Path(__file__).resolve().parents[1] / 'docs/validation/m6-hyperv-2026-12-23.json'
        hyperv_probes(args.archive, json.loads(path.read_bytes()), args.checker)
        return
    if args.sandbox:
        path = Path(__file__).resolve().parents[1] / 'docs/validation/m6-sandbox-2026-12-22.json'
        manifest = json.loads(path.read_bytes())
        for run in manifest['runs']:
            directory = args.archive / str(run['receiveBytes']) / run['sendMode']
            print(f'Checking {directory.relative_to(args.archive)}', flush=True)
            sandbox_probe(directory, run, manifest, args.checker)
        return
    platform = 'windows' if args.windows else 'wine'
    path = Path(__file__).resolve().parents[1] / f'docs/validation/m6-{platform}-2026-12-21.json'
    manifest = json.loads(path.read_bytes())
    if args.windows:
        for run in manifest['runs']:
            directory = args.archive / run['sendMode']
            print(f'Checking {directory.name}', flush=True)
            check(hashlib.sha256((directory / 'report.json').read_bytes()).hexdigest(),
                  run['reportSha256'], 'probe report')
            entry = {key: manifest[key] for key in ('sentSha256', 'wireSha256', 'cleanroomCodecCheck', 'sentCodecCheck')}
            entry.update({key: run[key] for key in ('sendMode', 'connectionId', 'passed', 'error', 'greetingMs', 'pingSentMs')})
            probe(directory, dict(entry, writes=run['completedWrites']), manifest)
        manifest = manifest['sessions']
    for tag, entry in manifest.items():
        if not isinstance(entry, dict):
            continue
        directory = args.archive / tag
        print(f'Checking {tag}', flush=True)
        if 'writes' in entry:
            probe(directory, entry, manifest)
        else:
            desktop(directory, entry, args.checker)
            if args.windows and tag == 'campaign-running':
                check(accepted_socket((directory / 'XDaemon.log').read_bytes()),
                      (entry['acceptedSocket'], entry['receiveBytes']), 'campaign join capacity')
                timeline, = json.loads((directory / 'final.json').read_bytes())['timelines']
                check([event['elapsedMs'] for event in timeline['events']], [0, 6, 8, 73802],
                      'campaign grant, player node, query and manual departure')
            if args.windows and tag in ('campaign-host', 'campaign-join'):
                verify_campaign_wire(directory, 'tx' if tag == 'campaign-host' else 'rx')
            if 'saveSha256' in entry:
                data = archived_save(directory, entry['saveSha256'])
                if tag == 'lan7/reconnected':
                    verify_founding(directory, data)
                elif args.windows and tag == 'running-join':
                    verify_rome(data, 2, 0x02)
                elif args.windows and tag == 'reload-host':
                    verify_rome(data, 2, 0x06)
                    verify_rome(archived_save(directory, entry['originalResaveSha256']), 3, 0x02)
                elif args.windows and tag == 'sim-join':
                    verify_simultaneous_task(directory, data, archived_save(directory, entry['originalResaveSha256']))
                elif args.windows and tag == 'active-host':
                    verify_departure(archived_save(directory, entry['firstSaveSha256']), data)
                elif args.windows and tag == 'campaign-host':
                    verify_campaign_events(data)
                    civs = 12 + 0x14a + 8 * 0xf2
                    check(struct.unpack_from('<hh', data, 28), (2, 109), 'scenario date')
                    check(struct.unpack_from('<i', data, civs + 2 * 0x594 + 2)[0], 67, 'scenario guest gold')


if __name__ == '__main__':
    main()
