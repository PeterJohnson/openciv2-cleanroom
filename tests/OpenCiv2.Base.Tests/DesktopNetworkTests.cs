using System.Diagnostics;
using System.Net;
using OpenCiv2.Network;
using OpenCiv2.Platform.Native;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed class DesktopNetworkTests
{
    // N05 §§3–7. Real sockets with an injected clock and ephemeral ports.
    [Fact]
    public void LoopbackHandshakeExchangeDiscoveryAndDisconnect()
    {
        using var host = new DesktopNetwork(true, 0, 0);
        using var client = new DesktopNetwork(false, discoveryPort: 0);
        uint tick = 0;
        void Until(Func<bool> done)
        {
            var watch = Stopwatch.StartNew();
            while (!done())
            {
                Assert.True(watch.ElapsedMilliseconds < 5000, "Loopback event timed out");
                host.Pump(tick);
                client.Pump(tick);
                Thread.Yield();
            }
        }

        client.Connect(IPAddress.Loopback, tick, 10000, host.Port);
        Until(() => host.Peers.AcceptPending);
        tick = 499;
        Assert.False(host.Pump(tick));
        Assert.Equal(-1, client.Peers.LocalId);
        tick = 500;
        Until(() => client.Peers.LocalId == 1);
        var payload = new byte[40000];
        new Random(12).NextBytes(payload);
        byte[]? reply = null;
        host.Peers.Secure += frame =>
        {
            Assert.Equal(0x01000002u, frame.Tag);
            Assert.True(host.Peers.Send(1, frame.Payload) > 0);
        };
        client.Peers.Secure += frame => reply = frame.Payload.ToArray();
        Assert.Equal(1, client.Peers.Send(0, payload, 2));
        Until(() => reply != null);
        Assert.Equal(payload, reply);

        Datagram? packet = null;
        host.BroadcastReceived += (_, received) => packet = received;
        Assert.Equal(7, client.Broadcast(42, new byte[] { 1, 2, 3 }, new(IPAddress.Loopback, host.DiscoveryPort)));
        Until(() => packet != null);
        Assert.Equal(42u, packet!.Header);
        Assert.Equal(new byte[] { 1, 2, 3 }, packet.Payload.ToArray());

        int lost = -1;
        host.Peers.Lost += id => lost = id;
        client.Peers.Close(0);
        Until(() => lost == 1);
        Assert.Equal(1, host.Peers.Count);
    }

    // N01 §§3–7. The same direct IPv4 path as the title menu.
    [Fact]
    public void DirectLobbyExchangesPlayerNodeAndServerAnswer()
    {
        using var host = new DesktopLobby("127.0.0.1", "Ada", "Test game", null, 0, 0, 0);
        using var guest = new DesktopLobby("127.0.0.1", "Lee", "", "127.0.0.1", 0, host.Port, 0);
        var elapsed = Stopwatch.StartNew();
        while (guest.Answer == null)
        {
            Assert.True(elapsed.ElapsedMilliseconds < 5000, "ServerAnswer timeout");
            uint now = (uint)elapsed.ElapsedMilliseconds;
            host.Pump(now);
            guest.Pump(now);
            Assert.Null(host.Error);
            Assert.Null(guest.Error);
            Thread.Yield();
        }
        Assert.Equal(2, host.PlayerCount);
        Assert.Equal("Test game", guest.Answer.Game);
        Assert.Equal("Ada", guest.Answer.Host);
        Assert.Equal(3, guest.Answer.Players);
    }
}
