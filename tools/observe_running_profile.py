"""N05/N01 running-game profile observation in the private M6 Windows Sandbox.

Run once per fresh output folder. The only client messages are registration,
query and cancellation. Keep raw frames private, including join state.
"""
import argparse
from contextlib import contextmanager
import hashlib
import os
from pathlib import Path
import select
import socket
import struct
import time


def request(connection, kind, sequence):
    if not 1 <= connection <= 6 or kind not in (47, 18, 50):
        raise ValueError('Expected an assigned player and a profile operation')
    body = b''
    if kind == 47:
        body = struct.pack('<I32s32siiBB2xi', connection, b'127.0.0.2', b'M6Profile', 0, 0, 0, 0, -1)
    size = 16 + len(body)
    total = (12 + size + 63) & ~63
    frame = struct.pack('<7I', total, connection << 24, size, 0x66606660, kind, size, sequence)
    return (frame + body).ljust(total, b'\0')


def observe(peer, rx, tx, *, cancel=True, desktop=None):
    deadline = time.monotonic() + 60

    def read(count):
        data = bytearray()
        if rx.tell() + count > 8 * 1024 * 1024:
            raise ValueError('Profile exceeds the capture limit')
        while len(data) < count:
            remaining = deadline - time.monotonic()
            if remaining <= 0:
                raise TimeoutError('Profile timeout')
            peer.settimeout(remaining)
            part = peer.recv(count - len(data))
            if not part:
                raise EOFError('Host closed during profile')
            rx.write(part)
            data.extend(part)
        return data

    total, tag, size, connection = struct.unpack_from('<IIIH', read(64))
    if (total, tag, size) != (64, 0xfa000000, 2):
        raise ValueError('Unexpected grant')
    if desktop is not None:
        # Only the unassigned 249 Player registration, query and cancellation.
        if (connection != 1 or not cancel or hashlib.sha256(desktop).hexdigest() !=
                'ac3703de39395fe7e297bb487c2007ae8ada56af4651818d17a40b6bd454b107'):
            raise ValueError('Expected the 249 profile close and connection 1')

    def send(kind, sequence):
        data = request(connection, kind, sequence)
        if desktop is not None:
            data = desktop[tx.tell():tx.tell() + len(data)]
        peer.sendall(data)
        tx.write(data)

    send(47, 0)
    send(18, 1)
    while True:
        total, tag, size = struct.unpack('<3I', read(12))
        if not 16 <= size <= total - 12 or total % 64:
            raise ValueError('Unexpected frame size')
        magic, kind, inner = struct.unpack_from('<3I', read(total - 12))
        if magic != 0x66606660 or inner != size:
            raise ValueError('Unexpected application header')
        if kind == 19:
            if cancel:
                send(50, 2)
            return connection
        if kind in (5, 11, 12, 17):
            raise RuntimeError(f'Host declined with message {kind}')


@contextmanager
def link(folder):
    folder.mkdir()
    with (folder / 'profile-rx.bin').open('xb') as rx, (folder / 'profile-tx.bin').open('xb') as tx:
        with socket.create_connection(('127.0.0.1', 4993), timeout=10) as peer:
            peer.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
            yield peer, rx, tx


def overlap(folder):
    folder.mkdir()
    with waiting(folder / 'watch') as watch:
        for name, cancel in [('close', False), ('cancel', True)]:
            with link(folder / name) as other:
                observe(*other, cancel=cancel)
            sample(name, watch)
    time.sleep(2)
    with link(folder / 'after') as last:
        observe(*last)


@contextmanager
def waiting(folder):
    with link(folder) as client:
        peer, rx, tx = client
        connection = observe(*client, cancel=False)
        try:
            yield peer, rx
        finally:
            data = request(connection, 50, 2)
            peer.sendall(data)
            tx.write(data)


def sample(phase, *watchers):
    streams = dict(watchers)
    deadline = time.monotonic() + 2
    while (remaining := deadline - time.monotonic()) > 0:
        ready, _, _ = select.select(list(streams), [], [], remaining)
        if not ready:
            break
        for peer in ready:
            data = peer.recv(65536)
            if not data:
                raise EOFError('Host closed waiting profile')
            rx = streams[peer]
            rx.write(data)
            if rx.tell() > 8 * 1024 * 1024:
                raise ValueError('Observer traffic exceeds the capture limit')
    print(phase, *(rx.tell() for rx in streams.values()), flush=True)


def cancellation_updates(folder):
    folder.mkdir()
    with waiting(folder / 'first') as first:
        with waiting(folder / 'second') as second:
            sample('second', first)
            for name in ('third', 'replacement'):
                with waiting(folder / name):
                    sample(name, first, second)
                sample(name + '-left', first, second)
        sample('second-left', first)
    time.sleep(2)
    with link(folder / 'after') as last:
        observe(*last)


def desktop_counts(folder):
    """Hold the real desktop at Game profile before starting these two observers."""
    folder.mkdir()
    with waiting(folder / 'single') as first:
        sample('single', first)
        with waiting(folder / 'pair') as second:
            sample('pair', first, second)
            time.sleep(15)
        sample('pair-left', first)
    print('both-left', flush=True)
    time.sleep(15)
    with waiting(folder / 'fresh') as last:
        sample('fresh', last)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('trial')
    mode = parser.add_mutually_exclusive_group()
    mode.add_argument('--overlap', action='store_true', help='compare TCP close and cancellation before seat choice')
    mode.add_argument('--updates', action='store_true', help='observe roster updates around profile cancellation')
    mode.add_argument('--desktop-counts', action='store_true', help='sample live joining desktop counts')
    mode.add_argument('--desktop-close', type=Path, help='send the 249 client capture between two profile controls')
    args = parser.parse_args()
    if os.environ.get('USERNAME') != 'WDAGUtilityAccount' or not args.trial.isalnum():
        parser.error('Use the M6 Sandbox with a fresh alphanumeric trial name')
    folder = Path(r'C:\M6Results') / args.trial
    if args.overlap:
        overlap(folder)
    elif args.updates:
        cancellation_updates(folder)
    elif args.desktop_counts:
        desktop_counts(folder)
    elif args.desktop_close:
        desktop = args.desktop_close.read_bytes()
        folder.mkdir()
        for name in ('before', 'desktop', 'after'):
            with link(folder / name) as trial:
                observe(*trial, desktop=desktop if name == 'desktop' else None)
            time.sleep(2)
    else:
        with link(folder) as trial:
            observe(*trial)


if __name__ == '__main__':
    main()
