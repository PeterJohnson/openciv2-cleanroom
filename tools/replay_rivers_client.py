"""Replay the recorded 270 client to a fresh original Rivers lobby in the M6 guest."""
import hashlib
import os
from pathlib import Path
import socket
import struct
import time


def exchange(peer, source, rx, tx, log):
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
    installed = granted = second = False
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
            if (mode, filename.split(b'\0')[0], directory.split(b'\0')[0]) != (
                    1, b'Network-1.NET', b'\\SCENARIO\\Rivers'):
                raise ValueError('Wrong scenario')
            installed = True
        elif kind == 42 and tx.tell() == 192 and installed and value == 2:
            send(256)
        elif kind == 38 and tx.tell() == 256 and not body:
            granted = True
        elif kind == 42 and tx.tell() == 256 and granted and value == 6:
            send(576)
        elif kind == 156 and tx.tell() == 576:
            send(640)
        elif kind == 105:
            second = value == 2
            if value == 1 and tx.tell() == 1024:
                send(1088)
        elif kind == 43 and tx.tell() == 640 and second and not body:
            send(704)
            send(1024)
        elif kind == 14 and tx.tell() == 1088 and not body:
            send(1152)
        elif kind == 15 and tx.tell() == 1152:
            return
    raise ValueError('Capture limit')


def main():
    if os.environ.get('USERNAME') != 'WDAGUtilityAccount':
        raise SystemExit('Run inside the M6 Windows Sandbox only')
    source = Path(__file__).with_name('client.bin').read_bytes()
    if hashlib.sha256(source).hexdigest() != '4e6aa94587b76ed99e2e8fd9b30ee381575aad7408045a3ea46b92e9a0561ed6':
        raise ValueError('Expected installed270 client recording')
    root = Path(r'C:\M6Results\rivers277')
    root.mkdir()
    with (root / 'rx.bin').open('xb', buffering=0) as rx, (root / 'tx.bin').open('xb', buffering=0) as tx:
        with socket.create_connection(('127.0.0.1', 4993), timeout=10) as peer, (root / 'steps.txt').open('x') as log:
            peer.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
            exchange(peer, source, rx, tx, log)


if __name__ == '__main__':
    main()
