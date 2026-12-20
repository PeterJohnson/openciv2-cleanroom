using OpenCiv2.Network;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class SimulatedPeer(ulong runtimeId, bool host) : IDisposable
    {
        public SessionRuntime Runtime { get; } = new(new(), new(runtimeId));
        public PeerTransport Transport { get; } = new(host);
        public ScriptedSocket Upstream { get; } = new();
        public ScriptedSocket Downstream { get; } = new();

        public void Join(PeerTransport listener, int id, uint now)
        {
            Transport.Connect(Upstream, now, 1000);
            Equal(id, listener.BeginAccept(Downstream, now));
            listener.FinishAccept(now + 499);
            Equal(0, Downstream.Attempts.Count);
            listener.FinishAccept(now + 500);
            var greeting = Downstream.Attempts.Single();
            BytesEqual(Wire.EncodeFrame(0xfa000000, [(byte)id, 0]), greeting);
            foreach (var b in greeting) Transport.Receive(0, [b], now + 501);
            Equal(id, Transport.LocalId);
        }

        public void Dispose() => Runtime.Dispose();
    }

    // N05 §§3–5. Tag sender changes only on broadcast relay.
    private static void PeerRouting()
    {
        using var server = new SimulatedPeer(1, true);
        using var first = new SimulatedPeer(2, false);
        using var second = new SimulatedPeer(3, false);
        var host = server.Transport;
        first.Join(host, 1, 0);
        second.Join(host, 2, 600);
        Equal(3, host.Count);
        List<uint> received = [];
        host.Secure += frame =>
        {
            Equal(3, second.Downstream.Attempts.Count);
            received.Add(frame.Tag);
        };
        second.Transport.Secure += frame => received.Add(frame.Tag);
        Equal(2, first.Transport.Send(2, [3], 0x1234));
        Equal(2, first.Transport.Send(255, [4], 0x5678));
        Equal(2, host.Receive(1, [.. first.Upstream.Attempts.SelectMany(bytes => bytes)], 1200).Delivered);
        Equal(1, first.Downstream.Attempts.Count);
        BytesEqual(Wire.EncodeFrame(0x01021234, [3]), second.Downstream.Attempts[1]);
        BytesEqual(Wire.EncodeFrame(0x00025678, [4]), second.Downstream.Attempts[2]);
        second.Transport.Receive(0, [.. second.Downstream.Attempts.Skip(1).SelectMany(bytes => bytes)], 1201);
        Equal(true, received.SequenceEqual([0x01ff5678u, 0x01021234u, 0x00025678u]));
        host.Receive(1, Wire.EncodeFrame(Wire.PingRequestTag, [1, 0, 42]), 1202);
        BytesEqual(Wire.EncodeFrame(Wire.PingReplyTag, [1, 0, 42]), first.Downstream.Attempts[^1]);
        first.Downstream.Results.Enqueue(new(0, SocketError.Fatal));
        host.Lost += id => { Equal(1, id); Equal(2, host.Count); };
        Equal(-13, host.Send(255, [9]));
        BytesEqual(Wire.EncodeFrame(0x00020000, [9]), second.Downstream.Attempts[^1]);
        second.Transport.Lost += id => { Equal(0, id); Equal(2, second.Transport.LocalId); };
        second.Transport.Disconnect(0);
        Equal(-1, second.Transport.LocalId);
    }

    // N05 §3. Greeting must complete immediately. Equality is already late across tick wrap.
    private static void PeerHandshakeFailures()
    {
        using var server = new SimulatedPeer(4, true);
        using var client = new SimulatedPeer(5, false);
        var host = server.Transport;
        var socket = client.Downstream;
        socket.Results.Enqueue(new(1));
        List<int> trace = [];
        host.Retired += id => trace.Add(-id);
        host.NewClient += (count, id) => { trace.Add(count); trace.Add(id); };
        Equal(1, host.BeginAccept(socket, uint.MaxValue - 400));
        host.FinishAccept(99);
        Equal(true, trace.SequenceEqual([-1, 1, 1]));
        var peer = client.Transport;
        peer.Connected += id => trace.Add(id);
        peer.Connect(client.Upstream, uint.MaxValue - 400, 500);
        peer.Receive(0, socket.Attempts.Single(), 99);
        peer.CheckTimeout(100);
        Equal(true, trace.SequenceEqual([-1, 1, 1, -1]));
        Equal(0, peer.Count);
    }
}
