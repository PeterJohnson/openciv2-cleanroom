"""Synthetic N05/N01 exchange for the Windows running-profile observer."""
import io
import struct
import unittest
from unittest.mock import Mock

import observe_running_profile as profile


def grant(connection):
    return struct.pack('<IIIH50x', 64, 0xfa000000, 2, connection)


def message(kind, size):
    total = (12 + size + 63) & ~63
    return struct.pack('<7I', total, 1 << 16, size, 0x66606660, kind, size, 42).ljust(total, b'\0')


class RunningProfileTests(unittest.TestCase):
    def exchange(self, data, chunk=64):
        stream = io.BytesIO(data)
        peer = Mock()
        peer.recv.side_effect = lambda count: stream.read(min(count, chunk))
        self.rx, self.tx = io.BytesIO(), io.BytesIO()
        profile.observe(peer, self.rx, self.tx)
        self.assertEqual(data, self.rx.getvalue())
        self.assertEqual(self.tx.getvalue(), b''.join(call.args[0] for call in peer.sendall.call_args_list))

    def test_cancel_before_any_claim(self):
        data = grant(2) + message(40, 44) + message(4, 640) + message(19, 308)
        for chunk in (1, 4096):
            self.exchange(data, chunk)
            tx = self.tx.getvalue()
            self.assertEqual(len(tx), 256)
            for sequence, (offset, size, kind) in enumerate([(0, 100, 47), (128, 16, 18), (192, 16, 50)]):
                self.assertEqual(struct.unpack_from('<7I', tx, offset),
                                 (128 if sequence == 0 else 64, 2 << 24, size, 0x66606660, kind, size, sequence))
            self.assertEqual(struct.unpack_from('<I76xi', tx, 28), (2, -1))

    def test_rejection_and_incomplete_answer_stop_before_cancellation(self):
        for response, error in [(message(17, 16), RuntimeError), (message(19, 308)[:-1], EOFError)]:
            with self.assertRaises(error):
                self.exchange(grant(1) + response)
            self.assertEqual(len(self.tx.getvalue()), 192)

    def test_no_registration_without_valid_grant(self):
        for connection in (0, 7):
            with self.assertRaises(ValueError):
                self.exchange(grant(connection))
            self.assertEqual(self.tx.getvalue(), b'')
