"""Synthetic loopback tests of the N05 observation tool. No original game runs."""
from concurrent.futures import ThreadPoolExecutor
import os
from pathlib import Path
import socket
import tempfile
from types import SimpleNamespace
import unittest
from unittest.mock import patch

import probe_original_peer as probe


GREETING = probe.frame(0xFA000000, b"\x01\x00")
PAYLOAD = b"\x01\x00" + bytes(range(2, 64))
REQUEST = probe.frame(0xFC000000, PAYLOAD)
ECHO = probe.frame(0xFD000000, PAYLOAD)


class PingTests(unittest.TestCase):
    def exchange(self, one_buffer, response, error=None, *, greeting=GREETING):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        with socket.socket() as listener, ThreadPoolExecutor(max_workers=1) as executor:
            listener.bind(("127.0.0.1", 0))
            listener.listen()
            listener.settimeout(5)
            host, port = listener.getsockname()
            args = SimpleNamespace(host=host, port=port, one_buffer=one_buffer,
                                   output=Path(folder.name), timeout=5)
            report = {"receiveChunks": []}

            def serve():
                connection, _ = listener.accept()
                with connection:
                    connection.settimeout(5)
                    connection.sendall(greeting[:9])
                    connection.sendall(greeting[9:])
                    request = bytearray()
                    while len(request) < len(REQUEST):
                        chunk = connection.recv(len(REQUEST) - len(request))
                        if not chunk:
                            break
                        request.extend(chunk)
                    if response:
                        connection.sendall(response)
                    return request

            server = executor.submit(serve)
            if error:
                with self.assertRaisesRegex(RuntimeError, error):
                    probe.observe(args, report)
            else:
                probe.observe(args, report)
            self.assertEqual(server.result(), REQUEST)
        self.assertEqual(report["receivedBeforePing"], len(greeting))
        self.assertEqual(bytes.fromhex(report["receivedStreamHex"]), greeting + response)
        self.assertEqual(bytes.fromhex(report["pingRequestHex"]), REQUEST)
        self.assertEqual([c["bytes"] for c in report["sendChunks"]],
                         [128] if one_buffer else [3] * 42 + [2])
        self.assertGreaterEqual(report["pingSentMs"], report["greetingMs"])
        if checker := os.environ.get("OC2_WIRE_CHECKER"):
            args.checker = Path(checker)
            probe.save_streams(args, report)
            self.assertEqual((args.output / "sent-stream.bin").read_bytes(), REQUEST)
            self.assertEqual((args.output / "received-stream.bin").read_bytes(), greeting + response)
            self.assertEqual(report["sentCodecCheck"]["frames"], 1)
            self.assertEqual(report["cleanroomCodecCheck"]["frames"], 2 if response else 1)
        return report

    def test_schedules_preserve_the_wire(self):
        for single in (True, False):
            result = self.exchange(single, ECHO)
            self.assertTrue(result["pingPayloadEqual"])
            self.assertGreaterEqual(result["echoMs"], result["pingSentMs"])

    def test_nonzero_grant_padding_is_preserved_but_does_not_change_the_id(self):
        # M6 309, second connection to the same original lobby.
        greeting = GREETING[:14] + REQUEST[14:64]
        for single in (True, False):
            result = self.exchange(single, ECHO, greeting=greeting)
            self.assertEqual(result["connectionId"], 1)
            self.assertTrue(result["pingPayloadEqual"])

    def test_greeting_alone(self):
        result = self.exchange(False, b"", "Original closed")
        self.assertNotIn("pingPayloadEqual", result)

    @patch("probe_original_peer.socket.create_connection")
    def test_premature_echo_is_not_evidence(self, connect):
        peer = connect.return_value.__enter__.return_value
        peer.recv.side_effect = [GREETING + ECHO, b""]
        report = {"receiveChunks": []}
        args = SimpleNamespace(host="127.0.0.1", port=4993, timeout=5, one_buffer=True)
        with self.assertRaisesRegex(RuntimeError, "before the request"):
            probe.observe(args, report)
        self.assertNotIn("pingPayloadEqual", report)

    @patch("probe_original_peer.socket.create_connection")
    def test_partial_supply_does_not_claim_full_request(self, connect):
        peer = connect.return_value.__enter__.return_value
        peer.recv.side_effect = [GREETING, b""]
        peer.sendall.side_effect = [None, TimeoutError()]
        report = {"receiveChunks": []}
        args = SimpleNamespace(host="127.0.0.1", port=4993, timeout=5, one_buffer=False)
        with self.assertRaises(TimeoutError):
            probe.observe(args, report)
        self.assertNotIn("pingSentMs", report)
        self.assertEqual([part["bytes"] for part in report["sendChunks"]], [3])
        self.assertEqual(bytes.fromhex(report["pingRequestHex"]), REQUEST)

    def test_wrong_echo(self):
        result = self.exchange(True, probe.frame(0xFD000000, bytes(64)), "did not preserve")
        self.assertNotIn("pingPayloadEqual", result)


if __name__ == "__main__":
    unittest.main()
