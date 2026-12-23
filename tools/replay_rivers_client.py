"""Replay one recorded client to a fresh original Rivers lobby in the M6 guest."""
import argparse
import hashlib
import os
from pathlib import Path
import socket
import struct
import time


def exchange(peer, source, rx, tx, log, *, through_roster=False, movement=None):
    deadline = time.monotonic() + 1200

    def read(length):
        result = bytearray()
        while len(result) < length:
            remaining = deadline - time.monotonic()
            if remaining <= 0:
                raise TimeoutError('Rivers replay deadline')
            peer.settimeout(remaining)
            part = peer.recv(length - len(result))
            if not part:
                raise EOFError('Original disconnected')
            rx.write(part)
            result.extend(part)
        return result

    def send(end):
        part = source[tx.tell():end]
        peer.sendall(part)
        tx.write(part)
        print('sent through', end, file=log, flush=True)

    if struct.unpack_from('<IIIH', read(64)) != (64, 0xfa000000, 2, 1):
        raise ValueError('Expected the first guest connection')
    send(192)
    installed = granted = our_turn = False
    seat = 1 if movement else 2
    expected_name = b'sc_a119.net' if movement else b'network-1.net'
    confirmed = restarted = False
    # The unsaved client has a shorter kind 21. Both end in 43 and 16.
    submitted = len(source) - 128
    while rx.tell() < 8 * 1024 * 1024:
        total, _, size = struct.unpack('<III', read(12))
        if not 16 <= size <= total - 12 or total % 64 or total > 1048576:
            raise ValueError('Invalid frame size')
        packet = read(total - 12)
        magic, kind, inner = struct.unpack_from('<III', packet)
        if magic != 0x66606660 or inner != size:
            raise ValueError('Invalid application header')
        body = packet[16:size]
        value = int.from_bytes(body[:4], 'little')
        print(rx.tell(), kind, value, file=log, flush=True)
        if kind == 6:
            mode, filename, directory = struct.unpack('<h260s262s', body)
            if (mode, filename.split(b'\0')[0].lower(), directory.split(b'\0')[0]) != (
                    1, expected_name, b'\\SCENARIO\\Rivers'):
                raise ValueError('Wrong scenario')
            installed = True
        elif kind == 42 and tx.tell() == 192 and installed and value == 1 << (3 - seat):
            send(256)
        elif kind == 38 and tx.tell() == 256 and not body:
            granted = True
        elif kind == 42 and tx.tell() == 256 and granted and value == 6:
            send(576)
        elif kind == 156 and tx.tell() == 576:
            send(640)
        elif kind == 105:
            our_turn = value == seat
            if not movement and value == 1 and tx.tell() == submitted:
                send(submitted + 64)
        elif kind == 43 and tx.tell() == 640 and our_turn and not body:
            send(704)
            if movement == 'paced':
                send(1728)
                time.sleep(2)
            send(1984 if movement else submitted)
        elif movement:
            if kind == 91 and not body and our_turn and tx.tell() == 1984:
                send(len(source))
            elif kind == 14:
                return
        elif kind == 14 and tx.tell() == submitted + 64 and not body:
            send(len(source))
        elif kind == 15 and tx.tell() == len(source):
            if not through_roster:
                return
            confirmed = True
        elif kind == 22 and confirmed:
            restarted = True
        elif kind == 4 and restarted:
            return
    raise ValueError('Capture limit')


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    modes = parser.add_mutually_exclusive_group()
    modes.add_argument('--unsaved', action='store_true', help='use the 278 client and read through the new roster')
    modes.add_argument('--movement', choices=['burst', 'paced'], help='use the 290 client for the timing control')
    args = parser.parse_args()
    if os.environ.get('USERNAME') != 'WDAGUtilityAccount':
        raise SystemExit('Run inside the M6 Windows Sandbox only')
    source = Path(__file__).with_name('client.bin').read_bytes()
    expected = ('fce08cb51cb8ae51361edb215520e6b0811d795d97733241a0c505810b3f7d0b' if args.unsaved else
                '4e6aa94587b76ed99e2e8fd9b30ee381575aad7408045a3ea46b92e9a0561ed6')
    if args.movement:
        expected = '558bce768af61abdbbd0699a3651e03c788a9b22966d262f38fdb572db2b1828'
    if hashlib.sha256(source).hexdigest() != expected:
        raise ValueError('Unexpected campaign client recording')
    root = Path(r'C:\M6Results') / ('rivers279' if args.unsaved else 'rivers277')
    if args.movement:
        root = Path(r'C:\M6Results') / ('rivers293' if args.movement == 'burst' else 'rivers294')
    root.mkdir()
    with (root / 'rx.bin').open('xb', buffering=0) as rx, (root / 'tx.bin').open('xb', buffering=0) as tx:
        with socket.create_connection(('127.0.0.1', 4993), timeout=10) as peer, (root / 'steps.txt').open('x') as log:
            peer.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
            exchange(peer, source, rx, tx, log, through_roster=args.unsaved, movement=args.movement)


if __name__ == '__main__':
    main()
