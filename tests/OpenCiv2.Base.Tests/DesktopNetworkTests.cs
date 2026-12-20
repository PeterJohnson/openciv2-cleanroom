using System.Diagnostics;
using System.Net;
using OpenCiv2.Formats.Content;
using OpenCiv2.Network;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;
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

    // N01 §§6–8. Two independent runtimes with different local generators.
    [Fact]
    public void GeneratedWorldIsTransferredAfterCivilizationClaims()
    {
        using var host = new DesktopLobby("127.0.0.1", "Ada", "Test game", null, 0, 0, 0);
        using var guest = new DesktopLobby("127.0.0.1", "Lee", "", "127.0.0.1", 0, host.Port, 0);
        using var first = new SessionRuntime(new(), new(9));
        using var second = new SessionRuntime(new(), new(10));
        var rules = NativeRules.Load(ClassicContent.Builtin.Load()).Input;
        using var a = new NetworkStart(first, host.Inbox, host.Lobby, true, new(45, "host"), new(rules));
        using var b = new NetworkStart(second, guest.Inbox, guest.Lobby, false, new(96, "guest"), new(rules));
        uint tick = 0;
        void Until(Func<bool> condition)
        {
            var timer = Stopwatch.StartNew();
            while (!condition())
            {
                Assert.True(timer.ElapsedMilliseconds < 10000, $"Timed out at {a.Phase}, {b.Phase}");
                if (host.Pump(tick) != null)
                {
                    a.Poll(tick);
                }
                if (guest.Pump(tick) != null)
                {
                    b.Poll(tick);
                }
                Assert.Null(guest.Error);
                Assert.Null(host.Error);
                tick++;
                Thread.Yield();
            }
        }
        Until(() => guest.Answer != null);
        a.Start();
        Until(() => b.Choosing);
        a.Choose(a.Choices().First().Leader, "Ada");
        Until(() => guest.Lobby.Claimed != 0);
        b.Choose(b.Choices().First().Leader, "Lee");
        Until(() => a.Ready && b.Ready && b.Phase == 3);
        Assert.True(host.Inbox.SetupComplete);
        Assert.True(guest.Inbox.SetupComplete);
        Assert.Equal(1, guest.Inbox.Received(156));
        Assert.Equal(0, guest.Inbox.Received(22));
        Assert.NotEqual(a.LocalCivilization, b.LocalCivilization);
        Assert.Equal(2, first.World.Globals.HumanPlayers.Count);
        Assert.Equal(first.World.Globals.HumanPlayers, second.World.Globals.HumanPlayers);
        Assert.True(first.World.Entities.Units.End >= 2);
        Assert.Equal(first.World.Entities.Units.End, second.World.Entities.Units.End);
        Assert.Equal(a.Image.Data[5].Backing, b.Image.Data[5].Backing);
        Assert.Equal(a.Image.Data[22].Backing, b.Image.Data[22].Backing);
    }
}
