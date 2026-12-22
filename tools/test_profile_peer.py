"""Synthetic N05/N01 exchange for the Windows running-profile observer."""
import io
from contextlib import contextmanager, redirect_stdout
from pathlib import Path
import struct
import tempfile
import unittest
from unittest.mock import Mock, patch

import observe_running_profile as profile
import replay_early_join


def grant(connection):
    return struct.pack('<IIIH50x', 64, 0xfa000000, 2, connection)


def message(kind, size):
    total = (12 + size + 63) & ~63
    return struct.pack('<7I', total, 1 << 16, size, 0x66606660, kind, size, 42).ljust(total, b'\0')


class RunningProfileTests(unittest.TestCase):
    def test_desktop_count_trial_releases_both_observers_before_refresh(self):
        events = []

        @contextmanager
        def connect(path):
            peer = Mock()
            slot = 3 if path.name == 'pair' else 2
            peer.recv.side_effect = io.BytesIO(grant(slot) + message(19, 308)).read
            tx = io.BytesIO()
            events.append(('open', slot))
            yield peer, io.BytesIO(), tx
            self.assertEqual(tx.getvalue(), b''.join(profile.request(slot, k, i)
                                                      for i, k in enumerate((47, 18, 50))))
            events.append(('close', slot))

        with (tempfile.TemporaryDirectory() as root, patch.object(profile, 'link', connect),
              patch.object(profile, 'sample'), patch.object(profile.time, 'sleep'),
              redirect_stdout(io.StringIO())):
            profile.desktop_counts(Path(root) / 'trial')
        self.assertEqual(events, [('open', 2), ('open', 3), ('close', 3), ('close', 2),
                                  ('open', 2), ('close', 2)])

    def test_waiting_profiles_keep_separate_fragmented_updates(self):
        first, second = Mock(), Mock()
        first.recv.side_effect = [b'ab', b'c']
        second.recv.return_value = b'xyz'
        a, b = io.BytesIO(), io.BytesIO()
        with (patch.object(profile.time, 'monotonic', side_effect=[0, 0, 1, 2]),
              patch.object(profile.select, 'select',
                           side_effect=[([first], [], []), ([second, first], [], [])]),
              redirect_stdout(io.StringIO()) as output):
            profile.sample('joined', (first, a), (second, b))
        self.assertEqual((a.getvalue(), b.getvalue()), (b'abc', b'xyz'))
        self.assertEqual(output.getvalue(), 'joined 3 3\n')

    def test_profile_window_close_requires_one_cancellation_before_eof(self):
        data = grant(1) + message(19, 308)
        registration = profile.request(1, 47, 0) + profile.request(1, 18, 1)
        cancel = profile.request(1, 50, 2)
        for before, suffix, valid in [(True, b'', True), (False, cancel, True), (False, b'', False),
                                      (False, cancel[:-1], False), (False, cancel * 2, False),
                                      (False, profile.request(2, 50, 2), False)]:
            peer = Mock()
            peer.makefile.return_value = io.BytesIO(registration + suffix)
            with self.subTest(before=before, suffix=suffix), redirect_stdout(io.StringIO()):
                if valid:
                    replay_early_join.profile_close(peer, data, before)
                else:
                    with self.assertRaises(ValueError):
                        replay_early_join.profile_close(peer, data, before)
                self.assertEqual(b''.join(call.args[0] for call in peer.sendall.call_args_list), data)

    def test_close_then_cancel_with_overlapping_observer(self):
        captures = {}
        update = message(4, 640)

        ready = iter([True, False, True, False])

        def poll(readers, writers, errors, timeout):
            return (readers if next(ready) else []), [], []

        @contextmanager
        def connect(folder):
            peer = Mock()
            rx, tx = io.BytesIO(), io.BytesIO()
            slot = 2 if folder.name in ('close', 'cancel') else 1
            data = grant(slot) + message(19, 308)
            stream = io.BytesIO(data)

            def receive(count):
                if part := stream.read(count):
                    return part
                return update

            peer.recv.side_effect = receive
            yield peer, rx, tx
            self.assertEqual(rx.getvalue(), data + (update * 2 if folder.name == 'watch' else b''))
            self.assertEqual(tx.getvalue(), b''.join(call.args[0] for call in peer.sendall.call_args_list))
            captures[folder.name] = tx.getvalue()

        with tempfile.TemporaryDirectory() as root, patch.object(profile, 'link', connect), \
                patch.object(profile.select, 'select', poll), patch('observe_running_profile.time.sleep'), \
                redirect_stdout(io.StringIO()):
            profile.overlap(Path(root) / 'trial')
        self.assertEqual(list(captures), ['close', 'cancel', 'watch', 'after'])
        self.assertEqual(captures['watch'], captures['after'])
        self.assertEqual(captures['close'], profile.request(2, 47, 0) + profile.request(2, 18, 1))
        self.assertEqual(captures['cancel'], captures['close'] + profile.request(2, 50, 2))
        self.assertEqual(captures['watch'][-64:], profile.request(1, 50, 2))

    def exchange(self, data, chunk=64, **options):
        stream = io.BytesIO(data)
        peer = Mock()
        peer.recv.side_effect = lambda count: stream.read(min(count, chunk))
        self.rx, self.tx = io.BytesIO(), io.BytesIO()
        profile.observe(peer, self.rx, self.tx, **options)
        self.assertEqual(data, self.rx.getvalue())
        self.assertEqual(self.tx.getvalue(), b''.join(call.args[0] for call in peer.sendall.call_args_list))

    def test_desktop_profile_replay_requires_exact_stream_and_grant(self):
        data = grant(1) + message(19, 308)
        desktop = bytearray(profile.request(1, 47, 0) + profile.request(1, 18, 1) + profile.request(1, 50, 2))
        struct.pack_into('<32s32s', desktop, 32, b'127.0.0.1', b'Player')
        self.exchange(data, chunk=1, desktop=desktop)
        self.assertEqual(self.tx.getvalue(), desktop)
        for packet, stream in [(grant(2), desktop), (data, desktop[:-1]), (data, desktop + desktop[-64:])]:
            with self.assertRaisesRegex(ValueError, '249 profile'):
                self.exchange(packet, desktop=stream)
            self.assertEqual(self.tx.getvalue(), b'')
        with self.assertRaises(EOFError):
            self.exchange(data[:-1], desktop=desktop)
        self.assertEqual(self.tx.getvalue(), desktop[:192])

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
