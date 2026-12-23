"""Regression checks for private mixed-peer evidence."""
import contextlib
import hashlib
import io
import json
import os
import struct
from pathlib import Path
import tempfile
import unittest
from unittest.mock import Mock, patch

import record_peer
import replay_campaign_join
import replay_early_join
import replay_mixed
import replay_rivers_client
import replay_rivers_move
import replay_timer_vote


class RiversMovementTests(unittest.TestCase):
    @staticmethod
    def frame(kind, x=7):
        data = bytearray(64)
        size = 44 if kind == 90 else 16
        struct.pack_into('<7I', data, 0, 64, 65536, size, 0x66606660, kind, size, 1)
        if kind == 90:
            struct.pack_into('<6i', data, 28, 1, -1, 0, 0, x, 13)
        return data

    def run_exchange(self, kinds, tail=b''):
        stream = b''.join(self.frame(k) for k in kinds) + tail
        self.peer = Mock()
        output = io.BytesIO()
        world = bytes(range(256)) * 152 + bytes(128)
        with contextlib.redirect_stdout(io.StringIO()):
            replay_rivers_move.exchange(self.peer, world, io.BytesIO(stream), output)
        self.assertEqual(output.getvalue(), stream)
        chunks = [call.args[0] for call in self.peer.sendall.call_args_list]
        self.assertEqual(b''.join(chunks), world)
        return list(map(len, chunks))

    def test_turn_start_clear_can_overtake_movement_in_saved_state(self):
        wire = bytearray()
        frames = []
        for kind, flags in [(92, 0x40), (21, 0), (92, 0x40)]:
            frames.append(dict(kind=kind, offset=len(wire), changes=[
                dict(id=5, offset=4, size=4, encoded=4, codec='raw')]))
            wire.extend(bytes(68) + struct.pack('<I', flags))
        for batches, expected in [([frames], 0), ([frames[:2], frames[2:]], 0x40)]:
            sections = {5: bytearray(32)}
            replay_mixed.rivers_dispatch(sections, wire, batches)
            self.assertEqual(sections[5][4], expected)

    def test_rivers_movement_waits_for_our_grant_and_one_ack(self):
        def frame(kind, body=b''):
            size = 16 + len(body)
            total = (size + 75) // 64 * 64
            header = struct.pack('<7I', total, 65536, size, 0x66606660, kind, size, 0)
            return (header + body).ljust(total, b'\xff')

        grant = struct.pack('<IIIH', 64, 0xfa000000, 2, 1).ljust(64, b'\0')
        path = struct.pack('<h260s262s', 1, b'sc_a119.net', b'\\SCENARIO\\Rivers')
        first, second = struct.pack('<I', 1), struct.pack('<I', 2)
        start = grant + frame(6, path) + frame(42, struct.pack('<I', 4)) + frame(38)
        ready = start + frame(42, struct.pack('<I', 6)) + frame(156) + frame(105, second) + frame(43)
        turn = ready + frame(105, first) + frame(43) + frame(43)
        for mode, data, ends in [('burst', ready, []), ('burst', turn, [704, 1984]),
                                 ('burst', turn + frame(91) * 2, [704, 1984, 3264]),
                                 ('paced', turn + frame(91), [704, 1728, 1984, 3264])]:
            with self.subTest(mode=mode, ends=ends), patch.object(replay_rivers_client.time, 'sleep') as sleep:
                peer = Mock()
                peer.recv.side_effect = io.BytesIO(data + frame(14)).read
                sent = io.BytesIO()
                replay_rivers_client.exchange(peer, bytes(3264), io.BytesIO(), sent, io.StringIO(), movement=mode)
                cuts = [0, 192, 256, 576, 640] + ends
                self.assertEqual([len(call.args[0]) for call in peer.sendall.call_args_list],
                                 [b - a for a, b in zip(cuts, cuts[1:])])
                if mode == 'paced':
                    sleep.assert_called_once_with(2)
                else:
                    sleep.assert_not_called()

    def test_optional_heartbeat(self):
        for extra, sizes in [([], [256]), ([43], [64, 192])]:
            with self.subTest(extra=extra):
                self.assertEqual(self.run_exchange([47, 18, 48, 46, 43, 44] + extra + [90, 162]),
                                 [64, 7168, 128, 30528, 896] + sizes)

    def test_wrong_early_or_duplicate_move(self):
        for kinds, x, limit in [([], 7, 64), ([18, 48, 46, 43], 9, 38784),
                                ([18, 48, 46, 43, 90], 7, 39040)]:
            with self.subTest(kinds=kinds):
                with self.assertRaisesRegex(ValueError, 'Unexpected movement'):
                    self.run_exchange(kinds, self.frame(90, x))
                self.assertEqual(sum(len(c.args[0]) for c in self.peer.sendall.call_args_list), limit)


class TimerVoteReplayTests(unittest.TestCase):
    def test_timer_requires_exactly_one_roman_completion(self):
        start = dict(kind=108, direction='rx', timerLimitMs=60000, elapsedMs=500)
        end = dict(kind=143, direction='tx', civilization=1, elapsedMs=61900)
        self.assertEqual(replay_timer_vote.expiry([start, end]), 61400)
        for events in ([start], [start, end, end], [start, dict(end, civilization=3)]):
            with self.assertRaises(ValueError):
                replay_timer_vote.expiry(events)

    def test_expiry_replay_uses_only_recorded_host_input(self):
        data = bytes(range(256)) * 214
        for response in (109, 110):
            peer = Mock()
            replies = (47, 18, 48, 46, 43, 140, 43, 43, 21, 86, response)
            peer.makefile.return_value = io.BytesIO(b''.join(
                struct.pack('<8I', 32, 0, 20, 0, kind, 20, 0, 1) for kind in replies))
            with patch('replay_timer_vote.time.sleep') as sleep, contextlib.redirect_stdout(io.StringIO()):
                if response == 109:
                    replay_timer_vote.feed(peer, data)
                    chunks = [call.args[0] for call in peer.sendall.call_args_list]
                    self.assertEqual(b''.join(chunks), data)
                    self.assertEqual([len(part) for part in chunks[-3:]], [64, 128, 128])
                    self.assertEqual(sleep.call_args_list[0].args, (20.002,))
                else:
                    with self.assertRaisesRegex(ValueError, 'Expected 109'):
                        replay_timer_vote.feed(peer, data)


class RunningRosterTests(unittest.TestCase):
    def test_transfer_requires_one_finish_and_ack_without_movement_replay(self):
        def stream(*kinds):
            return b''.join(struct.pack('<7I36x', 64, 0, 16, 0x66606660, k, 16, i)
                            for i, k in enumerate(kinds))
        before = stream(90, 90)
        replay_mixed.transfer_suffix(before, before + stream(21, 162, 43, 16), False, False)
        replay_mixed.transfer_suffix(before, before + stream(117, 162, 16), False, True)
        for suffix in ((90, 162, 16), (162, 162, 16), (162, 16, 16), (162,), (16, 162)):
            with self.assertRaises(ValueError):
                replay_mixed.transfer_suffix(before, before + stream(*suffix), False, False)

    def test_river_requests_are_ordered_and_unique(self):
        def move(x, y):
            return struct.pack('<7I6i12x', 64, 0, 44, 0x66606660, 90, 44, 0, 2, -1, 1, 0, x, y)
        first, second = move(23, 11), move(22, 10)
        replay_mixed.verify_river_moves(first + second)
        for data in (first, second + first, first + first + second, first + second[:-1]):
            with self.assertRaises(ValueError):
                replay_mixed.verify_river_moves(data)

    def test_running_join_script_requires_local_input_and_completion(self):
        ready = dict(Status='Ready', Detail='move.lua', CanStart=True,
                     CanPause=False, CanCancel=False, Paused=False)
        done = dict(ready, Status='Completed', Detail='Warrior moved north', CanStart=False)
        verify = replay_early_join.verify_task
        verify(ready, 'orders', True)
        verify(done, 'next', True)
        verify(done, 'closed', True)
        for task, phase in [(ready, 'prompt'), (ready, 'next'), (done, 'orders'),
                            (dict(done, Status='Failed'), 'closed'), (dict(done, CanCancel=True), 'next')]:
            with self.subTest(phase=phase, task=task), self.assertRaises(ValueError):
                verify(task, phase, True)
        with self.assertRaises(ValueError):
            verify(done, 'next', False)

    def test_babylon_replay_allows_only_two_local_draws(self):
        original = bytearray(2304)
        struct.pack_into('<III', original, 839, 3, 2856, 4)
        struct.pack_into('<III', original, 871, 3, 2876, 4)
        actual = original.copy()
        actual[851], actual[885] = 4, 99
        replay_early_join.late_replies(actual, original)
        peer = Mock()
        peer.makefile.return_value = io.BytesIO(actual)
        data = bytes(range(256)) * 245 + bytes(192)
        with patch('replay_early_join.time.sleep'), contextlib.redirect_stdout(io.StringIO()):
            replay_early_join.feed_late(peer, data, original)
        self.assertEqual(b''.join(call.args[0] for call in peer.sendall.call_args_list), data)
        for offset, value in [(851, 5), (885, 100), (1520, 1), (839, 2), (875, 0)]:
            changed = actual.copy()
            changed[offset] = value
            with self.subTest(offset=offset), self.assertRaises(ValueError):
                replay_early_join.late_replies(changed, original)
        with self.assertRaises(ValueError):
            replay_early_join.late_replies(actual[:-1], original)

    def test_recorded_france_wait_allows_only_heartbeats(self):
        data = bytes(73408)
        for final in (43, 162):
            peer = Mock()
            frames = b''.join(struct.pack('<8I', 32, 0, 20, 0, kind, 20, 0, 3)
                              for kind in (47, 18, 48, 46, 43, 43, final))
            peer.makefile.return_value = io.BytesIO(frames)
            with contextlib.redirect_stdout(io.StringIO()):
                if final == 43:
                    replay_early_join.feed(peer, data)
                    self.assertEqual(b''.join(call.args[0] for call in peer.sendall.call_args_list), data)
                else:
                    with self.assertRaisesRegex(ValueError, 'Expected 43'):
                        replay_early_join.feed(peer, data)

    def test_duplicate_connection_and_inactive_name(self):
        body = bytearray(624)
        struct.pack_into('<i', body, 0, 2)
        for i, name in enumerate((b'Current', b'Old', b'Inactive'), 1):
            struct.pack_into('<I32x32s8xBB2xi', body, 4 + i * 84, 1, name, 0, int(i != 3), -1)
        self.assertEqual(replay_mixed.active_profile_rows(body),
                         [(1, 1, b'Current', 0, -1), (2, 1, b'Old', 0, -1)])
        body[0] = 1
        with self.assertRaisesRegex(ValueError, 'active profile rows'):
            replay_mixed.active_profile_rows(body)


class CampaignDifferenceTests(unittest.TestCase):
    def test_word_then_partial_raw_update(self):
        compressed = struct.pack('<HBH2s', 4, 65, 0x8002, b'BC')
        wire = bytes(56 + 12) + compressed + bytes(12) + b'DE'
        changes = [dict(id=2, offset=0, codec='word', encoded=len(compressed), size=6),
                   dict(id=2, offset=1, codec='raw', encoded=2, size=2)]
        frames = [dict(kind=21, offset=0, changes=changes)]
        sections = {2: bytearray()}
        replay_mixed.campaign_differences(wire, frames, sections)
        self.assertEqual(sections[2], b'ADEABC')
        changes[1]['offset'] = 7
        with self.assertRaisesRegex(ValueError, 'gap in campaign section'):
            replay_mixed.campaign_differences(wire, frames, {2: bytearray()})

    def test_incomplete_or_oversized_word_record(self):
        for encoded in (b'\x02', b'\x02\x80X', b'\x03\x00X', b'\x01\x00X'):
            with self.subTest(encoded=encoded), self.assertRaises(ValueError):
                replay_mixed.campaign_word_record(encoded, 2)


class CampaignTaskTests(unittest.TestCase):
    def test_manual_guest_turn_does_not_count_as_a_third_script_submission(self):
        state = dict(play=dict(Observation=dict(Observer=dict(Value=2)), Ruler='Scenario Leader 2',
                               Civilization='Scenario People 2', Gold=67, Turn=7, CompletedRounds=3,
                               CanAct=False, Stopped=False, Units=[dict(Unit=dict(Position=dict(X=26, Y=10)))]),
                     automation=dict(Status='Completed', Detail='network-steps.lua (2 submitted)', CanStart=False))
        replay_mixed.verify_return_player(state, 2, 3)
        state['automation']['Detail'] = 'network-steps.lua (3 submitted)'
        with self.assertRaisesRegex(ValueError, 'return task'):
            replay_mixed.verify_return_player(state, 2, 3)

    def run_peer(self, handoff, actor=2, heartbeat=43, rivers_host=False, roster=False):
        kinds = [47, 18, 48, 46, 43, 44, 21, 162, heartbeat]
        if handoff:
            kinds.extend([43, 16])
        frames = b''.join(struct.pack('<8I', 32, 0, 20, 0, kind, 20, 0,
                                      actor if kind == 162 else 2) for kind in kinds)
        peer = Mock()
        peer.makefile.return_value = io.BytesIO(frames)
        data = bytes(range(256)) * 228 + bytes(192)
        with contextlib.redirect_stdout(io.StringIO()):
            replay_campaign_join.feed(peer, data, handoff, drop_after_end=not handoff,
                                      rivers_host=rivers_host, roster=roster)
        sent = b''.join(call.args[0] for call in peer.sendall.call_args_list)
        if rivers_host or roster:
            self.assertEqual(sent, data[:58496 if roster else 57536])
            self.assertEqual([len(call.args[0]) for call in peer.sendall.call_args_list],
                             [64, 7232, 128, 47744, 1088, 576] + ([704, 960] if roster else [640, 64]))
            return
        self.assertEqual(sent, data if handoff else data[:56192])

    def test_installed_host_stops_at_confirmation(self):
        self.run_peer(True, rivers_host=True)

    def test_installed_host_includes_successor_roster(self):
        self.run_peer(True, roster=True)
        with self.assertRaisesRegex(ValueError, 'Expected seat 2'):
            self.run_peer(True, actor=1, roster=True)

    def test_loss_stops_before_transfer(self):
        self.run_peer(False)
        self.run_peer(True)

    def test_wrong_or_duplicate_turn_submission(self):
        for handoff in (True, False):
            with self.assertRaisesRegex(ValueError, 'seat 2 in message 162'):
                self.run_peer(handoff, actor=1)
            with self.assertRaisesRegex(ValueError, 'Expected 43'):
                self.run_peer(handoff, heartbeat=162)

    def test_loss_disables_task_and_preserves_seat(self):
        state = dict(message='Lost connection to the host.',
                     automation=dict(Status='Stopped', Detail='Network session ended', Paused=False,
                                     CanStart=False, CanPause=False, CanCancel=False),
                     play=dict(Observation=dict(Observer=dict(Value=2)), Ruler='Scenario Leader 2',
                               Civilization='Scenario People 2', Gold=67, Turn=2, CompletedRounds=1,
                               CanAct=False, Stopped=True, Units=[dict(Unit=dict(Position=dict(X=24, Y=10)))]))
        replay_mixed.verify_task_state(state, 'stopped')
        for obj, key, value in [(state['play']['Observation']['Observer'], 'Value', 1),
                                (state['play'], 'CompletedRounds', 2),
                                (state['automation'], 'CanStart', True)]:
            with patch.dict(obj, {key: value}), self.assertRaises(ValueError):
                replay_mixed.verify_task_state(state, 'stopped')


class MixedArchiveTests(unittest.TestCase):
    def test_timed_rounds_detect_duplicate_finish_or_missing_timer(self):
        signals = []
        for turn in range(8, 12):
            for kind in (139, 140, 141, 142):
                signals.append(dict(kind=kind, direction='rx' if kind == 140 else 'tx'))
            for direction in (('rx', 'tx') if turn == 11 else ('tx', 'rx')):
                signals.append(dict(kind=109, direction=direction))
            if turn < 11:
                signals.append(dict(kind=143, direction='rx'))
        replay_mixed.verify_timed_rounds(signals)
        for changed in (signals[:-1], signals[:7] + signals[6:]):
            with self.assertRaisesRegex(ValueError, 'timed phase sequence'):
                replay_mixed.verify_timed_rounds(changed)

    def test_viking_resume_requires_one_upkeep_and_production_rollover(self):
        replay_mixed.verify_viking_upkeep(8, 6, 6, 53)
        replay_mixed.verify_viking_upkeep(10, 10, 0, 55)
        for turn, food, shields, gold in [(8, 4, 4, 52), (8, 8, 8, 54), (10, 10, 10, 55), (11, 12, 2, 55)]:
            with self.assertRaisesRegex(ValueError, 'Viking upkeep'):
                replay_mixed.verify_viking_upkeep(turn, food, shields, gold)

    @staticmethod
    def campaign_events():
        data = bytearray(b'EVNT' + struct.pack('<i', 2) + bytes(888) + b'Flood warning\0Scenario People 2\0')
        notice, award = 8, 452
        struct.pack_into('<II48xI', data, notice, 0x20, 0x2041, 0x11223344)
        struct.pack_into('<II36xi', data, award, 4, 0x2048, -1)
        struct.pack_into('<Iii', data, award + 372, 0x88776655, 2, 17)
        return data

    def rivers_pool(self):
        save = self.campaign_events()
        pool = bytearray(50000)
        pool[:444] = save[8:452]
        pool[452:896] = save[452:896]
        pool[904:936] = save[896:]
        for offset, value in [(56, 905), (444, 453), (824, 919), (900, 1)]:
            struct.pack_into('<I', pool, offset, value)
        return pool

    def test_rivers_first_turn_checks_the_returning_seat_and_fresh_unit(self):
        save = bytearray(18000)
        struct.pack_into('<hh', save, 28, 5, 124)
        save[46:48] = bytes([7, 6])
        save[58] = 4
        struct.pack_into('<ih', save, 2278 + 1430, 0, 14)
        struct.pack_into('<ih', save, 2278 + 2858, 67, 1)
        units = replay_mixed.unit_offset(save)
        struct.pack_into('<hh3xBB', save, units, 5, 13, 1, 0)
        sections = {1: save[12:342], 2: save[342:2278], 3: save[2278:13702],
                    5: save[units:units + 128], 11: save[-1172:], 23: self.rivers_pool()}
        save[-1172 + 1124] = 1
        save.extend(self.campaign_events())
        verify = replay_mixed.verify_rivers_first_input
        verify(sections, save)
        for key, offset in [(1, 16), (1, 35), (2, 242), (3, 1434), (3, 2858),
                            (5, 0), (5, 8), (11, 1124), (23, 457)]:
            changed = sections[key].copy()
            changed[offset] ^= 1
            with self.subTest(key=key, offset=offset), self.assertRaises(ValueError):
                verify({**sections, key: changed}, save)

    def test_rivers_admission_preserves_consumed_events_and_pool_references(self):
        save = self.campaign_events()
        pool = self.rivers_pool()
        replay_mixed.verify_rivers_pool(pool, save)
        for offset in (5, 56, 444, 457, 824, 832, 900, 904, 918):
            changed = pool.copy()
            changed[offset] ^= 0x20
            with self.subTest(offset=offset), self.assertRaises(ValueError):
                replay_mixed.verify_rivers_pool(changed, save)

    def test_rivers_replay_requires_seat_two_before_submission(self):
        def frame(kind, body=b''):
            size = 16 + len(body)
            total = (size + 12 + 63) & ~63
            header = struct.pack('<7I', total, 0, size, 0x66606660, kind, size, 0)
            # Header-only messages can have unrelated bytes in their padding.
            return (header + body).ljust(total, b'\xff')

        grant = struct.pack('<IIIH', 64, 0xfa000000, 2, 1).ljust(64, b'\0')
        path = struct.pack('<h260s262s', 1, b'Network-1.NET', b'\\SCENARIO\\Rivers')
        start = grant + frame(6, path) + frame(42, struct.pack('<I', 2))
        accepted = frame(38) + frame(42, struct.pack('<I', 6)) + frame(156)
        for owner, expected in [(1, 640), (2, 1024)]:
            turn = frame(105, struct.pack('<I', owner)) + frame(43) * 2
            peer = Mock()
            peer.recv.side_effect = io.BytesIO(start + accepted + turn).read
            sent = io.BytesIO()
            with self.assertRaises(EOFError):
                replay_rivers_client.exchange(peer, bytes(1152), io.BytesIO(), sent, io.StringIO())
            self.assertEqual(sent.tell(), expected)
            self.assertEqual(peer.sendall.call_count, 4 if owner == 1 else 6)

    def test_successor_keeps_game_name_but_advertises_its_own_player(self):
        body = bytearray(292)
        struct.pack_into('<32s32s', body, 0x70, b'Titan', b'Player')
        struct.pack_into('<80s', body, 0xbc, b'Authored campaign')
        struct.pack_into('<5h', body, 0x118, 4, 80, 50, 0, 3)
        replay_mixed.verify_successor_advertisement(body)
        struct.pack_into('<32s', body, 0x70, b'rTitan')
        replay_mixed.verify_successor_advertisement(body, b'rTitan')
        with self.assertRaisesRegex(ValueError, 'game and successor'):
            replay_mixed.verify_successor_advertisement(body, b'Titan')
        for game, host in [(b'Titan', b'Titan'), (b'Player', b'Player')]:
            struct.pack_into('<32s32s', body, 0x70, game, host)
            with self.assertRaisesRegex(ValueError, 'game and successor'):
                replay_mixed.verify_successor_advertisement(body)

    def test_installed_task_preserves_every_byte_outside_path_including_retained_tail(self):
        source = bytearray(2048)
        struct.pack_into('<II', source, 1152 + 16, 6, 540)
        start = 1152 + 12 + 278
        path = b'\\SCENARIO\\Rivers\0'
        source[start + len(path)] = 37
        installed = source.copy()
        installed[start:start + len(path)] = path
        replay_mixed.verify_installed_task_input(source, installed)
        for offset in (0, start - 1, start, start + len(path) - 1, start + len(path), -1):
            changed = installed.copy()
            changed[offset] ^= 1
            with self.subTest(offset=offset), self.assertRaises(ValueError):
                replay_mixed.verify_installed_task_input(source, changed)

    def test_roman_quit_clears_claim_before_host_row_and_mapping(self):
        body = bytearray(624)
        struct.pack_into('<i', body, 0, 3)
        for slot, (name, civ) in enumerate([(b'Titan', 1), (b'Player', 3), (b'M6Profile', -1)]):
            struct.pack_into('<I32x32s8xBB2xi', body, 4 + 84 * slot, slot, name, slot == 0, 1, civ)
        struct.pack_into('<i', body, 604, 1)
        verify = replay_mixed.verify_pending_roman_departure
        masks = (33, 11, 8, 8, 2)
        verify(body, masks)
        for offset in (4 + 76, 4 + 80, 596, 604):
            changed = body.copy()
            changed[offset] ^= 1
            with self.subTest(offset=offset), self.assertRaises(ValueError):
                verify(changed, masks)
        for prior in [(33, 11, 10, 10, 0), (33, 11, 8, 10, 0)]:
            with self.subTest(prior=prior), self.assertRaises(ValueError):
                verify(body, prior)
        struct.pack_into('<I', body, 4 + 2 * 84, 1)
        verify(body, masks, observer=1)
        with self.assertRaises(ValueError):
            verify(body, masks)

    def test_viking_reload_profile_advances_only_two_roman_goals_on_turn_34(self):
        prefix = bytes(5038)
        tail = b'other standing goals'
        saved = prefix + bytes.fromhex('00000000ff00' * 2) + tail
        updated = prefix + bytes.fromhex('0a0016000502090013000502') + tail
        reference = replay_mixed.viking_profile_reference
        self.assertEqual(reference(saved, 0), saved)
        self.assertEqual(reference(saved, 1), updated)
        self.assertEqual(reference(updated, 2), updated)
        with self.assertRaises(ValueError):
            reference(updated, 1)
        with self.assertRaises(ValueError):
            reference(saved, 2)

    def test_loss_during_roman_quit_preserves_viking_move_and_claim(self):
        before = bytearray(20000)
        before[46:48] = bytes([11, 10])
        struct.pack_into('<HH', before, 58, 9, 2)
        struct.pack_into('<i', before, len(before) - 1172 + 48, 60000)
        struct.pack_into('<h6xh', before, len(before) - 1172 + 308, 1, 1)
        before[-1172 + 0x470] = 10
        warrior = replay_mixed.unit_offset(before) + 7 * 32
        struct.pack_into('<hh', before, warrior, 58, 32)
        saved = before[:-1220] + before[-1172:]
        saved[47] = saved[-1172 + 0x470] = 8
        verify = replay_mixed.verify_viking_loss_save
        verify(before, saved)
        for offset in (47, warrior, warrior + 64, -1172 + 0x464, -1172 + 0x470):
            changed = saved.copy()
            changed[offset] ^= 8
            with self.subTest(offset=offset), self.assertRaises(ValueError):
                verify(before, changed)

    def test_campaign_relations_preserve_direction_and_distinguish_chat_setting(self):
        civs = 12 + 0x14a + 8 * 0xf2
        block = civs + 8 * 0x594
        data = bytearray(block + 1172) + self.campaign_events()
        for seat, gold, treaty in ((1, 54, 1), (2, 17, 0x804005)):
            row = civs + seat * 0x594
            struct.pack_into('<i', data, row + 2, gold)
            struct.pack_into('<I', data, row + 32 + 4 * (3 - seat), treaty)
        self.assertEqual(replay_mixed.river_relations(data), ((54, 17), (1, 0x804005)))
        for offset in (0x138, 0x13a):
            changed = data.copy()
            struct.pack_into('<h', changed, block + offset, 256)
            with self.assertRaisesRegex(ValueError, 'starts and chat options'):
                replay_mixed.river_relations(changed)

    def test_campaign_reward_requires_consumption_binding_and_string_presence(self):
        data = self.campaign_events()
        notice, award = 8, 452
        self.assertEqual(replay_mixed.verify_campaign_events(data), 0)
        for offset, value in [(notice + 4, 0x41), (award + 4, 0x48), (award + 4, 0x2008),
                              (award + 44, 2), (award + 372, 0), (award + 376, 3), (award + 380, 34)]:
            with self.subTest(offset=offset, value=value), self.assertRaises(ValueError):
                changed = data.copy()
                struct.pack_into('<I', changed, offset, value)
                replay_mixed.verify_campaign_events(changed)

    def test_campaign_reload_compares_all_event_bytes_except_nonzero_string_tokens(self):
        data = self.campaign_events()
        content = replay_mixed.campaign_event_content
        expected = content(data)
        tokens = {8 + 56, 8 + 444 + 372}
        for offset in tokens:
            changed = data.copy()
            struct.pack_into('<I', changed, offset, 0)
            with self.assertRaises(ValueError):
                content(changed)
            struct.pack_into('<I', data, offset, 1)
        self.assertEqual(content(b'header' + data), expected)
        for offset in (8 + 55, 8 + 60, 8 + 444 + 371, 8 + 444 + 384):
            changed = data.copy()
            changed[offset] ^= 1
            self.assertNotEqual(content(changed), expected)

    def test_campaign_restart_keeps_human_and_inactive_seats(self):
        data = bytearray(20000)
        struct.pack_into('<hh', data, 28, 4, 119)
        data[46:48] = bytes([7, 4])
        struct.pack_into('<HH', data, 58, 4, 0)
        struct.pack_into('<24s', data, 610, b'tribes 9')
        civ = 342 + 8 * 0xf2 + 0x594
        struct.pack_into('<ih', data, civ + 2, 0, 9)
        struct.pack_into('<ih', data, civ + 0x594 + 2, 67, 1)
        units = replay_mixed.unit_offset(data)
        struct.pack_into('<hh2xBBB', data, units, 44, 20, 0, 1, 6)
        struct.pack_into('<hh2xBBB', data, units + 32, 24, 10, 0, 2, 0)
        for slot in (2, 3):
            struct.pack_into('<h', data, units + slot * 32, -200)
        data[-1172 + 308] = 1
        data[-1172 + 0x470] = 4
        data.extend(self.campaign_events())
        verify = replay_mixed.verify_campaign_restart
        verify(data, data, 4, 9, 44, 20)
        for offset in (28, 47, 58, 610, 828, 1554, civ + 2, civ + 6, civ + 0x594 + 2,
                       units, units + 7, units + 32, units + 65):
            changed = data.copy()
            changed[offset] ^= 128
            with self.subTest(offset=offset), self.assertRaises(ValueError):
                verify(changed, data, 4, 9, 44, 20)

    def test_campaign_city_distinguishes_resumed_input_from_upkeep(self):
        data = bytearray(20000)
        struct.pack_into('<hh', data, 28, 8, 139)
        data[46:48] = bytes([7, 6])
        struct.pack_into('<HH', data, 58, 4, 1)
        for offset, name in [(586, b'Leader'), (610, b'tribes 2'), (828, b'Scenario Leader 2'),
                             (852, b'Scenario People 2')]:
            struct.pack_into('<24s', data, offset, name)
        civ = 12 + 0x14a + 8 * 0xf2 + 0x594
        struct.pack_into('<ih', data, civ + 2, 2, 2)
        struct.pack_into('<ih', data, civ + 0x594 + 2, 67, 1)
        data[civ + 0x68] = 1
        units = replay_mixed.unit_offset(data)
        struct.pack_into('<hh2xBBB', data, units, 11, 13, 0, 1, 0)
        struct.pack_into('<hh2xBBB', data, units + 32, 26, 10, 0, 2, 6)
        for slot in (2, 3):
            struct.pack_into('<h', data, units + slot * 32, -200)
        city = units + 128
        struct.pack_into('<hh4xB17xhh', data, city, 11, 13, 1, 2, 4)
        data[city + 0x34] = 2
        struct.pack_into('<hhh', data, city + 0x4a, 1, 1, 2)
        data[-1172 + 308] = 1
        data[-1172 + 0x470] = 6
        data.extend(self.campaign_events())
        verify = replay_mixed.campaign_city_record
        self.assertEqual(verify(data, 8, 6, 2, 2, (0, 6)), data[city:city + 88])
        for offset, value in [(city + 26, 3), (city + 28, 6), (city + 32, 65), (city + 0x34, 0),
                              (city + 0x34, 6), (city + 0x4c, 0), (city + 0x4e, 3),
                              (civ + 2, 3), (civ + 0x594 + 2, 84), (units + 8, 6)]:
            changed = data.copy()
            changed[offset] = value
            with self.subTest(offset=offset), self.assertRaises(ValueError):
                verify(changed, 8, 6, 2, 2, (0, 6))

    def test_campaign_guest_move_is_not_a_second_award_or_seat_change(self):
        data = bytearray(20000)
        struct.pack_into('<hh', data, 28, 2, 109)
        data[46:48] = bytes([7, 4])
        struct.pack_into('<H', data, 58, 3)
        for offset, name in [(586, b'Leader'), (610, b'tribes 0'), (828, b'Scenario Leader 2'),
                             (852, b'Scenario People 2')]:
            data[offset:offset + len(name)] = name
        civs = 12 + 0x14a + 8 * 0xf2
        struct.pack_into('<ih', data, civs + 0x594 + 2, 50, 0)
        treasury = civs + 2 * 0x594 + 2
        struct.pack_into('<ih', data, treasury, 67, 1)
        units = replay_mixed.unit_offset(data)
        for slot in (0, 2):
            struct.pack_into('<hh2xBBB', data, units + slot * 32, 53, 29, 0, 1, 6)
        struct.pack_into('<hh2xBBB', data, units + 32, 26, 10, 0, 2, 3)
        block = len(data) - 1172
        data[block + 308] = 1
        data[block + 0x470] = 4
        data.extend(self.campaign_events())
        replay_mixed.verify_client_checkpoint(data, 'east')
        for offset, value in [(treasury, 84), (586, 67), (block + 0x470, 6), (units + 32, 24), (units + 40, 6)]:
            with self.subTest(offset=offset), self.assertRaises(ValueError):
                changed = data.copy()
                changed[offset] = value
                replay_mixed.verify_client_checkpoint(changed, 'east')

    def test_roman_roster_keeps_host_flag_and_signed_civilization_separate_from_connection(self):
        packet = bytearray(640)
        struct.pack_into('<i', packet, 16, 2)
        for offset, connection, name, host, civ in [(20, 4, b'Host', 1, 1), (104, 2, b'Guest', 0, -1)]:
            struct.pack_into('<i32x32s8xBB2xi', packet, offset, connection, name, host, 1, civ)
        self.assertEqual(replay_mixed.roman_roster(packet), [(b'Host', 1, 1, 1), (b'Guest', 0, 1, -1)])
        packet[16] = 1
        with self.assertRaisesRegex(ValueError, 'lobby count'):
            replay_mixed.roman_roster(packet)

    def test_sandbox_capacity_comes_from_the_single_accepted_socket(self):
        listener = b"(  1) Socket 12 internal receive buffer size = 65536\r\n"
        accepted = b"(  5) Socket 34 internal receive buffer size = 120000\r\n"
        client = b"(  5) Client Addr = 127.0.0.1\r\n"
        log = listener + accepted + client
        self.assertEqual(replay_mixed.accepted_socket(log), (34, 120000))
        for invalid in (listener + client, listener + client + accepted, log + client,
                        log.replace(b"34", b"12"), log.replace(b"127.0.0.1", b"192.0.2.1")):
            with self.assertRaises(ValueError):
                replay_mixed.accepted_socket(invalid)

    def test_departure_requires_both_civilizations_and_one_remaining_human(self):
        before, after = bytearray(48), bytearray(48)
        struct.pack_into("<hh", before, 28, 1, -4000)
        struct.pack_into("<hh", after, 28, 2, -3980)
        before[46:48] = bytes([7, 6])
        after[46:48] = bytes([7, 2])
        replay_mixed.verify_departure(before, after)
        for masks in ([7, 6], [3, 2], [7, 4]):
            after[46:48] = bytes(masks)
            with self.assertRaisesRegex(ValueError, "departure roster"):
                replay_mixed.verify_departure(before, after)

    @patch("record_peer.subprocess.run")
    def test_running_game_failures_are_bound_to_connection_order(self, run):
        result = dict(frames=1, bytes=64, byteEqual=True, oneByteAndCoalesced=True)
        trace = dict(frames=[dict(offset=0, size=64, tag=0xfa000000, payload=2)])
        run.side_effect = lambda args, **kw: record_peer.subprocess.CompletedProcess(
            args, 0, json.dumps(trace if "--turn-trace" in args else result), "")
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            events = []
            for i, stream in enumerate(("z-tx", "z-rx", "b-tx", "a-tx")):
                name = f"tcp-{stream}.bin"
                (root / name).write_bytes(bytes(64))
                events.append(f"{i}\t{name}\t64\n")
            (root / "timeline-1.tsv").write_bytes("".join(events).encode())
            with contextlib.redirect_stdout(io.StringIO()) as out:
                self.assertEqual(record_peer.replay(root, "checker", turn_trace=True), 1)
            (root / "final.json").write_bytes(out.getvalue().encode())
            entry = dict(connections=replay_mixed.connection_summaries(json.loads(out.getvalue())),
                         grantOnlyConnections=[2, 3])
            replay_mixed.desktop(root, entry, "checker")
            with self.assertRaisesRegex(ValueError, "grant-only connections"):
                replay_mixed.desktop(root, dict(entry, grantOnlyConnections=[1, 3]), "checker")
            with self.assertRaisesRegex(ValueError, "missing stream count"):
                replay_mixed.desktop(root, dict(entry, grantOnlyConnections=[2]), "checker")

    def test_windows_save_interchange_checks_live_records_and_seat_masks(self):
        civs = 12 + 0x14a + 8 * 0xf2
        header = civs + 8 * 0x594
        first = header + 14 + 13 + 2 + 0x400 + 32
        data = bytearray(first + 2 * 88)
        struct.pack_into("<hh", data, 28, 2, -3980)
        data[46:48] = bytes([0xbf, 6])
        struct.pack_into("<HH", data, 12 + 0x2e, 1, 2)
        struct.pack_into("<h", data, civs + 0x594 + 0x68, 1)
        struct.pack_into("<7H", data, header, 2, 1, 1, 0, 0, 1, 1)
        for index, x in enumerate((-1, 18)):
            struct.pack_into("<hh4xb23x16s40x", data, first + index * 88, x, 40, 1, b"Rome")
        replay_mixed.verify_rome(data, 2, 6)
        with self.assertRaisesRegex(ValueError, "masks"):
            replay_mixed.verify_rome(data, 2, 2)
        with self.assertRaisesRegex(ValueError, "year"):
            replay_mixed.verify_rome(data, 3, 6)
        struct.pack_into("<h", data, first, 18)
        with self.assertRaisesRegex(ValueError, "city count"):
            replay_mixed.verify_rome(data, 2, 6)

    @patch("record_peer.subprocess.run")
    def test_grant_only_requires_explicit_failure_and_exact_replay(self, run):
        result = dict(frames=1, bytes=64, byteEqual=True, oneByteAndCoalesced=True)
        trace = dict(frames=[dict(offset=0, size=64, tag=0xfa000000, payload=2)])
        run.side_effect = lambda args, **kw: record_peer.subprocess.CompletedProcess(
            args, 0, json.dumps(trace if "--turn-trace" in args else result), "")
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            grant = root / "tcp-a-tx.bin"
            grant.write_bytes(bytes(64))
            timeline = root / "timeline-1.tsv"
            timeline.write_bytes(b"12\ttcp-a-tx.bin\t64\n")
            with contextlib.redirect_stdout(io.StringIO()) as out:
                self.assertEqual(record_peer.replay(root, "checker", turn_trace=True), 1)
            baseline = json.loads(out.getvalue())
            (root / "final.json").write_text(out.getvalue(), encoding="utf-8")
            entry = dict(connections=replay_mixed.connection_summaries(baseline))
            with self.assertRaisesRegex(ValueError, "one-sided"):
                replay_mixed.desktop(root, entry, "checker")
            entry["grantOnly"] = True
            replay_mixed.desktop(root, entry, "checker")
            grant.write_bytes(bytes(63) + b"x")
            with self.assertRaisesRegex(ValueError, "wire"):
                replay_mixed.desktop(root, entry, "checker")
            grant.write_bytes(bytes(64))
            timeline.write_bytes(b"12\ttcp-a-tx.bin\t63\n")
            with self.assertRaisesRegex(ValueError, "timeline"):
                replay_mixed.desktop(root, entry, "checker")

    def test_save_layouts(self):
        data = b"recorded NET"
        digest = hashlib.sha256(data).hexdigest()
        for name in ("Network-1.NET", "ui/resume.net", "ui/host/Network-1.NET", "ui/join/Network-3.NET"):
            with self.subTest(name=name), tempfile.TemporaryDirectory() as folder:
                root = Path(folder)
                save = root / name
                save.parent.mkdir(parents=True, exist_ok=True)
                save.write_bytes(data)
                (root / "other.NET").write_bytes(b"different game")
                self.assertEqual(replay_mixed.archived_save(root, digest), data)

    def test_reconnected_save_cannot_substitute_for_missing_or_changed_host_save(self):
        with tempfile.TemporaryDirectory() as folder:
            root = Path(folder)
            guest = root / "reconnected"
            guest.mkdir()
            data = b"guest NET"
            digest = hashlib.sha256(data).hexdigest()
            (guest / "Network-3.NET").write_bytes(data)
            self.assertEqual(replay_mixed.archived_save(guest, digest), data)
            with self.assertRaisesRegex(ValueError, "SHA-256"):
                replay_mixed.archived_save(root, digest)
            (root / "Network-3.NET").write_bytes(b"changed NET")
            with self.assertRaisesRegex(ValueError, "SHA-256"):
                replay_mixed.archived_save(root, digest)


class TimelineTests(unittest.TestCase):
    def setUp(self):
        temp = tempfile.TemporaryDirectory()
        self.addCleanup(temp.cleanup)
        self.root = Path(temp.name)
        self.tcp = self.root / "timeline-1.tsv"
        self.udp = self.root / "timeline-2.tsv"
        self.data = "12\ttcp-a-rx.bin\t2\n15\ttcp-a-tx.bin\t3\n15\ttcp-a-rx.bin\t6\n"
        self.tcp.write_bytes(self.data.encode())
        self.udp.write_bytes(b"100\tudp-b-rx.bin\t2\n")
        self.streams = []
        for name, sizes in [("tcp-a-rx.bin", [3, 5]), ("tcp-a-tx.bin", [3]), ("udp-b-rx.bin", [2])]:
            (self.root / name).write_bytes(bytes(sum(sizes)))
            row = dict(file=name)
            if name.startswith("tcp-"):
                row["trace"] = dict(frames=[dict(size=n, offset=sum(sizes[:i])) for i, n in enumerate(sizes)])
            self.streams.append(row)

    def read(self):
        return record_peer.read_timelines(self.root, self.streams)

    @patch("record_peer.replay", return_value=0)
    @patch("record_peer.subprocess.call", return_value=0)
    def test_player_capture(self, launch, replay):
        script = self.root / "private.lua"
        script.write_bytes(b"return function(s) end")
        for version in ([], ["--steps", "17"]):
            folder = self.root / ("steps" if version else "coroutine")
            command = ["record_peer", str(folder), "--desktop", __file__, "--checker", __file__,
                       "--host", "original", "--script", str(script), *version]
            with patch("sys.argv", command):
                self.assertEqual(record_peer.main(), 0)
            arguments = launch.call_args.args[0]
            self.assertEqual(arguments[1:arguments.index("--checkout-content")], ["--script", str(script.resolve()), *version])
            metadata = json.loads((folder / "run.json").read_text())
            self.assertEqual(metadata.get("stateVersion"), 17 if version else None)
            self.assertEqual(metadata["scriptSHA256"], hashlib.sha256(script.read_bytes()).hexdigest())
            self.assertNotIn(script.name, str(metadata))

    def test_cross_direction(self):
        first, second = self.read()
        self.assertEqual([(e["elapsedMs"], e["offset"], e["completed"]) for e in first["events"]],
                         [(0, 0, []), (3, 0, [0]), (3, 2, [0, 1])])
        self.assertEqual(second["events"][0]["elapsedMs"], 0)

    def test_legacy(self):
        self.udp.unlink()
        self.tcp.unlink()
        self.assertEqual(self.read(), [])

    def test_lobby_exchange(self):
        for host, client in [("tx", "rx"), ("rx", "tx")]:
            server = f"tcp-a-{host}.bin"
            guest = f"tcp-a-{client}.bin"
            streams = [
                dict(file=server, trace=dict(frames=[dict(tag=0xfa000000, payload=2), dict(kind=43), dict(kind=19)])),
                dict(file=guest, trace=dict(frames=[dict(kind=47), dict(kind=18)])),
            ]
            events = [dict(file=server, elapsedMs=2, completed=[0]),
                      dict(file=guest, elapsedMs=3, completed=[0, 1])]
            timeline = dict(file="clock", events=events)
            stalled, = record_peer.handshakes([timeline], streams)
            self.assertEqual(stalled, dict(link="tcp-a", timeline="clock", grantDirection=host,
                                           grantMs=2, playerNodeMs=3, queryMs=3))
            events.append(dict(file=server, elapsedMs=3, completed=[1]))
            ping, = record_peer.handshakes([timeline], streams)
            self.assertEqual(ping["firstHostFrameAfterQuery"], dict(index=1, kind=43, elapsedMs=3))
            self.assertNotIn("answerMs", ping)
            events.append(dict(file=server, elapsedMs=16, completed=[2]))
            complete, = record_peer.handshakes([timeline], streams)
            self.assertEqual(complete["queryToAnswerMs"], 13)
            self.assertEqual(complete["answerMs"], 16)
            with self.assertRaises(ValueError):
                record_peer.handshakes([dict(file="a", events=events[:1]), dict(file="b", events=events[1:])], streams)

    def test_invalid(self):
        for bad in [self.data[:-1], self.data.replace("12", "16"), self.data.replace("6", "-1"),
                    self.data.replace("6", "5"), self.data.replace("6", "7"),
                    self.data.replace("tcp-a-tx.bin", "../unknown"), self.data + "15\tudp-b-rx.bin\t2\n"]:
            with self.subTest(data=bad), self.assertRaises(ValueError):
                self.tcp.write_bytes(bad.encode())
                self.read()

    def test_missing_provider(self):
        self.udp.unlink()
        with self.assertRaises(ValueError):
            self.read()

    @patch("record_peer.subprocess.run")
    def test_state_trace_replay(self, run):
        run.return_value = record_peer.subprocess.CompletedProcess([], 0, '{"frames":[]}', '')
        with contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(record_peer.replay(self.root, "checker", state_trace=True), 0)
        baseline = json.loads(out.getvalue())
        self.assertTrue(baseline["stateTrace"])
        run.reset_mock()
        with contextlib.redirect_stdout(io.StringIO()):
            self.assertEqual(record_peer.replay(self.root, "checker", expected=baseline), 0)
        self.assertEqual(sum("--state-trace" in call.args[0] for call in run.call_args_list), 2)

    @patch("record_peer.subprocess.run")
    def test_replay_comparison(self, run):
        run.return_value = record_peer.subprocess.CompletedProcess([], 0, '{"frames":[]}', '')
        with contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(record_peer.replay(self.root, "checker", True), 0)
        baseline = json.loads(out.getvalue())
        self.tcp.write_bytes(self.data.replace("15", "18").encode())
        with contextlib.redirect_stdout(io.StringIO()) as out:
            self.assertEqual(record_peer.replay(self.root, "checker", True, baseline), 1)
        self.assertEqual(json.loads(out.getvalue())["changed"], ["timelines"])


@unittest.skipUnless(os.environ.get("OC2_WIRE_CHECKER"), "Set OC2_WIRE_CHECKER to a built WireRoundTrip executable")
class ProfileTraceTests(unittest.TestCase):
    def test_join_slot_extents_and_checksum(self):
        def section(kind, offset, data):
            checksum = sum(word for word, in struct.iter_unpack('<I', data)) & 0xffffffff
            return struct.pack('<5I', len(data), len(data), kind, checksum, offset) + data

        globals_ = bytearray(332)
        struct.pack_into('<h', globals_, 16, 6)
        globals_[34:36] = bytes([11, 8])
        struct.pack_into('<HH', globals_, 46, 513, 7)
        multiplayer = bytearray(1172)
        struct.pack_into('<H', multiplayer, 0x470, 10)
        names = bytes(8 * 0xf2)
        civs = bytearray(8 * 0x594)
        struct.pack_into('<hhh', civs, 7 * 0x594 + 0x68, 5, 9, 275)
        image = (section(1, 4, globals_) + section(3, 2272, civs) +
                 section(2, 336, names) + section(11, 105432, multiplayer))
        payload = struct.pack('<4I24xI', 0x66606660, 9, 44 + len(image), 1, len(image)) + image
        size = (len(payload) + 75) & ~63
        wire = (struct.pack('<III', size, 0x10000, len(payload)) + payload).ljust(size, b'\0')
        checker = os.environ['OC2_WIRE_CHECKER']
        with tempfile.TemporaryDirectory() as root:
            path = Path(root) / 'join.bin'
            path.write_bytes(wire)
            sections = replay_mixed.profile_sections(checker, path)
            g, mp = sections[1], sections[11]
            self.assertEqual((g['unitSlots'], g['citySlots'], mp['claimed']), (513, 7, 10))
            self.assertEqual(sections[3]['civilizations'][7], {'cityCount': 5, 'totalCitySize': 275})
            save = bytearray(12 + 0x14a) + names + civs
            replay_mixed.compare_profile_records(sections, save)
            save[-1] ^= 1
            with self.assertRaisesRegex(ValueError, 'join section 3 vs NET'):
                replay_mixed.compare_profile_records(sections, save)
            for kind, offset in [(1, 48), (3, len(globals_) + 20)]:
                damaged = bytearray(wire)
                damaged[12 + 44 + 20 + offset] ^= 1
                path.write_bytes(damaged)
                with self.assertRaisesRegex(ValueError, f'join section {kind} checksum'):
                    replay_mixed.profile_sections(checker, path)


@unittest.skipUnless(os.environ.get("OC2_WIRE_CHECKER"), "Set OC2_WIRE_CHECKER to a built WireRoundTrip executable")
class PopupTraceTests(unittest.TestCase):
    @staticmethod
    def popup(strings, numbers, payload):
        # N02 G5 inside a 64-byte aligned N05 frame. Keep independent of the C# writer.
        message = struct.pack("<4I7i", 0x66606660, 106, 44 + len(payload), 7,
                              27, strings, numbers, -1, 3, 0, len(payload)) + payload
        size = (len(message) + 75) & ~63
        return (struct.pack("<III", size, 0x10000, len(message)) + message).ljust(size, b"\0")

    def replay(self, frames, status, baseline=None):
        with tempfile.TemporaryDirectory() as root, contextlib.redirect_stdout(io.StringIO()) as out:
            for side in ("rx", "tx"):
                (Path(root) / f"tcp-test-{side}.bin").write_bytes(frames)
            result = record_peer.replay(Path(root), os.environ["OC2_WIRE_CHECKER"],
                                        expected=baseline, popup_trace=baseline is None)
        self.assertEqual(result, status, out.getvalue())
        self.assertNotIn("private", out.getvalue())
        self.assertNotIn("123456789", out.getvalue())
        return json.loads(out.getvalue())

    def test_turn_signals(self):
        def frame(tag, payload):
            return (struct.pack("<III", 64, tag, len(payload)) + payload).ljust(64, b"\0")

        def message(kind, sequence, body=b"", host=True):
            return frame(0x10000 if host else 0x1000000,
                         struct.pack("<4I", 0x66606660, kind, 16 + len(body), sequence) + body)

        def argument(value):
            return struct.pack("<i", value) + bytes(24)

        host = frame(0xfa000000, b"\1\0") + message(105, 1, struct.pack("<i", 511)) + message(22, 2)
        host += message(108, 3, argument(180000)) + message(139, 4) + message(141, 5) + message(142, 6)
        guest = message(162, 1, argument(3), False) + message(140, 2, argument(3), False)
        guest += message(143, 3, argument(3), False)
        for server, client in (("rx", "tx"), ("tx", "rx")):
            with tempfile.TemporaryDirectory() as folder:
                root = Path(folder)
                a, b = f"tcp-test-{server}.bin", f"tcp-test-{client}.bin"
                (root / a).write_bytes(host)
                (root / b).write_bytes(guest)
                (root / "timeline-a.tsv").write_text(
                    f"10\t{a}\t100\n12\t{a}\t92\n14\t{b}\t64\n14\t{a}\t128\n"
                    f"15\t{b}\t64\n16\t{a}\t128\n18\t{b}\t64\n", encoding="utf-8")

                def check(status, expected=None):
                    with contextlib.redirect_stdout(io.StringIO()) as out:
                        result = record_peer.replay(root, os.environ["OC2_WIRE_CHECKER"],
                                                    expected=expected, turn_trace=expected is None)
                    self.assertEqual(result, status, out.getvalue())
                    return json.loads(out.getvalue())

                report = check(0)
                self.assertTrue(report["turnTrace"] and report["popupTrace"])
                signals = report["turnSignals"][0]["signals"]
                self.assertEqual([e["kind"] for e in signals], [105, 22, 162, 108, 139, 140, 141, 142, 143])
                self.assertEqual([e["elapsedMs"] for e in signals], [2, 2, 4, 4, 4, 5, 6, 6, 8])
                self.assertEqual([e["civilization"] for e in signals if not e["fromHost"]], [3, 3, 3])
                self.assertEqual((signals[0]["civilizationWord"], signals[0]["civilization"]), (511, -1))
                self.assertEqual(signals[3]["timerLimitMs"], 180000)
                self.assertEqual(check(0, report)["changed"], [])
                signals[0]["civilization"] = 1
                self.assertEqual(check(1, report)["changed"], ["turnSignals"])
                (root / a).write_bytes(host[:64] + message(105, 1) + host[128:])
                self.assertEqual(check(1)["streams"][0 if server == "rx" else 1]["traceStatus"], 1)

    def test_private_arguments_and_unconsumed_tail(self):
        data = b"private\0\0" + struct.pack("<i", 123456789) + b"xx"
        frames = self.popup(2, 1, data) + self.popup(0, 0, b"")
        baseline = self.replay(frames, 0)
        self.assertTrue(baseline["popupTrace"] and baseline["stateTrace"])
        first, second = baseline["streams"][0]["trace"]["frames"]
        fields = ("popupKind", "stringCount", "numberCount", "auxA", "auxB", "extent", "popupTrailing")
        self.assertEqual([first[key] for key in fields], [27, 2, 1, -1, 3, len(data), 2])
        self.assertEqual(second["popupTrailing"], 0)
        self.replay(frames, 0, baseline)

    def test_invalid_counts_and_missing_data(self):
        for strings, numbers, data in [(-1, 0, b""), (0, -1, b""), (1, 0, b"private"),
                                       (0, 2147483647, b""), (1, 1, b"private\0abc")]:
            with self.subTest(strings=strings, numbers=numbers):
                report = self.replay(self.popup(strings, numbers, data), 1)
                self.assertIn("error", report["streams"][0]["trace"]["frames"][0])


if __name__ == "__main__":
    unittest.main()
