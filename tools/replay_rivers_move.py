"""Replay the 288 reload to one original client on isolated guest loopback."""
import hashlib
import os
from pathlib import Path
import socket
import struct


def exchange(peer, data, reader, output):
    end = 64
    peer.sendall(data[:end])
    boundaries = {(64, 18): 7232, (7232, 48): 7360, (7360, 46): 37888,
                  (37888, 43): 38784, (38784, 43): 38848}
    while output.tell() < 262144:
        header = reader.read(12)
        if not header:
            return
        if len(header) != 12:
            raise EOFError('Partial transport header')
        size, _, length = struct.unpack('<III', header)
        if size % 64 or not 64 <= size <= 65536 or not 16 <= length <= size - 12:
            raise ValueError('Invalid frame size')
        frame = header + reader.read(size - 12)
        if len(frame) != size:
            raise EOFError('Partial client frame')
        output.write(frame)
        kind, = struct.unpack_from('<I', frame, 16)
        print(kind, size, flush=True)
        stop = boundaries.get((end, kind))
        if kind == 90:
            # The original can move without another heartbeat. Retain the
            # entire recorded reply including 44 in either ordering.
            if end not in (38784, 38848) or length != 44 or struct.unpack_from(
                    '<6i', frame, 28) != (1, -1, 0, 0, 7, 13):
                raise ValueError('Unexpected movement request')
            stop = 39040
        if stop:
            peer.sendall(data[end:stop])
            end = stop
            print('sent', end, flush=True)
        if kind in (50, 162):
            return
    raise ValueError('Capture limit')


def main():
    if os.environ.get('USERNAME') != 'WDAGUtilityAccount':
        raise SystemExit('Run in the private M6 Windows Sandbox')
    data = Path(__file__).with_name('response.bin').read_bytes()
    if hashlib.sha256(data).hexdigest() != '3a12c894e059d35bf369b6763ba5d13613ebce3e5364fd91641007bd2415b097':
        raise ValueError('Expected the 288 host stream')
    root = Path(r'C:\M6Results\client290')
    root.mkdir()
    with socket.socket() as server:
        server.bind(('127.0.0.1', 4993))
        server.listen(1)
        server.settimeout(900)
        print('ready', flush=True)
        peer, _ = server.accept()
        with peer, (root / 'original.bin').open('xb', buffering=0) as output, peer.makefile('rb') as reader:
            peer.settimeout(600)
            exchange(peer, data, reader, output)


if __name__ == '__main__':
    main()
