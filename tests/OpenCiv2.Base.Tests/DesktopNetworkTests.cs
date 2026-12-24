using System.Diagnostics;
using System.Net;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO.Native;
using OpenCiv2.Network;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class DesktopNetworkTests
{
    [Theory]
    [InlineData("51", 2, 50, "5", 1, 5)]
    [InlineData("51", 1, 50, "1", 0, 1)]
    [InlineData("001", 3, 50, "00", 2, 0)]
    [InlineData("51", 2, null, "51", 2, 51)]
    [InlineData("999999", 6, null, "999999", 6, 999999)]
    [InlineData("1xx2", 4, null, "1x2", 3, 1)]
    [InlineData("x-7", 3, null, "-7", 2, -7)]
    [InlineData("0", 1, 0, "0", 1, 0)]
    public void ParleyGoldEditUsesSelectionEndAndDecimalPrefix(string text, int caret, int? treasury,
        string expected, int position, int amount) =>
        Assert.Equal(new ParleyGoldEdit(expected, position, amount), ParleyGoldEdit.Apply(text, caret, treasury));

    [Fact]
    public void ParleyGoldRejectsExcludedCaretAndExcessInput()
    {
        Assert.Null(ParleyGoldEdit.Apply("51", 0, 50));
        Assert.Null(ParleyGoldEdit.Apply("1234567", 7, null));
    }

    private sealed class StaleContactEffects : IDiplomacyTurnEffects
    {
        public void ExchangeAdvances(int from, int to) => Assert.Fail();
        public void Meet(int from, int to) => Assert.Fail();
        public void WarEnded(int from, int to) => Assert.Fail();
        public void ReviewRelation(int from, int human) => Assert.Fail();
        public void SeekWarAlly(int from, int human) { }
    }

    [Fact]
    public void OfferLayoutRetainsRightThenLeftAndRejectsBadItemSize()
    {
        var offer = new ParleyOffer(OfferMode.Barter, 2, 3, 9, new(OfferKind.Gold, 90),
            new(OfferKind.Cities, 1, new([500, 2])));
        var bytes = offer.Packet();
        Assert.Equal(64, bytes.Length);
        Assert.Equal(130, bytes[4]);
        Assert.Equal(9, bytes[32]);
        Assert.Equal(12, bytes[36]);
        Assert.Equal(17, bytes[44]);
        Assert.Equal(20, bytes[48]);
        Assert.Equal(offer.Packet(true), ParleyOffer.Decode(Messages.Decode(bytes)).Packet(true));
        bytes[36] = 16;
        Assert.Throws<OpenCiv2.IO.DecodeException>(() => ParleyOffer.Decode(Messages.Decode(bytes)));
    }

    [Fact]
    public void RunningJoinUsesCurrentRulerGenderBeforeCustomNameSelection()
    {
        using var source = new SessionRuntime(new(), new(150));
        using var target = new SessionRuntime(new(), new(151));
        var input = NativeRules.Load(ClassicContent.Builtin.Load()).Input;
        new RuleInstaller(input, source.Process.Rules).Load(true);
        new RuleInstaller(input, target.Process.Rules).Load(true);
        const int tribe = 1, civ = 2;
        source.World.Civilizations[civ].Tribe = tribe;
        var leader = source.Process.Rules.Leaders[tribe];
        var sent = new NetworkWorldImage(new(8, 6), true);
        var received = new NetworkWorldImage(new(8, 6), false);
        string Publish()
        {
            sent.CaptureJoin(source, new byte[50000]);
            foreach (var packet in sent.JoinPackets())
            {
                var result = received.ReceiveShared(Messages.DecodeArguments(packet), 0, target);
                Assert.Equal(ImageApplyStop.Complete, result.Stop);
            }
            return CivilizationText.Leader(target.World, target.Process.Rules, civ);
        }

        Assert.NotEqual(leader.Names[0].Text, leader.Names[1].Text);
        leader.Female = true;
        leader.LeaderName = leader.Names[1];
        Assert.Equal(leader.Names[1].Text, Publish());
        source.World.Names[civ].Leader = "River";
        leader.LeaderName = leader.LeaderName with { Custom = true };
        Assert.Equal("River", Publish());
        leader.Female = false;
        leader.LeaderName = leader.Names[0];
        Assert.Equal(leader.Names[0].Text, Publish());
    }

    [Fact]
    public void OriginalStockPoolReferencesSurviveNetworkPublication()
    {
        var input = NativeRules.Load(ClassicContent.Builtin.Load()).Input;
        var host = new RuleState();
        new RuleInstaller(input, host).Load(true);
        var encoder = new NetworkRuleTables(host, input);
        int Id(uint kind, int offset = 0) => System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(
            encoder.Encode(kind, host.Definitions).AsSpan(offset));
        Assert.Equal(892, Id(24, 4));
        Assert.Equal(1311, Id(33));
        Assert.Equal(0, Id(34));
        Assert.Equal(1327, Id(34, 8));
        Assert.Equal(1337, Id(34, 88));
        Assert.Equal(1338, Id(35));
        Assert.Equal(1344, Id(36));
        var stored = StateConversion.ToStored(host.Leaders[0]);
        var bytes = ClassicRecords.Encode(stored);
        encoder.ProjectLeader(0, bytes, new byte[48]);
        var leader = ClassicRecords.DecodeStoredLeader(bytes);
        Assert.Equal(1175, leader.LeaderName);
        Assert.Equal(1177, leader.Plural);
        Assert.Equal(1178, leader.Adjective);
        Assert.Equal(1155, leader.Titles[0][0]);
        Assert.Equal(1179, leader.Titles[1][0]);
        Assert.Equal(1182, leader.Titles[2][1]);
        Assert.Equal(1174, leader.Titles[6][1]);
        var previous = ClassicRecords.Encode(leader with { Plural = 2200, Adjective = -121 });
        var next = ClassicRecords.Encode(stored with { Female = 1, Adjective = -1 });
        encoder.ProjectLeader(0, next, previous);
        var promoted = ClassicRecords.DecodeStoredLeader(next);
        Assert.Equal(1176, promoted.LeaderName);
        Assert.Equal(2200, promoted.Plural);
        Assert.Equal(-121, promoted.Adjective);
        var takeover = ClassicRecords.Encode(stored with { Female = 1, LeaderName = -1, Plural = -1 });
        encoder.ProjectLeader(0, takeover, next);
        var custom = ClassicRecords.DecodeStoredLeader(takeover);
        Assert.Equal(-1176, custom.LeaderName);
        Assert.Equal(-2200, custom.Plural);
        Assert.Equal(121, custom.Adjective);
        var restored = ClassicRecords.Encode(stored);
        encoder.ProjectLeader(0, restored, takeover);
        Assert.Equal(1175, ClassicRecords.DecodeStoredLeader(restored).LeaderName);
        Assert.Equal(2200, ClassicRecords.DecodeStoredLeader(restored).Plural);
        Assert.Equal(1, StateConversion.ToStored(host.Leaders[0]).LeaderName);
    }

    [Fact]
    public void RuleBatchPreservesOpaqueBytesAndUsesInstalledNumericFields()
    {
        var input = NativeRules.Load(ClassicContent.Builtin.Load()).Input;
        var host = new RuleState();
        var guest = new RuleState();
        new RuleInstaller(input, host).Load(true);
        new RuleInstaller(input, guest).Load(true);
        var encoder = new NetworkRuleTables(host, input);
        var decoder = new NetworkRuleTables(guest, input);
        uint[] kinds = [23, 24, 25, 26, 27, 28, 29, 30, 33, 34, 35, 36];
        int[] sizes = [41, 1600, 536, 28, 1240, 792, 28, 56, 64, 104, 24, 36];
        Assert.Equal(kinds, encoder.Kinds);
        for (int i = 0; i < kinds.Length; i++)
        {
            uint kind = kinds[i];
            var table = encoder.Encode(kind, host.Definitions);
            Assert.Equal(sizes[i], table.Length);
            switch (kind)
            {
                case 23: table[40] = 221; break;
                case 24: table[8] = 172; table[10] = 254; break;
                case 25: table[7] = 100; table[5] = 17; break;
                case 26: table[2] = 255; break;
                case 27: table[7] = 192; table[10] = 21; break;
                case 28: table[16] = 5; table[23] = 10; table[32 * 24 + 15] = 201; break;
                case 34: table[12] = (byte)'K'; table[13] = 55; break;
                default: table[0] = 44; break;
            }
            decoder.Receive(kind, table, guest.Definitions);
            Assert.Equal(table, decoder.Encode(kind, guest.Definitions));
            Assert.Throws<InvalidDataException>(() => decoder.Receive(kind, table[..^1], guest.Definitions));
        }
        Assert.Equal(-2, guest.Definitions.Advances[0].AiValue);
        Assert.Equal(17, guest.Definitions.Improvements[0].Upkeep);
        Assert.Equal(AdvanceReference.None, guest.Definitions.WonderObsolescence[2]);
        Assert.Equal(21, guest.Definitions.Units[0].Movement);
        Assert.Equal(5, guest.Definitions.Terrain[0].Work!.Irrigation.YieldBonus);
        Assert.Equal("K", guest.Definitions.Orders[0].Shortcut);
        Assert.Equal(host.Definitions.Governments[0].Identity.Name, guest.Definitions.Governments[0].Identity.Name);
    }

    [Fact]
    public void HeartbeatUsesF01TicksAndRetainsExpiredDeadline()
    {
        uint now = 0;
        var inbox = new MessageInbox(new(true), new());
        var heartbeat = new Heartbeat(inbox, () => now);
        heartbeat.Begin(1);
        now = 59999;
        Assert.False(heartbeat.Missed(1));
        now = 60000;
        Assert.True(heartbeat.Missed(1));
        Assert.True(heartbeat.Missed(1));
        inbox.Increment(44);
        Assert.False(heartbeat.Missed(1));
        Assert.Equal(0, inbox.Received(44));
        heartbeat.Held = true;
        heartbeat.Begin(1);
        Assert.Equal(1, inbox.Received(44));
        now += 60000;
        Assert.False(heartbeat.Missed(1));
        Assert.Equal(1, inbox.Received(44));
    }

    [Fact]
    public void MapLocksCheckBothEndpointsAndKeepReplyOrdering()
    {
        var locks = new MapLocks();
        Assert.True(locks.TryAcquire(1, new(2, 2), new(4, 2)));
        Assert.False(locks.TryAcquire(1, new(2, 2), new(2, 4)));
        Assert.False(locks.TryAcquire(2, new(4, 2), new(6, 2)));
        Assert.False(locks.TryAcquire(2, new(6, 2), new(2, 2)));
        locks.Release(1);
        Assert.True(locks.TryAcquire(2, new(4, 2), new(6, 2)));
        locks.BeginRelease(2);
        locks.Released(2);
        Assert.Equal(1, locks[2].State);
        locks.Synchronize(2, default, default);
        Assert.Equal(0, locks[2].State);
        locks.Released(2);
        Assert.Equal(1, locks[2].State);
        locks.Reset();
        Assert.Equal(-1, locks[2].Source.X);
    }

    [Fact]
    public void RetryHostPromotionAfterPortConflict()
    {
        using var previous = new DesktopNetwork(true, 0, 0);
        int port = previous.Port;
        using var candidate = new DesktopNetwork(false, discoveryPort: 0);
        var conflict = Assert.Throws<IOException>(() => candidate.Reopen(null, 0, 5000, port));
        Assert.Contains($"TCP port {port} is already in use.", conflict.Message);
        candidate.Pump(1);
        previous.StopListening();
        candidate.Reopen(null, 2, 5000, port);
        Assert.Equal(port, candidate.Port);
        using var joining = new DesktopNetwork(false, discoveryPort: 0);
        joining.Connect(IPAddress.Loopback, 3, 5000, port);
        var watch = Stopwatch.StartNew();
        while (joining.Peers.LocalId == -1)
        {
            Assert.True(watch.ElapsedMilliseconds < 5000, "No ID after reopening the listener");
            uint now = 3 + (uint)watch.ElapsedMilliseconds;
            candidate.Pump(now);
            joining.Pump(now);
            Thread.Yield();
        }
        Assert.Equal(1, joining.Peers.LocalId);
    }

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

    [Fact]
    public void DiscoveryShowsAdvertisedCalendarAndMasks()
    {
        var details = new NetworkGameDetails();
        var game = new GameAdvertisement("127.0.0.1", "Test game", "Lee")
        {
            Open = 1,
            Flags = StateConversion.EncodeGameStatus(new() { Scenario = true }),
            Scenario = "ABCDEFGHIJKLMNOPQRSTUVWXYZ",
            Turn = 4,
            FirstLaunch = 2,
            Increment = 10,
            StartYear = 1851,
            Width = 81,
            Height = 30,
            Timer = 65999,
            Difficulty = (byte)Difficulty.King,
            Alive = 0b10001001,
            Players = 0b10000001,
            Phase = 3,
            Simultaneous = 1,
            DoubleProduction = 1
        };
        var text = details.Display(GameAdvertisement.Decode(game.Encode()));
        Assert.Equal(9, text.Split('\n').Length);
        Assert.Contains("Test game · Open", text);
        Assert.Contains("ABCDEFGHIJKLMNOPQRSTU · 1872 AD", text);
        Assert.Contains("Map 40 × 30", text);
        Assert.Contains("King · Simultaneous", text);
        Assert.Contains("Production ×2 · Movement ×1", text);
        Assert.Contains("Timer 01:05", text);
        Assert.Contains("2 civilizations · 2 players", text);
        Assert.EndsWith("2 civilizations · 1 player", details.Display(game with { Players = 1 }));
        text = details.Display(game with { Players = 7, Phase = 1, Timer = 0, Scenario = "", Flags = 0 });
        Assert.Contains("Test game · Full", text);
        Assert.Contains("Standard game", text);
        Assert.Contains("Before start", text);
        Assert.Contains("Timer Unlimited", text);
    }

    [Fact]
    public void FindLanGameJoinAndExpire()
    {
        var destination = new IPEndPoint(IPAddress.Loopback, 0);
        using var search = new DesktopDiscovery("127.0.0.1", 0, 0, destination);
        using var host = new DesktopLobby("127.0.0.1", "Ada", "Test game", null, 0, 0, 0,
            lan: true, destination: new(IPAddress.Loopback, search.Port));
        destination.Port = host.DiscoveryPort;
        Assert.Null(search.Poll(49));
        Assert.Null(search.Poll(50));
        var watch = Stopwatch.StartNew();
        GameAdvertisement WaitForListing(uint time)
        {
            while (true)
            {
                Assert.True(watch.ElapsedMilliseconds < 5000, "Discovery timeout");
                host.Pump(time);
                if (search.Poll(time) is { } changed)
                {
                    return Assert.Single(changed).Info;
                }
                Thread.Yield();
            }
        }
        var info = WaitForListing(50);
        Assert.Equal("Test game", info.Game);
        Assert.True(info.Selectable());
        using var client = new DesktopLobby("127.0.0.1", "Lee", "", info.Address, 50, host.Port, 0, lan: true);
        while (client.Answer == null)
        {
            Assert.True(watch.ElapsedMilliseconds < 5000, "ServerAnswer timeout");
            uint now = 50 + (uint)watch.ElapsedMilliseconds;
            host.Pump(now);
            client.Pump(now);
            Thread.Yield();
        }
        Assert.Equal("Ada", client.Answer.Host);
        host.Phase = 1;
        Assert.Null(search.Poll(1050));
        Assert.False(WaitForListing(1050).Selectable());
        host.Lobby.Handoff = true;
        Assert.Null(search.Poll(16050));
        host.Pump(16050);
        Assert.Empty(search.Poll(16300)!);
    }

    [Theory]
    [InlineData("")]
    [InlineData("0.0.0.0")]
    [InlineData("224.0.0.1")]
    [InlineData("255.255.255.255")]
    [InlineData("127.1")]
    [InlineData("010.0.0.1")]
    [InlineData("::1")]
    public void InvalidLobbyAddressRejectedBeforeRegistration(string address)
    {
        Assert.Throws<FormatException>(() => new DesktopDiscovery(address, 0, 0));
        Assert.Throws<FormatException>(() => new DesktopLobby(address, "Ada", "Game", null, 0, 0, 0));
        Assert.Throws<FormatException>(() => new DesktopLobby("127.0.0.1", "Lee", "", address, 0, 0, 0));
        using var host = new DesktopLobby("127.0.0.1", "Ada", "Game", null, 0, 0, 0);
        Assert.True(host.Port > 0);
    }

    [Fact]
    public void InternetWaitForIdAllowsFourAddressAttempts()
    {
        using var silent = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
        silent.Start();
        int port = ((IPEndPoint)silent.LocalEndpoint).Port;
        using var guest = new DesktopLobby("127.0.0.1", "Lee", "", "127.0.0.1", 0, port, 0);
        for (uint attempt = 0; attempt < 4; attempt++)
        {
            uint now = attempt * 21000;
            if (attempt != 0)
            {
                Assert.Throws<FormatException>(() => guest.RetryAddress("::1", now));
                Assert.True(guest.CanRetryAddress);
                guest.RetryAddress("127.0.0.1", now);
            }
            Assert.False(guest.CanRetryAddress);
            guest.Pump(now + 20667);
            Assert.Null(guest.Error);
            guest.Pump(now + 20684);
            Assert.Contains("connection ID", guest.Error);
            Assert.Equal(attempt != 3, guest.CanRetryAddress);
        }
        guest.RetryAddress("127.0.0.1", 84000);
        Assert.NotNull(guest.Error);
        Assert.Null(guest.Answer);
    }

    [Fact]
    public void RetryCanRegisterWithARespondingHost()
    {
        using var host = new DesktopLobby("127.0.0.1", "Ada", "Room", null, 0, 0, 0);
        using var guest = new DesktopLobby("127.0.0.1", "Lee", "", "127.0.0.1", 0, host.Port, 0);
        guest.Pump(21000);
        Assert.True(guest.CanRetryAddress);
        guest.RetryAddress("127.0.0.1", 22000);
        var watch = Stopwatch.StartNew();
        uint now = 22000;
        while (guest.Answer == null)
        {
            Assert.True(watch.ElapsedMilliseconds < 5000);
            host.Pump(now);
            guest.Pump(now);
            Assert.Null(guest.Error);
            now++;
            Thread.Yield();
        }
        Assert.Equal("Room", guest.Answer.Game);
        Assert.Equal(2, host.PlayerCount);
        Assert.False(guest.CanRetryAddress);
    }

    [Fact]
    public void LobbyRejectThenLeaveAndReuseSlot()
    {
        using var host = new DesktopLobby("127.0.0.1", "Ada", "Room", null, 0, 0, 0);
        uint now = 0;
        for (int attempt = 0; attempt < 3; attempt++)
        {
            using var client = new DesktopLobby("127.0.0.1", $"Guest {attempt}", "", "127.0.0.1", now, host.Port, 0);
            var watch = Stopwatch.StartNew();
            void Until(Func<bool> done)
            {
                while (!done())
                {
                    Assert.True(watch.ElapsedMilliseconds < 5000);
                    host.Pump(now);
                    client.Pump(now++);
                    Assert.Null(host.Error);
                    Thread.Yield();
                }
            }
            Until(() => client.Answer != null);
            Assert.Equal(2, host.PlayerCount);
            Assert.Equal($"Guest {attempt}", host.Lobby.Players[1].Name);
            if (attempt == 0)
            {
                host.Reject(1, now);
                Assert.True(host.Rejecting);
                Until(() => client.Error != null);
                Assert.Contains("declined", client.Error!);
                Assert.False(host.Rejecting);
            }
            else
            {
                if (attempt == 1)
                {
                    using var runtime = new SessionRuntime(new(), new(9));
                    using var setup = new NetworkStart(runtime, client.Inbox, client.Lobby, false,
                        new(10, "guest"), new(NativeRules.Load(ClassicContent.Builtin.Load()).Input));
                    setup.Leave(now);
                    Until(() =>
                    {
                        setup.Poll(now);
                        return !setup.Canceling && host.PlayerCount == 1;
                    });
                }
                client.Dispose();
                while (host.PlayerCount == 2)
                {
                    Assert.True(watch.ElapsedMilliseconds < 5000);
                    host.Pump(now++);
                }
            }
            Assert.Null(host.Error);
            Assert.Equal(1, host.PlayerCount);
            Assert.Equal(-1, host.Lobby.Players[1].Civilization);
        }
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
    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 0)]
    [InlineData(false, 1)]
    [InlineData(true, 1)]
    [InlineData(false, 1, true)]
    [InlineData(true, 1, true)]
    [InlineData(false, 0, false, true)]
    [InlineData(true, 0, false, true)]
    [InlineData(false, 0, true, true)]
    [InlineData(true, 0, true, true)]
    [InlineData(false, 0, false, true, 0, true)]
    [InlineData(true, 0, false, true, 0, true)]
    [InlineData(false, 0, false, false, 1)]
    [InlineData(false, 0, false, false, 2)]
    [InlineData(true, 0, false, false, 1)]
    [InlineData(true, 0, false, false, 2)]
    [InlineData(false, 0, false, false, 3)]
    [InlineData(false, 0, false, false, 4)]
    [InlineData(true, 0, false, false, 3)]
    [InlineData(true, 0, false, false, 4)]
    [InlineData(false, 0, false, false, 5)]
    [InlineData(false, 0, false, false, 6)]
    [InlineData(true, 0, false, false, 5)]
    [InlineData(true, 0, false, false, 6)]
    [InlineData(false, 0, false, false, 13)]
    [InlineData(false, 0, false, false, 14)]
    [InlineData(false, 0, false, false, 15)]
    [InlineData(false, 0, false, false, 16)]
    [InlineData(true, 0, false, false, 13)]
    [InlineData(true, 0, false, false, 14)]
    [InlineData(true, 0, false, false, 15)]
    [InlineData(true, 0, false, false, 16)]
    [InlineData(false, 0, false, false, 17)]
    [InlineData(true, 0, false, false, 17)]
    [InlineData(false, 0, false, false, 18)]
    [InlineData(true, 0, false, false, 18)]
    [InlineData(false, 0, false, false, 19)]
    [InlineData(true, 0, false, false, 19)]
    [InlineData(false, 0, false, false, 20)]
    [InlineData(true, 0, false, false, 20)]
    [InlineData(false, 0, false, false, 21)]
    [InlineData(true, 0, false, false, 21)]
    [InlineData(false, 0, false, false, 22)]
    [InlineData(true, 0, false, false, 22)]
    [InlineData(false, 0, false, false, 23)]
    [InlineData(true, 0, false, false, 23)]
    [InlineData(false, 0, false, false, 24)]
    [InlineData(true, 0, false, false, 24)]
    [InlineData(false, 0, false, false, 25)]
    [InlineData(true, 0, false, false, 25)]
    [InlineData(false, 0, false, false, 26)]
    [InlineData(true, 0, false, false, 26)]
    [InlineData(false, 0, false, false, 27)]
    [InlineData(true, 0, false, false, 27)]
    [InlineData(false, 0, false, false, 28)]
    [InlineData(true, 0, false, false, 28)]
    [InlineData(false, 0, false, false, 29)]
    [InlineData(true, 0, false, false, 29)]
    [InlineData(false, 0, false, false, 30)]
    [InlineData(true, 0, false, false, 30)]
    [InlineData(false, 0, false, false, 7)]
    [InlineData(true, 0, false, false, 7)]
    [InlineData(false, 0, false, false, 8)]
    [InlineData(true, 0, false, false, 8)]
    [InlineData(false, 0, false, false, 9)]
    [InlineData(true, 0, false, false, 9)]
    [InlineData(true, 2, false, false, 121)]
    [InlineData(false, 2, false, false, 121)]
    [InlineData(true, 2, false, false, 122)]
    [InlineData(false, 2, false, false, 122)]
    [InlineData(true, 2, false, false, 123)]
    [InlineData(false, 2, false, false, 123)]
    [InlineData(true, 2, false, false, 124)]
    [InlineData(false, 2, false, false, 124)]
    [InlineData(false, 2, false, false, 47)]
    [InlineData(true, 2, false, false, 47)]
    [InlineData(false, 2, false, false, 48)]
    [InlineData(true, 2, false, false, 48)]
    [InlineData(true, 0, false, false, 96)]
    [InlineData(false, 0, false, false, 97)]
    [InlineData(true, 0, false, false, 98)]
    [InlineData(true, 0, false, false, 99)]
    [InlineData(true, 0, false, false, 90)]
    [InlineData(false, 0, false, false, 91)]
    [InlineData(true, 0, false, false, 92)]
    [InlineData(false, 0, false, false, 93)]
    [InlineData(true, 0, false, false, 94)]
    [InlineData(false, 0, false, false, 95)]
    [InlineData(true, 0, false, true, 88)]
    [InlineData(false, 0, false, true, 88)]
    [InlineData(true, 0, false, true, 89)]
    [InlineData(false, 0, false, true, 89)]
    [InlineData(true, 0, false, false, 108)]
    [InlineData(true, 0, false, false, 109)]
    [InlineData(true, 0, false, false, 111)]
    [InlineData(true, 0, false, false, 113)]
    [InlineData(false, 0, false, false, 113)]
    [InlineData(true, 0, false, false, 114)]
    [InlineData(false, 0, false, false, 114)]
    [InlineData(true, 0, false, false, 115)]
    [InlineData(false, 0, false, false, 115)]
    [InlineData(true, 0, false, false, 125)]
    [InlineData(false, 0, false, false, 125)]
    [InlineData(true, 0, false, false, 126)]
    [InlineData(false, 0, false, false, 126)]
    [InlineData(true, 0, false, false, 117)]
    [InlineData(false, 0, false, false, 117)]
    [InlineData(true, 0, false, false, 118)]
    [InlineData(false, 0, false, false, 118)]
    [InlineData(true, 0, false, false, 119)]
    [InlineData(false, 0, false, false, 119)]
    [InlineData(true, 0, false, false, 120)]
    [InlineData(false, 0, false, false, 120)]
    [InlineData(true, 0, false, false, 116)]
    [InlineData(false, 0, false, false, 116)]
    [InlineData(false, 0, false, false, 111)]
    [InlineData(true, 0, false, false, 112)]
    [InlineData(false, 0, false, false, 112)]
    [InlineData(false, 0, false, false, 109)]
    [InlineData(true, 0, false, false, 110)]
    [InlineData(false, 0, false, false, 110)]
    [InlineData(false, 0, false, false, 108)]
    [InlineData(true, 0, false, false, 107)]
    [InlineData(false, 0, false, false, 107)]
    [InlineData(true, 0, false, false, 106)]
    [InlineData(false, 0, false, false, 106)]
    [InlineData(true, 0, false, false, 105)]
    [InlineData(true, 0, false, false, 104)]
    [InlineData(false, 0, false, false, 104)]
    [InlineData(true, 0, false, false, 102)]
    [InlineData(false, 0, false, false, 102)]
    [InlineData(true, 0, false, false, 103)]
    [InlineData(false, 0, false, false, 103)]
    [InlineData(true, 0, false, false, 100)]
    [InlineData(false, 0, false, false, 100)]
    [InlineData(true, 0, false, false, 101)]
    [InlineData(false, 0, false, false, 101)]
    [InlineData(true, 0, false, false, 87)]
    [InlineData(false, 0, false, false, 87)]
    [InlineData(true, 0, false, false, 83)]
    [InlineData(false, 0, false, false, 83)]
    [InlineData(true, 0, false, false, 84)]
    [InlineData(false, 0, false, false, 84)]
    [InlineData(true, 0, false, false, 85)]
    [InlineData(false, 0, false, false, 85)]
    [InlineData(true, 0, false, false, 86)]
    [InlineData(false, 0, false, false, 86)]
    [InlineData(true, 0, false, false, 77)]
    [InlineData(false, 0, false, false, 77)]
    [InlineData(true, 0, false, false, 78)]
    [InlineData(false, 0, false, false, 78)]
    [InlineData(true, 0, false, false, 79)]
    [InlineData(false, 0, false, false, 79)]
    [InlineData(true, 0, false, false, 80)]
    [InlineData(false, 0, false, false, 80)]
    [InlineData(true, 0, false, false, 81)]
    [InlineData(false, 0, false, false, 81)]
    [InlineData(true, 0, false, false, 82)]
    [InlineData(false, 0, false, false, 82)]
    [InlineData(true, 0, false, false, 73)]
    [InlineData(false, 0, false, false, 73)]
    [InlineData(true, 0, false, false, 74)]
    [InlineData(false, 0, false, false, 74)]
    [InlineData(true, 0, false, false, 75)]
    [InlineData(false, 0, false, false, 76)]
    [InlineData(true, 0, false, false, 72)]
    [InlineData(false, 0, false, false, 72)]
    [InlineData(true, 0, false, false, 70)]
    [InlineData(false, 0, false, false, 70)]
    [InlineData(true, 0, false, false, 71)]
    [InlineData(false, 0, false, false, 71)]
    [InlineData(true, 0, false, false, 68)]
    [InlineData(false, 0, false, false, 68)]
    [InlineData(true, 0, false, false, 69)]
    [InlineData(false, 0, false, false, 69)]
    [InlineData(true, 0, false, false, 67)]
    [InlineData(false, 0, false, false, 67)]
    [InlineData(true, 0, false, false, 66)]
    [InlineData(false, 0, false, false, 66)]
    [InlineData(true, 0, false, false, 65)]
    [InlineData(false, 0, false, false, 65)]
    [InlineData(true, 0, false, false, 61)]
    [InlineData(true, 0, false, false, 62)]
    [InlineData(false, 0, false, false, 61)]
    [InlineData(false, 0, false, false, 62)]
    [InlineData(true, 1, false, false, 59)]
    [InlineData(true, 1, false, false, 60)]
    [InlineData(false, 1, false, false, 59)]
    [InlineData(false, 1, false, false, 60)]
    [InlineData(true, 0, false, false, 55)]
    [InlineData(true, 0, false, false, 56)]
    [InlineData(true, 0, false, false, 57)]
    [InlineData(true, 0, false, false, 58)]
    [InlineData(false, 0, false, false, 55)]
    [InlineData(false, 0, false, false, 56)]
    [InlineData(false, 0, false, false, 57)]
    [InlineData(false, 0, false, false, 58)]
    [InlineData(true, 0, false, false, 53)]
    [InlineData(true, 0, false, false, 54)]
    [InlineData(false, 0, false, false, 53)]
    [InlineData(false, 0, false, false, 54)]
    [InlineData(true, 0, false, false, 49)]
    [InlineData(true, 0, false, false, 50)]
    [InlineData(true, 0, false, false, 51)]
    [InlineData(true, 0, false, false, 52)]
    [InlineData(false, 0, false, false, 49)]
    [InlineData(false, 0, false, false, 50)]
    [InlineData(false, 0, false, false, 51)]
    [InlineData(false, 0, false, false, 52)]
    [InlineData(false, 0, false, false, 45)]
    [InlineData(true, 0, false, false, 45)]
    [InlineData(false, 0, false, false, 46)]
    [InlineData(true, 0, false, false, 46)]
    [InlineData(false, 0, false, false, 43)]
    [InlineData(true, 0, false, false, 43)]
    [InlineData(false, 0, false, false, 44)]
    [InlineData(true, 0, false, false, 44)]
    [InlineData(true, 1, false, false, 41)]
    [InlineData(false, 1, false, false, 42)]
    [InlineData(false, 1, false, false, 37)]
    [InlineData(true, 1, false, false, 38)]
    [InlineData(true, 1, false, false, 39)]
    [InlineData(false, 1, false, false, 40)]
    [InlineData(false, 0, false, false, 33)]
    [InlineData(true, 0, false, false, 34)]
    [InlineData(false, 0, false, false, 36)]
    [InlineData(true, 0, false, false, 35)]
    [InlineData(false, 0, false, false, 31)]
    [InlineData(true, 0, false, false, 31)]
    [InlineData(false, 0, false, false, 32)]
    [InlineData(true, 0, false, false, 32)]
    [InlineData(false, 0, false, false, 10)]
    [InlineData(true, 0, false, false, 10)]
    [InlineData(false, 0, false, false, 11)]
    [InlineData(true, 0, false, false, 11)]
    [InlineData(false, 0, false, false, 12)]
    [InlineData(true, 0, false, false, 12)]
    [InlineData(false, 0, false, false, 0, true)]
    [InlineData(true, 0, false, false, 0, true)]
    [InlineData(false, 1, false, false, 0, false, true)]
    [InlineData(true, 1, false, false, 0, false, true)]
    [InlineData(true, 0, false, false, 63, false, false, true)]
    [InlineData(true, 0, false, false, 64, false, false, true)]
    [InlineData(false, 0, false, false, 63, false, false, true)]
    [InlineData(false, 0, false, false, 64, false, false, true)]
    [InlineData(false, 0, false, false, 0, false, false, true)]
    [InlineData(true, 0, false, false, 0, false, false, true)]
    [InlineData(false, 0, false, false, 0, false, false, false, true)]
    [InlineData(true, 0, false, false, 0, false, false, false, true)]
    [InlineData(false, 0, false, false, 0, false, false, false, false)]
    [InlineData(true, 0, false, false, 0, false, false, false, false)]
    [InlineData(false, 0, false, false, 0, false, false, false, null, true)]
    [InlineData(true, 0, false, false, 0, false, false, false, null, true)]
    [InlineData(false, 0, false, false, 0, false, false, false, null, false, true)]
    [InlineData(true, 0, false, false, 0, false, false, false, null, false, true)]
    public void GeneratedWorldAndTurnsWithMovement(bool simultaneous, int opponents, bool interrupt = false, bool transfer = false, int attack = 0, bool assets = false, bool diplomacy = false, bool retirement = false, bool? ballotHostLoss = null, bool apollo = false, bool setters = false) =>
        RunGeneratedWorld(simultaneous, opponents, interrupt, transfer, attack, assets, diplomacy, retirement, ballotHostLoss, apollo, setters);

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void IncitedTransfer(bool simultaneous, bool byHost) =>
        RunGeneratedWorld(simultaneous, 0, attack: byHost ? 7 : 9, incite: true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConcurrentScenarioBindings(bool publishHostFirst) =>
        RunGeneratedWorld(true, 0, assets: true, publishHostFirst: publishHostFirst);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OriginalEventPassWithoutPool(bool simultaneous) =>
        RunGeneratedWorld(simultaneous, 0, originalEvents: true);

    [Fact]
    public void EventImageWaitsForAdmission() =>
        RunGeneratedWorld(false, 1, assets: true, eventChooser: true);

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ForeignConquests(bool simultaneous, bool hostReports) =>
        RunGeneratedWorld(simultaneous, 0, foreignCaptures: hostReports);

    [Fact]
    public void ForeignConquestArtUsesTheObserversMap()
    {
        var report = new CaptureDisplay(new(2), new CitySlot(4), "Haven");
        var known = new MapCityAppearance(2, 1, true);
        var details = new MapCityDetails(new(3), CityKnowledge.Remembered, MapFact<MapCityAppearance>.Known(known),
            default, default, default);
        var city = new ObservedMapCity(new(2, 2), new(4), new(19), "Haven", 3, details);
        var map = new MapObservation(new(new(1), new(1), new(1), new(1), new(2)), 1, 10, 10, true,
            new([]), new([]), new([city]));
        Assert.Equal(known, report.Appearance(map));
        Assert.Null(report.Appearance(map with { Identity = map.Identity with { Observer = new(1) } }));
        Assert.Null(report.Appearance(map with { Cities = new([city with { Details = null }]) }));
        Assert.Null(report.Appearance(map with { Cities = new([city with { Name = "Refuge" }]) }));
        Assert.Null(report.Appearance(map with { Cities = new([city with { Slot = new(5) }]) }));
        Assert.Null(report.Appearance(map with { Cities = new([]) }));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SequentialTakeoverUpkeep(bool aiFirst) =>
        RunGeneratedWorld(false, aiFirst ? 1 : 0, transfer: true, takeoverSeat: aiFirst ? 7 : 2);

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void LocalThroneProgress(bool simultaneous, bool display) =>
        RunGeneratedWorld(simultaneous, 0, throne: display);

    private static void PrepareCapitals(GameState state, int host, int guest, bool display)
    {
        // Neutral barbarian scoring lets both capitals qualify on turn two.
        state.Globals.GameOptions.Throne = display;
        state.Globals.BarbarianActivity = 2;
        state.Globals.CityEnd = 2;
        state.Entities.Cities.SetEnd(2);
        for (ushort i = 0; i < 2; i++)
        {
            byte owner = (byte)(i == 0 ? host : guest);
            ref var city = ref state.Entities.Cities.Storage[i];
            city.Token = new((ushort)(100 + i));
            city.Position = state.Entities.Units.Scanned.ToArray().First(unit => unit.Owner.Value == owner).Position;
            state.Map.TileAt(city.Position).Features |= MapFeatures.CitySite;
            state.Map.TileAt(city.Position).Owner = owner;
            city.Owner = city.Founder = new(owner);
            city.Size = 9;
            city.Name = "Capital";
            city.KnownTo = state.Globals.HumanPlayers;
            state.Civilizations[owner].CityCount = 1;
            state.Civilizations[owner].TotalCitySize = 9;
            BuildingQueries.SetBuilding(state, new(i), BuildingIds.Palace, true);
        }
    }

    [Theory]
    [InlineData(false, false, false, null)]
    [InlineData(false, true, true, "Ignored")]
    [InlineData(true, false, false, null)]
    [InlineData(true, false, true, "Ignored")]
    [InlineData(true, true, false, null)]
    [InlineData(true, true, true, "Ignored")]
    [InlineData(true, false, false, "xUppsala")]
    [InlineData(true, true, false, "xUppsala")]
    [InlineData(false, true, false, "1234567890123456")]
    public void NetworkFoundingAtExpiry(bool simultaneous, bool guestFounds, bool replyBeforeExpiry, string? draft) =>
        RunGeneratedWorld(simultaneous, 0, foundingExpiry: (guestFounds, replyBeforeExpiry, draft));

    private static void RunGeneratedWorld(bool simultaneous, int opponents, bool interrupt = false, bool transfer = false,
        int attack = 0, bool assets = false, bool diplomacy = false, bool retirement = false,
        bool? ballotHostLoss = null, bool apollo = false, bool setters = false,
        DiplomacyCase? placement = null, bool hostResponds = false, bool incite = false, bool? publishHostFirst = null, bool? foreignCaptures = null, int? takeoverSeat = null, bool? throne = null,
        (bool Guest, bool Reply, string? Draft)? foundingExpiry = null, bool eventChooser = false, bool originalEvents = false)
    {
        using var host = new DesktopLobby("127.0.0.1", "Ada", "Test game", null, 0, 0, 0);
        using var guest = new DesktopLobby("127.0.0.1", "Lee", "", "127.0.0.1", 0, host.Port, 0);
        using var first = new SessionRuntime(new(), new(9));
        using var second = new SessionRuntime(new(), new(10));
        var rules = NativeRules.Load(ClassicContent.Builtin.Load()).Input;
        var hostRandom = new GameplayRandom(45, "host");
        var guestRandom = new GameplayRandom(96, "guest");
        using var a = new NetworkStart(first, host.Inbox, host.Lobby, true, hostRandom, new(rules));
        using var b = new NetworkStart(second, guest.Inbox, guest.Lobby, false, guestRandom, new(rules));
        uint tick = 0;
        bool disconnected = false;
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
                // Leave the request unread until the guest closes its socket in the pre-ack case.
                if (!disconnected && !(attack == 89 && first.World.Multiplayer.Handoff) && guest.Pump(tick) != null)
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
        Assert.Equal(5, a.MaximumOpponents);
        Assert.Throws<ArgumentOutOfRangeException>(() => a.Start(simultaneous, 30, 6));
        a.Start(simultaneous, 30, opponents, chatFromStart: opponents == 0);
        short mode = simultaneous ? (short)0x0180 : (short)0x0100;
        int[] wire = [];
        short? atOptions = null;
        short? atImage = null;
        short latest = 0;
        if (attack == 108)
        {
            ref var flags = ref first.World.Multiplayer.Saved;
            flags.SimultaneousWord = mode;
            flags.DoubleProductionWord = -321;
            flags.DoubleMovementWord = 257;
            guest.Inbox.Dispatch += (_, packet) =>
            {
                if (packet.Header.Kind == 51)
                {
                    wire = Messages.DecodeArguments(Messages.Encode(packet)).Arguments.ToArray();
                    atOptions = latest = second.World.Multiplayer.Saved.SimultaneousWord;
                }
                if (packet.Header.Kind == 7)
                { atImage = latest = second.World.Multiplayer.Saved.SimultaneousWord; }
            };
        }
        Until(() => b.Choosing);
        Assert.Null(a.JoiningProfile());
        var summary = b.JoiningProfile();
        Assert.Contains("Test game · Hosted by Ada", summary);
        Assert.Contains("4000 BC", summary);
        Assert.Contains("1 human ·", summary);
        Assert.Contains("Timer 30 seconds", summary);
        Assert.Contains("Map 40 × 50", summary);
        a.Choose(a.Choices().First().Leader, "Ada");
        Until(() => guest.Lobby.Claimed != 0);
        b.Choose(b.Choices().First(choice => takeoverSeat == null ||
            second.Process.Rules.Leaders[choice.Leader].Color == takeoverSeat).Leader, "Lee");
        Until(() => a.Ready && b.Ready && b.Phase == 3);
        Assert.True(b.WorldReceived);
        Assert.True(host.Inbox.SetupComplete);
        Assert.True(guest.Inbox.SetupComplete);
        Assert.Equal(1, guest.Inbox.Received(156));
        Assert.Equal(0, guest.Inbox.Received(22));
        Assert.NotEqual(a.LocalCivilization, b.LocalCivilization);
        Assert.Equal(2, first.World.Globals.HumanPlayers.Count);
        Assert.Equal(3 + opponents, first.World.Globals.CivsAlive.Count);
        Assert.Equal(first.World.Globals.CivsAlive, second.World.Globals.CivsAlive);
        Assert.Equal(first.World.Globals.HumanPlayers, second.World.Globals.HumanPlayers);
        Assert.True(first.World.Entities.Units.End >= 2);
        Assert.Equal(first.World.Entities.Units.End, second.World.Entities.Units.End);
        Assert.Equal(a.Image.Data[5].Backing, b.Image.Data[5].Backing);
        Assert.Equal(a.Image.Data[22].Backing, b.Image.Data[22].Backing);

        Assert.Equal(simultaneous, second.World.Multiplayer.Saved.Simultaneous);
        a.Dispose();
        b.Dispose();
        uint now = 0;
        using var local = Play(first, host, a, hostRandom, () => now);
        CitySlot? openCity = null;
        int windowRefreshes = 0, reportUpdates = 0;
        AdvisorKind? advisor = null;
        using var remote = Play(second, guest.Inbox, guest.Lobby, b, guestRandom, () => now, () => openCity,
            city => { Assert.Equal(openCity, city); windowRefreshes++; }, () => advisor, () => reportUpdates++);
        if (simultaneous)
        { Assert.Equal("production", remote.WaitingFor); }
        if (originalEvents)
        {
            // Original host publishes money and the new turn, but no event
            // pool between the award and its next actor/production signal.
            var world = second.World;
            var names = new string?[35];
            string?[] Text(string value)
            {
                var fields = new string?[35];
                fields[Event.TextBegin] = value;
                return fields;
            }
            var randomText = new EventValues
            {
                Trigger = EventTrigger.RandomTurn,
                Denominator = 2,
                Actions = new() { Text = true, JustOnce = true }
            };
            world.Events.Collection.Install(new([
                new(new(){Trigger=EventTrigger.Turn,Turn=2,Actions=new(){ChangeMoney=true,JustOnce=true},MoneyReceiverCiv=b.LocalCivilization,MoneyAmount=17},new(names)),
                new(new(){Trigger=EventTrigger.TurnInterval,Turn=2,Actions=new(){JustOnce=true}},new(names)),
                new(new(){Trigger=EventTrigger.Turn,Turn=3,Actions=new(){JustOnce=true}},new(names)),
                new(new(){Trigger=EventTrigger.RandomTurn,Denominator=2,Actions=new(){JustOnce=true}},new(names)),
                new(new(){Trigger=EventTrigger.Turn,Turn=-1},new(names)),
                new(randomText,new(Text("Lucky flood"))),
                new(randomText,new(Text("Ambiguous"))),
                new(randomText,new(Text("Ambiguous"))),
                new(randomText,new(Text("Old notice"))),
                new(new(){Trigger=EventTrigger.RandomTurn,Denominator=1,Actions=new(){JustOnce=true}},new(names))
            ]));
            world.Events.Loaded = true;
            bool Consumed(int index) => world.Events.Collection.At(index).Values.Actions.Consumed;
            void BeginActors()
            {
                uint kind = simultaneous ? 139u : 105u;
                int before = guest.Inbox.Received(kind);
                if (simultaneous)
                { host.Inbox.ControlHeader(255, kind); }
                else
                {
                    byte[] packet = new byte[20];
                    Messages.InitializeHeader(packet, kind, 20);
                    host.Inbox.BroadcastControl(packet);
                }
                Until(() => guest.Inbox.Received(kind) > before);
            }
            first.World.Globals.Turn = 1;
            local.Synchronize();
            Until(() => world.Globals.Turn == 1);
            BeginActors();
            Assert.False(Consumed(0));
            void Popup(string line)
            {
                int before = guest.Inbox.Received(106);
                ((INetworkDecisions)local).ScenarioLines([line]);
                Until(() => guest.Inbox.Received(106) > before);
            }
            Popup("Old notice");
            first.World.Globals.Turn = 2;
            local.Synchronize();
            Until(() => world.Globals.Turn == 2);
            Popup("Lucky flood");
            Popup("Lucky flood");
            Popup("Ambiguous");
            Assert.False(Consumed(5));
            first.World.Civilizations[b.LocalCivilization].Gold = 67;
            local.Synchronize();
            Until(() => world.Globals.Turn == 2 && world.Civilizations[b.LocalCivilization].Gold == 67);
            Assert.False(Consumed(0));
            BeginActors();
            Assert.True(Consumed(0));
            Assert.True(Consumed(1));
            BeginActors();
            Assert.False(Consumed(2));
            Assert.False(Consumed(3));
            Assert.False(Consumed(4));
            Assert.True(Consumed(5));
            Assert.False(Consumed(6));
            Assert.False(Consumed(7));
            Assert.False(Consumed(8));
            Assert.True(Consumed(9));
            Assert.Equal(67, world.Civilizations[b.LocalCivilization].Gold);
            return;
        }
        if (attack == 108)
        {
            Assert.Equal([-321, 257, (int)mode, 0, 0, 0], wire);
            void Verify(GameState state, short expected)
            {
                var flags = state.Multiplayer.Saved;
                Assert.Equal(simultaneous, flags.Simultaneous);
                Assert.True(flags.DoubleMovement && flags.DoubleProduction);
                Assert.Equal(expected, flags.SimultaneousWord);
                Assert.Equal(-321, flags.DoubleProductionWord);
                Assert.Equal(257, flags.DoubleMovementWord);
                byte[] classic = ClassicRecords.Encode(StateConversion.ToStored(flags));
                var stored = StateConversion.ToLive(ClassicRecords.DecodeMultiplayerRecord(classic));
                Assert.Equal(expected, stored.SimultaneousWord);
                Assert.Equal(-321, stored.DoubleProductionWord);
                Assert.Equal(257, stored.DoubleMovementWord);
                byte[] native = NativeWorldRecordCodec.Encode(state);
                Assert.True(native.AsSpan().StartsWith("OC2REC04"u8));
                var restored = new GameState(new());
                NativeWorldRecordCodec.Decode(native).Apply(restored);
                Assert.Equal(classic, ClassicRecords.Encode(StateConversion.ToStored(restored.Multiplayer.Saved)));
                Assert.Equal(native, NativeWorldRecordCodec.Encode(restored));
            }
            Verify(first.World, mode);
            // N02 priority 51 can overtake the full image. Section 11 carries
            // the host word, whereas 51 sign-extends its low byte.
            Assert.Equal((short)unchecked((sbyte)mode), atOptions);
            Assert.Equal(mode, atImage);
            Verify(second.World, latest);
            Assert.True(second.Process.Rules.DoubleMovementApplied);
            int previous = guest.Inbox.Received(51);
            Assert.True(host.Inbox.Send(255, Messages.EncodeArguments(51, [65538, -65536, 257, 0, 0, 0], [], 0)));
            Until(() => guest.Inbox.Received(51) > previous);
            Assert.Equal(2, second.World.Multiplayer.Saved.DoubleProductionWord);
            Assert.Equal(0, second.World.Multiplayer.Saved.DoubleMovementWord);
            Assert.Equal(1, second.World.Multiplayer.Saved.SimultaneousWord);
            return;
        }
        if (attack == 107)
        {
            int viewer = a.LocalCivilization, target = b.LocalCivilization;
            var meeting = local.Parley;
            Assert.Null(meeting.OpenIntelligence());
            Assert.True(meeting.Invite(target));
            Until(() => remote.Parley.Stage == Meeting.Invited);
            remote.Parley.Answer(true);
            Until(() => meeting.Stage == Meeting.Accepted);
            meeting.Compose();
            var world = first.World;
            world.Civilizations[target].Gold = 379;
            world.Civilizations[viewer].Treaties[target].Embassy = false;
            var denied = meeting.OpenIntelligence()!;
            Assert.Null(denied.Embassy);
            Assert.Null(meeting.BrowseCities());
            Assert.False(meeting.BrowseIntelligence());
            Assert.DoesNotContain("379", denied.Text);
            meeting.CloseIntelligence();
            world.Civilizations[viewer].Treaties[target].Embassy = true;
            var allowed = meeting.OpenIntelligence()!;
            Assert.Equal(379, allowed.Embassy!.Gold);
            Assert.Equal(target, allowed.Embassy.Contact.Civilization);
            Assert.Equal(viewer, allowed.Embassy.Actor);
            ulong after = hostRandom.Draws;
            Assert.Same(allowed, meeting.OpenIntelligence());
            Assert.Equal(after, hostRandom.Draws);
            Assert.Equal(local.Player!.Identity, local.PrepareEncyclopedia()!.Observer);
            Assert.Equal(remote.Player!.Identity, remote.PrepareEncyclopedia()!.Observer);
            now = 20000;
            local.PumpClock();
            Assert.Same(allowed, meeting.Intelligence);
            now = 20017;
            local.PumpClock();
            Assert.Null(meeting.Intelligence);
            Assert.Equal(Meeting.Compose, meeting.Stage);
            world.Civilizations[viewer].Treaties[target].Embassy = false;
            world.Globals.Status.Scored = true;
            Assert.Empty(meeting.OpenIntelligence()!.Embassy!.Cities);
            world.Globals.CityEnd = 1;
            world.Entities.Cities.SetEnd(1);
            ref var city = ref world.Entities.Cities.Storage[0];
            city.Token = new(100);
            city.Position = world.Entities.Units.Storage[0].Position;
            city.Owner = city.Founder = new((byte)target);
            city.Size = 3;
            city.Name = "Haven";
            city.Production = -39;
            world.Civilizations[target].CityCount = 1;
            world.Civilizations[target].TotalCitySize = 3;
            after = hostRandom.Draws;
            Assert.Contains("Haven (building ", Assert.Single(meeting.BrowseCities()!));
            Assert.Equal(after, hostRandom.Draws);
            Assert.Null(meeting.BrowseCities());
            now = 50000;
            local.PumpClock();
            Assert.Empty(meeting.Intelligence!.Embassy!.Cities);
            var retry = meeting.ReturnToIntelligence()!;
            Assert.Equal("Haven", Assert.Single(retry.Embassy!.Cities).Name);
            Assert.Same(retry, meeting.ReturnToIntelligence());
            local.PumpClock();
            Assert.Same(retry, meeting.Intelligence);
            Assert.True(meeting.BrowseIntelligence());
            world.Globals.Status.Scored = false;
            Assert.Null(meeting.ReturnToIntelligence()!.Embassy);
            world.Globals.Status.Scored = true;
            meeting.CloseIntelligence();
            Assert.NotNull(meeting.OpenIntelligence()!.Embassy);
            Assert.True(meeting.BrowseIntelligence());
            remote.Parley.Close();
            Until(() => !meeting.Active);
            Assert.Null(meeting.Intelligence);
            return;
        }
        if (attack == 106)
        {
            int packets = 0;
            void Refresh(int selection)
            {
                Assert.True(host.Inbox.Send(1, Messages.EncodeArguments(127, [selection, 0, 0, 0, 0, 0], [], 0)));
                packets++;
                Until(() => guest.Inbox.Received(127) == packets);
            }
            Refresh(2);
            Assert.Equal(0, reportUpdates);
            int expected = 0;
            foreach (var (kind, selection) in new[] {
                (AdvisorKind.CityStatus, 1), (AdvisorKind.Military, 2), (AdvisorKind.MilitaryLosses, 2),
                (AdvisorKind.Attitudes, 4), (AdvisorKind.Trade, 5), (AdvisorKind.Science, 6),
                (AdvisorKind.Wonders, 7), (AdvisorKind.TopCities, 8), (AdvisorKind.Demographics, 9),
                (AdvisorKind.Casualties, 12) })
            {
                advisor = kind;
                Refresh(selection == 12 ? 2 : 12);
                Assert.Equal(expected, reportUpdates);
                Refresh(selection);
                Assert.Equal(++expected, reportUpdates);
            }
            advisor = AdvisorKind.MilitaryLosses;
            first.World.NetworkDecisions!.CombatReports();
            packets++;
            Until(() => guest.Inbox.Received(127) == packets);
            Assert.Equal(++expected, reportUpdates);
            second.World.NetworkDecisions!.CombatReports();
            Assert.Equal(++expected, reportUpdates);
            return;
        }
        if (attack == 105)
        {
            // No valid site. An AI exhausts F05 at candidate 2001.
            var map = first.World.Map;
            foreach (var point in Enumerable.Range(0, map.Geometry.Area).Select(map.Geometry.Coordinates))
            { map.TileAt(point).Terrain = Terrain.Ocean; }
            int seat = Enumerable.Range(1, 7).First(c => !first.World.Globals.CivsAlive.Contains(c));
            first.World.Globals.CivsAlive = first.World.Globals.CivsAlive.With(seat);
            var client = second.World.RemoteEntities!;
            ulong before = guestRandom.Draws;
            Assert.Null(client.NewCivilization(seat));
            Until(() => host.Inbox.Received(95) == 1);
            Assert.True(host.Inbox.DispatchPaused);
            Assert.True(remote.Chat.Show());
            Assert.True(remote.Chat.Send([a.LocalCivilization], "After placement"));
            for (int frame = 0; frame < 30; frame++)
            {
                ulong previous = hostRandom.Draws;
                local.PumpClock();
                host.Pump(tick++);
                Assert.Equal(previous + 128, hostRandom.Draws);
                Assert.True(host.Inbox.DispatchPaused);
                Assert.Equal(0, host.Inbox.Received(104));
            }
            local.PumpClock();
            Assert.False(host.Inbox.DispatchPaused);
            Until(() => guest.Inbox.Received(97) == 1 && guest.Inbox.Priority == 0 && guest.Inbox.Ordinary == 0 &&
                local.Chat.History.EndsWith("After placement", StringComparison.Ordinal));
            Assert.Equal(0, client.NewCivilization(seat));
            Assert.False(first.World.Globals.CivsAlive.Contains(seat));
            Assert.Equal(before, guestRandom.Draws);
            return;
        }
        if (attack is >= 90 and <= 99)
        {
            CheckServerWait(attack, second, remote, guest, b.LocalCivilization, tick, ref now);
            return;
        }
        if (opponents == 0)
        {
            Assert.True(local.Chat.Show());
            Assert.Empty(remote.Chat.History);
            Assert.False(local.Chat.Send([], "No recipient"));
            Assert.True(local.Chat.Send([b.LocalCivilization], "Hello, Lee!"));
            Until(() => remote.Chat.Unread == 1);
            Assert.EndsWith("Hello, Lee!", remote.Chat.History);
            Assert.True(remote.Chat.Show());
            Assert.Equal(0, remote.Chat.Unread);
            local.Chat.Mute(b.LocalCivilization, true);
            Assert.True(remote.Chat.Send([a.LocalCivilization], "Muted"));
            remote.Chat.Anonymous = true;
            Assert.True(remote.Chat.Send([a.LocalCivilization], "Anonymous reply"));
            Until(() => local.Chat.History.EndsWith("Anonymous reply", StringComparison.Ordinal));
            Assert.DoesNotContain("Muted", local.Chat.History);
            Assert.Contains("From Anonymous", local.Chat.History);
            local.Chat.MuteAnonymous = true;
            Assert.True(remote.Chat.Send([a.LocalCivilization], "Suppressed"));
            local.Chat.Mute(b.LocalCivilization, false);
            remote.Chat.Anonymous = false;
            Assert.True(remote.Chat.Send([a.LocalCivilization], "Named reply"));
            Until(() => local.Chat.History.EndsWith("Named reply", StringComparison.Ordinal));
            Assert.DoesNotContain("Suppressed", local.Chat.History);
            var folder = Directory.CreateTempSubdirectory("m6-chat-");
            try
            {
                var files = new DesktopChatFiles(folder.FullName, "Ada", a.LocalCivilization);
                var peerFiles = new DesktopChatFiles(folder.FullName, "Ada", b.LocalCivilization);
                Assert.Equal(8192, files.Capacity());
                var profile = Path.Combine(files.DirectoryPath, "CIV.INI");
                File.WriteAllText(profile, "[Civilization Gold]\nChatShowSize=58000\nOther=1");
                Assert.Equal(57344, files.Capacity());
                Assert.Contains("Other=1", File.ReadAllText(profile));
                files.Write(new string('A', 8192) + "é");
                local.Chat.Configure(8192, files.History, files.Write, files.Macro);
                Assert.Equal(8192, local.Chat.History.Length);
                Assert.EndsWith("é", local.Chat.History);
                Assert.Empty(peerFiles.History(8192));
                Assert.Empty(new DesktopChatFiles(folder.FullName, "Lee", a.LocalCivilization).History(8192));
                Assert.Null(local.Chat.Macro(690));
                File.WriteAllText(Path.Combine(files.DirectoryPath, "chatmac1.txt"), "First\r\nSecond\r\n");
                File.WriteAllText(Path.Combine(files.DirectoryPath, "chatmac2.txt"), "One\nTwo");
                Assert.Equal("First", local.Chat.Macro(690));
                Assert.Equal("One", local.Chat.Macro(691));
                Assert.Equal("Second", local.Chat.Macro(690));
                Assert.Equal("wo", local.Chat.Macro(691));
                Assert.Equal("First", local.Chat.Macro(690));
                Assert.Null(local.Chat.Macro(692));
                var firstAdjective = local.Chat.Macro(688);
                var secondAdjective = local.Chat.Macro(688);
                Assert.Equal(firstAdjective, local.Chat.Macro(688));
                Assert.NotEqual(firstAdjective, secondAdjective);
                Assert.EndsWith("Ada ", local.Chat.Macro(689));
                Assert.EndsWith("Lee ", local.Chat.Macro(689));
                local.Chat.LogSession();
                Assert.Equal(local.Chat.History, files.History(8192));
                local.Chat.SaveOnClose = true;
                local.Chat.Close();
                Assert.Empty(files.History(8192));
                Assert.Empty(local.Chat.History);
                Assert.True(local.Chat.Show());
            }
            finally { folder.Delete(true); }
        }
        else
        {
            // Chieftain grants contact even with ChatFromStart disabled.
            Assert.Equal(b.LocalCivilization, Assert.Single(local.Chat.Contacts()).Civilization);
            Assert.Equal(a.LocalCivilization, Assert.Single(remote.Chat.Contacts()).Civilization);
            ref var contact = ref second.World.Civilizations[a.LocalCivilization].Treaties[b.LocalCivilization];
            contact.Contact = false;
            Assert.Empty(remote.Chat.Contacts());
            contact.Contact = true;
        }
        var one = local.Player!;
        var two = remote.Player!;
        bool cancel = false;
        bool prompts = opponents == 0 && !interrupt && !transfer && attack == 0 && !assets && !diplomacy;
        int notices = 0, closures = 0;
        HashSet<NetworkTurns> introduced = [], prompted = [];
        if (prompts)
        {
            local.ShowTurnPrompts = remote.ShowTurnPrompts = true;
            var order = new List<string>();
            Action? completion = null;
            void Begin(NetworkTurns turns) => turns.Drag.Begin(
                finish => { order.Add("post"); completion = finish; },
                () => { order.Add("release"); Assert.True(turns.Drag.Active); turns.Drag.End(); });
            Begin(local);
            Until(() => { local.PumpClock(); return guest.Inbox.Received(93) == 1; });
            now = 10334;
            local.PumpClock();
            Assert.True(local.Drag.Active);
            now = 10350;
            local.Drag.Input();
            Assert.False(local.Drag.Active);
            Assert.Equal(["post", "release"], order);
            Assert.Equal(0, guest.Inbox.Received(94));
            completion!();
            Until(() => { local.PumpClock(); return guest.Inbox.Received(94) == 1; });
            order.Clear();
            Begin(remote);
            now += 10500;
            remote.PumpClock();
            Assert.False(remote.Drag.Active);
            Assert.Equal(["post", "release"], order);
            completion!();
            order.Clear();
            Begin(remote);
            var packet = Messages.Encode(new(new(94), new([])));
            for (int n = 0; n < 33; n++)
            { guest.Inbox.Secure(new(0, packet, [], [])); }
            Assert.True(remote.Drag.Active);
            guest.Inbox.Secure(new(0, packet, [], []));
            Assert.False(remote.Drag.Active);
            Assert.Equal(["post", "release"], order);
            completion!();
            Until(() => guest.Inbox.Priority == 0);
            Assert.Equal(0, host.Inbox.Received(93));
            Assert.Equal(0, host.Inbox.Received(94));
            local.CloseTimerWindows += () => closures++;
            first.World.Casualties[a.LocalCivilization].Count = 1;
        }
        int[] dispatched = new int[169];
        var historians = new List<int>();
        void Count(ushort sender, Message packet) => dispatched[packet.Header.Kind]++;
        host.Inbox.Dispatch += Count;
        guest.Inbox.Dispatch += Count;
        List<string> outcomes = [];
        List<int> thronePrompts = [];
        bool checkDrain = prompts;
        Queue<int> choices = new();
        void Run(SessionRuntime runtime, NetworkTurns turns, string name, params NamedValue[] args)
        {
            var player = turns.Player!;
            var command = player.Submit(new(name, new(args)));
            Assert.NotEqual(CommandStatus.Rejected, command.Status);
            if (checkDrain)
            {
                checkDrain = false;
                Assert.Same(first, runtime);
                int before = runtime.World.Globals.Turn;
                Assert.True(host.Inbox.Enqueue(1, Messages.Encode(new(new(94), new([])))));
                Assert.True(host.Inbox.Enqueue(1, Messages.Encode(new(new(116), new([])))));
                for (int pass = 0; pass < 3; pass++)
                {
                    runtime.AdvanceOne();
                    Assert.Equal(before, runtime.World.Globals.Turn);
                    Assert.False(player.Result(command.Correlation.Command)!.Status.Terminal());
                }
            }
            Until(() =>
            {
                command = player.Result(command.Correlation.Command)!;
                if (command.Status.Terminal())
                {
                    return true;
                }
                if (attack == 72 && command.Interaction is { } history && ScoreDisplay.Read(history.Spec) is ScoreDisplay.Chronicle chronicle)
                {
                    historians.Add(runtime.World.Multiplayer.LocalHuman);
                    Assert.Single(chronicle.Rows, row => row.Local);
                    Assert.True(player.Reply(history.Id, 0).Accepted);
                    Assert.False(player.Reply(history.Id, 0).Accepted);
                }
                else if (retirement && command.Interaction is { } report)
                {
                    outcomes.Add(report.Spec.Prompt);
                    Assert.True(outcomes.Count < 30);
                    Assert.True(player.Reply(report.Id, report.Spec.Choices[0]).Accepted);
                }
                else if (throne.HasValue && command.Interaction is { } advance
                    && (advance.Spec.Prompt == "Choose the next advance."
                        || advance.Spec.Prompt.StartsWith("Your civilization has reached", StringComparison.Ordinal)))
                { Assert.True(player.Reply(advance.Id, advance.Spec.Choices[0]).Accepted); }
                else if (throne.HasValue && command.Interaction is { } room && room.Spec.Prompt.StartsWith("Throne room", StringComparison.Ordinal))
                {
                    thronePrompts.Add(runtime.World.Multiplayer.LocalHuman);
                    Assert.True(player.Reply(room.Id, -1).Accepted);
                    Assert.False(player.Reply(room.Id, -1).Accepted);
                }
                else if (prompts && command.Interaction is { } intro && intro.Spec.Prompt.StartsWith("In the Beginning", StringComparison.Ordinal))
                {
                    Assert.True(introduced.Add(turns));
                    Assert.Equal(!simultaneous && turns == remote, prompted.Contains(turns));
                    Assert.Equal(0, runtime.World.Multiplayer.Saved.Introduced[runtime.World.Multiplayer.LocalHuman]);
                    Assert.Contains(player.ObserveSinglePlayer()!.Civilization, intro.Spec.Prompt);
                    Assert.True(player.Reply(intro.Id, 0).Accepted);
                    Assert.False(player.Reply(intro.Id, 0).Accepted);
                }
                else if (prompts && command.Interaction is { } notice && notice.Spec.Prompt.Contains("it is your turn.", StringComparison.Ordinal))
                {
                    if (!simultaneous && prompted.Contains(turns))
                    { Assert.EndsWith("0:30", turns.TimerText); }
                    if (prompted.Add(turns))
                    {
                        bool alreadyShown = simultaneous || turns == local;
                        Assert.Equal(alreadyShown, introduced.Contains(turns));
                        Assert.Equal(alreadyShown ? 1 : 0, runtime.World.Multiplayer.Saved.Introduced[runtime.World.Multiplayer.LocalHuman]);
                    }
                    Assert.Equal(simultaneous, notice.Spec.Prompt.Contains("at the same time", StringComparison.Ordinal));
                    notices++;
                    if (notice.Spec.Choices.Count == 2)
                    {
                        Assert.Contains("one unit", notice.Spec.Prompt);
                        Assert.True(player.Reply(notice.Id, 1).Accepted);
                    }
                    else if (notices == 2)
                    {
                        now += 20000;
                        turns.PumpClock();
                        Assert.Equal(notice.Id, player.Result(command.Correlation.Command)!.Interaction!.Id);
                        now += 17;
                        turns.PumpClock();
                        Assert.Null(player.Result(command.Correlation.Command)!.Interaction);
                        Assert.False(player.Reply(notice.Id, 0).Accepted);
                    }
                    else { Assert.True(player.Reply(notice.Id, 0).Accepted); }
                }
                else if (command.Interaction is { } question && choices.TryDequeue(out int answer))
                {
                    Assert.Contains(answer, question.Spec.Choices);
                    Assert.True(player.Reply(question.Id, answer).Accepted);
                }
                else if (command.Interaction is { } prompt && name == NetworkTurns.Found)
                {
                    var response = cancel ? player.Cancel(command.Correlation.Command) : prompt.Spec.TextInput == null ? player.Reply(prompt.Id, 0)
                        : player.Reply(prompt.Id, 0, "New Town");
                    Assert.True(response.Accepted, response.Code);
                }
                else
                {
                    Assert.True(command.Status != CommandStatus.AwaitingInteraction, command.Interaction?.Spec.ToString());
                }
                runtime.AdvanceOne();
                return false;
            });
            Assert.True(command.Status == CommandStatus.Completed, command.Code);
            turns.Synchronize();
        }
        void Move(SessionRuntime runtime, NetworkTurns turns, SessionRuntime peer)
        {
            var world = runtime.World;
            var active = turns.Player!.ObserveSinglePlayer()!.ActiveUnit!;
            var target = active.Value;
            var from = world.Entities.Units.At(target.Slot).Position;
            for (int i = 0; i < 8; i++)
            {
                (int x, int y)[] directions = [(1, -1), (2, 0), (1, 1), (0, 2), (-1, 1), (-2, 0), (-1, -1), (0, -2)];
                var to = new MapPoint(from.X + directions[i].x, from.Y + directions[i].y);
                if (!world.Map.Geometry.InBounds(to) || world.Map.TileAt(to).Terrain == Terrain.Ocean || world.Map.Hut(to))
                {
                    continue;
                }
                var viewer = runtime == first ? remote : local;
                var drawings = new List<NetworkDrawing>();
                var owners = new List<ArgumentMessage>();
                var monitor = runtime == first ? guest.Inbox : host.Inbox;
                void ObserveOwner(ushort _, Message packet)
                {
                    if (packet.Header.Kind == 148)
                    { owners.Add(Messages.DecodeArguments(Messages.Encode(packet))); }
                }
                if (prompts)
                {
                    monitor.Dispatch += ObserveOwner;
                    viewer.Draw += drawings.Add;
                    foreach (var side in new[] { world, peer.World })
                    {
                        side.Globals.GameOptions.EnemyMoves = true;
                        side.Map.TileAt(from).Owner = null;
                        side.Map.Mutate(new TileChange.Revelation(from, world.Globals.HumanPlayers));
                        side.Map.Mutate(new TileChange.Revelation(to, world.Globals.HumanPlayers));
                        side.Entities.Units.At(target.Slot).Visibility = world.Globals.HumanPlayers;
                    }
                }
                Run(runtime, turns, PlayerMovementCommands.Move, new("unit", new CommandValue.Unit(target)),
                    new("direction", new CommandValue.Integer(i)));
                Assert.Equal(to, world.Entities.Units.At(target.Slot).Position);
                Until(() => peer.World.Entities.Units.At(target.Slot).Position == to);
                if (prompts)
                {
                    Until(() => drawings.Count != 0);
                    monitor.Dispatch -= ObserveOwner;
                    int owner = world.Entities.Units.At(target.Slot).Owner.Value;
                    Assert.Equal([from.X, from.Y, owner, runtime == first ? 0 : 1, 0, 0], Assert.Single(owners).Arguments);
                    Assert.Equal((byte)owner, peer.World.Map.TileAt(from).Owner);
                    var drawing = Assert.Single(drawings);
                    Assert.Equal(112u, drawing.Kind);
                    Assert.Equal(from, drawing.Point);
                    Assert.Equal(to, drawing.Destination);
                    Assert.Equal(world.Entities.Units.At(target.Slot).Owner, drawing.Unit!.Value.Owner);
                    Assert.Null(drawing.Unit.Value.Target);
                    Assert.Equal(MapUnitDetails.Withheld, drawing.Unit.Value.Details);
                    var queue = runtime == first ? guest.Inbox : host.Inbox;
                    ushort sender = (ushort)(runtime == first ? 0 : 1);
                    void Inject(uint kind, int[] fields, byte[]? payload = null) =>
                        Assert.True(queue.Enqueue(sender, Messages.EncodeArguments(kind, fields, payload ?? [], 0)));
                    drawings.Clear();
                    var record = ClassicRecords.Encode(StateConversion.ToStored(world.Entities.Units.At(target.Slot)));
                    peer.World.Globals.GameOptions.EnemyMoves = false;
                    void FlipAfterReceipt(ushort _, Message packet)
                    {
                        if (packet.Header.Kind == 112)
                        { peer.World.Globals.GameOptions.EnemyMoves = !peer.World.Globals.GameOptions.EnemyMoves; }
                    }
                    queue.Dispatch += FlipAfterReceipt;
                    Inject(112, [target.Slot.Value, from.X, from.Y, i, -1, 1], record);
                    Inject(124, [to.X, to.Y, 1, 0, 0, 0]);
                    int abort = queue.Received(163);
                    Assert.True(queue.Enqueue(sender, Messages.Encode(new(new(163), new([])))));
                    Until(() => queue.Received(163) == abort + 2);
                    Assert.Equal(new uint[] { 124, 163 }, drawings.Select(d => d.Kind));
                    Assert.True(peer.World.Globals.GameOptions.EnemyMoves);
                    drawings.Clear();
                    Inject(112, [target.Slot.Value, from.X, from.Y, i, -1, 1], record);
                    Until(() => drawings.Count != 0);
                    Assert.Equal(112u, Assert.Single(drawings).Kind);
                    Assert.False(peer.World.Globals.GameOptions.EnemyMoves);
                    queue.Dispatch -= FlipAfterReceipt;
                    peer.World.Globals.GameOptions.EnemyMoves = true;
                    drawings.Clear();
                    var hidden = Enumerable.Range(0, peer.World.Map.Geometry.Area).Select(peer.World.Map.Geometry.Coordinates)
                        .First(p => !peer.World.Map.IsRevealedTo(p, peer.World.Multiplayer.LocalHuman));
                    Inject(125, [hidden.X, hidden.Y, 0, 0, 0, 0]);
                    Inject(113, [from.X, from.Y, 0, 0, 0, 0]);
                    Until(() => drawings.Count != 0);
                    Assert.Equal(113u, Assert.Single(drawings).Kind);
                    viewer.Draw -= drawings.Add;
                }
                Assert.Equal(target.Token, peer.World.Entities.Units.At(target.Slot).Token);
                Assert.Equal(world.Entities.Units.At(target.Slot).MovesUsed, peer.World.Entities.Units.At(target.Slot).MovesUsed);
                return;
            }
            throw new InvalidOperationException("No adjacent land for movement test.");
        }
        UnitSlot AddUnit(int owner, MapPoint at) => PlaceWarrior(first, local, owner, at);
        void CheckAlerts(bool byHost, params string[] phrases)
        {
            var player = (byHost ? remote : local).Player!;
            var receiving = byHost ? second : first;
            foreach (var phrase in phrases)
            {
                var command = player.Submit(new(NetworkTurns.Advance, new([])));
                Until(() =>
                {
                    receiving.AdvanceOne();
                    command = player.Result(command.Correlation.Command)!;
                    Assert.False(command.Status.Terminal(), command.Code);
                    return command.Interaction != null;
                });
                Assert.Contains(phrase, command.Interaction!.Spec.Prompt);
                if (foreignCaptures.HasValue)
                {
                    Assert.Equal(new CaptureDisplay(new((byte)receiving.World.Multiplayer.LocalHuman), new CitySlot(4), phrase),
                        CaptureDisplay.Read(command.Interaction.Spec));
                    Assert.Null(command.Interaction.Spec.CityReport);
                }
                if (phrase == "taken your knowledge")
                { Assert.Equal(RuleIllustrationKind.Technology, command.Interaction.Spec.Options[0].Illustration!.Kind); }
                if (phrase == "cannot be bribed")
                { Assert.Equal(new RuleIllustration(RuleIllustrationKind.Government, (int)Government.Democracy), command.Interaction.Spec.Options[0].Illustration); }
                if (phrase is "were identified" or "not identified")
                { Assert.Equal(new RuleIllustration(RuleIllustrationKind.Building, 39 + WonderIds.Manhattan), command.Interaction.Spec.Options[0].Illustration); }
                Assert.True(player.Reply(command.Interaction.Id, 0).Accepted);
                Until(() =>
                {
                    receiving.AdvanceOne();
                    return player.Result(command.Correlation.Command)!.Status.Terminal();
                });
                Assert.Equal(CommandStatus.Completed, player.Result(command.Correlation.Command)!.Status);
            }
        }
        void Attack()
        {
            bool byHost = attack % 2 == 1;
            bool bribe = attack is 5 or 6;
            bool treaty = attack is >= 33 and <= 36;
            bool sabotage = attack is >= 13 and <= 16, survives = attack is 13 or 14;
            var refuge = new MapPoint(20, 20);
            bool loses = attack is 3 or 4;
            var acting = byHost ? local : remote;
            var machine = byHost ? first : second;
            var world = first.World;
            int attacker = byHost ? a.LocalCivilization : b.LocalCivilization;
            int otherSeat = byHost ? b.LocalCivilization : a.LocalCivilization;
            bool allied = attack is >= 37 and <= 42;
            bool help = attack is 41 or 42;
            bool underAttack = attack is 37 or 38 || help;
            int defender = allied ? Enumerable.Range(1, 7).Single(c => world.Globals.CivsAlive.Contains(c) &&
                !world.Globals.HumanPlayers.Contains(c)) : otherSeat;
            var unit = acting.Player!.ObserveSinglePlayer()!.ActiveUnit!.Value;
            var from = world.Entities.Units.At(unit.Slot).Position;
            (int x, int y)[] directions = [(1, -1), (2, 0), (1, 1), (0, 2), (-1, 1), (-2, 0), (-1, -1), (0, -2)];
            var tiles = directions.Select(d => new MapPoint(from.X + d.x, from.Y + d.y)).ToArray();
            int direction = Array.FindIndex(tiles, p => world.Map.Geometry.InBounds(p) && world.Map.TileAt(p).Terrain != Terrain.Ocean &&
                !world.Map.Hut(p) && world.Map.UnitOwner(p) == null);
            Assert.True(direction >= 0);
            var target = tiles[direction];
            if (attack is >= 113 and <= 116)
            {
                bool sea = attack >= 115;
                int craft = sea ? UnitTypeIds.Trireme : simultaneous ? UnitTypeIds.StealthBomber : UnitTypeIds.Bomber;
                AddUnit(attacker, refuge);
                foreach (var side in new[] { first, second })
                {
                    var state = side.World;
                    ref var mover = ref state.Entities.Units.At(unit.Slot);
                    mover.Type = new((byte)craft);
                    mover.Counter = 1;
                    var rules = side.Process.Rules.Definitions;
                    rules.Units[craft] = rules.Units[craft] with
                    {
                        Movement = 3,
                        Range = 2,
                        Domain = sea ? RuleDomain.Sea : RuleDomain.Air,
                        Abilities = new() { CoastBound = sea }
                    };
                    if (sea)
                    {
                        rules.Cosmic = rules.Cosmic with { TriremeLossDenominator = 2 };
                        foreach (var point in directions.Select(d => new MapPoint(
                            state.Map.Geometry.WrapX(target.X + d.x, state.Globals.Rules.FlatWorld), target.Y + d.y))
                            .Append(target).Where(state.Map.Geometry.InBounds))
                        { state.Map.TileAt(point).Terrain = Terrain.Ocean; }
                    }
                    mover.MovesUsed = checked((byte)(UnitMovement.Allowance(state, rules, mover) - 1));
                }
                local.Synchronize();
                Until(() => second.World.Globals.UnitEnd == world.Globals.UnitEnd);
                var observing = byHost ? guestRandom : hostRandom;
                var rolling = byHost ? hostRandom : guestRandom;
                if (sea)
                {
                    for (int attempt = 0; ; attempt++)
                    {
                        Assert.True(attempt < 100);
                        var checkpoint = rolling.Capture();
                        if (rolling.PrimaryModulo(new ChoiceKey("test.coast", "fixture", attempt), 2) == 0)
                        {
                            rolling.Restore(checkpoint, checkpoint.Position.Draws);
                            break;
                        }
                    }
                }
                rolling.RecordChoices(512);
                ulong prior = observing.Draws;
                int request = sea ? 77 : 55, count = dispatched[request];
                List<MovementLossSound> cues = [], foreignCues = [];
                acting.LossSound += cues.Add;
                (byHost ? remote : local).LossSound += foreignCues.Add;
                int areas = 0;
                (byHost ? guest : host).Inbox.Dispatch += (_, packet) =>
                {
                    if (packet.Header.Kind != 117)
                    { return; }
                    var fields = Messages.DecodeArguments(Messages.Encode(packet)).Arguments;
                    if (fields[0] == target.X && fields[1] == target.Y)
                    { areas++; }
                };
                Run(machine, acting, PlayerMovementCommands.Move, new("unit", new CommandValue.Unit(unit)),
                    new("direction", new CommandValue.Integer(direction)));
                Assert.False(machine.World.Entities.Units.Live(unit.Slot));
                Until(() => areas > 0 && !first.World.Entities.Units.Live(unit.Slot) && !second.World.Entities.Units.Live(unit.Slot));
                Assert.Equal(byHost ? 0 : 1, dispatched[request] - count);
                Assert.Equal(sea ? 1 : 0, rolling.Capture().Trace!.Events.Count(c => c.Key.Site == "U05.coast-loss"));
                Assert.Empty(foreignCues);
                Assert.Equal(sea ? MovementLossSound.Sinking : simultaneous ? MovementLossSound.JetSputter :
                    MovementLossSound.EngineSputter, Assert.Single(cues));
                Assert.Equal(prior, observing.Draws);
                return;
            }
            if (attack is 111 or 112)
            {
                var guard = AddUnit(attacker, target);
                foreach (var side in new[] { first, second })
                {
                    var state = side.World;
                    ref var tile = ref state.Map.TileAt(target);
                    tile.Features |= MapFeatures.CitySite | MapFeatures.Fortification;
                    tile.Owner = (byte)attacker;
                    ref var plane = ref state.Entities.Units.At(unit.Slot);
                    plane.Type = new(UnitTypeIds.Bomber);
                    plane.Counter = 1;
                    var rules = side.Process.Rules.Definitions.Units;
                    rules[plane.Type.Value] = rules[plane.Type.Value] with { Attack = 3, Domain = RuleDomain.Air, Range = 2 };
                }
                local.Synchronize();
                Until(() => second.World.Entities.Units.Live(guard));
                int beforeBottom = dispatched[67], beforeReply = dispatched[68];
                int redraws = 0;
                (byHost ? guest : host).Inbox.Dispatch += (_, packet) =>
                {
                    if (packet.Header.Kind != 114)
                    { return; }
                    var fields = Messages.DecodeArguments(Messages.Encode(packet)).Arguments;
                    if (fields[0] == target.X && fields[1] == target.Y)
                    { redraws++; }
                };
                Run(machine, acting, PlayerMovementCommands.Move, new("unit", new CommandValue.Unit(unit)),
                    new("direction", new CommandValue.Integer(direction)));
                Assert.Equal(byHost ? 0 : 1, dispatched[67] - beforeBottom);
                Assert.Equal(byHost ? 0 : 1, dispatched[68] - beforeReply);
                Until(() => redraws > 0 && new[] { first, second }.All(side =>
                    side.World.Entities.Units.At(guard).Next == unit.Slot && side.World.Entities.Units.At(unit.Slot).Counter == 0));
                foreach (var side in new[] { first, second })
                {
                    ref var landed = ref side.World.Entities.Units.At(unit.Slot);
                    Assert.Equal(target, landed.Position);
                    Assert.Equal(guard, landed.Previous);
                    Assert.Null(landed.Next);
                    Assert.Equal(0, UnitMovement.Left(side.World, side.Process.Rules.Definitions, landed));
                }
                return;
            }
            if (attack is 109 or 110)
            {
                var diplomat = AddUnit(defender, target);
                world.Entities.Units.At(diplomat).Type = new(UnitTypeIds.Diplomat);
                foreach (var side in new[] { first, second })
                {
                    var state = side.World;
                    var rules = side.Process.Rules.Definitions.Units;
                    int mover = state.Entities.Units.At(unit.Slot).Type.Value;
                    rules[mover] = rules[mover] with { Attack = 2, Role = RuleRole.Attack };
                    rules[UnitTypeIds.Diplomat] = rules[UnitTypeIds.Diplomat] with { Role = RuleRole.Diplomacy };
                    DiplomaticRelations.Set(state, attacker, defender, new() { Contact = true, Peace = true });
                    state.Globals.CityEnd = 2;
                    state.Entities.Cities.SetEnd(2);
                    for (int index = 0; index < 2; index++)
                    {
                        int owner = index == 0 ? attacker : defender;
                        state.Civilizations[owner].CityCount = 1;
                        ref var city = ref state.Entities.Cities.Storage[index];
                        city.Token = new((uint)(100 + index));
                        city.Position = index == 0 ? from : refuge;
                        city.Owner = city.Founder = new((byte)owner);
                        city.Size = 3;
                        city.Name = index == 0 ? "Home" : "Haven";
                        state.Map.TileAt(city.Position).Features |= MapFeatures.CitySite;
                        state.Map.TileAt(city.Position).Owner = (byte)owner;
                    }
                }
                local.Synchronize();
                Until(() => second.World.Entities.Units.Live(diplomat));
                int sounds = 0;
                local.ExpulsionSound += () => sounds++;
                remote.ExpulsionSound += () => sounds++;
                var observing = byHost ? guestRandom : hostRandom;
                ulong prior = observing.Draws;
                int lifts = dispatched[75], placements = dispatched[69];
                List<ArgumentMessage> sent = [];
                List<ArgumentMessage> redraws = [];
                (byHost ? guest : host).Inbox.Dispatch += (_, packet) =>
                {
                    if (packet.Header.Kind == 106)
                    { sent.Add(Messages.DecodeArguments(Messages.Encode(packet))); }
                    if (packet.Header.Kind is 117 or 114)
                    { redraws.Add(Messages.DecodeArguments(Messages.Encode(packet))); }
                };
                choices.Enqueue(0);
                Run(machine, acting, PlayerMovementCommands.Move, new("unit", new CommandValue.Unit(unit)),
                    new("direction", new CommandValue.Integer(direction)));
                Assert.Empty(choices);
                Assert.Equal(refuge, machine.World.Entities.Units.At(diplomat).Position);
                Until(() => sent.Count > 0);
                var popup = Assert.Single(sent);
                Assert.Equal(95, popup.Arguments[0]);
                Assert.Equal(diplomat.Value, popup.Arguments[3]);
                Assert.Equal(1, sounds);
                CheckAlerts(byHost, "Haven");
                Assert.Equal(2, sounds);
                Assert.Equal(prior, observing.Draws);
                Assert.Equal(byHost ? 0 : 1, dispatched[75] - lifts);
                Assert.Equal(byHost ? 0 : 2, dispatched[69] - placements);
                Assert.Contains(redraws, p => p.Header.Kind == 117 && p.Arguments[0] == from.X &&
                    p.Arguments[1] == from.Y && p.Arguments[2] == attacker);
                Assert.Contains(redraws, p => p.Header.Kind == 114 && p.Arguments[0] == target.X && p.Arguments[1] == target.Y);
                Until(() => new[] { first, second }.All(side => side.World.Entities.Units.At(diplomat).Position == refuge &&
                    side.World.Entities.Units.At(diplomat).Visibility.Count == 0));
                foreach (var side in new[] { first, second })
                { Assert.Equal(from, side.World.Entities.Units.At(unit.Slot).Position); }
                return;
            }
            if (attack is >= 83 and <= 86)
            {
                bool food = attack >= 85;
                foreach (var side in new[] { first, second })
                {
                    var state = side.World;
                    var definitions = side.Process.Rules.Definitions;
                    ref var trader = ref state.Entities.Units.At(unit.Slot);
                    state.Calculation.FoodRows = 7;
                    if (food)
                    { trader.Type = new(UnitTypeIds.Freight); }
                    int tradeType = trader.Type.Value;
                    definitions.Units[tradeType] = definitions.Units[tradeType] with { Role = RuleRole.Trade };
                    trader.Home = new(0);
                    trader.Counter = food ? byte.MaxValue : (byte)0;
                    state.Globals.CityEnd = 2;
                    state.Entities.Cities.SetEnd(2);
                    for (ushort index = 0; index < 2; index++)
                    {
                        int owner = index == 0 ? attacker : defender;
                        state.Civilizations[owner].CityCount = 1;
                        ref var market = ref state.Entities.Cities.Storage[index];
                        market.Token = new((uint)(100 + index));
                        market.Position = index == 0 ? from : target;
                        market.Owner = market.Founder = new((byte)owner);
                        market.Size = 3;
                        market.Name = index == 0 ? "Home" : "Haven";
                        market.BaseTrade = 24;
                        for (int i = 0; i < 3; i++)
                        { market.Supplies[i] = (sbyte)(i + 1); market.Demands[i] = -1; }
                        state.Map.TileAt(market.Position).Features |= MapFeatures.CitySite;
                        state.Map.TileAt(market.Position).Owner = (byte)owner;
                    }
                }
                var observer = byHost ? guestRandom : hostRandom;
                var draws = byHost ? hostRandom : guestRandom;
                draws.RecordChoices(512);
                List<bool> cues = [];
                (byHost ? remote : local).TradeSound += cues.Add;
                ulong prior = observer.Draws;
                var destination = byHost ? second : first;
                List<int> sent = [];
                (byHost ? guest : host).Inbox.Dispatch += (_, packet) =>
                {
                    if (packet.Header.Kind == 106)
                    { sent.Add(Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0]); }
                };
                int gold = world.Civilizations[attacker].Gold;
                Run(machine, acting, PlayerMovementCommands.Move, new("unit", new CommandValue.Unit(unit)),
                    new("direction", new CommandValue.Integer(direction)));
                Assert.False(machine.World.Entities.Units.Live(unit.Slot));
                Until(() => !destination.World.Entities.Units.Live(unit.Slot) && sent.Count >= (food ? 1 : 2)
                    && destination.World.Entities.Cities.Storage[0].RouteCount == 1);
                Assert.Equal(food ? new[] { 16 } : [15, 17], sent);
                Assert.Equal(prior, observer.Draws);
                Assert.Equal(food ? 0 : 3, draws.Capture().Trace!.Events.Count(c => c.Key.Site == "C07.delivery-return"));
                Assert.Equal(machine.World.Civilizations[attacker].Gold, destination.World.Civilizations[attacker].Gold);
                Assert.Equal(!food, world.Civilizations[attacker].Gold > gold);
                Assert.Equal(food ? 0 : 1, destination.World.Entities.Cities.Storage[1].RouteCount);
                Assert.Equal(food ? 14 : 0, destination.World.Entities.Cities.Storage[1].FoodBox);
                CheckAlerts(byHost, food ? ["Haven"] : ["Haven", "Home"]);
                Assert.Equal(food, Assert.Single(cues));
                return;
            }
            if (attack is >= 77 and <= 82)
            {
                bool risk = attack >= 79, down = attack is 79 or 80;
                if (risk)
                {
                    var enemy = AddUnit(defender, tiles.First(p => p != target && world.Map.Geometry.InBounds(p)
                        && world.Map.UnitOwner(p) == null));
                    local.Synchronize();
                    Until(() => second.World.Entities.Units.Live(enemy));
                }
                foreach (var side in new[] { first, second })
                {
                    var state = side.World;
                    var definitions = side.Process.Rules.Definitions;
                    definitions.Units[2] = definitions.Units[2] with { Role = RuleRole.AirSuperiority, Movement = 12 };
                    state.Civilizations[attacker].Treaties[defender].War = true;
                    state.Globals.CityEnd = 2;
                    state.Entities.Cities.SetEnd(2);
                    state.Civilizations[attacker].CityCount = 2;
                    for (ushort index = 0; index < 2; index++)
                    {
                        ref var airport = ref state.Entities.Cities.Storage[index];
                        airport.Token = new((uint)(100 + index));
                        airport.Position = index == 0 ? from : target;
                        airport.Owner = airport.Founder = new((byte)attacker);
                        airport.Size = 3;
                        airport.Name = index == 0 ? "Home" : "Haven";
                        state.Map.TileAt(airport.Position).Features |= MapFeatures.CitySite;
                        state.Map.TileAt(airport.Position).Owner = (byte)attacker;
                        BuildingQueries.SetBuilding(state, new(index), BuildingIds.Airport, true);
                    }
                }
                var observer = byHost ? guestRandom : hostRandom;
                var draws = byHost ? hostRandom : guestRandom;
                ulong prior = observer.Draws;
                choices.Enqueue(1);
                if (risk)
                {
                    choices.Enqueue(1);
                    for (int attempt = 0; ; attempt++)
                    {
                        Assert.True(attempt < 100);
                        var checkpoint = draws.Capture();
                        if ((draws.PrimaryModulo(new ChoiceKey("test.airlift", "fixture", attempt), 6) == 0) == down)
                        {
                            draws.Restore(checkpoint, checkpoint.Position.Draws);
                            break;
                        }
                    }
                }
                int relocations = host.Inbox.Received(69);
                draws.RecordChoices(512);
                Run(machine, acting, LocalGameplaySession.Airlift, new NamedValue("unit", new CommandValue.Unit(unit)));
                Assert.Empty(choices);
                Assert.Equal(relocations + (byHost ? 0 : 1), host.Inbox.Received(69));
                Assert.Equal(prior, observer.Draws);
                Assert.Equal(risk ? 1 : 0, draws.Capture().Trace!.Events.Count(c => c.Key.Site == "U05.player-airlift"));
                var destination = byHost ? second : first;
                Until(() => destination.World.Entities.Cities.Storage[1].Flags.Airlifted &&
                    (down ? !destination.World.Entities.Units.Live(unit.Slot) : destination.World.Entities.Units.At(unit.Slot).Position == target));
                foreach (var state in new[] { world, second.World })
                {
                    Assert.True(state.Entities.Cities.Storage[0].Flags.Airlifted);
                    Assert.True(state.Entities.Cities.Storage[1].Flags.Airlifted);
                    Assert.Equal(!down, state.Entities.Units.Live(unit.Slot));
                    if (!down)
                    { Assert.Equal(target, state.Entities.Units.At(unit.Slot).Position); }
                }
                return;
            }
            if (attack is >= 73 and <= 76)
            {
                bool show = attack <= 74;
                foreach (var side in new[] { first, second })
                {
                    var state = side.World;
                    var definitions = side.Process.Rules.Definitions;
                    definitions.Cosmic = definitions.Cosmic with { ParadropRange = 6 };
                    state.Entities.Units.At(unit.Slot).Type = new(UnitTypeIds.Paratroopers);
                    state.Map.TileAt(from).Features |= MapFeatures.CitySite;
                    state.Globals.RevealMap = 1;
                    state.Globals.GameOptions.EnemyMoves = show;
                }
                var observer = byHost ? guestRandom : hostRandom;
                var draws = byHost ? hostRandom : guestRandom;
                var queue = (byHost ? guest : host).Inbox;
                var viewer = byHost ? remote : local;
                var destination = byHost ? second : first;
                ulong prior = observer.Draws;
                draws.RecordChoices(512);
                var relay = new List<uint>();
                var slides = new List<NetworkDrawing>();
                viewer.Draw += drawing => { if (drawing.Kind == 112) { slides.Add(drawing); } };
                queue.Dispatch += (_, packet) =>
                {
                    if (packet.Header.Kind is not (112 or 114 or 106)) { return; }
                    relay.Add(packet.Header.Kind);
                    if (packet.Header.Kind != 112) { return; }
                    var slide = Messages.DecodeArguments(Messages.Encode(packet));
                    Assert.Equal([unit.Slot.Value, target.X, target.Y, slide.Arguments[3], -1, 0], slide.Arguments);
                    var moved = StateConversion.ToLive(ClassicRecords.DecodeStoredUnit(slide.Payload.ToArray()));
                    Assert.Equal(target, moved.Position);
                    Assert.False(moved.Flags.Paradropped);
                };
                int lifts = host.Inbox.Received(75), relocations = host.Inbox.Received(69);
                Run(machine, acting, LocalGameplaySession.Paradrop, new("unit", new CommandValue.Unit(unit)),
                    new("x", new CommandValue.Integer(target.X)), new("y", new CommandValue.Integer(target.Y)));
                Assert.True(machine.World.Entities.Units.At(unit.Slot).Flags.Paradropped);
                Assert.Equal(lifts + (byHost ? 0 : 1), host.Inbox.Received(75));
                Assert.Equal(relocations + (byHost ? 0 : 1), host.Inbox.Received(69));
                Until(() => destination.World.Entities.Units.At(unit.Slot).Flags.Paradropped && viewer.PendingDrawings == 0);
                Assert.Equal(target, destination.World.Entities.Units.At(unit.Slot).Position);
                Assert.Equal(prior, observer.Draws);
                Assert.Contains(draws.Capture().Trace!.Events, c => c.Key.Site == "U05.paradrop-approach");
                Assert.Equal(show ? new uint[] { 114, 112 } : [114u], relay);
                if (show)
                { Assert.Equal(target, Assert.Single(slides).Destination); }
                else
                { Assert.Empty(slides); }
                return;
            }
            if (attack is >= 68 and <= 71)
            {
                bool barbarians = attack >= 70;
                int owner = barbarians ? 0 : attacker;
                int count = barbarians ? 2 : 1;
                int step = Enumerable.Range(0, 4).First(n => new[] { n, n + 4 }.All(j =>
                {
                    var p = new MapPoint(target.X + directions[j].x, target.Y + directions[j].y);
                    return world.Map.Geometry.InBounds(p) && world.Map.UnitOwner(p) == null && p != from;
                }));
                var sites = barbarians ? new[] { step, step + 4 }.Select(j =>
                    new MapPoint(target.X + directions[j].x, target.Y + directions[j].y)).ToArray() : [target];
                for (ushort seed = 0; seed < 32; seed++)
                {
                    world.Map.PatternSeed = second.World.Map.PatternSeed = seed;
                    if (world.Map.HutCandidate(target)) { break; }
                }
                foreach (var state in new[] { world, second.World })
                {
                    state.Map.TileAt(target).Owner = null;
                    if (barbarians)
                    {
                        state.Globals.Turn = (short)(80 + step);
                        foreach (var p in sites)
                        { state.Map.TileAt(p).Terrain = Terrain.Grassland; }
                    }
                    Assert.True(state.Map.Hut(target));
                }
                var draws = byHost ? hostRandom : guestRandom;
                var observer = byHost ? guestRandom : hostRandom;
                ulong prior = observer.Draws;
                for (int attempt = 0; ; attempt++)
                {
                    Assert.True(attempt < 100);
                    var checkpoint = draws.Capture();
                    if (draws.PrimaryModulo(new ChoiceKey("test.hut", "fixture", attempt), 5) == (barbarians ? 3 : 1))
                    {
                        draws.Restore(checkpoint, checkpoint.Position.Draws);
                        break;
                    }
                }
                draws.RecordChoices(512);
                int start = world.UnitTotals[owner];
                int requests = host.Inbox.Received(61);
                uint redraw = barbarians ? 114u : 117u;
                int areas = (byHost ? guest : host).Inbox.Received(redraw);
                Run(machine, acting, PlayerMovementCommands.Move, new("unit", new CommandValue.Unit(unit)),
                    new("direction", new CommandValue.Integer(direction)));
                Assert.Equal(target, machine.World.Entities.Units.At(unit.Slot).Position);
                Assert.Single(draws.Capture().Trace!.Events, c => c.Key.Site == "W06.hut-outcome");
                Assert.Equal(prior, observer.Draws);
                Assert.Equal(requests + (byHost ? 0 : count), host.Inbox.Received(61));
                Until(() => (byHost ? guest : host).Inbox.Received(redraw) >= areas + count &&
                    first.World.UnitTotals[owner] >= start + count && second.World.UnitTotals[owner] >= start + count);
                foreach (var state in new[] { world, second.World })
                {
                    Assert.False(state.Map.Hut(target));
                    Assert.Equal(start + count, state.UnitTotals[owner]);
                    var pool = state.Entities.Units;
                    foreach (var site in sites)
                    {
                        var reward = Enumerable.Range(0, pool.End).Single(i => i != unit.Slot.Value &&
                            pool.Storage[i].Token.Occupied && pool.Storage[i].Position == site);
                        Assert.Equal(owner, pool.Storage[reward].Owner.Value);
                        Assert.Equal(world.Entities.Units.Storage[reward].Type, second.World.Entities.Units.Storage[reward].Type);
                        Assert.Null(pool.Storage[reward].Home);
                    }
                }
                return;
            }
            if (loses)
            {
                AddUnit(attacker, tiles.First(p => p != target && world.Map.Geometry.InBounds(p) &&
                    world.Map.TileAt(p).Terrain != Terrain.Ocean && world.Map.UnitOwner(p) == null));
            }
            bool nuclear = attack is >= 55 and <= 58, intercept = attack is 57 or 58;
            var impact = directions.Select(d => new MapPoint(world.Map.Geometry.WrapX(target.X + d.x, world.Globals.Rules.FlatWorld),
                target.Y + d.y)).Where(world.Map.Geometry.InBounds).ToArray();
            bool ships = attack is 45 or 46;
            bool stacked = attack is 43 or 44;
            if (stacked)
            { AddUnit(defender, target); }
            var slot = AddUnit(defender, target);
            int type = world.Entities.Units.At(unit.Slot).Type.Value;
            foreach (var side in new[] { first, second })
            {
                var rules = side.Process.Rules.Definitions.Units;
                rules[type] = rules[type] with { Attack = (byte)(loses ? 1 : 90), Firepower = (byte)(loses ? 1 : 10), Role = RuleRole.Attack };
                if (bribe)
                {
                    rules[type] = rules[type] with { Attack = 0, Role = RuleRole.Diplomacy };
                    side.World.Civilizations[attacker].Gold = 1000;
                }
                if (sabotage)
                {
                    var state = side.World;
                    state.Globals.Rules = GameRules.Normal;
                    state.Entities.Units.At(unit.Slot).Type = new(UnitTypeIds.Spy);
                    state.Entities.Units.At(unit.Slot).Flags.Veteran = false;
                    state.Globals.CityEnd = 1;
                    state.Entities.Cities.SetEnd(1);
                    ref var city = ref state.Entities.Cities.Storage[0];
                    city.Token = new(100);
                    city.Position = refuge;
                    state.Map.TileAt(refuge).Features |= MapFeatures.CitySite;
                    state.Map.TileAt(refuge).Owner = (byte)attacker;
                    city.Owner = city.Founder = new((byte)attacker);
                    city.Size = 3;
                    city.Name = "Refuge";
                    city.KnownTo = state.Globals.HumanPlayers;
                    state.Civilizations[attacker].CityCount = 1;
                    state.Civilizations[attacker].TotalCitySize = 3;
                }
                if (nuclear)
                {
                    var state = side.World;
                    state.Globals.RevealMap = 1;
                    rules[type] = rules[type] with { Attack = 99, Domain = RuleDomain.Air, Range = 1 };
                    state.Globals.CityEnd = 1;
                    state.Entities.Cities.SetEnd(1);
                    ref var city = ref state.Entities.Cities.Storage[0];
                    city.Token = new(100);
                    city.Position = target;
                    state.Map.TileAt(target).Features |= MapFeatures.CitySite;
                    state.Map.TileAt(target).Owner = (byte)defender;
                    city.Owner = city.Founder = new((byte)defender);
                    city.Size = 6;
                    city.Name = "Haven";
                    city.KnownTo = state.Globals.HumanPlayers;
                    state.Civilizations[defender].CityCount = 1;
                    state.Civilizations[defender].TotalCitySize = 6;
                    foreach (var point in impact)
                    {
                        ref var tile = ref state.Map.TileAt(point);
                        tile.Terrain = Terrain.Plains;
                        tile.Features |= MapFeatures.Road | MapFeatures.Fortification;
                        for (int viewer = 1; viewer < 8; viewer++)
                        { state.Map.Remembered(viewer, point) = MapFeatures.None; }
                    }
                    if (intercept) { BuildingQueries.SetBuilding(state, new(0), BuildingIds.SdiDefense, true); }
                }
                if (ships) { rules[2] = rules[2] with { Domain = RuleDomain.Sea }; }
                if (loses) { rules[2] = rules[2] with { Defense = 90, Firepower = 10 }; }
                side.World.Civilizations[attacker].LastContactTurn[defender] = world.Globals.Turn;
                side.World.Civilizations[defender].LastContactTurn[attacker] = world.Globals.Turn;
                side.World.Civilizations[attacker].Treaties[defender].Contact = true;
                side.World.Civilizations[defender].Treaties[attacker].Contact = true;
                side.World.Civilizations[attacker].Treaties[defender].War = true;
                side.World.Civilizations[defender].Treaties[attacker].War = !treaty;
                side.World.Civilizations[defender].Treaties[attacker].Ceasefire = attack is 35 or 36;
                if (allied)
                {
                    side.World.Globals.RevealMap = 1;
                    side.World.Civilizations[defender].Treaties[attacker].Peace = true;
                    // Without prior contact the ally does not enter the war
                    // automatically. The recipient can still hear the appeal.
                    if (underAttack)
                    { side.World.Civilizations[otherSeat].Treaties[attacker].Contact = false; }
                    int ally = underAttack ? defender : attacker;
                    side.World.Civilizations[otherSeat].Treaties[ally].Alliance = true;
                    side.World.Civilizations[ally].Treaties[otherSeat].Alliance = true;
                }
            }
            local.Synchronize();
            Until(() => second.World.Entities.Units.Live(slot));
            var observerRandom = byHost ? guestRandom : hostRandom;
            var attackerRandom = byHost ? hostRandom : guestRandom;
            ulong before = observerRandom.Draws, attackStart = attackerRandom.Draws;
            if (sabotage)
            {
                // Pick the next low bit on the acting machine only, retaining
                // the independent observer stream for the no-reroll assertion.
                for (int attempt = 0; ; attempt++)
                {
                    Assert.True(attempt < 100);
                    var checkpoint = attackerRandom.Capture();
                    if (attackerRandom.PrimaryModulo(new ChoiceKey("test.spy", "fixture", attempt), 2) == (survives ? 1 : 0))
                    {
                        attackerRandom.Restore(checkpoint, checkpoint.Position.Draws);
                        break;
                    }
                }
                attackStart = attackerRandom.Draws;
            }
            if (bribe)
            {
                int prior = machine.World.Civilizations[defender].Gold;
                var inbox = (byHost ? guest : host).Inbox;
                int reports = inbox.Received(106);
                var initial = machine.World.Civilizations[attacker].Government;
                machine.World.Civilizations[attacker].Government = Government.Democracy;
                foreach (bool autoplay in new[] { true, false })
                {
                    machine.World.Multiplayer.Saved.AutoplayActive = autoplay;
                    using var refused = acting.Gameplay.Missions.Units.Bribe(unit.Slot.Value, defender, "network/democracy");
                    Assert.Null(refused.Resume());
                    Assert.Equal(0, refused.Result);
                }
                machine.World.Civilizations[attacker].Government = initial;
                Until(() => inbox.Received(106) > reports);
                CheckAlerts(byHost, "cannot be bribed");
                Assert.Equal(reports + 1, inbox.Received(106));
                Assert.Equal(prior, machine.World.Civilizations[defender].Gold);
                Assert.Equal(attacker, machine.World.Entities.Units.At(unit.Slot).Owner.Value);
            }
            if (bribe && byHost)
            {
                int prior = world.Civilizations[defender].Gold;
                foreach (bool affordable in new[] { false, true })
                {
                    int noticesBefore = guest.Inbox.Received(106);
                    var answer = world.NetworkDecisions!.AskBribe(defender, unit.Slot.Value, affordable ? 1 : 30000, affordable);
                    Assert.Null(answer());
                    Until(() => guest.Inbox.Received(106) > noticesBefore);
                    choices.Enqueue(affordable ? 1 : 0);
                    Run(second, remote, NetworkTurns.Advance);
                    Until(() => answer() != null);
                    Assert.Equal(affordable ? 1 : 0, answer());
                    Assert.Equal(prior, second.World.Civilizations[defender].Gold);
                    Assert.Equal(attacker, world.Entities.Units.At(unit.Slot).Owner.Value);
                }
            }
            int batchStart = dispatched[89];
            int popups = dispatched[106];
            int subversions = world.Civilizations[attacker].SubversionCount;
            List<int> alerts = [];
            if (allied || stacked || ships || nuclear)
            {
                (byHost ? guest : host).Inbox.Dispatch += (_, packet) =>
                {
                    if (stacked && packet.Header.Kind is 127 or 163 or 117)
                    { alerts.Add((int)packet.Header.Kind); }
                    if (nuclear && packet.Header.Kind == 125) { alerts.Add(125); }
                    if (packet.Header.Kind == 126)
                    { alerts.Add(126); }
                    if (packet.Header.Kind == 106)
                    { alerts.Add(Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0]); }
                };
            }
            if (ships)
            {
                // Force a defender promotion before the shore bombardment.
                // Repeating it cannot reissue the warning or consume a roll.
                var promotion = new CombatPromotion(machine.World, machine.Process.Rules.Definitions, attackerRandom,
                    _ => Assert.Fail("Remote promotion reached the attacker"));
                promotion.Promote(slot);
                promotion.Promote(slot);
                Assert.Equal(attackStart, attackerRandom.Draws);
                acting.Synchronize();
            }
            int active = world.Civilizations[attacker].UnitsActive[2];
            int damage = UnitMovement.RemainingHitPoints(world, first.Process.Rules.Definitions, ref world.Entities.Units.At(slot)) / 2;
            if (bribe || sabotage) { choices.Enqueue(1); }
            Run(machine, acting, PlayerMovementCommands.Move, new("unit", new CommandValue.Unit(unit)),
                new("direction", new CommandValue.Integer(direction)));
            Assert.Equal(before, observerRandom.Draws);
            if (nuclear)
            {
                Until(() => alerts.Count >= 2 && new[] { first.World, second.World }.All(state =>
                    !state.Entities.Units.Live(unit.Slot) && state.Entities.Units.Live(slot) == intercept &&
                    state.Entities.Cities.Storage[0].Size == (intercept ? 6 : 3)));
                Assert.Equal(intercept ? new[] { 41, 42 } : [41, 125], alerts);
                if (intercept)
                {
                    CheckAlerts(byHost, "used nuclear weapons", "Haven");
                    Assert.Contains(acting.Player!.ObserveNotices()!.Items, n => n.Text.Contains("Haven", StringComparison.Ordinal));
                    Assert.Equal(attackStart, attackerRandom.Draws);
                }
                else
                {
                    CheckAlerts(byHost, "used nuclear weapons");
                    if (!byHost) { Until(() => dispatched[89] >= batchStart + 2); }
                    foreach (var point in impact)
                    {
                        var features = first.World.Map.TileAt(point).Features;
                        Assert.False(features.HasFlag(MapFeatures.Fortification));
                        Assert.Equal(features, second.World.Map.TileAt(point).Features);
                        for (int viewer = 1; viewer < 8; viewer++)
                        {
                            Assert.True(first.World.Map.Remembered(viewer, point).HasFlag(MapFeatures.Road));
                            Assert.Equal(first.World.Map.Remembered(viewer, point), second.World.Map.Remembered(viewer, point));
                        }
                    }
                    Assert.Equal(first.World.Globals.PollutedTiles, second.World.Globals.PollutedTiles);
                    Assert.True(attackerRandom.Draws > attackStart);
                }
                Assert.Equal(before, observerRandom.Draws);
                return;
            }
            if (sabotage)
            {
                Assert.Empty(choices);
                Assert.Equal(attackStart + 1, attackerRandom.Draws);
                Until(() => dispatched[106] > popups && dispatched[124] > 0 &&
                    new[] { first.World, second.World }.All(state =>
                        state.Entities.Units.At(slot).Damage == damage &&
                        (survives ? state.Entities.Units.At(unit.Slot).Position == refuge &&
                            state.Entities.Units.At(unit.Slot).Flags.Veteran : !state.Entities.Units.Live(unit.Slot))));
                Assert.True(damage > 0);
                Assert.Equal(byHost || !survives ? 0 : 1, host.Inbox.Received(69));
                Assert.Equal(byHost || survives ? 0 : 1, host.Inbox.Received(79));
                var observer = byHost ? remote : local;
                var victim = observer.Player!;
                var read = victim.Submit(new(NetworkTurns.Advance, new([])));
                Until(() =>
                {
                    (byHost ? second : first).AdvanceOne();
                    read = victim.Result(read.Correlation.Command)!;
                    Assert.False(read.Status.Terminal(), read.Code);
                    return read.Interaction != null;
                });
                Assert.Contains("sabotaged", read.Interaction!.Spec.Prompt);
                Assert.True(victim.Reply(read.Interaction.Id, 0).Accepted);
                Assert.Equal(before, observerRandom.Draws);
                return;
            }
            if (bribe)
            {
                Assert.Empty(choices);
                Until(() => first.World.Entities.Units.At(slot).Owner.Value == attacker &&
                    second.World.Entities.Units.At(slot).Owner.Value == attacker && dispatched[106] > popups);
                Assert.Equal(byHost ? 0 : 1, host.Inbox.Received(99));
                int remaining = first.World.Civilizations[attacker].Gold;
                Assert.InRange(remaining, 0, 999);
                if (!byHost)
                {
                    Assert.True(guest.Inbox.Send(0, Messages.EncodeArguments(99, [slot.Value, attacker, 5, 0, 0, 0], [], 0)));
                    Until(() => host.Inbox.Received(99) == 2);
                }
                foreach (var side in new[] { first, second })
                {
                    Assert.Equal(remaining, side.World.Civilizations[attacker].Gold);
                    Assert.Equal(active + 1, side.World.Civilizations[attacker].UnitsActive[2]);
                    Assert.Equal(subversions + 1, side.World.Civilizations[attacker].SubversionCount);
                    Assert.True(side.World.Entities.Units.At(slot).Visibility.Contains(defender));
                    Assert.Null(side.World.Entities.Units.At(slot).Home);
                    Assert.Equal(UnitOrder.None, side.World.Entities.Units.At(slot).Orders);
                    Assert.Equal((byte?)attacker, side.World.Map.UnitOwner(target));
                }
                return;
            }
            if (ships)
            {
                Until(() => alerts.Count >= 2 && !first.World.Entities.Units.Live(slot) && !second.World.Entities.Units.Live(slot));
                Assert.Equal([32, 48], alerts);
                CheckAlerts(byHost, "veteran", "ships");
                // Exercise the rest of the wire layouts without replaying combat.
                var network = machine.World.NetworkDecisions!;
                network.CombatOpening(defender, new(CombatOpeningNoticeKind.MissileAttack, unit, null, new(["Harbor"])));
                network.CombatOpening(defender, new(CombatOpeningNoticeKind.BatteryWithSdi, unit, 1,
                    new(["", "Battery", "Harbor", "SDI"])));
                network.CombatOpening(defender, new(CombatOpeningNoticeKind.Battery, unit, 1,
                    new(["", "Fortress", "Harbor"])));
                network.CombatOpening(defender, new(CombatOpeningNoticeKind.Scramble, unit, null,
                    new(["Northern", "Fighter", "Harbor"])));
                network.CombatOpening(defender, new(CombatOpeningNoticeKind.AmphibiousAttack, unit, null,
                    new(["", "Northern", "Marine"])));
                network.CombatLosses(defender, false, 3);
                network.Ransom(defender, 150);
                Until(() => alerts.Count >= 9);
                Assert.Equal([32, 48, 47, 49, 50, 51, 52, 54, 55], alerts);
                CheckAlerts(byHost, "Harbor", "SDI", "Fortress", "Fighter", "Marine", "defeated 3 units", "150 gold");
                Assert.Equal(before, observerRandom.Draws);
            }
            if (allied)
            {
                var state = acting.Gameplay.Combat.State;
                Assert.True(state.TreatyNotices[otherSeat]);
                Assert.Equal(underAttack ? 1 : 2, state.AllyWarnings[otherSeat]);
                Until(() => alerts.Count >= (underAttack ? 3 : 2));
                Assert.Equal(underAttack ? new[] { 58, 59, 126 } : [58, 60], alerts);
                CheckAlerts(byHost, "peace agreement", underAttack ? "under attack" : "attacking");
                var player = (byHost ? remote : local).Player!;
                var receiving = byHost ? second : first;
                if (underAttack)
                {
                    var request = player.Submit(new(NetworkTurns.Advance, new([])));
                    Until(() =>
                    {
                        receiving.AdvanceOne();
                        request = player.Result(request.Correlation.Command)!;
                        Assert.False(request.Status.Terminal(), request.Code);
                        return request.Interaction != null;
                    });
                    var dialog = request.Interaction!;
                    Assert.Contains("emissary", dialog.Spec.Prompt);
                    Assert.True(player.Reply(dialog.Id, help ? 0 : 1).Accepted);
                    Assert.False(player.Reply(dialog.Id, 0).Accepted);
                    if (help)
                    {
                        Until(() =>
                        {
                            receiving.AdvanceOne();
                            request = player.Result(request.Correlation.Command)!;
                            Assert.False(request.Status.Terminal(), request.Code);
                            return request.Interaction != null;
                        });
                        Assert.Contains("request help", request.Interaction!.Spec.Prompt);
                        Assert.True(player.Reply(request.Interaction.Id, 1).Accepted);
                        Assert.False(player.Reply(request.Interaction.Id, 0).Accepted);
                    }
                    Until(() =>
                    {
                        receiving.AdvanceOne();
                        return player.Result(request.Correlation.Command)!.Status.Terminal();
                    });
                    Assert.Equal(CommandStatus.Completed, player.Result(request.Correlation.Command)!.Status);
                    Assert.Equal(0, receiving.World.Diplomacy.EmissaryResponse);
                    Assert.False(receiving.World.Diplomacy.AskedEmissary);
                    if (help)
                    {
                        Until(() => first.World.Civilizations[otherSeat].Treaties[attacker].War &&
                            second.World.Civilizations[otherSeat].Treaties[attacker].War);
                        return;
                    }
                    Until(() => DiplomaticAttitudes.Get(first.World, defender, otherSeat) == 100 &&
                        DiplomaticAttitudes.Get(second.World, defender, otherSeat) == 100);
                    Assert.False(receiving.World.Civilizations[otherSeat].Treaties[attacker].War);
                }
                return;
            }
            if (stacked)
            {
                Until(() => alerts.Count >= 4);
                Assert.Equal([53, 127, 163, 117], alerts.Take(4));
                Assert.Equal(2, acting.Gameplay.Combat.State.KillCount);
                foreach (var peer in new[] { first.World, second.World })
                { Assert.Equal(2, peer.Civilizations[defender].UnitsLost[2]); }
                var victim = (byHost ? remote : local).Player!;
                var read = victim.Submit(new(NetworkTurns.Advance, new([])));
                Until(() =>
                {
                    (byHost ? second : first).AdvanceOne();
                    read = victim.Result(read.Correlation.Command)!;
                    Assert.False(read.Status.Terminal(), read.Code);
                    return read.Interaction != null;
                });
                Assert.Contains("lost 2 units", read.Interaction!.Spec.Prompt);
                Assert.True(victim.Reply(read.Interaction.Id, 0).Accepted);
                Assert.Equal(before, observerRandom.Draws);
                return;
            }
            if (treaty)
            {
                Until(() => dispatched[106] > popups);
                var victim = (byHost ? remote : local).Player!;
                var read = victim.Submit(new(NetworkTurns.Advance, new([])));
                Until(() =>
                {
                    (byHost ? second : first).AdvanceOne();
                    read = victim.Result(read.Correlation.Command)!;
                    Assert.False(read.Status.Terminal(), read.Code);
                    return read.Interaction != null;
                });
                Assert.Contains(attack >= 35 ? "ceasefire" : "sneak attack", read.Interaction!.Spec.Prompt);
                Assert.True(victim.Reply(read.Interaction.Id, 0).Accepted);
                Assert.False(victim.Reply(read.Interaction.Id, 0).Accepted);
                Assert.Equal(before, observerRandom.Draws);
            }
            Assert.True(attackerRandom.Draws > attackStart);
            if (loses)
            {
                Until(() => !first.World.Entities.Units.Live(unit.Slot) && !second.World.Entities.Units.Live(unit.Slot));
                Assert.True(first.World.Entities.Units.Live(slot));
                Assert.True(second.World.Entities.Units.Live(slot));
                Assert.Equal(1, first.World.Civilizations[attacker].UnitsLost[type]);
                Assert.Equal(1, second.World.Civilizations[attacker].UnitsLost[type]);
                Assert.Equal(1, machine.World.Casualties[attacker].Count);
                Assert.Equal(first.World.Entities.Units.At(slot).Damage, second.World.Entities.Units.At(slot).Damage);
                return;
            }
            Until(() => !first.World.Entities.Units.Live(slot) && !second.World.Entities.Units.Live(slot));
            Assert.Equal(1, first.World.Civilizations[defender].UnitsLost[2]);
            Assert.Equal(1, second.World.Civilizations[defender].UnitsLost[2]);
            var history = (byHost ? second : first).World.Casualties[defender];
            Assert.Equal(1, history.Count);
            Assert.Equal(target, history.At(0).Position);
            Assert.Equal(world.Globals.Year, history.At(0).Year);
            Assert.Equal(0, machine.World.Casualties[defender].Count);
            Assert.Equal(first.World.Entities.Units.At(unit.Slot).Damage, second.World.Entities.Units.At(unit.Slot).Damage);
            Assert.Equal(first.World.Entities.Units.At(unit.Slot).Position, second.World.Entities.Units.At(unit.Slot).Position);
        }
        if (retirement)
        {
            bool landing = attack is 63 or 64;
            int winner = attack == 63 ? a.LocalCivilization : b.LocalCivilization;
            if (landing)
            {
                ref var nation = ref first.World.Civilizations[winner];
                nation.SpaceshipFlags.Exists = nation.SpaceshipFlags.Launched = true;
                nation.SpaceshipLaunchYear = -4050;
                nation.SpaceshipArrivalYear = -4000;
            }
            else
            {
                first.World.Globals.Status.Scenario = true;
                first.World.Scenario.MaximumTurns = 1;
            }
            Run(first, local, NetworkTurns.Advance);
            Assert.True(local.Stopped);
            if (landing)
            {
                Assert.Equal(winner, first.World.SpaceshipWinner);
                Assert.True(first.World.Civilizations[winner].SpaceshipFlags.FirstArrivalVictory);
                Assert.Contains(outcomes, text => text.StartsWith(attack == 63 ? "Arrival at Alpha Centauri" :
                    "Another civilization reaches Alpha Centauri", StringComparison.Ordinal));
            }
            else
            {
                Assert.StartsWith("Scenario ended", outcomes[0]);
                Assert.Contains("Ada", outcomes[0]);
            }
            int hostReports = outcomes.Count;
            Assert.True(hostReports > 2);
            Until(() => guest.Inbox.Received(107) != 0);
            Assert.Equal(landing ? attack == 63 ? EndReason.LocalSpace : EndReason.OtherSpace : EndReason.Retirement, second.World.PendingEndReason);
            if (landing)
            {
                Assert.Equal(winner, second.World.SpaceshipWinner);
                Assert.True(second.World.Civilizations[winner].SpaceshipFlags.Arrived);
                Assert.True(second.World.Civilizations[winner].SpaceshipFlags.FirstArrivalVictory);
            }
            Assert.True(second.World.Globals.Status.Won);
            remote.RecordLoss(0);
            remote.PumpClock();
            Assert.False(remote.Stopped);
            Run(second, remote, NetworkTurns.Advance);
            if (!landing)
            {
                Assert.Contains("Lee", outcomes[hostReports]);
                Run(second, remote, NetworkTurns.Advance);
            }
            else
            {
                if (attack == 63)
                {
                    Assert.Contains("spaceship has arrived", outcomes[hostReports]);
                    Run(second, remote, NetworkTurns.Advance);
                }
                Assert.Equal(attack == 63 ? 1 : 0, outcomes.Skip(hostReports).Count(text =>
                    text.Contains("spaceship has arrived", StringComparison.Ordinal)));
                Assert.Contains(outcomes.Skip(hostReports), text => text.StartsWith(attack == 64 ? "Arrival at Alpha Centauri" :
                    "Another civilization reaches Alpha Centauri", StringComparison.Ordinal));
            }
            Assert.True(remote.Stopped);
            Until(() => host.Inbox.Received(45) == 1);
            Assert.Equal(1, dispatched[107]);
            Assert.Equal(1, dispatched[simultaneous ? 143 : 162]);
            Assert.Equal(0, dispatched[simultaneous ? 139 : 22]);
            Assert.Equal(EndReason.None, second.World.PendingEndReason);
            Assert.Equal(EndReason.None, first.World.PendingEndReason);
            Assert.True(local.GameClosed);
            Assert.True(remote.GameClosed);
            return;
        }
        int initialGold = first.World.Civilizations[a.LocalCivilization].Gold;
        if (assets)
        {
            var names = new string?[35];
            names[0] = "Scout";
            names[1] = "Oak";
            names[4] = "Café";
            names[5] = "";
            names[33] = "Treasurer";
            var hostNames = names.ToArray();
            if (publishHostFirst.HasValue)
            { hostNames[1] = "Pine"; }
            first.World.Events.Collection.Install(new([
                new(new(){Trigger=EventTrigger.Turn,Turn=1,Actions=new(){ChangeMoney=true,JustOnce=true,Text=true},MoneyReceiverCiv=a.LocalCivilization,MoneyAmount=37},new(names)),
                new(new(){Trigger=EventTrigger.Turn,Turn=999},new(names)),
                new(new(){Trigger=EventTrigger.CityTaken,WhoCiv=a.LocalCivilization,WhomCiv=publishHostFirst.HasValue ? -2 : b.LocalCivilization,
                    Actions=new(){ChangeMoney=true,JustOnce=true},MoneyReceiverCiv=b.LocalCivilization,MoneyAmount=17},new(hostNames)),
                new(new(){Trigger=EventTrigger.CityTaken,WhoCiv=-2,WhomCiv=-2,
                    Actions=new(){ChangeMoney=true,JustOnce=true},MoneyReceiverCiv=a.LocalCivilization,MoneyAmount=13},new(names))
            ]));
            first.World.Events.Loaded = true;
        }
        if (eventChooser)
        {
            using var chooser = new DesktopLobby("127.0.0.3", "Pat", "", "127.0.0.1", tick, host.Port, 0);
            using var third = new SessionRuntime(new(), new(11));
            using var setup = new NetworkStart(third, chooser.Inbox, chooser.Lobby, false,
                new GameplayRandom(191, "chooser"), new(rules));
            void PumpChooser()
            {
                if (chooser.Pump(tick) != null)
                { setup.Poll(tick); }
            }
            Until(() => { PumpChooser(); return setup.Choosing; });
            List<uint> received = [];
            chooser.Inbox.Dispatch += (_, packet) => received.Add(packet.Header.Kind);
            choices.Enqueue(0);
            Run(first, local, NetworkTurns.Advance);
            // Wait for a later roster refresh on the same ordered connection.
            Assert.True(host.Lobby.PublishList());
            Until(() => { PumpChooser(); return received.Contains(4u); });
            Assert.DoesNotContain(7u, received);
            Assert.DoesNotContain(37u, received);
            Assert.True(setup.Choosing);
            int previousImages = guest.Inbox.Received(7);
            received.Clear();
            Assert.True(local.Resynchronize());
            Assert.True(host.Lobby.PublishList());
            Until(() => { PumpChooser(); return received.Contains(4u) && guest.Inbox.Received(7) > previousImages; });
            Assert.DoesNotContain(7u, received);
            Assert.DoesNotContain(37u, received);
            // Older hosts broadcast both packets even to a chooser.
            ushort destination = checked((ushort)host.Lobby.Players.Single(p => p.Name == "Pat").Connection);
            Assert.True(a.Image.SendFull(host.Inbox, destination));
            Assert.True(host.Inbox.Send(destination, Messages.EncodeArguments(37, [1, 4, 0, 0, 0, 0], [], 0)));
            Until(() => { PumpChooser(); return received.Contains(37u); });
            Assert.Contains(7u, received);
            Assert.False(setup.WorldReceived);
            Assert.False(third.World.Events.Loaded);
            Until(() => second.World.Events.Loaded);
            Assert.True(second.World.Events.Collection.At(0).Values.Actions.Consumed);
            Assert.Equal(initialGold + 37, second.World.Civilizations[a.LocalCivilization].Gold);
            chooser.Dispose();
            Until(() => { local.PumpClock(); return host.PlayerCount == 2; });
            Assert.True(local.ScheduleTransfer());
            using var late = new DesktopLobby("127.0.0.4", "Late", "", "127.0.0.1", tick, host.Port, 0);
            Until(() => { late.Pump(tick); return late.Inbox.Received(11) != 0; });
            Assert.Equal(2, host.PlayerCount);
            Assert.False(first.World.Multiplayer.Handoff);
            return;
        }
        if (attack == 72)
        {
            first.World.Globals.NextHistoryTurn = 0;
            hostRandom.RecordChoices(512);
            ulong before = guestRandom.Draws;
            ulong display = second.PresentationRandom.Draws;
            Run(first, local, NetworkTurns.Advance);
            Until(() => two.ObserveSinglePlayer()!.CanAdvance);
            Run(second, remote, NetworkTurns.Advance);
            Assert.Equal([a.LocalCivilization, b.LocalCivilization], historians);
            Assert.Single(hostRandom.Capture().Trace!.Events, c => c.Key.Site == "F04.history");
            Assert.Equal(before, guestRandom.Draws);
            Assert.Equal(display + 1, second.PresentationRandom.Draws);
            Assert.Equal(first.World.Globals.NextHistoryTurn, second.World.Globals.NextHistoryTurn);
            Assert.InRange(first.World.Globals.NextHistoryTurn, 21, 60);
            return;
        }
        if (setters)
        {
            // Before the first scan, actor zero does not imply an AI phase.
            var point = new MapPoint(0, 0);
            var changes = first.World.NetworkMovement!;
            int features = guest.Inbox.Received(144), remembered = guest.Inbox.Received(151);
            int marker = guest.Inbox.Received(121);
            bool road = first.World.Map.TileAt(point).Features.HasFlag(MapFeatures.Road);
            changes.ChangeFeatures(new(point, MapFeatures.Road, !road));
            changes.ChangeFeatures(new(point, MapFeatures.Road, !road));
            changes.ChangeFeatures(new(point, MapFeatures.Road, road));
            changes.Remember(point, 1, first.World.Map.Remembered(1, point), immediate: true);
            Assert.True(host.Inbox.Header(1, 121));
            Until(() => guest.Inbox.Received(121) > marker);
            Assert.Equal(features + 2, guest.Inbox.Received(144));
            Assert.Equal(remembered + 1, guest.Inbox.Received(151));
            Assert.Equal(road, second.World.Map.TileAt(point).Features.HasFlag(MapFeatures.Road));
        }
        for (int turn = 1; turn <= 3; turn++)
        {
            if (throne is bool display && turn == 2)
            {
                PrepareCapitals(first.World, a.LocalCivilization, b.LocalCivilization, display);
                PrepareCapitals(second.World, a.LocalCivilization, b.LocalCivilization, display);
            }
            if (assets && turn == 1) { choices.Enqueue(0); }
            Run(first, local, NetworkTurns.Advance);
            if (assets && turn == 1)
            {
                Until(() => two.ObserveSinglePlayer()!.CanAdvance);
                choices.Enqueue(0);
                Run(second, remote, NetworkTurns.Advance);
                Assert.Empty(choices);
            }
            if (simultaneous)
            {
                Assert.False(one.ObserveSinglePlayer()!.CanAct);
                if (prompts && turn == 2)
                {
                    Assert.Equal("production", local.WaitingFor);
                    Assert.Empty(local.TimerText);
                }
                Until(() => two.ObserveSinglePlayer()!.CanAdvance);
                Run(second, remote, NetworkTurns.Advance);
                Assert.False(two.ObserveSinglePlayer()!.CanAct);
                Until(() => one.ObserveSinglePlayer()!.CanAdvance);
                Run(first, local, NetworkTurns.Advance);
                Until(() => two.ObserveSinglePlayer()!.CanAdvance);
                Run(second, remote, NetworkTurns.Advance);
                Until(() => two.ObserveSinglePlayer()!.CanAdvance);
                Run(second, remote, NetworkTurns.Advance);
                Assert.True(two.ObserveSinglePlayer()!.CanAct);
            }
            Assert.True(one.ObserveSinglePlayer()!.CanAct);
            Assert.NotNull(one.ObserveSinglePlayer()!.ActiveUnit);
            Assert.Equal(simultaneous, two.ObserveSinglePlayer()!.CanAct);
            Assert.Equal(turn, first.World.Globals.Turn);
            if (foundingExpiry is { } expiry)
            {
                if (expiry.Guest && !simultaneous)
                {
                    Run(first, local, NetworkTurns.EndTurn);
                    Until(() => two.ObserveSinglePlayer()!.CanAdvance);
                    Run(second, remote, NetworkTurns.Advance);
                }
                var (player, machine, clock, peer) = expiry.Guest ? (two, second, remote, first) : (one, first, local, second);
                var builder = player.ObserveSinglePlayer()!.ActiveUnit!.Value;
                var command = player.Submit(new(NetworkTurns.Found, new([new("unit", new CommandValue.Unit(builder))])));
                var id = command.Correlation.Command;
                Until(() =>
                {
                    machine.AdvanceOne();
                    command = player.Result(id)!;
                    Assert.False(command.Status.Terminal(), command.Code);
                    return command.Interaction != null;
                });
                var prompt = command.Interaction!;
                string initial = prompt.Spec.TextInput!.InitialText;
                clock.PumpClock(new(command.Correlation, prompt.Id, "Earlier edit"));
                Assert.Equal(prompt.Id, player.Result(id)!.Interaction!.Id);
                if (expiry.Reply)
                { Assert.True(player.Reply(prompt.Id, 0, "Harbour").Accepted); }
                now += 30000;
                NetworkTurns.FoundingDraft? draft = expiry.Draft is { } text
                    ? new(command.Correlation, prompt.Id, text)
                    : expiry.Guest ? new(command.Correlation, new(prompt.Id.Value + 1), "Wrong prompt")
                    : simultaneous ? new(command.Correlation with { Command = new(id.Value + 1) }, prompt.Id, "Wrong command")
                    : null;
                clock.PumpClock(draft);
                Assert.EndsWith("0:00", clock.TimerText);
                Assert.False(player.Reply(prompt.Id, 0, "Stale").Accepted);
                Until(() =>
                {
                    machine.AdvanceOne();
                    clock.PumpClock();
                    command = player.Result(id)!;
                    Assert.Null(command.Interaction);
                    return command.Status.Terminal();
                });
                Assert.Equal(CommandStatus.Completed, command.Status);
                clock.Synchronize();
                Until(() => !peer.World.Entities.Units.Live(builder.Slot));
                foreach (var world in new[] { first.World, second.World })
                {
                    Assert.False(world.Entities.Units.Live(builder.Slot));
                    Assert.Equal(1, world.Entities.Cities.End);
                    string expected = expiry.Reply ? "Harbour" : expiry.Draft is { Length: <= 15 } edit ? edit : initial;
                    Assert.Equal(expected, world.Entities.Cities.Storage[0].Name);
                }
                return;
            }
            if (prompts)
            {
                Assert.Equal(turn == 1, local.ReviewCasualties);
                local.ReviewedCasualties();
                Assert.Equal(1, first.World.Casualties[a.LocalCivilization].Reported);
                Assert.True(closures > 0);
            }
            if (assets)
            {
                Until(() => second.World.Events.Loaded);
                foreach (var state in new[] { first.World, second.World })
                {
                    if (turn == 1) { Assert.Equal(initialGold + 37, state.Civilizations[a.LocalCivilization].Gold); }
                    Assert.True(state.Events.Collection.At(0).Values.Actions.Consumed);
                    Assert.Equal("Café", state.Events.Collection.At(1).Strings[4].Value);
                    Assert.Equal("", state.Events.Collection.At(1).Strings[5].Value);
                    Assert.Equal("Treasurer", state.Events.Collection.At(1).Strings[33].Value);
                }
            }
            if (foreignCaptures is bool hostReports)
            {
                var sender = hostReports ? local : remote;
                var receiver = hostReports ? remote : local;
                var destination = hostReports ? guest : host;
                var viewer = hostReports ? second : first;
                int sounds = 0;
                receiver.BarracksSound += () => sounds++;
                int previous = destination.Inbox.Received(106);
                int observer = viewer.World.Multiplayer.LocalHuman;
                var reports = new[] { CaptureNoticeKind.WinnerAlly, CaptureNoticeKind.LoserAlly, CaptureNoticeKind.General };
                foreach (var report in reports)
                {
                    ((INetworkDecisions)sender).CaptureNotice(new(report, new CitySlot(4), 3, 4, observer,
                        report.ToString(), "Winners", "Losers", 0, false), new(10, 10));
                }
                Until(() => destination.Inbox.Received(106) >= previous + reports.Length);
                Assert.Equal(0, sounds);
                for (int i = 0; i < reports.Length; i++)
                {
                    CheckAlerts(hostReports, reports[i].ToString());
                    Assert.Equal(i + 1, sounds);
                }
                return;
            }
            if (publishHostFirst is bool sendHostFirst)
            {
                int hostCiv = a.LocalCivilization, guestCiv = b.LocalCivilization;
                int hostGold = first.World.Civilizations[hostCiv].Gold;
                int guestGold = second.World.Civilizations[guestCiv].Gold;
                var hostEntries = new[] { first.World.Events.Collection.At(2), first.World.Events.Collection.At(3) };
                var guestEntries = new[] { second.World.Events.Collection.At(2), second.World.Events.Collection.At(3) };
                void Taken(NetworkTurns peer, string name, int winner, int loser)
                {
                    using var action = peer.Gameplay.Lifecycle.Triggers.BeginTaken(() => name, winner, loser, "concurrent/" + name);
                    Assert.Null(action.Resume());
                    Assert.NotNull(action.Result);
                }
                Taken(local, "Pine", hostCiv, guestCiv);
                Taken(remote, "Oak", guestCiv, hostCiv);
                Assert.True(hostEntries[0].Values.Actions.Consumed);
                Assert.False(hostEntries[1].Values.Actions.Consumed);
                Assert.False(guestEntries[0].Values.Actions.Consumed);
                Assert.True(guestEntries[1].Values.Actions.Consumed);
                int toHost = host.Inbox.Received(37), toGuest = guest.Inbox.Received(37);
                (sendHostFirst ? local : remote).Synchronize();
                (sendHostFirst ? remote : local).Synchronize();
                Until(() => host.Inbox.Received(37) > toHost && guest.Inbox.Received(37) > toGuest);
                foreach (var (state, entries) in new[] { (first.World, hostEntries), (second.World, guestEntries) })
                {
                    Assert.Same(entries[0], state.Events.Collection.At(2));
                    Assert.Same(entries[1], state.Events.Collection.At(3));
                    Assert.True(entries[0].Values.Actions.Consumed);
                    Assert.True(entries[1].Values.Actions.Consumed);
                    Assert.Equal(guestCiv, entries[0].Values.WhomCiv);
                    Assert.Equal(guestCiv, entries[1].Values.WhoCiv);
                    Assert.Equal(hostCiv, entries[1].Values.WhomCiv);
                }
                Taken(remote, "Pine", hostCiv, guestCiv);
                Taken(local, "Oak", guestCiv, hostCiv);
                foreach (var state in new[] { first.World, second.World })
                {
                    Assert.Equal(hostGold + 13, state.Civilizations[hostCiv].Gold);
                    Assert.Equal(guestGold + 17, state.Civilizations[guestCiv].Gold);
                }
                return;
            }
            if (diplomacy)
            {
                int hostCiv = a.LocalCivilization, guestCiv = b.LocalCivilization;
                var world = first.World;
                DiplomaticRelations.Set(world, hostCiv, guestCiv, new() { Contact = true, Alliance = true });
                local.Synchronize();
                Until(() => second.World.Civilizations[guestCiv].Treaties[hostCiv].Alliance);
                choices = new([8 + guestCiv, 6, 16 + guestCiv]);
                Run(first, local, NetworkTurns.Foreign);
                Assert.Empty(choices);
                Until(() => remote.Parley.Stage == Meeting.Invited);
                Assert.Equal(1, guest.Inbox.Received(152));
                Assert.Equal(82, second.World.Civilizations[hostCiv].Attitude[guestCiv]);
                string category = RuleText.Display(second.Process.Rules.Definitions.DiplomaticAttitudes[6].Name);
                Assert.Equal(category, remote.Parley.Attitude);
                Assert.Contains(category, remote.Parley.Invitation);
                Assert.Contains("Ada", remote.Parley.Invitation);
                Assert.Contains("Lee", remote.Parley.Invitation);
                second.World.Civilizations[hostCiv].Attitude[guestCiv] = 0;
                Assert.Equal(RuleText.Display(second.Process.Rules.Definitions.DiplomaticAttitudes[0].Name), remote.Parley.Attitude);
                Assert.Contains(category, remote.Parley.Invitation);
                second.World.Civilizations[hostCiv].Attitude[guestCiv] = 82;
                remote.Parley.Answer(false);
                Until(() => !local.Parley.Active);
                Assert.False(remote.Parley.Active);
                Assert.Equal("Audience declined.", local.Parley.Notice);
                var incident = local.Gameplay.Lifecycle.Incidents.Begin(hostCiv, guestCiv, "network/incident");
                Assert.Null(incident.Resume());
                Assert.True(incident.Completed);
                Until(() => guest.Inbox.Received(164) == 1);
                Assert.True(world.Civilizations[hostCiv].Treaties[guestCiv].Alliance);
                Assert.True(two.ObserveSinglePlayer()!.CanAdvance);
                choices.Enqueue(1);
                Run(second, remote, NetworkTurns.Advance);
                Assert.Empty(choices);
                Until(() => !world.Civilizations[hostCiv].Treaties[guestCiv].Alliance);
                Assert.False(world.Civilizations[guestCiv].Treaties[hostCiv].War);
                const int advance = AdvanceIds.AdvancedFlight;
                int count = world.Civilizations[guestCiv].NumAdvances;
                Assert.False(world.Civilizations[guestCiv].Advances.Contains(advance));
                using var grant = local.Gameplay.Research.Grants.Begin(guestCiv, advance, 0, true, "network/transfer");
                Assert.Null(grant.Resume());
                Assert.True(grant.Completed);
                Until(() => guest.Inbox.Received(155) == 1);
                Assert.Equal(count, world.Civilizations[guestCiv].NumAdvances);
                Assert.False(world.Civilizations[guestCiv].Advances.Contains(advance));
                Run(second, remote, NetworkTurns.Advance);
                Until(() => world.Civilizations[guestCiv].Advances.Contains(advance));
                Assert.Equal(count + 1, world.Civilizations[guestCiv].NumAdvances);
                Assert.Equal(count + 1, second.World.Civilizations[guestCiv].NumAdvances);
                Assert.Equal(0, host.Inbox.Received(155));

                world.NetworkDecisions!.Government(guestCiv, true);
                Until(() => guest.Inbox.Received(159) == 1);
                choices = new([2, 1]);
                Run(second, remote, NetworkTurns.Advance);
                Assert.Empty(choices);
                Until(() => (int)world.Civilizations[guestCiv].Government == 2);
                world.Civilizations[guestCiv].TaxRate = 9;
                world.Civilizations[guestCiv].ScienceRate = 1;
                local.Synchronize();
                new CivilizationRates(world, first.Process, local.Gameplay.Stacks).EnforceMaximum(guestCiv, _ => throw new InvalidOperationException("Wrong rate authority"));
                Until(() => guest.Inbox.Received(158) == 1);
                Assert.Equal(9, world.Civilizations[guestCiv].TaxRate);
                choices.Enqueue(1);
                Run(second, remote, NetworkTurns.Advance);
                Assert.Empty(choices);
                Until(() => world.Civilizations[guestCiv].TaxRate <= 7);
                world.NetworkDecisions.Rates(guestCiv, false);
                Until(() => guest.Inbox.Received(157) == 1);
                choices.Enqueue(1);
                Run(second, remote, NetworkTurns.Advance);
                Assert.Empty(choices);
                int ai = Enumerable.Range(1, 7).Single(c => world.Globals.CivsAlive.Contains(c) && !world.Globals.HumanPlayers.Contains(c));
                int reviews = guest.Inbox.Received(160), requests = guest.Inbox.Received(161);
                world.NetworkDecisions.Politics(ai, guestCiv, false);
                world.NetworkDecisions.Politics(ai, guestCiv, true);
                Until(() => guest.Inbox.Received(160) > reviews && guest.Inbox.Received(161) > requests);
                var focus = world.Entities.Units.Storage[0].Position;
                foreach (var state in new[] { world, second.World })
                {
                    state.Civilizations[guestCiv].LastContactTurn[ai] = -1;
                    state.Civilizations[guestCiv].Treaties[ai].Contact = false;
                }
                using var contact = local.Gameplay.Diplomacy.Contact.Begin(ai, guestCiv, focus, "network/forward");
                ulong before = hostRandom.Draws;
                Assert.Null(contact.Resume());
                Assert.True(contact.Completed);
                Assert.False(world.Civilizations[guestCiv].Treaties[ai].Contact);
                Assert.Equal(before, hostRandom.Draws);
                Until(() => guest.Inbox.Received(153) == 1);
                Assert.True(two.ObserveSinglePlayer()!.CanAdvance);
                var meeting = two.Submit(new(NetworkTurns.Advance, new([])));
                Until(() =>
                {
                    second.AdvanceOne();
                    meeting = two.Result(meeting.Correlation.Command)!;
                    if (meeting.Interaction is { } question)
                    {
                        var options = question.Spec.Choices;
                        int choice = options.Contains(-1) ? -1 : options.Contains(0) ? 0 : options[0];
                        Assert.True(two.Reply(question.Id, choice).Accepted);
                    }
                    return meeting.Status.Terminal();
                });
                Assert.True(meeting.Status == CommandStatus.Completed, meeting.Code);
                Until(() => world.Civilizations[guestCiv].Treaties[ai].Contact);
                Assert.True(second.World.Civilizations[guestCiv].Treaties[ai].Contact);
                Assert.Equal(before, hostRandom.Draws);
                return;
            }
            if (attack is >= 49 and <= 54)
            {
                bool hostLeaves = attack % 2 == 1, retire = attack is 51 or 52, kill = attack >= 53;
                first.World.Multiplayer.Saved.KillOnRetirement = second.World.Multiplayer.Saved.KillOnRetirement = kill;
                if (!hostLeaves && !simultaneous)
                {
                    Run(first, local, NetworkTurns.EndTurn);
                    Until(() => two.ObserveSinglePlayer()!.CanAdvance);
                    Run(second, remote, NetworkTurns.Advance);
                }
                var departing = hostLeaves ? local : remote;
                var survivor = hostLeaves ? remote : local;
                var machine = hostLeaves ? first : second;
                var staying = hostLeaves ? second : first;
                var player = departing.Player!;
                var civ = machine.World.Multiplayer.LocalHuman;
                // Original Quit can carry a title and tribe but an empty ruler (M6 369).
                bool unnamed = hostLeaves && !retire && !simultaneous;
                if (unnamed)
                {
                    var leader = machine.Process.Rules.Leaders[machine.World.Civilizations[civ].Tribe];
                    leader.LeaderName = leader.LeaderName with { Custom = true };
                    machine.World.Names[civ].Leader = "";
                }
                var delivered = new List<uint>();
                (hostLeaves ? guest : host).Inbox.Dispatch += (_, packet) =>
                {
                    uint id = packet.Header.Kind;
                    if (id is 52 or 45 or 162 or 143 or 14 || id == 106 && Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0] is 0 or 1)
                    { delivered.Add(id); }
                };
                foreach (bool confirm in new[] { false, true })
                {
                    var command = player.Submit(new(retire ? NetworkTurns.Retire : NetworkTurns.Quit, new([])));
                    int dialogs = 0;
                    Until(() =>
                    {
                        local.PumpClock();
                        remote.PumpClock();
                        machine.AdvanceOne();
                        command = player.Result(command.Correlation.Command)!;
                        if (command.Interaction is { } dialog)
                        {
                            if (dialogs++ == 0)
                            {
                                Assert.Equal(retire ? "Retire from this game?" : "Quit this game?", dialog.Spec.Prompt);
                                Assert.True(player.Reply(dialog.Id, confirm ? 1 : 0).Accepted);
                                Assert.False(player.Reply(dialog.Id, 1).Accepted);
                            }
                            else
                            {
                                Assert.True(retire && dialogs < 20);
                                Assert.True(player.Reply(dialog.Id, dialog.Spec.Choices[0]).Accepted);
                            }
                        }
                        return command.Status.Terminal();
                    });
                    Assert.Equal(confirm ? CommandStatus.Completed : CommandStatus.Cancelled, command.Status);
                    Assert.Equal(retire && confirm, dialogs > 1);
                    Assert.Equal(confirm, machine.World.Multiplayer.PlayerHasQuit);
                    if (!confirm)
                    {
                        Assert.Empty(delivered);
                        Assert.True(player.ObserveSinglePlayer()!.CanAct);
                    }
                }
                Until(() =>
                {
                    local.PumpClock();
                    remote.PumpClock();
                    now++;
                    return departing.GameClosed && !survivor.Transferring &&
                        (hostLeaves ? staying.World.Multiplayer.NetworkHost : host.PlayerCount == 1);
                });
                Assert.False(survivor.Stopped);
                Assert.False(staying.World.Globals.HumanPlayers.Contains(civ));
                Assert.Equal(!kill, staying.World.Globals.CivsAlive.Contains(civ));
                // Kinds 52 and 45 can overtake ordinary messages in the priority queue.
                if (!hostLeaves) { Until(() => delivered.Count >= 4); }
                Assert.Equal(hostLeaves ? new uint[] { 14, 106 } : [45, 52, 106, simultaneous ? 143u : 162u], delivered.Order());
                bool sawNotice = false;
                for (int step = 0; step < 10 && !survivor.Player!.ObserveSinglePlayer()!.CanAct; step++)
                {
                    Until(() => survivor.Player!.ObserveSinglePlayer()!.CanAdvance);
                    var next = survivor.Player!.Submit(new(NetworkTurns.Advance, new([])));
                    Until(() =>
                    {
                        staying.AdvanceOne();
                        next = survivor.Player.Result(next.Correlation.Command)!;
                        if (next.Interaction is { } prompt)
                        {
                            Assert.False(sawNotice);
                            Assert.Contains(kill ? "have retired" : "computer will play", prompt.Spec.Prompt);
                            if (unnamed)
                            {
                                Assert.StartsWith("The leader of the ", prompt.Spec.Prompt);
                                Assert.DoesNotContain("  ", prompt.Spec.Prompt);
                            }
                            sawNotice = true;
                            Assert.True(survivor.Player.Reply(prompt.Id, 0).Accepted);
                        }
                        return next.Status.Terminal();
                    });
                    Assert.Equal(CommandStatus.Completed, next.Status);
                }
                Assert.True(sawNotice);
                Assert.True(survivor.Player!.ObserveSinglePlayer()!.CanAct);
                // The final human ends the session without another migration.
                var lastPeer = hostLeaves ? guest : host;
                int beforeUnlock = lastPeer.Inbox.Received(42);
                int claim = 1 << staying.World.Multiplayer.LocalHuman;
                Assert.NotEqual(0, lastPeer.Lobby.Claimed & claim);
                var last = survivor.Player.Submit(new(NetworkTurns.Quit, new([])));
                Until(() =>
                {
                    staying.AdvanceOne();
                    last = survivor.Player.Result(last.Correlation.Command)!;
                    if (last.Interaction is { } question)
                    {
                        Assert.Contains("last player", DepartureDisplay.Read(question.Spec)!.Consequences);
                        Assert.True(survivor.Player.Reply(question.Id, 1).Accepted);
                    }
                    return last.Status.Terminal();
                });
                Assert.Equal(CommandStatus.Completed, last.Status);
                Assert.True(survivor.GameClosed);
                Assert.False(survivor.Transferring);
                Assert.Equal(0, lastPeer.Lobby.Claimed & claim);
                Assert.Equal(0, staying.World.Globals.HumanPlayers.Count);
                Assert.Equal(beforeUnlock + 2, lastPeer.Inbox.Received(42));
                Assert.True(staying.World.Globals.CivsAlive.Contains(staying.World.Multiplayer.LocalHuman));
                return;
            }
            if (attack == 67)
            {
                if (!simultaneous)
                {
                    Run(first, local, NetworkTurns.EndTurn);
                    Until(() => two.ObserveSinglePlayer()!.CanAdvance);
                    Run(second, remote, NetworkTurns.Advance);
                }
                int victim = b.LocalCivilization, killer = a.LocalCivilization;
                int mask = 1 << victim;
                first.World.Globals.Rules.NoRestart = true;
                int history = first.World.Eliminations.Count;
                int locks = host.Inbox.Received(42);
                var traffic = new List<uint>();
                guest.Inbox.Dispatch += (_, packet) =>
                {
                    if (packet.Header.Kind is 42 or 107 or 116 or 98 ||
                        packet.Header.Kind == 106 && Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0] == 14)
                    { traffic.Add(packet.Header.Kind); }
                };
                Assert.NotEqual(0, host.Lobby.Claimed & mask);
                int? result = null;
                Until(() =>
                {
                    local.PumpClock();
                    result = second.World.RemoteEntities!.CheckCivilization(victim, killer);
                    return result != null;
                });
                Assert.Equal(1, result);
                // The last settler causes a nested check. Both checks redraw, but only the
                // outer has a killer. N02 drains the priority queue independently.
                Assert.Equal([42u, 98u], traffic.Where(id => id < 103));
                Assert.Equal([106u, 107u, 116u, 116u], traffic.Where(id => id >= 103));
                Assert.Equal(locks + 2, host.Inbox.Received(42));
                Assert.Equal(0, host.Lobby.Claimed & mask);
                Assert.Equal(0, guest.Lobby.Claimed & mask);
                Assert.Equal(EndReason.Defeat, second.World.PendingEndReason);
                Assert.Equal(EndReason.Conquest, first.World.PendingEndReason);
                foreach (var state in new[] { first.World, second.World })
                {
                    Assert.Equal(history + 1, state.Eliminations.Count);
                    Assert.False(state.Globals.HumanPlayers.Contains(victim));
                    Assert.True(state.Globals.HumanPlayers.Contains(killer));
                    Assert.False(state.Globals.CivsAlive.Contains(victim));
                }
                CheckAlerts(true, "civilization has been destroyed");
                return;
            }
            if (attack == 104)
            {
                int owner = b.LocalCivilization;
                var state = first.World;
                var tables = first.Process.Rules.Definitions;
                var pos = new MapPoint(4, 4);
                var left = AddUnit(owner, pos);
                var right = AddUnit(owner, pos);
                state.Entities.Units.At(left).Flags.Veteran = state.Entities.Units.At(right).Flags.Veteran = true;
                state.Globals.CityEnd = 1;
                state.Entities.Cities.SetEnd(1);
                ref var city = ref state.Entities.Cities.Storage[0];
                city.Token = new(101);
                city.Owner = city.Founder = new((byte)owner);
                city.Size = 2;
                city.Position = pos;
                city.Name = "Workshop";
                state.Globals.WonderCity[WonderIds.Leonardo] = 0;
                tables.WonderObsolescence[WonderIds.Leonardo] = AdvanceReference.Never;
                state.Civilizations[owner].Advances = state.Civilizations[owner].Advances.With(5);
                tables.Units[2] = tables.Units[2] with { ObsoleteBy = (AdvanceReference)5 };
                tables.Units[61] = tables.Units[2] with { ObsoleteBy = AdvanceReference.Never, Prerequisite = (AdvanceReference)5 };
                local.UpgradeScreenValue = 3;
                List<(int Kind, int A, int B)> announcements = [];
                List<bool> updates = [];
                guest.Inbox.Dispatch += (_, packet) =>
                {
                    if (packet.Header.Kind == 106)
                    {
                        var fields = Messages.DecodeArguments(Messages.Encode(packet)).Arguments;
                        announcements.Add((fields[0], fields[3], fields[4]));
                    }
                    if (packet.Header.Kind == 114)
                    {
                        var units = second.World.Entities.Units;
                        var upgraded = updates.Count == 0 ? left : right;
                        updates.Add(units.At(upgraded).Type.Value == 61 && !units.At(upgraded).Flags.Veteran);
                    }
                };
                var wonders = new WonderEffects(state, tables, _ => Assert.Fail("Private upgrade displayed on the host"), _ => { });
                wonders.UpgradeForLeonardo(owner);
                Until(() => updates.Count >= 2);
                CheckAlerts(true, "is upgrading your");
                Assert.Equal([(62, 61, 3)], announcements);
                Assert.Equal([true, true], updates);
                return;
            }
            if (attack is 102 or 103)
            {
                bool byHost = attack == 103;
                var receiving = byHost ? guest.Inbox : host.Inbox;
                var random = byHost ? guestRandom : hostRandom;
                ulong beforeResearch = random.Draws;
                List<(int Kind, int A, int B)> announcements = [];
                receiving.Dispatch += (_, packet) =>
                {
                    if (packet.Header.Kind != 106)
                    { return; }
                    var fields = Messages.DecodeArguments(Messages.Encode(packet)).Arguments;
                    announcements.Add((fields[0], fields[3], fields[4]));
                };
                FoundationCases.FoundationSuite.ExerciseRemoteResearch((byHost ? first : second).World.NetworkDecisions!);
                Until(() => announcements.Count >= 2);
                CheckAlerts(byHost, "Last tie celebrates a golden age of Nation 1 philosophy", "Building 39 is obsolete after the discovery of Advance 60");
                Assert.Equal([(84, 0, 0), (77, 60, 39)], announcements);
                Assert.Equal(beforeResearch, random.Draws);
                return;
            }
            if (attack is 100 or 101)
            {
                bool byHost = attack == 101;
                var receiving = byHost ? guest.Inbox : host.Inbox;
                var random = byHost ? guestRandom : hostRandom;
                ulong beforeSchism = random.Draws;
                List<int> schisms = [];
                receiving.Dispatch += (_, packet) =>
                {
                    if (packet.Header.Kind == 106)
                    { schisms.Add(Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0]); }
                };
                var notice = FoundationCases.FoundationSuite.ExerciseRemoteSchism((byHost ? first : second).World.NetworkDecisions!);
                Until(() => schisms.Count != 0);
                CheckAlerts(byHost, $"Civil war has divided the {notice.ParentAdjective} civilization. The {notice.RebelAdjective} rebels have emerged.");
                Assert.Equal([22], schisms);
                Assert.Equal(beforeSchism, random.Draws);
                return;
            }
            if (attack == 87)
            {
                int explosions = 0;
                remote.LargeExplosion += () => explosions++;
                List<int> popups = [];
                guest.Inbox.Dispatch += (_, packet) =>
                {
                    if (packet.Header.Kind == 106)
                    { popups.Add(Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0]); }
                };
                ulong prior = guestRandom.Draws;
                FoundationCases.FoundationSuite.ExerciseRemoteProduction(first.World.NetworkDecisions!, b.LocalCivilization);
                Until(() => popups.Count >= 8);
                Assert.Equal([18, 19, 20, 74, 71, 70, 71, 72], popups);
                CheckAlerts(true, "started building", "switched from", "abandoned", "nearing completion",
                    "West", "Nuclear weapons", "Haven", "North");
                Assert.Equal(1, explosions);
                Assert.Equal(prior, guestRandom.Draws);
                return;
            }
            if (attack == 66)
            {
                var packets = new List<int[]>();
                var kinds = new List<uint>();
                guest.Inbox.Dispatch += (_, packet) =>
                {
                    if (packet.Header.Kind is 106 or 114 or 117)
                    { kinds.Add(packet.Header.Kind); packets.Add(Messages.DecodeArguments(Messages.Encode(packet)).Arguments.ToArray()); }
                };
                ulong before = guestRandom.Draws;
                FoundationCases.FoundationSuite.ExerciseRemoteRaids(first.World.NetworkDecisions!, a.LocalCivilization, b.LocalCivilization);
                Until(() => packets.Count >= 3);
                Assert.Equal([20, 10, 0, 0, 0, 0], packets[0]);
                Assert.Equal([2, 2, 0, 6, 0, 0], packets[1]);
                Assert.Equal([78, 1, 0, 0, 0, 0], packets[2]);
                CheckAlerts(true, "uprising has occurred near First city", "landing near Haven0");
                Assert.Equal(3, packets.Count);
                FoundationCases.FoundationSuite.ExerciseHutDraws(first.World.NetworkMovement!);
                Until(() => packets.Count >= 7);
                Assert.Equal([16, 12, 0, 0, 0, 0], packets[3]);
                Assert.Equal([17, 11, 0, 0, 0, 0], packets[4]);
                Assert.Equal([16, 14, 0, 0, 0, 0], packets[5]);
                Assert.Equal([15, 11, 0, 0, 0, 0], packets[6]);
                Assert.Equal([114u, 106u, 106u, 117u, 114u, 114u, 114u], kinds);
                Assert.Equal(before, guestRandom.Draws);
                return;
            }
            if (attack == 65)
            {
                var world = first.World;
                var point = new MapPoint(10, 10);
                world.Map.TileAt(point).Terrain = Terrain.Grassland;
                var packets = new List<int>();
                guest.Inbox.Dispatch += (_, packet) =>
                {
                    if (packet.Header.Kind != 106) { return; }
                    var popup = Messages.DecodeArguments(Messages.Encode(packet));
                    Assert.Empty(popup.Payload);
                    Assert.Equal([0, 0, 0, 0, 0], popup.Arguments.Skip(1));
                    packets.Add(popup.Arguments[0]);
                };
                var warnings = new List<WarmingNotice>();
                var warming = new GlobalWarming(world, warnings.Add, _ => { });
                ulong before = guestRandom.Draws;
                world.Globals.PollutedTiles = 40;
                world.Globals.WarmingCounter = 11;
                Assert.Empty(warming.Update());
                world.Globals.WarmingCounter = 16;
                Assert.Empty(warming.Update());
                Assert.Equal([WarmingNotice.FearWarming, WarmingNotice.GlobalWarming], warnings);
                Until(() => second.World.Globals.GlobalWarmings == 1 &&
                    second.World.Map.TileAt(point).Terrain == world.Map.TileAt(point).Terrain);
                Assert.NotEqual(Terrain.Grassland, world.Map.TileAt(point).Terrain);
                Assert.Equal([4, 3], packets);
                CheckAlerts(true, "Scientists warn", "changing the world's terrain");
                Assert.Equal(before, guestRandom.Draws);
                return;
            }
            if (attack is 61 or 62)
            {
                bool byHost = attack == 61;
                if (!byHost && !simultaneous)
                {
                    Run(first, local, NetworkTurns.EndTurn);
                    Until(() => two.ObserveSinglePlayer()!.CanAdvance);
                    Run(second, remote, NetworkTurns.Advance);
                }
                var machine = byHost ? first : second;
                var receiving = byHost ? second : first;
                var observer = (byHost ? remote : local).Player!;
                var acting = byHost ? local : remote;
                var world = machine.World;
                int civ = world.Multiplayer.LocalHuman;
                var packets = new List<int>();
                void Track(ushort sender, Message packet)
                {
                    if (packet.Header.Kind == 106)
                    { packets.Add(Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0]); }
                }
                host.Inbox.Dispatch += Track;
                guest.Inbox.Dispatch += Track;
                var random = byHost ? guestRandom : hostRandom;
                ulong before = random.Draws;
                world.Globals.FirstLaunchTurn = -1;
                world.Civilizations[civ].SpaceshipFlags.Exists = true;
                world.Civilizations[civ].SpaceshipArrivalYear = 2018;
                acting.Cities.Spaceship.Launch(civ);
                acting.Synchronize();
                Until(() => packets.Count > 0 && receiving.World.Civilizations[civ].SpaceshipFlags.Launched);
                var command = observer.Submit(new(NetworkTurns.Advance, new([])));
                int step = 0;
                Until(() =>
                {
                    receiving.AdvanceOne();
                    command = observer.Result(command.Correlation.Command)!;
                    if (command.Interaction is { } dialog)
                    {
                        Assert.True(step < 3);
                        if (step == 0)
                        {
                            Assert.Contains("launched", dialog.Spec.Prompt);
                            Assert.Contains("2018", dialog.Spec.Prompt);
                        }
                        if (step == 1)
                        { Assert.Equal(new CivilizationSlot((byte)civ), dialog.Spec.SpaceshipLaunch); }
                        if (step == 2)
                        {
                            Assert.Null(dialog.Spec.SpaceshipLaunch);
                            Assert.Equal([0], dialog.Spec.Choices);
                        }
                        step++;
                        Assert.True(observer.Reply(dialog.Id, 0).Accepted);
                        Assert.False(observer.Reply(dialog.Id, 0).Accepted);
                    }
                    return command.Status.Terminal();
                });
                Assert.True(command.Status == CommandStatus.Completed, command.Code);
                Assert.Equal(3, step);
                Assert.Equal(world.Globals.Turn, receiving.World.Globals.FirstLaunchTurn);
                var losses = new List<SpaceshipLossNotice>();
                SpaceshipLifecycle.Lost(world, machine.Process.Rules, civ, losses.Add);
                world.Civilizations[civ].SpaceshipFlags.Exists = true;
                SpaceshipLifecycle.Lost(world, machine.Process.Rules, civ, losses.Add);
                SpaceshipLifecycle.Lost(world, machine.Process.Rules, civ, losses.Add);
                acting.Synchronize();
                Until(() => packets.Count >= 3 && !receiving.World.Civilizations[civ].SpaceshipFlags.Launched);
                CheckAlerts(byHost, "returning home", "destroyed");
                Assert.Equal([true, false], losses.Select(item => item.Returning));
                Assert.Equal([11, 12, 13], packets);
                Assert.Equal(before, random.Draws);
                return;
            }
            if (attack is 59 or 60)
            {
                bool byHost = attack == 59;
                if (!byHost && !simultaneous)
                {
                    Run(first, local, NetworkTurns.EndTurn);
                    Until(() => two.ObserveSinglePlayer()!.CanAdvance);
                    Run(second, remote, NetworkTurns.Advance);
                }
                var machine = byHost ? first : second;
                var acting = byHost ? local : remote;
                var world = machine.World;
                int ai = Enumerable.Range(1, 7).Single(c => world.Globals.CivsAlive.Contains(c) && !world.Globals.HumanPlayers.Contains(c));
                int viewer = byHost ? b.LocalCivilization : a.LocalCivilization;
                var changes = new List<(int Kind, int Fields, int Portrait)>();
                (byHost ? guest : host).Inbox.Dispatch += (_, packet) =>
                {
                    if (packet.Header.Kind != 106) { return; }
                    var fields = Messages.DecodeArguments(Messages.Encode(packet)).Arguments;
                    changes.Add((fields[0], fields[1], fields[3]));
                };
                var observers = new List<GovernmentChangeNotice>();
                var governments = new GovernmentChanges(world, machine.Process.Rules, acting.Gameplay.Stacks,
                    _ => Assert.Fail(), _ => Assert.Fail(), observers.Add);
                world.Globals.RevealMap = 0;
                world.Civilizations[world.Multiplayer.LocalHuman].Treaties[ai].Embassy = false;
                world.Civilizations[viewer].Treaties[ai].Embassy = false;
                ref var nation = ref world.Civilizations[ai];
                nation.Government = Government.Despotism;
                nation.Flags.Revolution = false;
                nation.TaxRate = 6;
                int science = nation.ScienceRate;
                governments.Change(ai, 2);
                Assert.Equal(6, nation.TaxRate);
                Assert.False(nation.Flags.Revolution);
                world.Civilizations[viewer].Treaties[ai].Embassy = true;
                governments.Change(ai, 5);
                Assert.True(nation.Flags.Revolution);
                Assert.Equal(2, nation.TaxRate);
                string title = CivilizationText.Title(world, machine.Process.Rules, ai);
                string leader = CivilizationText.Leader(world, machine.Process.Rules, ai);
                governments.Change(ai, 3);
                Assert.False(nation.Flags.Revolution);
                Assert.Equal(3, nation.TaxRate);
                Assert.Empty(observers);
                world.Globals.RevealMap = 1;
                governments.Change(ai, 4);
                Assert.True(Assert.Single(observers).Overthrown);
                Assert.False(nation.Flags.Revolution);
                world.Multiplayer.Saved.AutoplayActive = true;
                nation.Flags.Revolution = true;
                governments.Change(ai, 6);
                Assert.Single(observers);
                Assert.True(nation.Flags.Revolution);
                Assert.Equal(science, nation.ScienceRate);
                world.Multiplayer.Saved.AutoplayActive = false;
                acting.Synchronize();
                var receiving = byHost ? second : first;
                Until(() => changes.Count >= 4 && (int)receiving.World.Civilizations[ai].Government == 6);
                Assert.Equal([(44, 1, 2), (43, 4, 3), (43, 4, 4), (44, 1, 4)], changes);
                CheckAlerts(byHost, "overthrown", $"{title} {leader}", "changing its government", "overthrown");
                Assert.True(receiving.World.Civilizations[ai].Flags.Revolution);
                Assert.Equal(2, receiving.World.Civilizations[ai].TaxRate);
                return;
            }
            if (placement is { } diplomaticAction)
            {
                // A call for help is answered during the other peer's turn.
                bool offTurn = diplomaticAction is DiplomacyCase.CallDeclined or DiplomacyCase.LateAlliance
                    || PoliticalRequest(diplomaticAction);
                if (!simultaneous && (offTurn ? hostResponds : !hostResponds))
                {
                    Run(first, local, NetworkTurns.EndTurn);
                    Until(() => two.ObserveSinglePlayer()!.CanAdvance);
                    Run(second, remote, NetworkTurns.Advance);
                }
                ExercisePlacement(diplomaticAction, simultaneous, hostResponds,
                    new(first, host, local, hostRandom, a.LocalCivilization),
                    new(second, guest, remote, guestRandom, b.LocalCivilization), Until, AddUnit);
                return;
            }
            if (attack is 47 or 48 or >= 121 and <= 124)
            {
                bool byHost = attack % 2 == 1;
                if (!simultaneous && !byHost)
                {
                    Run(first, local, NetworkTurns.EndTurn);
                    Until(() => two.ObserveSinglePlayer()!.CanAdvance);
                    Run(second, remote, NetworkTurns.Advance);
                }
                var machine = byHost ? first : second;
                var world = machine.World;
                var observer = byHost ? guestRandom : hostRandom;
                ulong before = observer.Draws;
                int actor = byHost ? a.LocalCivilization : b.LocalCivilization;
                int viewer = byHost ? b.LocalCivilization : a.LocalCivilization;
                var rivals = Enumerable.Range(1, 7).Where(c => world.Globals.CivsAlive.Contains(c) && !world.Globals.HumanPlayers.Contains(c)).ToArray();
                int ai = rivals[0], other = rivals[1];
                List<int> delivered = [];
                (byHost ? guest : host).Inbox.Dispatch += (_, packet) =>
                {
                    if (packet.Header.Kind == 106)
                    { delivered.Add(Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0]); }
                };
                var gameplay = (byHost ? local : remote).Gameplay;
                var war = gameplay.Diplomacy.War;
                if (attack >= 121)
                {
                    int partner = attack <= 122 ? viewer : ai;
                    int target = attack <= 122 ? ai : viewer;
                    world.Civilizations[actor].Gold = 30000;
                    world.Civilizations[partner].Gold = 0;
                    world.Civilizations[partner].Treaties[target] = new() { Contact = true };
                    world.Civilizations[actor].Treaties[target] = new() { War = true };
                    var effects = new WarOfferEffects();
                    var favors = new DiplomaticFavors(world, machine.Process.Rules, byHost ? hostRandom : guestRandom,
                        gameplay.Research.Stance, gameplay.Diplomacy.Technology, gameplay.Research.Grants,
                        new(world, machine.Process.Rules, effects), war, effects);
                    using var operation = favors.Begin(actor, partner, new(10, 10), "network/mercenary");
                    Assert.IsType<DiplomaticFavorDecision.Menu>(operation.Resume());
                    Assert.IsType<DiplomaticFavorDecision.Target>(operation.Resume(new(2)));
                    var offer = Assert.IsType<DiplomaticFavorDecision.War>(operation.Resume(new(target))).Offer;
                    int price = offer.Gold!.Value;
                    Assert.Null(operation.Resume(new(1)));
                    Assert.True(operation.Completed);
                    Assert.Equal(1, effects.Declarations);
                    Until(() => delivered.Count >= 1);
                    CheckAlerts(byHost, "declared war");
                    Assert.Equal([98], delivered);
                    foreach (var state in new[] { first.World, second.World })
                    {
                        Assert.True(state.Civilizations[partner].Treaties[target].War);
                        Assert.True(state.Civilizations[target].Treaties[partner].War);
                        Assert.True(state.Civilizations[partner].Treaties[actor].Mercenary);
                        Assert.Equal(price, state.Civilizations[partner].Gold);
                        Assert.Equal(30000 - price, state.Civilizations[actor].Gold);
                    }
                    Assert.Equal(before, observer.Draws);
                    return;
                }
                world.Multiplayer.Saved.AutoplayActive = true;
                void Activate(int defender, int enemy)
                {
                    world.Civilizations[defender].Treaties[enemy].Contact = true;
                    world.Civilizations[defender].Treaties[actor].Alliance = true;
                    world.Civilizations[actor].Treaties[enemy] = new() { Contact = true };
                    war.ActivateAllies(defender, enemy);
                    Assert.True(world.Civilizations[actor].Treaties[enemy].War);
                    Assert.True(world.Civilizations[enemy].Treaties[actor].War);
                    war.ActivateAllies(defender, enemy);
                }
                Activate(viewer, ai);
                Activate(ai, viewer);
                var maintenance = new DiplomacyTurn(world, machine.Process.Rules.Definitions,
                    byHost ? hostRandom : guestRandom, new StaleContactEffects());
                world.Globals.Turn = 16;
                world.Globals.RevealMap = 0;
                for (int pass = 0; pass < 3; pass++)
                {
                    world.Civilizations[other].Treaties[ai] = new() { Contact = true, War = true };
                    world.Civilizations[ai].Treaties[other] = new() { Contact = true, War = true };
                    world.Civilizations[viewer].Treaties[other].Embassy = false;
                    world.Civilizations[viewer].Treaties[ai].Embassy = pass == 1;
                    if (pass == 2) { world.Globals.RevealMap = 1; }
                    maintenance.Run(other, $"network/stale/{pass}");
                    Assert.False(world.Civilizations[other].Treaties[ai].Contact);
                }
                Until(() => delivered.Count >= 4);
                CheckAlerts(byHost, "are joining", "have called", "war between", "war between");
                Assert.Equal([57, 56, 80, 80], delivered);
                Assert.Equal(before, observer.Draws);
                return;
            }
            bool device = attack is >= 117 and <= 120;
            bool taken = attack is 125 or 126;
            if (taken)
            { attack = attack == 125 ? 7 : 9; }
            bool partisans = attack is 31 or 32;
            if (partisans)
            { attack = attack == 31 ? 7 : 9; }
            if (device || attack is >= 7 and <= 12 or >= 17 and <= 32)
            {
                bool byHost = attack <= 8 || attack == 11 || attack >= 17 && attack % 2 == 1;
                bool spy = incite || attack >= 11;
                if (!byHost && !simultaneous)
                {
                    Run(first, local, NetworkTurns.EndTurn);
                    Until(() => two.ObserveSinglePlayer()!.CanAdvance);
                    Run(second, remote, NetworkTurns.Advance);
                }
                var acting = byHost ? local : remote;
                var defending = byHost ? remote : local;
                var activeRuntime = byHost ? first : second;
                var passiveRuntime = byHost ? second : first;
                var sender = byHost ? host.Inbox : guest.Inbox;
                var receiver = byHost ? guest.Inbox : host.Inbox;
                int loser = byHost ? b.LocalCivilization : a.LocalCivilization;
                bool timeout = attack is 8 or 10;
                int winner = byHost ? a.LocalCivilization : b.LocalCivilization;
                var unit = acting.Player!.ObserveSinglePlayer()!.ActiveUnit!.Value;
                var from = first.World.Entities.Units.At(unit.Slot).Position;
                var destinations = Enumerable.Range(0, 8).Select(d => MovementRelocation.Destination(first.World, from, d)).ToArray();
                int direction = Array.FindIndex(destinations, p => first.World.Map.Geometry.InBounds(p) &&
                    first.World.Map.TileAt(p).Terrain != Terrain.Ocean && !first.World.Map.Hut(p) && first.World.Map.UnitOwner(p) == null);
                Assert.True(direction >= 0);
                foreach (var machine in new[] { first, second })
                {
                    var units = machine.Process.Rules.Definitions.Units;
                    int type = machine.World.Entities.Units.At(unit.Slot).Type.Value;
                    if (spy)
                    { machine.World.Entities.Units.At(unit.Slot).Type = new(UnitTypeIds.Spy); }
                    else
                    { units[type] = units[type] with { Attack = 9, Role = RuleRole.Attack }; }
                }
                foreach (var state in new[] { first.World, second.World })
                {
                    state.Globals.CityEnd = 2;
                    state.Entities.Cities.SetEnd(2);
                    for (int i = 0; i < 2; ++i)
                    {
                        ref var city = ref state.Entities.Cities.Storage[i];
                        city.Token = new((ushort)(100 + i));
                        city.Position = i == 0 ? destinations[direction] : new(20, 20);
                        state.Map.TileAt(city.Position).Features |= MapFeatures.CitySite;
                        state.Map.TileAt(city.Position).Owner = (byte)loser;
                        city.Owner = city.Founder = new((byte)loser);
                        city.Size = 9;
                        if (attack is 21 or 22) { city.ShieldBox = 15; }
                        city.Name = i == 0 ? "Capital" : "Refuge";
                        city.KnownTo = state.Globals.HumanPlayers;
                    }
                    state.Civilizations[winner].Treaties[loser].War = true;
                    state.Civilizations[loser].Treaties[winner].War = true;
                    state.Civilizations[winner].LastContactTurn[loser] = state.Globals.Turn;
                    state.Civilizations[loser].LastContactTurn[winner] = state.Globals.Turn;
                    state.Civilizations[loser].CityCount = 2;
                    state.Civilizations[loser].TotalCitySize = 18;
                    state.Civilizations[loser].Gold = 2000;
                    BuildingQueries.SetBuilding(state, new(0), BuildingIds.Palace, true);
                    if (partisans)
                    {
                        state.Globals.FirstDiscoverer[AdvanceIds.GuerrillaWarfare] = (byte)loser;
                        state.Civilizations[winner].Reputation = 7;
                        state.Globals.PowerRank[loser] = 6;
                        state.Globals.PowerRank[winner] = 1;
                        foreach (int side in new[] { winner, loser })
                        { state.Civilizations[side].Advances = state.Civilizations[side].Advances.With(AdvanceIds.GuerrillaWarfare); }
                    }
                    if (attack is 25 or 26)
                    {
                        BuildingQueries.SetBuilding(state, new(0), BuildingIds.Temple, true);
                        state.Civilizations[winner].Advances = state.Civilizations[winner].Advances.With(AdvanceIds.Gunpowder);
                    }
                    // Isolate ordinary palace tests from generated starting technology differences.
                    if (!taken && !partisans && attack is >= 7 and <= 10)
                    { state.Civilizations[loser].Advances = state.Civilizations[winner].Advances; }
                    if (taken || attack >= 27)
                    {
                        state.Civilizations[winner].Advances = default;
                        state.Civilizations[loser].Advances = default(AdvanceSet).With(AdvanceIds.Writing);
                    }
                    if (device)
                    {
                        state.Civilizations[winner].Advances = default(AdvanceSet).With(AdvanceIds.Rocketry).With(AdvanceIds.NuclearFission);
                        state.Globals.WonderCity[WonderIds.Manhattan] = BuildingQueries.Destroyed;
                        state.Civilizations[winner].Government = Government.Despotism;
                        ref var home = ref state.Entities.Cities.Storage[1];
                        home.Owner = home.Founder = new((byte)winner);
                        state.Map.TileAt(home.Position).Owner = (byte)winner;
                        state.Civilizations[winner].CityCount = state.Civilizations[loser].CityCount = 1;
                        state.Civilizations[winner].TotalCitySize = state.Civilizations[loser].TotalCitySize = 9;
                        state.Entities.Units.At(unit.Slot).Flags.Veteran = false;
                    }
                }
                if (incite)
                {
                    var center = destinations[direction];
                    var ring = Enumerable.Range(0, 21).Select(i => LocalCityEconomy.Position(first.World, center, i))
                        .Where(first.World.Map.Geometry.InBounds).ToArray();
                    var guardSlot = AddUnit(loser, center);
                    first.World.Entities.Units.At(guardSlot).Orders = UnitOrder.Fortified;
                    foreach (var state in new[] { first.World, second.World })
                    {
                        BuildingQueries.SetBuilding(state, new(0), BuildingIds.Palace, false);
                        BuildingQueries.SetBuilding(state, new(1), BuildingIds.Palace, true);
                        state.Civilizations[winner].Gold = 20000;
                        state.Civilizations[loser].Government = Government.Despotism;
                        foreach (var tile in ring)
                        {
                            if (tile != from && tile != center)
                            { state.Map.TileAt(tile).RevealedTo = state.Map.TileAt(tile).RevealedTo.With(winner, false); }
                            state.Map.Remembered(winner, tile) = MapFeatures.Pollution;
                        }
                    }
                    int revoltMarkers = guest.Inbox.Received(121);
                    local.Synchronize();
                    Assert.True(host.Inbox.Header(1, 121));
                    Until(() => guest.Inbox.Received(121) > revoltMarkers);
                    var beforeCount = activeRuntime.World.Civilizations[winner].SubversionCount;
                    int? price = null;
                    var revoltNotices = new List<bool>();
                    receiver.Dispatch += (_, packet) =>
                    {
                        if (packet.Header.Kind == 106 && Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0] == 94)
                        {
                            var map = passiveRuntime.World.Map;
                            revoltNotices.Add(ring.All(point => map.IsRevealedTo(point, winner) &&
                                !map.Remembered(winner, point).HasFlag(MapFeatures.Pollution)));
                        }
                    };
                    var answers = new Queue<int>([(int)CityMission.Incite, 1]);
                    var player = acting.Player!;
                    var request = player.Submit(new(PlayerMovementCommands.Move,
                        new([new("unit", new CommandValue.Unit(unit)), new("direction", new CommandValue.Integer(direction))])));
                    Until(() =>
                    {
                        activeRuntime.AdvanceOne();
                        request = player.Result(request.Correlation.Command)!;
                        if (request.Interaction is { } prompt)
                        {
                            if (MissionDisplay.Read(prompt.Spec)?.Price is int cost)
                            { Assert.Null(price); price = cost; }
                            var answer = answers.TryDequeue(out int choice) ? choice : prompt.Spec.Choices[0];
                            Assert.True(prompt.Spec.Choices.Contains(answer), prompt.Spec.Prompt);
                            Assert.True(player.Reply(prompt.Id, answer).Accepted);
                            Assert.False(player.Reply(prompt.Id, answer).Accepted);
                        }
                        return request.Status.Terminal();
                    });
                    Assert.True(request.Status == CommandStatus.Completed, request.Code);
                    Assert.Empty(answers);
                    Assert.NotNull(price);
                    acting.Synchronize();
                    Until(() => passiveRuntime.World.Entities.Cities.Storage[0].Owner.Value == winner && receiver.Received(120) >= 2);
                    Assert.True(Assert.Single(revoltNotices));
                    foreach (var state in new[] { first.World, second.World })
                    {
                        Assert.Equal(22000 - price.Value, state.Civilizations[winner].Gold + state.Civilizations[loser].Gold);
                        Assert.Equal(beforeCount + 2, state.Civilizations[winner].SubversionCount);
                        Assert.Equal(activeRuntime.World.Civilizations[winner].Gold, state.Civilizations[winner].Gold);
                        Assert.Equal(winner, state.Entities.Units.At(guardSlot).Owner.Value);
                        Assert.Equal(new CitySlot(0), state.Entities.Units.At(guardSlot).Home);
                        Assert.Equal(UnitOrder.Fortified, state.Entities.Units.At(guardSlot).Orders);
                        Assert.Equal((byte)winner, state.Map.TileAt(center).Owner);
                        Assert.All(ring, point => Assert.True(state.Map.IsRevealedTo(point, winner)));
                        Assert.All(ring, point => Assert.False(state.Map.Remembered(winner, point).HasFlag(MapFeatures.Pollution)));
                    }
                    return;
                }
                if (!device && attack >= 29)
                {
                    var detector = AddUnit(loser, destinations[direction]);
                    ref var guard = ref first.World.Entities.Units.At(detector);
                    guard.Type = new(UnitTypeIds.Spy);
                    guard.Flags.Veteran = true;
                    local.Synchronize();
                    Until(() => second.World.Entities.Units.Live(detector));
                    var random = byHost ? hostRandom : guestRandom;
                    for (int attempt = 0; ; attempt++)
                    {
                        Assert.True(attempt < 100);
                        var checkpoint = random.Capture();
                        random.PrimaryModulo(new ChoiceKey("test.spy", "scan", attempt), 100);
                        if (random.PrimaryModulo(new ChoiceKey("test.spy", "detect", attempt), 100) < 60)
                        {
                            random.Restore(checkpoint, checkpoint.Position.Draws);
                            break;
                        }
                    }
                }
                acting.Synchronize();
                if (device)
                {
                    var draws = byHost ? hostRandom : guestRandom;
                    var observer = byHost ? guestRandom : hostRandom;
                    ulong prior = observer.Draws;
                    bool identified = attack < 119;
                    // Each ordinary land neighbor consumes four blast draws before identification.
                    int land = Enumerable.Range(0, 8).Select(d => MovementRelocation.Destination(first.World, destinations[direction], d))
                        .Count(p => first.World.Map.Geometry.InBounds(p) && !first.World.Map.TileAt(p).Ocean);
                    for (int attempt = 0; ; attempt++)
                    {
                        Assert.True(attempt < 500);
                        var checkpoint = draws.Capture();
                        bool survived = true;
                        for (int i = 0; i < 4; i++)
                        { survived &= draws.PrimaryModulo(new ChoiceKey("test.device", "capture", i), 3) != 0; }
                        for (int i = 0; i < 4 * land; i++)
                        { draws.PrimaryModulo(new ChoiceKey("test.device", "blast", i), 2); }
                        if (survived && (draws.PrimaryModulo(new ChoiceKey("test.device", "identify", attempt), 2) == 0) == identified)
                        {
                            draws.Restore(checkpoint, checkpoint.Position.Draws);
                            break;
                        }
                    }
                    draws.RecordChoices(512);
                    List<int> sent = [];
                    receiver.Dispatch += (_, packet) =>
                    {
                        if (packet.Header.Kind == 106)
                        { sent.Add(Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0]); }
                    };
                    choices.Enqueue((int)CityMission.PlantNuclear);
                    choices.Enqueue(1);
                    Run(activeRuntime, acting, PlayerMovementCommands.Move, new("unit", new CommandValue.Unit(unit)),
                        new("direction", new CommandValue.Integer(direction)));
                    Assert.Empty(choices);
                    Assert.Equal(4, draws.Capture().Trace!.Events.Count(c => c.Key.Site == "V06.escape.survive"));
                    var attribution = Assert.Single(draws.Capture().Trace!.Events, c => c.Key.Site == "V06.device.identification");
                    Assert.Equal(identified, attribution.Result.AsInteger() == 0);
                    Until(() => sent.Count >= 2 && first.World.Entities.Cities.Storage[0].Size == 5 && second.World.Entities.Cities.Storage[0].Size == 5);
                    Assert.Equal(new[] { 41, identified ? 93 : 92 }, sent);
                    CheckAlerts(byHost, "nuclear weapons", identified ? "were identified" : "not identified");
                    Assert.Equal(prior, observer.Draws);
                    return;
                }
                if (attack >= 17)
                {
                    var (action, text) = attack switch
                    {
                        17 or 18 => (CityMission.Embassy, "established an embassy"),
                        19 or 20 => (CityMission.Investigate, "investigated Capital"),
                        21 or 22 => (CityMission.Sabotage, "sabotaged production"),
                        23 or 24 => (CityMission.Poison, "poisoned the water"),
                        25 or 26 => (CityMission.Sabotage, "destroyed"),
                        27 or 28 => (CityMission.Steal, "stole"),
                        _ => (CityMission.Steal, "caught")
                    };
                    int soundCount = 0;
                    defending.SpySound += () => soundCount++;
                    defending.MediumExplosion += () => soundCount += 2;
                    var observer = byHost ? guestRandom : hostRandom;
                    ulong priorDraws = observer.Draws;
                    choices.Enqueue((int)action);
                    if (action is CityMission.Embassy or CityMission.Investigate or CityMission.Steal || attack is 25 or 26)
                    { choices.Enqueue(0); }
                    int reports = receiver.Received(106);
                    Run(activeRuntime, acting, PlayerMovementCommands.Move, new("unit", new CommandValue.Unit(unit)),
                        new("direction", new CommandValue.Integer(direction)));
                    Assert.Empty(choices);
                    Until(() => receiver.Received(106) > reports && new[] { activeRuntime.World, passiveRuntime.World }.All(state =>
                        action switch
                        {
                            CityMission.Embassy => state.Civilizations[winner].Treaties[loser].Embassy,
                            CityMission.Investigate => state.Entities.Cities.Storage[0].Flags.Investigated,
                            CityMission.Sabotage when attack is 25 or 26 => !BuildingQueries.HasBuilding(state, new(0), BuildingIds.Temple),
                            CityMission.Sabotage => state.Entities.Cities.Storage[0].ShieldBox == 0,
                            CityMission.Steal when attack >= 29 => !state.Civilizations[winner].Advances.Contains(AdvanceIds.Writing) &&
                                !state.Entities.Cities.Storage[0].Flags.TechnologyStolen && state.Entities.Units.Live(unit.Slot),
                            CityMission.Steal => state.Civilizations[winner].Advances.Contains(AdvanceIds.Writing) && state.Entities.Cities.Storage[0].Flags.TechnologyStolen,
                            _ => state.Entities.Cities.Storage[0].Size == 8
                        }));
                    var player = defending.Player!;
                    var command = player.Submit(new(NetworkTurns.Advance, new([])));
                    Until(() =>
                    {
                        passiveRuntime.AdvanceOne();
                        command = player.Result(command.Correlation.Command)!;
                        Assert.False(command.Status.Terminal(), command.Code);
                        return command.Interaction != null;
                    });
                    Assert.Contains(text, command.Interaction!.Spec.Prompt);
                    Assert.Null(command.Interaction.Spec.CityReport);
                    Assert.True(player.Reply(command.Interaction.Id, 0).Accepted);
                    Assert.Equal(attack is 25 or 26 ? 2 : 1, soundCount);
                    Assert.Equal(priorDraws, observer.Draws);
                    return;
                }
                if (spy)
                {
                    var authority = byHost ? hostRandom : guestRandom;
                    var observer = byHost ? guestRandom : hostRandom;
                    var draws = authority.Draws;
                    var watching = observer.Draws;
                    int sounds = 0;
                    acting.SpySound += () => sounds++;
                    choices.Enqueue((int)CityMission.Chat);
                    choices.Enqueue(0);
                    Run(activeRuntime, acting, PlayerMovementCommands.Move, new("unit", new CommandValue.Unit(unit)),
                        new("direction", new CommandValue.Integer(direction)));
                    Assert.Empty(choices);
                    Assert.Equal(1, sounds);
                    Assert.Equal(byHost ? 0 : 1, host.Inbox.Received(75));
                    Assert.Equal(byHost ? 0 : 1, host.Inbox.Received(69));
                    Assert.Equal(draws + 1, authority.Draws);
                    Assert.Equal(watching, observer.Draws);
                    Until(() => passiveRuntime.World.Civilizations[winner].Treaties[loser].SpyChat);
                    var mission = activeRuntime.World.Entities.Units.At(unit.Slot);
                    Assert.Equal(from, mission.Position);
                    Assert.True(mission.Flags.SpyMission);
                    Assert.Equal(loser, mission.Counter);
                    Assert.InRange(mission.AuxiliaryTimer, 10, 22);
                    var mirrored = passiveRuntime.World.Entities.Units.At(unit.Slot);
                    Assert.Equal(mission.AuxiliaryTimer, mirrored.AuxiliaryTimer);
                    Assert.True(mirrored.Flags.SpyMission);
                    return;
                }
                int winnerCues = 0, loserCues = 0;
                acting.BarracksSound += () => ++winnerCues;
                defending.BarracksSound += () => ++loserCues;
                if (partisans)
                {
                    hostRandom.RecordChoices(512);
                    guestRandom.RecordChoices(512);
                }
                int partisanSlot = -1, cues = 0;
                List<uint> packets = [];
                receiver.Dispatch += (_, packet) =>
                {
                    if (packet.Header.Kind == 122 && Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0] == (int)CombatSound.Infantry)
                    { ++cues; }
                    if (packet.Header.Kind is 120 or 137 or 138 or 113 or 114)
                    { packets.Add(packet.Header.Kind); }
                    if (packet.Header.Kind == 106)
                    {
                        var fields = Messages.DecodeArguments(Messages.Encode(packet)).Arguments;
                        packets.Add((uint)fields[0]);
                        if (fields[0] == 31)
                        { partisanSlot = fields[3]; }
                    }
                };
                var captured = destinations[direction];
                var radius = Enumerable.Range(0, 21).Select(i => LocalCityEconomy.Position(first.World, captured, i))
                    .Where(first.World.Map.Geometry.InBounds).ToArray();
                foreach (var state in new[] { first.World, second.World })
                {
                    foreach (var tile in radius)
                    { state.Map.TileAt(tile).Claimant = (byte)loser; }
                    state.Map.TileAt(radius[0]).Claimant = (byte)winner;
                    state.Map.Remembered(winner, captured) = MapFeatures.Road;
                    state.Map.Remembered(loser, captured) = MapFeatures.Road;
                }
                var neighbors = Enumerable.Range(0, 8).Select(i => LocalCityEconomy.Position(first.World, captured, i))
                    .Where(first.World.Map.Geometry.InBounds).ToArray();
                var hiddenNeighbors = neighbors.Where((point, index) => point != from && index % 2 == 0).ToArray();
                Assert.NotEmpty(hiddenNeighbors);
                var exploration = new OpenCiv2.IO.ByteWriter();
                exploration.I32(hiddenNeighbors.Length);
                foreach (var point in hiddenNeighbors)
                {
                    exploration.I32(2);
                    exploration.I32(point.X);
                    exploration.I32(point.Y);
                    exploration.I32(1 << winner);
                    exploration.I32(1);
                }
                foreach (var state in new[] { first.World, second.World })
                {
                    foreach (var point in neighbors)
                    {
                        ref var tile = ref state.Map.TileAt(point);
                        tile.RevealedTo = tile.RevealedTo.With(winner, !hiddenNeighbors.Contains(point));
                    }
                }
                int revealed = 0;
                var claims = new OpenCiv2.IO.ByteWriter();
                claims.I32(radius.Length - 1);
                foreach (var tile in radius.Skip(1))
                {
                    claims.I32(6);
                    claims.I32(tile.X);
                    claims.I32(tile.Y);
                    claims.I32(winner);
                }
                int batches = 0;
                // Establish the fixture on both mirrors before a priority
                // movement diff can overtake an ordinary setup publication.
                int markers = guest.Inbox.Received(121);
                local.Synchronize();
                Assert.True(host.Inbox.Header(1, 121));
                Until(() => guest.Inbox.Received(121) > markers);
                var centerUpdates = new List<ArgumentMessage>();
                receiver.Dispatch += (_, packet) =>
                {
                    if (packet.Header.Kind is not (89 or 148 or 151))
                    { return; }
                    var update = Messages.DecodeArguments(Messages.Encode(packet));
                    if (packet.Header.Kind == 89)
                    {
                        if (update.Payload.SequenceEqual(claims.ToArray()))
                        { batches++; }
                        if (update.Payload.SequenceEqual(exploration.ToArray()))
                        { revealed++; }
                    }
                    else if (update.Arguments[0] == captured.X && update.Arguments[1] == captured.Y)
                    { centerUpdates.Add(update); }
                };
                var move = acting.Player!.Submit(new(PlayerMovementCommands.Move, new([new("unit", new CommandValue.Unit(unit)),
                    new("direction", new CommandValue.Integer(direction))])));
                Assert.NotEqual(CommandStatus.Rejected, move.Status);
                void Step()
                {
                    activeRuntime.AdvanceOne();
                    move = acting.Player!.Result(move.Correlation.Command)!;
                    Assert.False(move.Status is CommandStatus.Failed or CommandStatus.Rejected, move.Code);
                    if (move.Interaction is { } prompt)
                    { Assert.True(acting.Player!.Reply(prompt.Id, prompt.Spec.Choices[0]).Accepted); }
                }
                int popups = receiver.Received(106);
                Until(() =>
                {
                    Step();
                    Assert.False(move.Status.Terminal());
                    return receiver.Received(106) > popups;
                });
                if (timeout)
                {
                    now += 59999;
                    Step();
                    Assert.Equal(2000, first.World.Civilizations[loser].Gold);
                    // Movement already set the center owner. Change it during
                    // the palace pause to require a second, distinct W01 write.
                    foreach (var state in new[] { first.World, second.World })
                    {
                        Assert.Equal((byte)winner, state.Map.TileAt(captured).Owner);
                        state.Map.TileAt(captured).Owner = (byte)loser;
                    }
                    now++;
                }
                else
                {
                    choices.Enqueue(1);
                    Run(passiveRuntime, defending, NetworkTurns.Advance);
                    Until(() => sender.Received(119) == 1);
                    Assert.Empty(choices);
                }
                Until(() => { Step(); return move.Status.Terminal(); });
                Assert.Equal(CommandStatus.Completed, move.Status);
                acting.Synchronize();
                Until(() => passiveRuntime.World.Entities.Cities.Storage[0].Owner.Value == winner && packets.Count(k => k == 120) >= 2);
                Assert.Equal(byHost ? 0 : 1, batches);
                Assert.Equal(byHost ? 0 : 1, revealed);
                foreach (var state in new[] { first.World, second.World })
                { Assert.All(neighbors, point => Assert.True(state.Map.IsRevealedTo(point, winner))); }
                Assert.Equal(timeout ? new uint[] { 148, 151, 151 } : [151u, 151u], centerUpdates.Select(packet => packet.Header.Kind));
                if (timeout)
                { Assert.Equal([captured.X, captured.Y, winner, byHost ? 0 : 1, 0, 0], centerUpdates[0].Arguments); }
                Assert.Equal(new[] { winner, loser }, centerUpdates.TakeLast(2).Select(packet => packet.Arguments[3]));
                foreach (var state in new[] { first.World, second.World })
                {
                    Assert.All(radius, point => Assert.Equal(winner, state.Map.TileAt(point).Claimant));
                    Assert.Equal((byte)winner, state.Map.TileAt(captured).Owner);
                }
                foreach (var state in new[] { first.World, second.World })
                { Assert.Equal(timeout, BuildingQueries.HasBuilding(state, new(1), BuildingIds.Palace)); }
                if (timeout)
                { Until(() => receiver.Received(106) > popups + 1); }
                Assert.Equal(first.World.Civilizations[loser].Gold, second.World.Civilizations[loser].Gold);
                Assert.Equal(1, winnerCues);
                Assert.Equal(1, loserCues);
                Assert.Equal(timeout ? 1 : 0, packets.Count(k => k == 24));
                if (taken)
                {
                    Until(() => packets.Contains(99) && passiveRuntime.World.Civilizations[winner].Advances.Contains(AdvanceIds.Writing));
                    Assert.Single(packets, p => p == 99);
                    Assert.True(activeRuntime.World.Civilizations[winner].Advances.Contains(AdvanceIds.Writing));
                    Assert.True(passiveRuntime.World.Civilizations[loser].Advances.Contains(AdvanceIds.Writing));
                    CheckAlerts(byHost, "taken your knowledge");
                }
                int start = packets.IndexOf(137);
                Assert.True(start > 0, string.Join(",", packets));
                if (partisans)
                {
                    Assert.Equal(1, cues);
                    Assert.Equal(1, packets.Count(k => k == 31));
                    Assert.InRange(partisanSlot, 0, EntityLimits.Units - 1);
                    static Choice[] VeteranRolls(GameplayRandom random) => random.Capture().Trace!.Events
                        .Where(c => c.Key.Site == "C09.partisans.veteran").ToArray();
                    var rolls = VeteranRolls(byHost ? hostRandom : guestRandom);
                    Assert.NotEmpty(rolls);
                    Assert.Empty(VeteranRolls(byHost ? guestRandom : hostRandom));
                    foreach (var state in new[] { first.World, second.World })
                    {
                        int created = 0;
                        for (int i = 0; i < state.Entities.Units.End; i++)
                        {
                            ref var soldier = ref state.Entities.Units.Storage[i];
                            if (soldier.Token.Occupied && soldier.Type.Value == UnitTypeIds.Partisans)
                            { Assert.Equal(rolls[created++].Result.AsInteger() != 0, soldier.Flags.Veteran); }
                        }
                        Assert.Equal(rolls.Length, created);
                        ref var last = ref state.Entities.Units.Storage[partisanSlot];
                        Assert.Equal(UnitTypeIds.Partisans, last.Type.Value);
                        Assert.Equal(loser, last.Owner.Value);
                        Assert.Equal(UnitOrder.Fortified, last.Orders);
                    }
                    Assert.Equal(2, defending.Player!.ObserveNotices()!.Items.Count(n => n.Text.Contains("Capital", StringComparison.Ordinal)));
                    return;
                }
                uint[] expected = taken ? [120, 137, 138, 113, 114, 27, 99, 120] : [120, 137, 138, 113, 114, 27, 120];
                Assert.Equal(expected, packets.Skip(start - 1).Take(expected.Length));
                Assert.Single(defending.Player!.ObserveNotices()!.Items, n => n.Text.Contains("Capital", StringComparison.Ordinal));
                return;
            }
            if (attack != 0 && !transfer)
            {
                if (attack % 2 == 0 && !simultaneous)
                {
                    Run(first, local, NetworkTurns.EndTurn);
                    Until(() => two.ObserveSinglePlayer()!.CanAdvance);
                    Run(second, remote, NetworkTurns.Advance);
                }
                Attack();
                return;
            }
            if (turn == 1)
            {
                if (!transfer && opponents == 0)
                {
                    if (ballotHostLoss is bool loseHost)
                    {
                        Assert.True(local.ProposeTimer(90));
                        Until(() => remote.Question != null);
                        if (!loseHost)
                        {
                            disconnected = true;
                            guest.Dispose();
                            bool lost = false;
                            host.Lobby.PlayingLoss += _ => lost = true;
                            Until(() => lost);
                            now += 40000;
                            local.PumpClock();
                            Assert.True(local.Voting);
                            now += 20;
                            local.PumpClock();
                            Assert.False(local.Voting);
                            Assert.Equal("Timer change rejected.", local.VoteNotice);
                            Assert.Equal(30, local.TimerSeconds);
                            Until(() =>
                            {
                                local.PumpClock();
                                return local.LostPlayer != null;
                            });
                            Assert.False(first.World.Globals.HumanPlayers.Contains(b.LocalCivilization));
                            Assert.True(one.ObserveSinglePlayer()!.CanAct);
                            return;
                        }
                        var pending = remote.Question!;
                        host.Dispose();
                        var watchdog = Stopwatch.StartNew();
                        while (!remote.Stopped)
                        {
                            Assert.True(watchdog.ElapsedMilliseconds < 10000);
                            guest.Pump(tick++);
                            remote.PumpClock();
                            Thread.Yield();
                        }
                        Assert.Null(guest.Error);
                        Assert.False(second.World.TurnLoopActive);
                        Assert.Null(remote.Question);
                        Assert.False(remote.ReplyVote(pending, true));
                        Assert.Equal("Lost connection to the host.", remote.ConnectionFailure);
                        Assert.False(second.World.Multiplayer.NetworkHost);
                        return;
                    }
                    var proposer = local.Parley;
                    var reviewer = remote.Parley;
                    int initial = reviewer.Balance;
                    first.World.Civilizations[a.LocalCivilization].Gold = 100;
                    local.Synchronize();
                    Assert.True(proposer.Invite(b.LocalCivilization));
                    Until(() => reviewer.Stage == Meeting.Invited);
                    Assert.False(local.CanSave);
                    reviewer.Answer(true);
                    Until(() => proposer.Stage == Meeting.Accepted);
                    Assert.False(local.Chat.SendParley("Too early"));
                    proposer.Compose();
                    local.Chat.Anonymous = true;
                    remote.Chat.Close();
                    remote.Chat.Mute(a.LocalCivilization, true);
                    Assert.True(local.Chat.SendParley("Within the audience"));
                    Until(() => remote.Chat.History.EndsWith("Within the audience", StringComparison.Ordinal));
                    Assert.Contains("Ada", remote.Chat.History.Split("\r\n")[^1]);
                    Assert.False(remote.Chat.AutoOpen);
                    Assert.Equal(1, remote.Chat.Unread);
                    Assert.True(remote.Chat.Muted(a.LocalCivilization));
                    remote.Chat.Mute(a.LocalCivilization, false);
                    local.Chat.Anonymous = false;
                    Assert.True(proposer.Offer(OfferMode.Gold, new(OfferKind.Gold, 40)));
                    Until(() => reviewer.Reviewing != null);
                    Assert.Equal(100, proposer.Balance);
                    Assert.Equal(initial, reviewer.Balance);
                    reviewer.Accept();
                    reviewer.Accept();
                    Until(() => proposer.Balance == 60 && reviewer.Balance == initial + 40);
                    var barter = new ParleyOffer(OfferMode.Barter, b.LocalCivilization, a.LocalCivilization, 9,
                        new(OfferKind.Gold, 20), new(OfferKind.Gold, 30));
                    Assert.True(reviewer.Offer(barter.Mode, barter.Right, barter.Left));
                    Until(() => proposer.Reviewing != null);
                    proposer.Accept();
                    Until(() => proposer.Balance == 70 && reviewer.Balance == initial + 30);
                    Assert.True(guest.Inbox.Send(0, barter.Packet(true)));
                    Assert.True(proposer.Offer(OfferMode.Treaty, new(OfferKind.Treaty, 1)));
                    Until(() => reviewer.Reviewing != null);
                    reviewer.Counter();
                    Until(() => proposer.Stage == Meeting.AwaitOffer);
                    Assert.Equal(70, proposer.Balance);
                    Assert.True(reviewer.Offer(OfferMode.ExchangeMaps, new(OfferKind.Maps, 0)));
                    Until(() => proposer.Reviewing != null);
                    proposer.Accept();
                    Until(() => reviewer.Stage == Meeting.AwaitOffer && host.Inbox.Received(134) >= 3);
                    proposer.Close();
                    Until(() => !reviewer.Active);
                    Assert.Equal("Negotiation cancelled.", reviewer.Notice);
                    Assert.False(remote.Chat.SendParley("Too late"));
                    Assert.Equal(0, guest.Inbox.Received(129));
                    Assert.Equal(0, host.Inbox.Received(129));
                    int replies = host.Inbox.Received(128);
                    Assert.True(proposer.Invite(b.LocalCivilization));
                    Until(() => reviewer.Stage == Meeting.Invited);
                    proposer.Close();
                    Until(() => !reviewer.Active);
                    reviewer.Answer(true);
                    Assert.Equal("Negotiation cancelled.", reviewer.Notice);
                    Assert.Equal(replies, host.Inbox.Received(128));
                    Assert.Equal(0, guest.Inbox.Received(129));

                    // V05 retains stale cancellations across audience startup.
                    host.Inbox.Increment(129);
                    Assert.True(proposer.Invite(b.LocalCivilization));
                    local.PumpClock();
                    Assert.False(proposer.Active);
                    Assert.Equal("Negotiation cancelled.", proposer.Notice);
                    Assert.Equal(0, host.Inbox.Received(129));
                    Until(() => reviewer.Stage == Meeting.Invited);
                    reviewer.Answer(false);
                    Until(() => host.Inbox.Received(128) > replies);
                    Assert.False(proposer.Active);
                    Assert.True(one.ObserveSinglePlayer()!.CanAct);
                    void Ballot(int kind, bool accept)
                    {
                        Until(() => remote.Question != null);
                        var question = remote.Question!;
                        Assert.Equal(kind, question.Kind);
                        Assert.True(local.Voting);
                        Assert.False(local.CanSave);
                        Assert.True(remote.ReplyVote(question, accept));
                        Assert.False(remote.ReplyVote(question, accept));
                        Until(() =>
                        {
                            local.PumpClock();
                            return !local.Voting && local.VoteNotice == remote.VoteNotice;
                        });
                    }
                    Assert.False(remote.ProposeTimer(60));
                    Assert.False(local.ProposeTimer(1));
                    Assert.False(remote.BeginTimerChange());
                    Assert.True(local.BeginTimerChange());
                    Assert.False(local.CanSave);
                    Assert.False(local.BeginTimerChange());
                    Assert.False(local.ScheduleTransfer());
                    Assert.False(local.SubmitTimer("9"));
                    Assert.False(local.SubmitTimer("-32768"));
                    Assert.Equal(short.MinValue, first.World.Multiplayer.Saved.AutoplayTurns);
                    Assert.True(first.World.Multiplayer.Saved.AutoplayActive);
                    Assert.True(first.World.PlayerPhaseActive);
                    Assert.False(local.SubmitTimer("-2"));
                    Assert.False(first.World.Multiplayer.Saved.AutoplayActive);
                    Assert.False(local.Voting);
                    var timeLeft = local.TimerText;
                    now += 5000;
                    local.PumpClock();
                    Assert.Equal(timeLeft, local.TimerText);
                    local.CancelTimerChange();
                    Assert.True(local.CanSave);
                    Assert.Equal(30, local.TimerSeconds);
                    Assert.False(local.SubmitTimer("90"));
                    Assert.True(local.BeginTimerChange());
                    Assert.True(local.SubmitTimer("90"));
                    Assert.False(local.ScheduleTransfer());
                    local.CancelTimerChange();
                    Ballot(64, false);
                    Assert.Equal(30, local.TimerSeconds);
                    Assert.True(local.ProposeTimer(60));
                    Ballot(64, true);
                    Until(() => remote.TimerSeconds == 60);
                    Assert.True(local.ProposeTimer(0));
                    Until(() => remote.Question != null);
                    now += 40000;
                    local.PumpClock();
                    Assert.True(local.Voting);
                    now += 20;
                    local.PumpClock();
                    Assert.False(local.Voting);
                    Assert.Equal(60, local.TimerSeconds);
                    Until(() => remote.Question == null);
                    Assert.True(local.ProposeTimer(30));
                    Ballot(64, true);
                    Until(() => remote.TimerSeconds == 30);
                    var normal = local.CurrentOptions;
                    var fast = normal with { DoubleProduction = true, DoubleMovement = true };
                    byte movement = first.Process.Rules.Definitions.Units[0].Movement;
                    Assert.True(local.ProposeOptions(fast, new BufferedHallStorage()));
                    Ballot(67, false);
                    Assert.Equal(normal, local.CurrentOptions);
                    Assert.True(local.ProposeOptions(fast, new BufferedHallStorage()));
                    Ballot(67, true);
                    Assert.Equal(fast, remote.CurrentOptions);
                    Assert.Equal(movement * 2, second.Process.Rules.Definitions.Units[0].Movement);
                    Assert.True(local.ProposeOptions(normal, new BufferedHallStorage()));
                    Ballot(67, true);
                    Assert.Equal(normal, remote.CurrentOptions);
                    Assert.Equal(movement, second.Process.Rules.Definitions.Units[0].Movement);
                }
                Assert.False(remote.Resynchronize());
                if (!simultaneous)
                {
                    var old = first.World.PowerHistory[1][1];
                    second.World.PowerHistory[1][1] ^= 0x55;
                    second.World.Globals.GameOptions.Tutorial = true;
                    Assert.True(local.Resynchronize());
                    Until(() => second.World.PowerHistory[1][1] == old);
                    Assert.True(second.World.Globals.GameOptions.Tutorial);
                    second.World.Globals.GameOptions.Tutorial = false;
                    Assert.False(remote.Stopped);
                }
                else
                {
                    Assert.True(local.Resynchronize());
                    Assert.True(local.ResynchronizationPending);
                    Assert.False(local.Resynchronize());
                }
                Move(first, local, second);
            }
            if (turn == 2 && !transfer && opponents == 0 && !throne.HasValue)
            {
                Assert.True(local.CanSave);
                Assert.Equal(simultaneous, remote.CanSave);
                var folder = Directory.CreateTempSubdirectory("m6-save-");
                try
                {
                    var change = local.BeginPasswordChange();
                    Assert.Equal(LocalPasswordChangePhase.NewPassword, change.Phase);
                    change.Reply(true, "Example");
                    change.Reply(true);
                    var storage = new ClassicStorage(folder.FullName);
                    Assert.Equal(CoreSaveStatus.Success, local.SaveClassic("network.NET", storage, new(), new(4, 4)));
                    var saved = ClassicFiles.DecodeStoredSave(File.ReadAllBytes(Path.Combine(folder.FullName, "network.NET")));
                    Assert.Equal((short)GameMode.Tcp, saved.Globals.Multiplayer);
                    Assert.Equal(2, saved.Globals.Turn);
                    Assert.Equal(a.LocalCivilization, saved.Multiplayer!.ResumeCiv);
                    Assert.Equal(first.World.Entities.Units.End, saved.Units.Count);
                    Assert.Equal(4, saved.CursorX);
                    Assert.Equal((1 << a.LocalCivilization) | (1 << b.LocalCivilization), saved.Multiplayer.ClaimedHumans);
                    Reload(folder.FullName, saved, simultaneous);
                    if (prompts)
                    {
                        Reload(folder.FullName, saved, simultaneous, scenario: true);
                        Reload(folder.FullName, saved, simultaneous, scenario: true, sharedTribe: true);
                        ReloadLastSurvivor(folder.FullName, saved, simultaneous);
                    }
                }
                finally
                {
                    folder.Delete(true);
                }
            }
            if (transfer && turn == 2)
            {
                void Take(NetworkTurns owner)
                {
                    using var taken = owner.Gameplay.Lifecycle.Triggers.BeginTaken(() => "Oak", a.LocalCivilization, b.LocalCivilization, "transfer/taken");
                    Assert.Null(taken.Resume());
                    Assert.NotNull(taken.Result);
                }
                var publications = new List<uint>();
                if (assets)
                {
                    guest.Inbox.Dispatch += (_, message) =>
                    {
                        if (message.Header.Kind is 7 or 37 or 14)
                        { publications.Add(message.Header.Kind); }
                    };
                    int before = first.World.Civilizations[b.LocalCivilization].Gold;
                    Take(local);
                    Assert.Equal(before + 17, first.World.Civilizations[b.LocalCivilization].Gold);
                    Assert.True(first.World.Events.Collection.At(2).Values.Actions.Consumed);
                    var guestEntry = second.World.Events.Collection.At(2);
                    Assert.False(guestEntry.Values.Actions.Consumed);
                    local.Synchronize();
                    Until(() => publications.Count >= 2);
                    Assert.Equal(new uint[] { 7, 37 }, publications);
                    Assert.Same(guestEntry, second.World.Events.Collection.At(2));
                    Assert.True(guestEntry.Values.Actions.Consumed);
                    Take(remote);
                    Assert.Equal(before + 17, second.World.Civilizations[b.LocalCivilization].Gold);
                    publications.Clear();
                }
                int nextCiv = 0;
                if (takeoverSeat != null)
                {
                    Assert.Equal(1, a.LocalCivilization);
                    Assert.Equal(takeoverSeat.Value, b.LocalCivilization);
                    nextCiv = Enumerable.Range(2, 6).First(id => first.World.Globals.CivsAlive.Contains(id));
                    Assert.Equal(opponents == 0, nextCiv == b.LocalCivilization);
                    // F04 normalizes the treasury at entry. A resumed AI
                    // must skip that work, a promoted local ruler must run it.
                    first.World.Civilizations[nextCiv].Gold = 30001;
                    local.Synchronize();
                    Until(() => second.World.Civilizations[nextCiv].Gold == 30001);
                }
                Assert.True(local.ScheduleTransfer());
                Run(first, local, NetworkTurns.EndTurn);
                if (simultaneous)
                {
                    Run(second, remote, NetworkTurns.EndTurn);
                    Until(() => one.ObserveSinglePlayer()!.CanAdvance);
                    Run(first, local, NetworkTurns.Advance);
                }
                Assert.True(local.Transferring);
                if (attack is 88 or 89)
                {
                    bool loseHost = attack == 88;
                    if (loseHost)
                    { Until(() => remote.Transferring); }
                    var waiting = loseHost ? remote : local;
                    var connection = loseHost ? guest : host;
                    now += 120000;
                    waiting.PumpClock();
                    Assert.False(waiting.Stopped);
                    Assert.True(waiting.Transferring);
                    (loseHost ? host : guest).Dispose();
                    var elapsed = Stopwatch.StartNew();
                    while (!waiting.Stopped)
                    {
                        Assert.True(elapsed.ElapsedMilliseconds < 5000, waiting.TransferMessage);
                        connection.Pump(tick++);
                        waiting.PumpClock();
                        Thread.Yield();
                    }
                    Assert.False(waiting.Transferring);
                    Assert.Contains("disconnected", waiting.TransferMessage);
                    Assert.Equal(waiting.TransferMessage, waiting.ConnectionFailure);
                    Assert.False(second.World.Multiplayer.NetworkHost);
                    Assert.Equal(0, guest.Inbox.Received(15));
                    return;
                }
                if (interrupt)
                {
                    // Retire the only remaining human during the acknowledgment
                    // wait. Pump the provider separately from the handoff callback.
                    Until(() => remote.Transferring);
                    Assert.True(guest.Inbox.Send(0, Messages.EncodeArguments(45,
                        [b.LocalCivilization, 0, 0, 0, 0, 0], [], 0)));
                    Until(() => host.PlayerCount == 1);
                    Assert.Equal(0, first.World.Globals.HumanPlayers.Count);
                    byte resume = first.World.Multiplayer.Saved.ResumeCiv;
                    local.PumpClock();
                    Assert.True(local.Stopped);
                    Assert.False(local.Transferring);
                    Assert.Equal(resume, first.World.Multiplayer.Saved.ResumeCiv);
                    Assert.Contains("No human players", local.TransferMessage);
                    Assert.Equal(local.TransferMessage, local.ConnectionFailure);
                    Assert.Equal(0, guest.Inbox.Received(15));
                    Assert.Equal(0, guest.Inbox.Received(22));
                    return;
                }
                Until(() =>
                {
                    local.PumpClock();
                    remote.PumpClock();
                    now++;
                    return local.Stopped && !remote.Transferring;
                });
                Assert.Empty(local.TimerText);
                Assert.Null(local.ConnectionFailure);
                Assert.Null(remote.ConnectionFailure);
                Assert.False(remote.Stopped, remote.TransferMessage);
                Assert.True(second.World.Multiplayer.NetworkHost);
                if (assets)
                {
                    Assert.Equal(new uint[] { 7, 37, 14 }, publications);
                    Assert.Equal(first.World.Civilizations[b.LocalCivilization].Gold, second.World.Civilizations[b.LocalCivilization].Gold);
                }
                Assert.Equal(1, guest.PlayerCount);
                Assert.Equal(0, guest.Lobby.Mappings[b.LocalCivilization]);
                Assert.False(second.World.Globals.HumanPlayers.Contains(a.LocalCivilization));
                Assert.True(second.World.Globals.HumanPlayers.Contains(b.LocalCivilization));
                for (int step = 0; step < 8 && !two.ObserveSinglePlayer()!.CanAct; step++)
                {
                    Run(second, remote, NetworkTurns.Advance);
                }
                Assert.True(two.ObserveSinglePlayer()!.CanAct);
                if (takeoverSeat != null)
                {
                    Assert.Equal(opponents == 0 ? 30000 : 30001, second.World.Civilizations[nextCiv].Gold);
                    Assert.NotNull(two.ObserveSinglePlayer()!.ActiveUnit);
                    Assert.Equal(nextCiv == b.LocalCivilization ? nextCiv : 0, second.World.Multiplayer.ResumeCiv);
                }
                Assert.Equal(2, second.World.Globals.Turn);
                if (simultaneous)
                {
                    Assert.Equal(b.LocalCivilization, second.World.Multiplayer.ResumeCiv);
                    Assert.Null(two.ObserveSinglePlayer()!.ActiveUnit);
                    // A peer finishing movement can publish a cleared shared wait flag
                    // while this local human phase is still waiting at idle input.
                    ref var globals = ref second.World.Globals;
                    bool savedWait = globals.TransientFlags.EndOfTurn;
                    globals.TransientFlags.EndOfTurn = false;
                    Assert.True(((ILocalOptions)remote).ReadOptions(two)!.EndOfTurn);
                    Assert.False(globals.TransientFlags.EndOfTurn);
                    globals.TransientFlags.EndOfTurn = savedWait;
                    Run(second, remote, NetworkTurns.EndTurn);
                    for (int step = 0; step < 8 && !two.ObserveSinglePlayer()!.CanAct; step++)
                    { Run(second, remote, NetworkTurns.Advance); }
                    Assert.True(two.ObserveSinglePlayer()!.CanAct);
                    Assert.Equal(3, second.World.Globals.Turn);
                    Assert.NotNull(two.ObserveSinglePlayer()!.ActiveUnit);
                    savedWait = globals.TransientFlags.EndOfTurn;
                    globals.TransientFlags.EndOfTurn = true;
                    Assert.False(((ILocalOptions)remote).ReadOptions(two)!.EndOfTurn);
                    Assert.True(globals.TransientFlags.EndOfTurn);
                    globals.TransientFlags.EndOfTurn = savedWait;

                    // Finish the current actor before U04 can offer input for its successor.
                    var skipped = two.ObserveSinglePlayer()!.ActiveUnit!.Value;
                    var point = second.World.Entities.Units.At(skipped.Slot).Position;
                    var next = PlaceWarrior(second, remote, b.LocalCivilization, point);
                    Run(second, remote, PlayerMovementCommands.Skip, new NamedValue("unit", new CommandValue.Unit(skipped)));
                    Assert.True(((ILocalOptions)remote).ReadOptions(two)!.ResumeMovement);
                    Assert.False(UnitActivation.Selectable(second.World, second.Process.Rules.Definitions, skipped.Slot.Value));
                    Assert.True(UnitActivation.Selectable(second.World, second.Process.Rules.Definitions, next.Value));
                    Run(second, remote, NetworkTurns.Advance);
                    Assert.True(two.ObserveSinglePlayer()!.CanAct);
                    Assert.NotEqual(skipped, two.ObserveSinglePlayer()!.ActiveUnit);
                    Assert.False(((ILocalOptions)remote).ReadOptions(two)!.ResumeMovement);
                }
                if (assets)
                {
                    int gold = second.World.Civilizations[b.LocalCivilization].Gold;
                    Assert.True(second.World.Events.Collection.At(2).Values.Actions.Consumed);
                    Take(remote);
                    Assert.Equal(gold, second.World.Civilizations[b.LocalCivilization].Gold);
                }
                Assert.True(guest.Port > 0);
                return;
            }
            if (turn == 3)
            {
                Assert.EndsWith("0:30", local.TimerText);
                int previous = closures;
                now += 30000;
                local.PumpClock();
                if (prompts) { Assert.Equal(previous + 1, closures); }
                Assert.False(one.ObserveSinglePlayer()!.CanAct);
                Run(first, local, NetworkTurns.Advance);
            }
            else
            {
                Run(first, local, NetworkTurns.EndTurn);
            }
            if (!simultaneous)
            {
                Until(() => two.ObserveSinglePlayer()!.CanAdvance);
                if (prompts && turn < 3)
                { Assert.Empty(local.TimerText); }
                Run(second, remote, NetworkTurns.Advance);
            }
            Assert.False(one.ObserveSinglePlayer()!.CanAct);
            Assert.True(two.ObserveSinglePlayer()!.CanAct);
            Assert.NotNull(two.ObserveSinglePlayer()!.ActiveUnit);
            Assert.Equal(turn, second.World.Globals.Turn);
            if (throne.HasValue && turn == 2)
            {
                Assert.Equal(1, first.World.Civilizations[a.LocalCivilization].ThroneRoomUpgrades);
                Assert.Equal(1, second.World.Civilizations[b.LocalCivilization].ThroneRoomUpgrades);
                if (simultaneous)
                {
                    foreach (var side in new[] { first, second })
                    {
                        ref var owner = ref side.World.Civilizations[side.World.Multiplayer.LocalHuman];
                        Assert.False(owner.SpaceshipFlags.Exists);
                        Assert.Equal(427, owner.SpaceshipArrivalYear - owner.SpaceshipLaunchYear);
                    }
                }
                Assert.Equal(throne.Value ? new int[] { a.LocalCivilization, b.LocalCivilization } : [], thronePrompts);
                return;
            }
            if (setters)
            {
                var point = new MapPoint(0, 0);
                foreach (var world in new[] { first.World, second.World })
                {
                    world.Map.TileAt(point) = new Tile { Terrain = Terrain.Desert, Owner = 2 };
                    world.Map.Remembered(1, point) = MapFeatures.Road;
                }
                var replies = new List<ArgumentMessage>();
                guest.Inbox.Dispatch += (_, packet) =>
                {
                    if (packet.Header.Kind is >= 144 and <= 151)
                    { replies.Add(Messages.DecodeArguments(Messages.Encode(packet))); }
                };
                void Request(uint kind, int value, int d = 1, int e = 0, int f = 0) =>
                    Assert.True(guest.Inbox.Send(0, Messages.EncodeArguments(kind, [0, 0, value, d, e, f], [], 0)));

                Request(144, 0x110, 2, 1);
                Request(144, 0x10, 1, 1); // no change
                Request(145, 0xc3);
                Request(146, 0x104, 1, 1);
                Request(147, 0x123);
                Request(148, 256);
                Request(149, 0x125);
                Request(150, 0x12);
                Request(151, 0x104, 1, 2, 1);
                Until(() => replies.Count >= 8);
                Assert.Equal(Enumerable.Range(144, 8).Select(i => (uint)i), replies.Select(r => r.Header.Kind));
                Assert.Equal(new[] { 0x110, 0xc3, 0x104, 0x123, 15, 0x125, 0x12, 4 }, replies.Select(r => r.Arguments[2]));
                Assert.Equal(2, replies[0].Arguments[3]);
                Assert.Equal(0, replies[0].Arguments[4]);
                Assert.Equal(0, replies[7].Arguments[5]);
                foreach (var world in new[] { first.World, second.World })
                {
                    var tile = world.Map.TileAt(point);
                    Assert.Equal(MapFeatures.Road, tile.Features);
                    Assert.Equal(Terrain.Forest, tile.Terrain);
                    Assert.True(tile.River && tile.ResourceSuppressed);
                    Assert.Equal(CivilizationSet.Only(2), tile.RevealedTo);
                    Assert.Equal(3, tile.Fertility);
                    Assert.Null(tile.Owner);
                    Assert.Equal(37, tile.Region);
                    Assert.Equal(2, tile.Claimant);
                    Assert.Equal(MapFeatures.Road | MapFeatures.Irrigation, world.Map.Remembered(1, point));
                }
                Assert.Equal(3, dispatched[151]); // Pre-scan publish, guest request, host relay.
                // Batched setters reduce the same operands. They send one
                // ordinary difference stream without direct replies.
                int[] records = [8, 0, 0, 0, 16, 0, 1, 0, 0, 0x21, 2, 0, 0, 4, 0,
                    3, 0, 0, 47, 4, 0, 0, 8, 5, 0, 0, 265, 6, 0, 0, 17, 7, 0, 0, 24, 1, 0];
                var batch = new OpenCiv2.IO.ByteWriter();
                foreach (int word in records)
                { batch.I32(word); }
                Assert.True(guest.Inbox.Send(0, Messages.EncodeArguments(89, [0, 0, 0, 0, 0, 0], batch.ToArray(), 0)));
                Until(() => second.World.Map.TileAt(point).Owner == 8);
                Assert.Equal(8, replies.Count);
                foreach (var world in new[] { first.World, second.World })
                {
                    var tile = world.Map.TileAt(point);
                    Assert.Equal(MapFeatures.None, tile.Features);
                    Assert.Equal(Terrain.Plains, tile.Terrain);
                    var bytes = RecordCompatibility.Find(world.Lifetime)!.Map!.Export(world.Map, 0);
                    Assert.Equal(0xe0, bytes.TerrainFlags);
                    Assert.True(tile.River && tile.ResourceSuppressed);
                    Assert.Equal(0, tile.RevealedTo.Count);
                    Assert.Equal(15, tile.Fertility);
                    Assert.Equal((byte)8, tile.Owner);
                    Assert.Equal(9, tile.Region);
                    Assert.Equal(1, tile.Claimant);
                    Assert.Equal(MapFeatures.Road | MapFeatures.Mine, world.Map.Remembered(1, point));
                }

                // W04 emits immediate operations for completed work. Changing
                // only the terrain leaves remembered feature bits unchanged.
                replies.Clear();
                var builder = two.ObserveSinglePlayer()!.ActiveUnit!.Value;
                var worker = builder.Slot;
                var site = second.World.Entities.Units.At(worker).Position;
                foreach (var state in new[] { first.World, second.World })
                {
                    state.Entities.Units.At(worker).Type = new(UnitTypeIds.Engineers);
                    state.Entities.Units.At(worker).Counter = 60;
                    state.Map.TileAt(site).Terrain = Terrain.Forest;
                    state.Map.TileAt(site).River = false;
                    state.Map.TileAt(site).Features = MapFeatures.Unit;
                    state.Map.Remembered(b.LocalCivilization, site) = MapFeatures.None;
                }
                void Finish(UnitOrder job) => Run(second, remote, LocalGameplaySession.Work,
                    new("unit", new CommandValue.Unit(builder)), new("job", new CommandValue.Integer((int)job)));
                Finish(UnitOrder.Road);
                second.World.Entities.Units.At(worker).Counter = 60;
                second.World.Entities.Units.At(worker).MovesUsed = 0;
                Finish(UnitOrder.Irrigate);
                Assert.Equal(Terrain.Plains, second.World.Map.TileAt(site).Terrain);
                Until(() => replies.Count >= 3);
                Assert.Equal(new uint[] { 144, 151, 145 }, replies.Select(packet => packet.Header.Kind));
                Assert.Equal([site.X, site.Y, (int)Terrain.Plains, 0, 0, 0], replies[2].Arguments);
                foreach (var state in new[] { first.World, second.World })
                {
                    Assert.Equal(Terrain.Plains, state.Map.TileAt(site).Terrain);
                    Assert.Equal(MapFeatures.Unit | MapFeatures.Road, state.Map.TileAt(site).Features);
                    Assert.Equal(state.Map.TileAt(site).Features, state.Map.Remembered(b.LocalCivilization, site));
                }
                return;
            }
            if (apollo)
            {
                int hidden = Array.FindIndex(second.World.Map.Tiles.ToArray(), tile => !tile.RevealedTo.Contains(0));
                Assert.True(hidden >= 0);
                var prior = second.World.Map.Tiles[hidden].RevealedTo;
                var visibility = second.World.Entities.Units.Storage[0].Visibility;
                int hostNotices = one.ObserveNotices()!.Items.Count;
                int guestNotices = two.ObserveNotices()!.Items.Count;
                int redraws = dispatched[116];
                int callbacks = 0;
                ApolloRevelation.Run(second.World, () => callbacks++, () => callbacks++);
                Assert.Equal(0, callbacks);
                Assert.Equal(prior, second.World.Map.Tiles[hidden].RevealedTo);
                Assert.Equal(guestNotices, two.ObserveNotices()!.Items.Count);
                Until(() => two.ObserveNotices()!.Items.Count > guestNotices);
                Assert.Equal(1, dispatched[88]);
                Assert.Equal(redraws + 1, dispatched[116]);
                Assert.Equal(hostNotices + 1, one.ObserveNotices()!.Items.Count);
                Assert.Equal(guestNotices + 1, two.ObserveNotices()!.Items.Count);
                Assert.Equal(one.ObserveNotices()!.Items.Last().Text, two.ObserveNotices()!.Items.Last().Text);
                Assert.Equal(visibility, second.World.Entities.Units.Storage[0].Visibility);
                foreach (var world in new[] { first.World, second.World })
                {
                    foreach (var tile in world.Map.Tiles)
                    { Assert.Equal(8, tile.RevealedTo.Count); }
                    for (int c = 1; c <= 7; ++c)
                    { Assert.Equal(world.Map.Tiles[hidden].Features, world.Map.RememberedLayer(c)[hidden]); }
                }
                first.World.Multiplayer.Saved.AutoplayActive = true;
                ApolloRevelation.Run(first.World, () => callbacks++, () => Assert.Fail("Autoplay announced Apollo"));
                Assert.Equal(1, callbacks);
                Until(() => dispatched[116] == redraws + 2);
                Assert.Equal(guestNotices + 1, two.ObserveNotices()!.Items.Count);
                return;
            }
            if (turn == 1 && assets)
            {
                int before = second.World.Civilizations[a.LocalCivilization].Gold;
                var entry = first.World.Events.Collection.At(3);
                Assert.False(entry.Values.Actions.Consumed);
                using var guestAction = remote.Gameplay.Lifecycle.Triggers.BeginTaken(() => "Oak", b.LocalCivilization, a.LocalCivilization, "guest/taken");
                Assert.Null(guestAction.Resume());
                Assert.NotNull(guestAction.Result);
                Assert.True(second.World.Events.Collection.At(3).Values.Actions.Consumed);
                if (!transfer)
                {
                    // A mismatched definition must reject the entire event update,
                    // including an otherwise valid consumption and wildcard binding.
                    var changed = second.World.Events.Collection.At(2);
                    int prior = host.Inbox.Received(37);
                    byte[]? receivedPool = null;
                    void CapturePool(ushort sender, Message message)
                    {
                        if (message.Header.Kind == 7)
                        { receivedPool = Messages.DecodeArguments(Messages.Encode(message)).Payload.ToArray(); }
                    }
                    host.Inbox.Dispatch += CapturePool;
                    changed.Values.MoneyAmount++;
                    remote.Synchronize();
                    Until(() => host.Inbox.Received(37) > prior);
                    host.Inbox.Dispatch -= CapturePool;
                    Assert.Equal(17, first.World.Events.Collection.At(2).Values.MoneyAmount);
                    Assert.False(entry.Values.Actions.Consumed);
                    Assert.Equal(-2, entry.Values.WhoCiv);
                    changed.Values.MoneyAmount--;
                    var raw = Assert.IsType<byte[]>(receivedPool);
                    Assert.True(Compression.ExpandSharedImage(ref raw, 1, true).Complete);
                    const int node = 452, start = Sections.PrefixSize;
                    int operand = start + 2 * node;
                    var record = ClassicRecords.DecodeEventRecord(raw.AsSpan(operand, 444));
                    ClassicRecords.Encode(record with { MoneyAmount = 17 }).CopyTo(raw, operand);
                    // A different process can relocate all present strings and
                    // links and leave unrelated bytes beyond each terminator.
                    int strings = start + 4 * node;
                    for (int i = 0; i < 4; i++)
                    {
                        int offset = start + i * node;
                        foreach (int field in new[] { 8, 16, 56, 60, 0x174, 444, 448 })
                        {
                            if (raw.AsSpan(offset + field, 4).IndexOfAnyExcept((byte)0) >= 0)
                            { raw[offset + field + 3] = 0x73; }
                        }
                    }
                    raw[strings + 10] = 0x75;
                    raw[^1] = 0x32;
                    void Relink()
                    {
                        int previous = host.Inbox.Received(37);
                        var bytes = new byte[raw.Length];
                        int length = 0;
                        Assert.True(Compression.EncodeRuns(RunCode.Word, raw, bytes, ref length).Complete);
                        Assert.True(guest.Inbox.Send(0, Messages.EncodeArguments(7, [1, 0, 0, 0, 0, 0], bytes[..length], 0)));
                        Assert.True(guest.Inbox.Send(0, Messages.EncodeArguments(37, [1, 4, 0, 0, 0, 0], [], 0)));
                        Until(() => host.Inbox.Received(37) > previous);
                    }
                    raw[strings]++;
                    Relink();
                    Assert.False(entry.Values.Actions.Consumed);
                    raw[strings]--;
                    raw.AsSpan(start + 60, 4).Clear();
                    Relink();
                    Assert.False(entry.Values.Actions.Consumed);
                    raw[start + 63] = 0x73;
                    Relink();
                    Assert.True(entry.Values.Actions.Consumed);
                    ((INetworkDecisions)remote).ScenarioStateChanged();
                }
                remote.Synchronize();
                Until(() => entry.Values.Actions.Consumed);
                Assert.Same(entry, first.World.Events.Collection.At(3));
                Assert.Equal(b.LocalCivilization, entry.Values.WhoCiv);
                Assert.Equal(a.LocalCivilization, entry.Values.WhomCiv);
                Assert.Equal(before + 13, first.World.Civilizations[a.LocalCivilization].Gold);
                using var repeated = local.Gameplay.Lifecycle.Triggers.BeginTaken(() => "Oak", b.LocalCivilization, a.LocalCivilization, "host/repeated");
                Assert.Null(repeated.Resume());
                Assert.Equal(before + 13, first.World.Civilizations[a.LocalCivilization].Gold);
            }
            if (turn == 1)
            {
                Move(second, remote, first);
            }
            if (turn == 2 && !transfer && opponents == 0 && !assets)
            {
                var profile = remote.Profile();
                Assert.Contains("Test game", profile);
                Assert.Contains("Turn 2", profile);
                Assert.Contains("2 humans", profile);
                Assert.Contains("Map 40 × 50", profile);
                Assert.True(remote.CanEditOptions);
                Assert.False(remote.CanPropose);
                var optionsFolder = Directory.CreateTempSubdirectory("m6-chat-options-");
                try
                {
                    var options = remote.CurrentOptions;
                    var storage = new ClassicStorage(optionsFolder.FullName);
                    int votes = dispatched[106];
                    Assert.True(remote.ProposeOptions(options with
                    {
                        ClearChatOnBoot = true,
                        DoubleProduction = !options.DoubleProduction
                    }, storage));
                    Assert.False(remote.Voting);
                    Assert.Equal(options.DoubleProduction, remote.CurrentOptions.DoubleProduction);
                    Assert.Equal(votes, dispatched[106]);
                    var loaded = new ProcessContext();
                    Assert.Equal(PreferenceLoadStatus.Success, PreferenceFiles.Load(loaded, new(1024, true), storage));
                    Assert.True(loaded.MultiplayerPreferences.ClearChatBoot);
                    Assert.False(loaded.MultiplayerPreferences.ClearChatNewGame);
                    string History(bool newGame, bool firstSession)
                    {
                        remote.Chat.Configure(8192, _ => "previous", _ => { }, (_, _) => null, newGame, firstSession);
                        return remote.Chat.History;
                    }
                    Assert.Empty(History(false, true));
                    Assert.Equal("previous", History(true, false));
                    Assert.True(remote.ProposeOptions(options with { ClearChatOnNewGame = true }, storage));
                    Assert.Empty(History(true, false));
                    Assert.Equal("previous", History(false, true));
                    Assert.Equal(PreferenceLoadStatus.Success, PreferenceFiles.Load(loaded, new(1024, true), storage));
                    Assert.False(loaded.MultiplayerPreferences.ClearChatBoot);
                    Assert.True(loaded.MultiplayerPreferences.ClearChatNewGame);
                    Assert.False(local.CurrentOptions.ClearChatOnNewGame);
                }
                finally
                { optionsFolder.Delete(true); }
                Until(() => second.World.Multiplayer.Saved.Passwords[a.LocalCivilization] == "Example");
                var folder = Directory.CreateTempSubdirectory("m6-guest-save-");
                try
                {
                    var storage = new ClassicStorage(folder.FullName);
                    Assert.Equal(CoreSaveStatus.Success, remote.SaveClassic("network.NET", storage, new(), new(6, 6)));
                    var saved = ClassicFiles.DecodeStoredSave(File.ReadAllBytes(Path.Combine(folder.FullName, "network.NET")));
                    Assert.Equal(b.LocalCivilization, saved.Multiplayer!.ResumeCiv);
                    Assert.Equal((1 << a.LocalCivilization) | (1 << b.LocalCivilization), saved.Multiplayer.ClaimedHumans);
                    Reload(folder.FullName, saved, simultaneous, guestFile: true);
                }
                finally
                {
                    folder.Delete(true);
                }
            }
            if (turn == 3 && opponents == 0)
            {
                var builder = two.ObserveSinglePlayer()!.ActiveUnit!.Value;
                cancel = true;
                Run(second, remote, NetworkTurns.Found, new NamedValue("unit", new CommandValue.Unit(builder)));
                Assert.Equal(0, first.World.Entities.Cities.End);
                Assert.Equal(0, second.World.Entities.Cities.End);
                Assert.True(first.World.Entities.Units.Live(builder.Slot));
                Assert.True(second.World.Entities.Units.Live(builder.Slot));
                cancel = false;
                var foundingSite = second.World.Entities.Units.At(builder.Slot).Position;
                const MapFeatures improvements = MapFeatures.Irrigation | MapFeatures.Mine | MapFeatures.Road |
                    MapFeatures.Railroad | MapFeatures.Fortification;
                foreach (var state in new[] { first.World, second.World })
                {
                    state.Map.TileAt(foundingSite).Features |= improvements;
                    for (int c = 1; c <= 7; c++)
                    { state.Map.Remembered(c, foundingSite) = MapFeatures.Road; }
                }
                var creation = new List<ArgumentMessage>();
                var cleanup = new List<ArgumentMessage>();
                void CaptureCenter(Message packet, List<ArgumentMessage> log)
                {
                    if (packet.Header.Kind is not (144 or 151))
                    { return; }
                    var update = Messages.DecodeArguments(Messages.Encode(packet));
                    if (update.Arguments[0] == foundingSite.X && update.Arguments[1] == foundingSite.Y)
                    { log.Add(update); }
                }
                guest.Inbox.Dispatch += (_, packet) => CaptureCenter(packet, creation);
                host.Inbox.Dispatch += (_, packet) => CaptureCenter(packet, cleanup);
                Run(second, remote, NetworkTurns.Found, new NamedValue("unit", new CommandValue.Unit(builder)));
                Until(() => first.World.Entities.Cities.End == 1 && first.World.Entities.Cities.Storage[0].Name == "New Town");
                Assert.Equal(new[] { 2, 64 }, creation.Where(p => p.Header.Kind == 144).Take(2).Select(p => p.Arguments[2]));
                Assert.Equal(new[] { 1, 0 }, creation.Where(p => p.Header.Kind == 144).Take(2).Select(p => p.Arguments[3]));
                var clear = Assert.Single(cleanup, p => p.Header.Kind == 144);
                Assert.Equal([foundingSite.X, foundingSite.Y, 0x7c, 0, 1, 0], clear.Arguments);
                Until(() => cleanup.Count(p => p.Header.Kind == 151) >= 7);
                Assert.Equal(Enumerable.Range(1, 7), cleanup.Where(p => p.Header.Kind == 151).Select(p => p.Arguments[3]));
                foreach (var state in new[] { first.World, second.World })
                {
                    var final = state.Map.TileAt(foundingSite).Features;
                    Assert.True(final.HasFlag(MapFeatures.CitySite));
                    Assert.Equal(MapFeatures.None, final & improvements);
                    for (int c = 1; c <= 7; c++)
                    { Assert.Equal(final, state.Map.Remembered(c, foundingSite)); }
                }
                Assert.False(second.World.Entities.Units.Live(builder.Slot));
                Assert.False(first.World.Entities.Units.Live(builder.Slot));
                Assert.Equal(first.World.Entities.Cities.Storage[0].Token, second.World.Entities.Cities.Storage[0].Token);
                Assert.Equal(1, first.World.Civilizations[b.LocalCivilization].CityCount);
                if (assets)
                {
                    int donor = a.LocalCivilization, receiver = b.LocalCivilization;
                    var life = remote.Gameplay.Lifecycle;
                    var client = second.World.RemoteEntities!;
                    int Request(Func<int?> action)
                    {
                        int? result = null;
                        Until(() =>
                        {
                            local.PumpClock();
                            result = action();
                            return result != null;
                        });
                        return result!.Value;
                    }
                    using var existing = life.Create(receiver, "existing");
                    Assert.Equal(0, existing.Advance(64));
                    Assert.Equal(0, host.Inbox.Received(95));
                    var citySlot = new CitySlot(0);
                    var center = second.World.Entities.Cities.At(citySlot).Position;
                    using var check = life.Elimination.Begin(receiver, donor, "check", life.Incidents);
                    Assert.Equal(0, Request(() => { Assert.Null(check.Resume()); return check.Result; }));
                    Assert.Equal(1, guest.Inbox.Received(98));
                    second.World.Entities.Cities.At(citySlot).ShieldBox = 250;
                    int Claim() => Request(() => client.AcquireWonder(receiver, citySlot, WonderIds.Pyramids, 200, 39));
                    Assert.Equal(1, Claim());
                    Assert.Equal(0, Claim());
                    Assert.Equal(2, guest.Inbox.Received(72));
                    foreach (var state in new[] { first.World, second.World })
                    {
                        Assert.Equal(0, state.Globals.WonderCity[WonderIds.Pyramids]);
                        Assert.True(state.Entities.Cities.At(citySlot).Flags.WonderBuilt);
                        Assert.Equal(0, state.Entities.Cities.At(citySlot).ShieldBox);
                    }
                    UnitSlot Create()
                    {
                        using var op = life.Units.Begin(new(2), new((byte)receiver), center, "create");
                        int created = Request(() => { Assert.Null(op.Resume()); return op.Result?.Value; });
                        var id = new UnitSlot((ushort)created);
                        Assert.Equal(first.World.Entities.Units.At(id).Token, second.World.Entities.Units.At(id).Token);
                        Assert.Equal(receiver, second.World.Entities.Units.At(id).Owner.Value);
                        return id;
                    }
                    void Remove(CivilizationElimination.Operation op, params UnitSlot[] removed)
                    {
                        using (op)
                        {
                            Assert.Equal(1, Request(() => { Assert.Null(op.Resume()); return op.Result; }));
                            foreach (var id in removed)
                            {
                                Assert.False(first.World.Entities.Units.Live(id));
                                Assert.False(second.World.Entities.Units.Live(id));
                            }
                        }
                    }
                    var fighter = Create();
                    Remove(life.Elimination.BeginDestroy(life.Loss, fighter.Value, "destroy", life.Incidents), fighter);
                    Assert.Equal(1, guest.Inbox.Received(80));
                    Assert.True(guest.Inbox.Received(114) > 0);
                    fighter = Create();
                    Remove(life.Elimination.BeginEraseCargo(life.Loss, fighter.Value, "cargo", life.Incidents), fighter);
                    Assert.Equal(1, guest.Inbox.Received(78));
                    var firstMember = Create();
                    var secondMember = Create();
                    Request(() => client.Bottom(secondMember) ? 1 : null);
                    Assert.Equal(firstMember, second.World.Entities.Units.At(secondMember).Previous);
                    Request(() => client.Detach(secondMember) ? 1 : null);
                    Assert.Null(second.World.Entities.Units.At(secondMember).Previous);
                    Request(() => client.Attach(secondMember, center) ? 1 : null);
                    Assert.Equal(firstMember, second.World.Entities.Units.At(secondMember).Next);
                    Assert.Equal(0, Request(() => client.Gather(secondMember, false)));
                    Assert.Equal(0, windowRefreshes);
                    openCity = citySlot;
                    void Change(int unit, int x, int y) =>
                        host.Inbox.Send(1, Messages.EncodeArguments(135, [unit, x, y, 0, 0, 0], [], 0));
                    Change(-1, -1, -1);
                    Change(-1, center.X, center.Y);
                    Change(firstMember.Value, -1, -1);
                    foreach (int cityId in new[] { -1, 1, 0 })
                    { host.Inbox.Send(1, Messages.EncodeArguments(136, [cityId, 0, 0, 0, 0, 0], [], 0)); }
                    int redraw = guest.Inbox.Received(138);
                    host.Inbox.Header(1, 138);
                    Until(() => guest.Inbox.Received(138) == redraw + 1);
                    Assert.Equal(4, windowRefreshes);
                    first.World.Entities.Cities.At(citySlot).ShieldBox++;
                    local.Synchronize();
                    Until(() => windowRefreshes > 4);
                    Assert.Equal(first.World.Entities.Cities.At(citySlot).ShieldBox, second.World.Entities.Cities.At(citySlot).ShieldBox);
                    int changes = guest.Inbox.Received(135), homes = guest.Inbox.Received(136);
                    int deletes = guest.Inbox.Received(56);
                    Remove(life.Elimination.BeginEraseStack(life.Loss, firstMember.Value, "stack", life.Incidents), firstMember, secondMember);
                    Assert.Equal(deletes + 2, guest.Inbox.Received(56));
                    Assert.Equal(changes + 2, guest.Inbox.Received(135));
                    Assert.Equal(homes, guest.Inbox.Received(136));
                    openCity = null;
                    var world = first.World;
                    var point = Enumerable.Range(0, world.Map.Geometry.Area).Select(world.Map.Geometry.Coordinates)
                        .First(p => !world.Map.TileAt(p).Ocean && world.Map.CityOrUnitOwner(p) == null);
                    var slot = AddUnit(donor, point);
                    world.Entities.Units.At(slot).MovesUsed = 2;
                    world.Entities.Units.At(slot).Orders = UnitOrder.Sleeping;
                    int token = unchecked((int)world.Entities.Units.At(slot).Token.Value);
                    local.Synchronize();
                    Until(() => second.World.Entities.Units.Live(slot));
                    int prior = world.UnitTotals[donor];
                    int guestPrior = world.UnitTotals[receiver];
                    Assert.True(local.Parley.Invite(receiver));
                    Until(() => remote.Parley.Stage == Meeting.Invited);
                    remote.Parley.Answer(true);
                    Until(() => local.Parley.Stage == Meeting.Accepted);
                    local.Parley.Compose();
                    Assert.Contains(local.Parley.Choices(OfferKind.Units, false), row => row.Id == token);
                    Assert.True(local.Parley.Offer(OfferMode.Units, new(OfferKind.Units, 3, new([0, token, token]))));
                    Until(() => remote.Parley.Reviewing != null);
                    remote.Parley.Accept();
                    Until(() =>
                    {
                        local.PumpClock();
                        return second.World.Entities.Units.At(slot).Owner.Value == receiver;
                    });
                    foreach (var state in new[] { world, second.World })
                    {
                        var unit = state.Entities.Units.At(slot);
                        Assert.Equal(receiver, unit.Owner.Value);
                        Assert.Equal(point, unit.Position);
                        Assert.Equal(0, unit.MovesUsed);
                        Assert.Equal(UnitOrder.None, unit.Orders);
                        Assert.Equal(new CitySlot(0), unit.Home);
                        Assert.True(unit.Visibility.Contains(receiver));
                        Assert.Equal(prior - 1, state.UnitTotals[donor]);
                        Assert.Equal(guestPrior + 1, state.UnitTotals[receiver]);
                    }
                    foreach (var state in new[] { world, second.World })
                    { state.Entities.Units.At(slot).Visibility = state.Globals.HumanPlayers; }
                    string UnitLabel(bool byHome = false) => local.Parley.Choices(OfferKind.Units, true, byHome: byHome)
                        .Single(row => row.Id == token).Name;
                    Assert.DoesNotContain("New Town", UnitLabel(true));
                    local.Parley.Ask(OfferKind.Units);
                    Until(() => remote.Parley.DisclosureQuestion == OfferKind.Units);
                    remote.Parley.AnswerDisclosure(false);
                    Assert.Null(remote.Parley.DisclosureQuestion);
                    Assert.Equal(0, host.Inbox.Received(167));
                    local.Parley.Ask(OfferKind.Units);
                    Until(() => remote.Parley.DisclosureQuestion == OfferKind.Units);
                    remote.Parley.AnswerDisclosure(true);
                    Until(() => local.Parley.Disclosed(OfferKind.Units, true));
                    Assert.Contains("New Town", UnitLabel());
                    Assert.StartsWith("New Town", UnitLabel(true));
                    Assert.False(local.Parley.Disclosed(OfferKind.Cities, true));
                    local.Parley.Ask(OfferKind.Cities);
                    Until(() => remote.Parley.DisclosureQuestion == OfferKind.Cities);
                    remote.Parley.AnswerDisclosure(true);
                    Until(() => local.Parley.Disclosed(OfferKind.Cities, true));
                    var order = new List<uint>();
                    void ObserveDisclosure(ushort sender, Message packet)
                    {
                        if (packet.Header.Kind is >= 165 and <= 168)
                        { order.Add(packet.Header.Kind); }
                    }
                    host.Inbox.Dispatch += ObserveDisclosure;
                    remote.Parley.ShareAll(false);
                    Until(() => order.Count == 2);
                    Assert.Equal(new uint[] { 166, 168 }, order);
                    Assert.DoesNotContain("New Town", UnitLabel(true));
                    remote.Parley.ShareAll(true);
                    Until(() => order.Count == 4);
                    Assert.Equal(new uint[] { 166, 168, 165, 167 }, order);
                    host.Inbox.Dispatch -= ObserveDisclosure;
                    // Keep one independent unit. Cession removes the field unit homed to New Town.
                    var spare = AddUnit(receiver, point);
                    local.Synchronize();
                    Until(() => second.World.Entities.Units.Live(spare));
                    var city = Assert.Single(remote.Parley.Choices(OfferKind.Cities, false));
                    Assert.Contains("New Town", city.Name);
                    Assert.True(remote.Parley.Offer(OfferMode.Cities, new(OfferKind.Cities, 1, new([city.Id, 99]))));
                    Until(() => { local.PumpClock(); return local.Parley.Reviewing != null; });
                    int areas = guest.Inbox.Received(117);
                    local.Parley.Accept();
                    Until(() => second.World.Entities.Cities.Storage[0].TurnsCaptured == 3 && guest.Inbox.Received(117) == areas + 2);
                    foreach (var state in new[] { world, second.World })
                    {
                        var record = state.Entities.Cities.Storage[0];
                        Assert.Equal(receiver, record.Founder.Value);
                        Assert.Equal(donor, record.Owner.Value);
                        Assert.Equal(3, record.TurnsCaptured);
                        Assert.Equal((byte?)donor, state.Map.CityOwner(record.Position));
                        Assert.Equal(1, state.Civilizations[donor].CityCount);
                        Assert.Equal(0, state.Civilizations[receiver].CityCount);
                        Assert.False(state.Entities.Units.Live(slot));
                        Assert.True(state.Entities.Units.Live(spare));
                    }
                    local.Parley.Close();
                    Until(() => !remote.Parley.Active);
                    Assert.False(local.Parley.Disclosed(OfferKind.Cities, true));
                    Assert.False(remote.Parley.Disclosed(OfferKind.Units, false));
                    using var retire = life.Civilizations.Begin(receiver, 1, 1, "retire");
                    Request(() => { Assert.Null(retire.Resume()); return retire.Completed ? 1 : null; });
                    Assert.Equal(1, guest.Inbox.Received(53));
                    Assert.False(first.World.Globals.HumanPlayers.Contains(receiver));
                    Assert.True(first.World.Entities.Units.Live(spare));
                    return;
                }
            }
            if (interrupt && turn == 3)
            {
                Assert.False(one.ObserveSinglePlayer()!.CanAdvance);
                break;
            }
            bool repair = local.ResynchronizationPending;
            int full = dispatched[7];
            if (repair)
            {
                Assert.Equal(1, turn);
                second.World.Map.RememberedLayer(b.LocalCivilization)[0] ^= MapFeatures.Pollution;
                second.World.Globals.GameOptions.Tutorial = true;
            }
            if (prompts && !simultaneous && turn == 1)
            {
                now += 3000;
                local.PumpClock();
                remote.PumpClock();
                Assert.EndsWith("0:27", remote.TimerText);
            }
            Run(second, remote, NetworkTurns.EndTurn);
            if (prompts && !simultaneous && turn < 3)
            { Assert.Empty(remote.TimerText); }
            if (simultaneous)
            {
                Assert.Equal("other players", remote.WaitingFor);
                if (turn < 3)
                { Assert.Empty(remote.TimerText); }
            }
            Until(() => one.ObserveSinglePlayer()!.CanAdvance);
            Run(first, local, NetworkTurns.Advance);
            if (repair)
            {
                Assert.False(local.ResynchronizationPending);
                Assert.Null(local.ResynchronizationFailure);
                Until(() => dispatched[7] > full);
                Assert.Equal(full + 1, dispatched[7]);
                Assert.Equal(first.World.Map.RememberedLayer(b.LocalCivilization)[0], second.World.Map.RememberedLayer(b.LocalCivilization)[0]);
                Assert.True(second.World.Globals.GameOptions.Tutorial);
                second.World.Globals.GameOptions.Tutorial = false;
            }
            Assert.Equal(turn, local.CompletedRounds);
            Assert.Equal(turn, remote.CompletedRounds);
            if (prompts)
            {
                Assert.Equal(2, introduced.Count);
                Assert.Equal(2, prompted.Count);
                Assert.Equal(1, first.World.Multiplayer.Saved.Introduced[a.LocalCivilization]);
                Assert.Equal(1, second.World.Multiplayer.Saved.Introduced[b.LocalCivilization]);
                foreach (int kind in simultaneous ? new[] { 139, 140, 141, 142, 143 } : new[] { 22, 162 })
                { Assert.Equal(turn, dispatched[kind]); }
                if (simultaneous)
                {
                    Assert.Equal(0, host.Inbox.Received(140));
                    Assert.Equal(0, host.Inbox.Received(143));
                    Assert.Equal(0, guest.Inbox.Received(139));
                    Assert.Equal(0, guest.Inbox.Received(141));
                    Assert.Equal(0, guest.Inbox.Received(142));
                }
            }
        }
        if (opponents > 0)
        {
            int ai = Enumerable.Range(1, 7).Single(c => first.World.Globals.CivsAlive.Contains(c) &&
                !first.World.Globals.HumanPlayers.Contains(c));
            Assert.True(first.World.Civilizations[ai].CityCount > 0, "The AI should have founded its capital");
            Until(() => second.World.Civilizations[ai].CityCount == first.World.Civilizations[ai].CityCount);
            Assert.Equal(first.World.Entities.Cities.Storage[0].Position, second.World.Entities.Cities.Storage[0].Position);
            Assert.Equal(first.World.Entities.Cities.Storage[0].Name, second.World.Entities.Cities.Storage[0].Name);
        }
        disconnected = true;
        guest.Dispose();
        Until(() =>
        {
            local.PumpClock();
            return local.LostPlayer != null;
        });
        Assert.Equal("Lee", local.LostPlayer);
        Assert.Equal(1, host.PlayerCount);
        Assert.Equal(-1, host.Lobby.Mappings[b.LocalCivilization]);
        Assert.False(first.World.Globals.HumanPlayers.Contains(b.LocalCivilization));
        Assert.True(first.World.Globals.CivsAlive.Contains(b.LocalCivilization));
        Assert.Equal(0, host.Lobby.Claimed & (1 << b.LocalCivilization));
        for (int step = 0; step < 8 && !one.ObserveSinglePlayer()!.CanAct; step++)
        {
            Run(first, local, NetworkTurns.Advance);
        }
        Assert.True(one.ObserveSinglePlayer()!.CanAct);
        Assert.Equal(4, first.World.Globals.Turn);
        Run(first, local, NetworkTurns.EndTurn);
        for (int step = 0; step < 8 && !one.ObserveSinglePlayer()!.CanAct; step++)
        {
            Run(first, local, NetworkTurns.Advance);
        }
        Assert.True(one.ObserveSinglePlayer()!.CanAct);
        Assert.Equal(5, first.World.Globals.Turn);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void RunningJoinTakesControlAfterWorldTransfer(bool simultaneous, bool reconnect)
    {
        uint now = 0;
        using var host = new DesktopLobby("127.0.0.1", "Ada", "Room", null, now, 0, 0);
        using var successor = new DesktopLobby("127.0.0.2", "Lee", "", "127.0.0.1", now, host.Port, 0);
        using var first = new SessionRuntime(new(), new(1));
        using var second = new SessionRuntime(new(), new(2));
        using var third = new SessionRuntime(new(), new(3));
        var rules = NativeRules.Load(ClassicContent.Builtin.Load()).Input;
        var random = new GameplayRandom(45, "first");
        var next = new GameplayRandom(92, "second");
        var last = new GameplayRandom(184, "third");
        using var a = new NetworkStart(first, host.Inbox, host.Lobby, true, random, new(rules));
        using var b = new NetworkStart(second, successor.Inbox, successor.Lobby, false, next, new(rules));
        var peers = new List<(DesktopLobby Connection, NetworkStart Setup)> { (host, a), (successor, b) };
        var playing = new List<(SessionRuntime Runtime, NetworkTurns Turns)>();
        var advancing = new Dictionary<NetworkTurns, CommandId>();
        var welcomed = new HashSet<NetworkTurns>();
        void Until(Func<bool> done, string phase, bool play = false)
        {
            var watch = Stopwatch.StartNew();
            while (!done())
            {
                Assert.True(watch.ElapsedMilliseconds < 10000, $"{phase} at {now}, turn {first.World.Globals.Turn}");
                foreach (var (connection, setup) in peers)
                {
                    if (connection.Pump(now) != null && !setup.Ready) { setup.Poll(now); }
                    Assert.Null(connection.Error);
                }
                foreach (var (runtime, turns) in playing)
                {
                    turns.PumpClock();
                    Assert.False(turns.Stopped);
                    if (!play) { continue; }
                    if (runtime.HasPendingCommands)
                    {
                        runtime.AdvanceOne();
                        if (advancing.TryGetValue(turns, out var id) &&
                            turns.Player!.Result(id)?.Interaction is { } notice)
                        {
                            Assert.Contains((reconnect ? "Lee" : "Pat") + " has joined the game.", notice.Spec.Prompt);
                            Assert.True(welcomed.Add(turns));
                            Assert.True(turns.Player.Reply(notice.Id, 0).Accepted);
                        }
                        if (!runtime.HasPendingCommands) { turns.Synchronize(); }
                    }
                    else if (turns.Player!.ObserveSinglePlayer()!.CanAdvance && !turns.NeedsInput)
                    {
                        advancing[turns] = turns.Player.Submit(new(NetworkTurns.Advance, new([]))).Correlation.Command;
                    }
                }
                now++;
                Thread.Yield();
            }
        }
        Until(() => successor.Answer != null, "registration");
        a.Start(simultaneous, computerPlayers: reconnect ? 0 : 1,
            doubleProduction: reconnect, doubleMovement: reconnect);
        Until(() => b.Choosing, "lobby");
        a.Choose(a.Choices().First().Leader, "Ada");
        Until(() => successor.Lobby.Claimed != 0, "claim");
        b.Choose(b.Choices().First().Leader, "Lee");
        Until(() => a.Ready && b.Ready, "launch");
        a.Dispose();
        b.Dispose();
        using var local = Play(first, host, a, random, () => now);
        using var remote = Play(second, successor, b, next, () => now);
        playing.Add((first, local));
        playing.Add((second, remote));
        Until(() => local.CanSave && (!simultaneous || remote.CanSave), "first input", true);
        var pendingOffer = new ParleyOffer(OfferMode.Gold, b.LocalCivilization, a.LocalCivilization, 9, new(OfferKind.Gold, 3));
        if (reconnect)
        {
            first.World.Civilizations[b.LocalCivilization].Gold = 50;
            local.Synchronize();
            Assert.True(remote.Parley.Invite(a.LocalCivilization));
            Until(() => local.Parley.Stage == Meeting.Invited, "guest invitation");
            local.Parley.Answer(true);
            Until(() => remote.Parley.Stage == Meeting.Accepted, "guest audience");
            remote.Parley.Compose();
            Assert.True(remote.Parley.Offer(pendingOffer.Mode, pendingOffer.Right));
            Until(() => local.Parley.Reviewing != null, "host review");
            local.Parley.Accept();
            // Disconnect before the guest can send Execute.
            playing.RemoveAt(1);
            peers.RemoveAt(1);
            successor.Dispose();
            Until(() => local.LostPlayer != null, "disconnect");
            Assert.False(first.World.Globals.HumanPlayers.Contains(b.LocalCivilization));
        }
        if (!reconnect)
        {
            using var chooser = new DesktopLobby("127.0.0.4", "Chooser", "", "127.0.0.1", now, host.Port, 0);
            using var setup = new NetworkStart(third, chooser.Inbox, chooser.Lobby, false, last, new(rules));
            peers.Add((chooser, setup));
            Until(() => setup.Choosing, "temporary profile");
            int claim = Assert.Single(setup.Choices()).Leader;
            chooser.Lobby.RequestNation(claim, 0);
            Until(() => chooser.Inbox.Received(38) != 0, "temporary claim");
            peers.RemoveAt(2);
            chooser.Dispose();
            Until(() => host.PlayerCount == 2, "abandoned chooser");
            Assert.Equal(0, host.Lobby.Claimed & (1 << claim));
        }
        // An abandoned running join must not leak its claim, admit the
        // departed player or leave the existing players' clocks on hold.
        using (var pending = new DesktopLobby("127.0.0.5", "Pending", "", "127.0.0.1", now, host.Port, 0))
        using (var candidate = new SessionRuntime(new(), new(30)))
        using (var attempt = new NetworkStart(candidate, pending.Inbox, pending.Lobby, false, new(815, "pending"), new(rules)))
        {
            int previous = host.PlayerCount;
            int count = successor.Inbox.Received(156);
            peers.Add((pending, attempt));
            Until(() => attempt.Choosing, "aborted join profile");
            Assert.False(local.CanTransfer);
            Assert.Equal(!reconnect, local.CanResynchronize);
            int seat = Assert.Single(attempt.Choices()).Leader;
            attempt.Choose(seat, "Pending");
            Until(() => local.Joining, "aborted join hold");
            Assert.False(first.World.Globals.HumanPlayers.Contains(seat));
            Assert.NotEqual(0, host.Lobby.Claimed & (1 << seat));
            Assert.False(local.CanSave);
            // Let the host queue MapStruct and the image before the
            // disconnect. A successful map send does not finish admission.
            local.PumpClock();
            local.PumpClock();
            Assert.True(local.Joining);
            if (simultaneous)
            {
                attempt.Leave(now);
                // Deliver cancellation before the next transfer step. Once
                // ReadyToStart is already on the wire it cannot be retracted.
                var wait = Stopwatch.StartNew();
                while (attempt.Canceling || !host.Inbox.PendingCancellation((ushort)pending.Lobby.Connection))
                {
                    Assert.True(wait.ElapsedMilliseconds < 5000);
                    pending.Pump(now);
                    attempt.Poll(now);
                    host.Pump(now++);
                    Thread.Yield();
                }
                Until(() => host.PlayerCount == previous, "flush cancellation");
            }
            peers.RemoveAt(peers.Count - 1);
            pending.Dispose();
            Until(() => !local.Joining && host.PlayerCount == previous && local.CanSave &&
                (reconnect || !remote.Joining && successor.Inbox.Received(102) > 0), "recover interrupted transfer");
            Assert.False(first.World.Globals.HumanPlayers.Contains(seat));
            Assert.Equal(0, host.Lobby.Claimed & (1 << seat));
            Assert.Equal(previous, first.World.Multiplayer.PlayerCount);
            if (!reconnect)
            {
                Assert.Equal(count, successor.Inbox.Received(156));
                Until(() => !second.World.Globals.HumanPlayers.Contains(seat), "restore computer control");
            }
        }
        using var other = new DesktopLobby(reconnect ? "127.0.0.2" : "127.0.0.3", reconnect ? "Lee" : "Pat", "", "127.0.0.1", now, host.Port, 0);
        using var c = new NetworkStart(third, other.Inbox, other.Lobby, false, last, new(rules));
        peers.Add((other, c));
        Until(() => c.Choosing && other.Answer != null, "running profile");
        Assert.True(other.Answer!.Selectable());
        Assert.Equal(3, other.Answer.Phase);
        Assert.False(c.WorldReceived);
        Assert.True(c.Restored);
        var available = Assert.Single(c.Choices()).Leader;
        if (reconnect) { Assert.Equal(b.LocalCivilization, available); }
        Action? privateReply = null;
        Func<bool>? resolved = null;
        if (!reconnect)
        {
            first.World.NetworkDecisions!.Rates(b.LocalCivilization, false);
            Until(() => successor.Inbox.Received(157) == 1, "rate request");
            var player = remote.Player!;
            var decision = player.Submit(new(NetworkTurns.Advance, new([])));
            Until(() =>
            {
                second.AdvanceOne();
                decision = player.Result(decision.Correlation.Command)!;
                return decision.Interaction != null;
            }, "private rates");
            var id = decision.Interaction!.Id;
            privateReply = () =>
            {
                Assert.True(player.Reply(id, 1).Accepted);
                second.AdvanceOne();
                Assert.Equal(CommandStatus.Pending, player.Result(decision.Correlation.Command)!.Status);
            };
            resolved = () =>
            {
                second.AdvanceOne();
                decision = player.Result(decision.Correlation.Command)!;
                if (!decision.Status.Terminal()) { return false; }
                Assert.Equal(CommandStatus.Completed, decision.Status);
                Assert.False(player.Reply(id, 1).Accepted);
                return true;
            };
        }
        c.Choose(available, reconnect ? "Lee" : "Pat");
        Until(() => reconnect ? local.Joining : remote.Joining, "hold");
        Assert.False(reconnect ? local.CanSave : remote.CanSave);
        privateReply?.Invoke();
        Until(() => c.Ready && !remote.Joining && !local.Joining, "transfer");
        c.Dispose();
        using var late = Play(third, other, c, last, () => now);
        if (resolved != null)
        {
            Until(resolved, "resolve retained rates");
            Assert.Equal(0, other.Inbox.Received(157));
        }
        playing.Add((third, late));
        Assert.Equal(first.World.Globals.Turn, third.World.Globals.Turn);
        Assert.Equal(first.World.Entities.Units.End, third.World.Entities.Units.End);
        Assert.Equal(reconnect ? 1 : 2, third.World.Globals.HumanPlayers.Count);
        Assert.False(first.World.Globals.HumanPlayers.Contains(available));
        Assert.NotEqual(0, other.Lobby.Claimed & (1 << available));
        Assert.Equal(simultaneous, third.World.Multiplayer.Saved.Simultaneous);
        Assert.Equal(reconnect, third.World.Multiplayer.Saved.DoubleProduction);
        Assert.Equal(reconnect, third.Process.Rules.DoubleMovementApplied);
        Assert.Equal(first.Process.Rules.Definitions.Units[0].Movement, third.Process.Rules.Definitions.Units[0].Movement);
        Assert.Equal(first.Process.Rules.Definitions.Units[0].Movement, second.Process.Rules.Definitions.Units[0].Movement);
        var listing = host.Lobby.Describe();
        Assert.Equal(GameAdvertisement.Mask(host.PlayerCount), listing.Players);
        Assert.Equal(StateConversion.EncodeCivilizations(first.World.Globals.CivsAlive), listing.Alive);
        Assert.Equal(StateConversion.EncodeGameStatus(first.World.Globals.Status), listing.Flags);
        Assert.Equal(first.World.Globals.FirstLaunchTurn, listing.FirstLaunch);
        // Bit zero participates in LAN admission but is never selectable.
        Assert.True(first.World.Globals.CivsAlive.Contains(0));
        Assert.True(listing.Selectable());
        using (var extra = new DesktopLobby("127.0.0.5", "Extra", "", "127.0.0.1", now, host.Port, 0))
        using (var fourth = new SessionRuntime(new(), new(4)))
        using (var full = new NetworkStart(fourth, extra.Inbox, extra.Lobby, false, new(923, "fourth"), new(rules)))
        {
            int beforeCount = host.PlayerCount;
            peers.Add((extra, full));
            Until(() => full.Choosing && extra.Answer != null, "full game profile");
            Assert.Empty(full.Choices());
            Assert.False(full.CheckAvailability());
            Assert.Equal("No civilizations are available.", full.ChoiceFailure);
            Until(() => !full.Canceling && host.PlayerCount == beforeCount, "full chooser cancellation");
            peers.Remove((extra, full));
        }
        if (reconnect)
        {
            Assert.False(local.Parley.Active);
            int balance = first.World.Civilizations[b.LocalCivilization].Gold;
            Assert.Equal(50, balance);
            Assert.True(other.Inbox.Send(0, pendingOffer.Packet(true)));
            Until(() => host.Inbox.Received(134) == 1, "old approval");
            Assert.Equal(balance, first.World.Civilizations[b.LocalCivilization].Gold);
        }
        local.Player!.Submit(new(NetworkTurns.EndTurn, new([])));
        if (!reconnect)
        {
            Until(() => remote.CanSave, "second input", true);
            remote.Player!.Submit(new(NetworkTurns.EndTurn, new([])));
        }
        int expected = simultaneous ? 0 : reconnect ? 1 : 2;
        Until(() => late.CanSave && welcomed.Count >= expected && !first.HasPendingCommands &&
            (reconnect || !second.HasPendingCommands), "late input", true);
        Assert.Equal(expected, welcomed.Count);
        Assert.DoesNotContain(late, welcomed);
        Assert.Equal(!simultaneous, welcomed.Contains(local));
        Assert.Equal(simultaneous ? 2 : 1, third.World.Globals.Turn);
        Assert.True(first.World.Globals.HumanPlayers.Contains(available));
        Assert.True(third.World.Globals.HumanPlayers.Contains(available));
        Assert.True(late.Player!.ObserveSinglePlayer()!.CanAct);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    public void ThirdPeerReconnectsToPromotedHost(bool promoteDecidingPlayer, bool paidHelp = false, bool simultaneous = false) =>
        ThreePeers(paidHelp ? TransferCase.AcceptAid : TransferCase.Government, promoteDecidingPlayer, simultaneous);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IntroductionAfterPromotionPreservesReconnectedTurn(bool promoteDecidingPlayer) =>
        ThreePeers(TransferCase.Government, promoteDecidingPlayer, false, introduceAfterPromotion: true);

    [Fact]
    public void GovernmentNoticesVisitRemoteObserversInCivilizationOrder() =>
        ThreePeers(TransferCase.GovernmentNotices, false, false);

    private static UnitSlot PlaceWarrior(SessionRuntime first, NetworkTurns local, int owner, MapPoint at)
    {
        var world = first.World;
        ref var civ = ref world.Civilizations[owner];
        var pool = world.Entities.Units;
        var reserved = OpenCiv2.Core.State.EntityAllocation.ReserveUnit(pool, new((byte)owner), civ.MilitaryCount, world.Globals.HumanPlayers)!.Value;
        world.Globals.UnitEnd = (short)pool.End;
        civ.UnitsActive[2]++;
        civ.MilitaryCount++;
        world.UnitTotals[owner]++;
        ref var created = ref pool.At(reserved);
        created = new()
        {
            Type = new(2),
            Owner = new((byte)owner),
            Token = first.Process.Tokens.AssignUnit(),
            Position = new(-1, -1),
            Destination = new(-1, -1),
            Orders = UnitOrder.None,
            Visibility = world.Globals.HumanPlayers
        };
        local.Gameplay.Stacks.AttachAtFront(reserved.Value, at, false);
        return reserved;
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RefuseAidDuringTransfer(bool promoteResponder, bool simultaneous) =>
        ThreePeers(TransferCase.RefuseAid, promoteResponder, simultaneous);

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TransferAfterLift(bool promoteResponder, bool simultaneous) =>
        ThreePeers(TransferCase.AfterLift, promoteResponder, simultaneous);

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PoliticalOfferDuringTransfer(bool promoteResponder, bool simultaneous) =>
        ThreePeers(TransferCase.PoliticalOffer, promoteResponder, simultaneous);

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PoliticalPlacementDuringTransfer(bool promoteResponder, bool simultaneous) =>
        ThreePeers(TransferCase.PoliticalPlacement, promoteResponder, simultaneous);

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void BribeQuoteDuringTransfer(bool promoteResponder, bool simultaneous) =>
        ThreePeers(TransferCase.Bribe, promoteResponder, simultaneous);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CommittedBribeDuringTransfer(bool promotePayer) =>
        ThreePeers(TransferCase.CommittedBribe, promotePayer, true);

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    public void PalaceDecisionDuringTransfer(bool promoteResponder, bool simultaneous, bool expire) =>
        ThreePeers(expire ? TransferCase.PalaceTimeout : TransferCase.Palace, promoteResponder, simultaneous);

    private sealed class RemoteQuotePresentation(int? payer = null) : IUnitEspionageEffects
    {
        public int Publications { get; private set; }
        public int Redraws { get; private set; }
        public void Publish() => Publications++;
        public void Redraw(MapPoint position) => Redraws++;
        public void Incorruptible(UnitMissionSubject target, int actor) => Assert.Fail();
        public List<int> Recruitments { get; } = [];
        public void Sound(UnitEspionageSound sound)
        {
            Assert.NotNull(payer);
            Assert.Equal(UnitEspionageSound.Spy, sound);
        }
        public void RefreshStatus(int civilization) => Assert.Equal(payer, civilization);
        public void Recruited(UnitMissionSubject unit, int gold) => Recruitments.Add(gold);
        public void EnsureVisible(MapPoint position) => Assert.Fail();
        public void Deserted(UnitMissionSubject target, string newOwnerPlural) => Assert.Fail();
        public void Delay(int ticks) => Assert.Fail();
        public void Sabotaged(UnitMissionSubject actor, UnitMissionSubject target) => Assert.Fail();
        public void Explosion(MapPoint position) => Assert.Fail();
    }

    private enum TransferCase { Palace, PalaceTimeout, Bribe, CommittedBribe, GovernmentNotices, Government, AcceptAid, RefuseAid, AfterLift, PoliticalOffer, PoliticalPlacement }

    private static void ThreePeers(TransferCase scenario, bool promoteDecidingPlayer, bool simultaneous, bool introduceAfterPromotion = false)
    {
        bool governmentNotices = scenario == TransferCase.GovernmentNotices;
        bool bribe = scenario == TransferCase.Bribe;
        bool palace = scenario is TransferCase.Palace or TransferCase.PalaceTimeout;
        bool timeout = scenario == TransferCase.PalaceTimeout;
        bool paidHelp = !palace && scenario is not (TransferCase.Government or TransferCase.GovernmentNotices or TransferCase.Bribe);
        bool refuse = scenario is TransferCase.RefuseAid or TransferCase.AfterLift;
        bool afterLift = scenario is TransferCase.AfterLift or TransferCase.PoliticalPlacement;
        bool political = scenario is TransferCase.PoliticalOffer or TransferCase.PoliticalPlacement;
        uint now = 0;
        using var host = new DesktopLobby("127.0.0.1", "Ada", "Room", null, now, 0, 0);
        using var successor = new DesktopLobby("127.0.0.2", "Lee", "", "127.0.0.1", now, host.Port, 0);
        using var other = new DesktopLobby("127.0.0.3", "Pat", "", "127.0.0.1", now, host.Port, 0);
        using var first = new SessionRuntime(new(), new(1));
        using var second = new SessionRuntime(new(), new(2));
        using var third = new SessionRuntime(new(), new(3));
        var rules = NativeRules.Load(ClassicContent.Builtin.Load()).Input;
        var random = new GameplayRandom(45, "first");
        var next = new GameplayRandom(92, "second");
        var last = new GameplayRandom(184, "third");
        using var a = new NetworkStart(first, host.Inbox, host.Lobby, true, random, new(rules));
        using var b = new NetworkStart(second, successor.Inbox, successor.Lobby, false, next, new(rules));
        using var c = new NetworkStart(third, other.Inbox, other.Lobby, false, last, new(rules));
        NetworkTurns[] turns = [];
        NetworkTurns? paused = null;
        void Until(Func<bool> done, string phase)
        {
            var watch = Stopwatch.StartNew();
            while (!done())
            {
                Assert.True(watch.ElapsedMilliseconds < 10000, $"{phase} at {now}, {successor.PlayerCount} players, {successor.Lobby.Awaited} awaited");
                if (host.Pump(now) != null && !a.Ready) { a.Poll(now); }
                if (successor.Pump(now) != null && !b.Ready) { b.Poll(now); }
                if (other.Pump(now) != null && !c.Ready) { c.Poll(now); }
                Assert.Null(host.Error);
                Assert.Null(successor.Error);
                Assert.Null(other.Error);
                foreach (var turn in turns)
                {
                    // Deliver 76 but hold the responder's callback until 14 arrives.
                    if (turn == paused)
                    {
                        if (!turn.Transferring) { continue; }
                        paused = null;
                    }
                    turn.PumpClock();
                }
                now++;
                Thread.Yield();
            }
        }
        Until(() => successor.Answer != null && other.Answer != null, "register");
        a.Start(simultaneous, computerPlayers: paidHelp || bribe ? 2 : governmentNotices ? 1 : 0, chatFromStart: true);
        Until(() => b.Choosing && c.Choosing, "profile");
        a.Choose(a.Choices().First().Leader, "Ada");
        Until(() => successor.Lobby.Claimed != 0, "claim one");
        b.Choose(b.Choices().First().Leader, "Lee");
        Until(() => System.Numerics.BitOperations.PopCount(other.Lobby.Claimed) == 2, "claim two");
        c.Choose(c.Choices().First().Leader, "Pat");
        Until(() => a.Ready && b.Ready && c.Ready, "launch");
        a.Dispose();
        b.Dispose();
        c.Dispose();
        using var original = Play(first, host, a, random, () => now);
        using var promoted = Play(second, successor, b, next, () => now);
        using var remaining = Play(third, other, c, last, () => now);
        turns = [original, promoted, remaining];
        if (governmentNotices)
        {
            var world = first.World;
            int ai = Enumerable.Range(1, 7).Single(id => world.Globals.CivsAlive.Contains(id) && !world.Globals.HumanPlayers.Contains(id));
            world.Globals.RevealMap = 1;
            world.Civilizations[ai].Government = Government.Despotism;
            world.Civilizations[ai].Flags.Revolution = false;
            var announcements = new List<GovernmentChangeNotice>();
            var changes = new GovernmentChanges(world, first.Process.Rules, original.Gameplay.Stacks,
                _ => Assert.Fail(), _ => Assert.Fail(), announcements.Add);
            var notices = new Dictionary<int, int>();
            void Listen(MessageInbox inbox, int viewer) => inbox.Dispatch += (_, packet) =>
            {
                if (packet.Header.Kind == 106)
                { notices.Add(viewer, Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0]); }
            };
            Listen(successor.Inbox, b.LocalCivilization);
            Listen(other.Inbox, c.LocalCivilization);
            changes.Change(ai, 6);
            Until(() => notices.Count == 2, "government notices");
            Assert.True(Assert.Single(announcements).Overthrown);
            Assert.Equal(43, notices[Math.Min(b.LocalCivilization, c.LocalCivilization)]);
            Assert.Equal(44, notices[Math.Max(b.LocalCivilization, c.LocalCivilization)]);
            Assert.True(world.Civilizations[ai].Flags.Revolution);
            Assert.Equal(2, world.Civilizations[ai].TaxRate);
            return;
        }
        first.World.Civilizations[c.LocalCivilization].Treaties[a.LocalCivilization].SpyChat = true;
        Assert.True(original.Chat.Send([b.LocalCivilization], "Treaty test"));
        Until(() => promoted.Chat.Unread == 1 && remaining.Chat.Unread == 1, "interception");
        Assert.DoesNotContain("Intercepted", promoted.Chat.History);
        Assert.Contains("Intercepted", remaining.Chat.History);
        Assert.Contains("Treaty test", remaining.Chat.History);
        first.World.Civilizations[c.LocalCivilization].Treaties[a.LocalCivilization].SpyChat = false;
        first.World.Civilizations[b.LocalCivilization].Gold = 100;
        original.Synchronize();
        Until(() => promoted.Parley.Balance == 100, "initial treasury");
        int before = remaining.Parley.Balance;
        // Both invitations are already on the wire when the first arrives.
        Assert.True(promoted.Parley.Invite(c.LocalCivilization));
        Assert.True(remaining.Parley.Invite(b.LocalCivilization));
        Until(() => !promoted.Parley.Active && !remaining.Parley.Active, "crossed invitations");
        Assert.Equal("Player is busy.", promoted.Parley.Notice);
        Assert.Equal("Player is busy.", remaining.Parley.Notice);
        Assert.False(original.Parley.Active);
        Assert.True(promoted.Parley.Invite(c.LocalCivilization));
        Until(() => remaining.Parley.Stage == Meeting.Invited, "invitation");
        remaining.Parley.Answer(true);
        Until(() => promoted.Parley.Stage == Meeting.Accepted, "audience");
        promoted.Parley.Compose();
        ushort peer = (ushort)successor.Lobby.Connection;
        Assert.True(host.Inbox.Send(peer, Messages.EncodeArguments(165, [c.LocalCivilization, 1, 0, 0, 0, 0], [], 0)));
        Assert.True(other.Inbox.Send(peer, Messages.EncodeArguments(165, [a.LocalCivilization, 1, 0, 0, 0, 0], [], 0)));
        Until(() => successor.Inbox.Received(165) == 2, "mismatched disclosure");
        Assert.False(promoted.Parley.Disclosed(OfferKind.Cities, true));
        remaining.Parley.ShareAll(true);
        Until(() => promoted.Parley.Disclosed(OfferKind.Units, true), "private detail flags");
        Assert.True(promoted.Parley.Disclosed(OfferKind.Cities, true));
        Assert.Equal(0, host.Inbox.Received(167));
        var gift = new ParleyOffer(OfferMode.Gold, b.LocalCivilization, c.LocalCivilization, 9, new(OfferKind.Gold, 12));
        Assert.True(promoted.Parley.Offer(gift.Mode, gift.Right));
        Until(() => remaining.Parley.Reviewing != null, "review");
        Assert.Equal(0, host.Inbox.Received(130));
        // A third party sees Busy without replacing the open private offer.
        var pendingGift = remaining.Parley.Reviewing;
        Assert.True(original.Parley.Invite(c.LocalCivilization));
        Until(() => !original.Parley.Active, "third-party invitation");
        Assert.Equal("Player is busy.", original.Parley.Notice);
        Assert.Equal(Meeting.AwaitResponse, promoted.Parley.Stage);
        Assert.Same(pendingGift, remaining.Parley.Reviewing);
        Assert.True(promoted.Parley.Disclosed(OfferKind.Cities, true));
        Assert.True(successor.Inbox.Send(0, gift.Packet(true)));
        Until(() => host.Inbox.Received(134) == 1, "premature execution");
        Assert.Equal(100, first.World.Civilizations[b.LocalCivilization].Gold);
        remaining.Parley.Accept();
        Until(() => promoted.Parley.Balance == 88 && remaining.Parley.Balance == before + 12, "guest exchange");
        Assert.True(successor.Inbox.Send(0, gift.Packet(true)));
        Until(() => host.Inbox.Received(134) == 3, "duplicate execution");
        Assert.Equal(88, first.World.Civilizations[b.LocalCivilization].Gold);
        int buyer = b.LocalCivilization, seller = c.LocalCivilization, target = a.LocalCivilization;
        third.World.Civilizations[seller].Treaties[target].Contact = true;
        Assert.Contains(remaining.Parley.Choices(OfferKind.War, true), row => row.Id == target);
        Assert.False(remaining.Parley.TreatyOptions(true).Enabled[3]);
        Assert.True(remaining.Parley.Offer(OfferMode.Barter,
            new(OfferKind.War, 1, new([target])), new(OfferKind.Treaty, 1)));
        Until(() => promoted.Parley.Reviewing != null, "treaty for war");
        promoted.Parley.Accept();
        Until(() => second.World.Civilizations[buyer].Treaties[target].War &&
            third.World.Civilizations[seller].Treaties[buyer].Peace, "mixed barter");
        Assert.False(first.World.Civilizations[seller].Treaties[target].War);
        Assert.False(promoted.Parley.TreatyOptions(true).Enabled[1]);
        Assert.True(promoted.Parley.TreatyOptions(true).Enabled[3]);
        Assert.False(promoted.Parley.TreatyOptions(false).Enabled[3]);
        Assert.True(promoted.Parley.Offer(OfferMode.Demand, new(OfferKind.TreatyChoice, 0)));
        Until(() => remaining.Parley.Reviewing != null, "ceasefire demand");
        remaining.Parley.Accept();
        Until(() => second.World.Civilizations[buyer].Treaties[seller].Ceasefire, "ceasefire");
        Assert.Equal(2, promoted.Parley.TreatyOptions(false).Selected);
        // Two guests cancel peace while the host is outside the dialogue.
        // Both sides retain ceasefire and can immediately negotiate again.
        Until(() => third.World.Civilizations[buyer].Treaties[seller].Ceasefire, "shared ceasefire");
        int priorExecution = host.Inbox.Received(134);
        Assert.True(remaining.Parley.Offer(OfferMode.Treaty, new(OfferKind.Treaty, 3)));
        Until(() => promoted.Parley.Notice == "Treaty cancelled." &&
            !first.World.Civilizations[buyer].Treaties[seller].Peace, "guest cancellation");
        Assert.Equal(Meeting.Compose, remaining.Parley.Stage);
        Assert.Equal(Meeting.AwaitOffer, promoted.Parley.Stage);
        foreach (var state in new[] { first.World, second.World, third.World })
        {
            Assert.False(state.Civilizations[buyer].Treaties[seller].Peace);
            Assert.True(state.Civilizations[seller].Treaties[buyer].Ceasefire);
        }
        Assert.Equal(priorExecution, host.Inbox.Received(134));
        promoted.Parley.Close();
        Until(() => !remaining.Parley.Active, "close");
        Assert.True(promoted.Chat.Show());
        promoted.Chat.Close();
        List<string> promotionPrompts = [];
        void Run(SessionRuntime runtime, NetworkTurns session, string name)
        {
            var client = session.Player!;
            var command = client.Submit(new(name, new([])));
            Until(() =>
            {
                command = client.Result(command.Correlation.Command)!;
                if (introduceAfterPromotion && session == promoted && command.Interaction is { } notice)
                {
                    promotionPrompts.Add(notice.Spec.Prompt);
                    Assert.True(client.Reply(notice.Id, 0).Accepted);
                }
                if ((refuse || afterLift) && command.Interaction is { } research)
                {
                    Assert.Equal("Choose the next advance.", research.Spec.Prompt);
                    Assert.True(client.Reply(research.Id, research.Spec.Choices[0]).Accepted);
                }
                if (command.Status.Terminal()) { return true; }
                runtime.AdvanceOne();
                return false;
            }, name);
            Assert.True(command.Status == CommandStatus.Completed, command.Code);
        }
        void StartRound(SessionRuntime runtime, NetworkTurns leader, params (SessionRuntime Runtime, NetworkTurns Session)[] guests)
        {
            Run(runtime, leader, NetworkTurns.Advance);
            if (!simultaneous) { return; }
            void Advance(SessionRuntime machine, NetworkTurns side)
            {
                Until(() => side.Player!.ObserveSinglePlayer()!.CanAdvance, "phase grant");
                Run(machine, side, NetworkTurns.Advance);
            }
            foreach (var guest in guests) { Advance(guest.Runtime, guest.Session); }
            Advance(runtime, leader);
            foreach (var guest in guests)
            {
                Advance(guest.Runtime, guest.Session);
                Advance(guest.Runtime, guest.Session);
                Assert.True(guest.Session.Player!.ObserveSinglePlayer()!.CanAct);
            }
        }
        void ApproveMovement(NetworkTurns leader, bool enabled, params NetworkTurns[] voters)
        {
            var change = leader.CurrentOptions with { DoubleMovement = enabled };
            Assert.True(leader.ProposeOptions(change, new BufferedHallStorage()));
            foreach (var voter in voters)
            {
                Until(() => voter.Question != null, "movement ballot");
                Assert.True(voter.ReplyVote(voter.Question!, true));
            }
            Until(() => !leader.Voting && voters.All(voter => voter.CurrentOptions.DoubleMovement == enabled && voter.VoteNotice == "Multiplayer options approved."),
                "movement settings");
        }
        StartRound(first, original, (second, promoted), (third, remaining));
        byte initialMovement = first.Process.Rules.Definitions.Units[0].Movement;
        ApproveMovement(original, true, promoted, remaining);
        Assert.Equal(initialMovement * 2, second.Process.Rules.Definitions.Units[0].Movement);
        var deciding = promoteDecidingPlayer ? second : third;
        var participant = (promoteDecidingPlayer ? promoted : remaining).Player!;
        var destination = promoteDecidingPlayer ? successor : other;
        var bystander = promoteDecidingPlayer ? other : successor;
        int civ = deciding.World.Multiplayer.LocalHuman;
        int ally = 0, enemy = a.LocalCivilization;
        UnitSlot subject = default;
        if (bribe || scenario == TransferCase.CommittedBribe)
        {
            int victim = Enumerable.Range(1, 7).First(civilization => first.World.Globals.CivsAlive.Contains(civilization) &&
                !first.World.Globals.HumanPlayers.Contains(civilization));
            var source = first.World;
            var point = Enumerable.Range(0, source.Map.Geometry.Area).Select(source.Map.Geometry.Coordinates)
                .First(p => !source.Map.TileAt(p).Ocean && source.Map.CityOrUnitOwner(p) == null);
            subject = PlaceWarrior(first, original, victim, point);
            source.Civilizations[civ].Gold = 20000;
            original.Synchronize();
            Until(() => second.World.Entities.Units.Live(subject) && third.World.Entities.Units.Live(subject), "bribe target");
        }
        int treasury = deciding.World.Civilizations[civ].Gold;
        int subversions = deciding.World.Civilizations[civ].SubversionCount;
        if (scenario == TransferCase.CommittedBribe)
        {
            var payingPeer = promoteDecidingPlayer ? promoted : remaining;
            var effects = new RemoteQuotePresentation(civ);
            using var purchase = new UnitEspionage(deciding.World, deciding.Process.Rules, payingPeer.Gameplay.Stacks,
                payingPeer.Gameplay.Lifecycle.Elimination, payingPeer.Gameplay.Lifecycle.Incidents, effects)
                .Bribe(subject.Value, civ, "transfer/paid");
            int cost = Assert.IsType<UnitMissionDecision.Bribe>(purchase.Resume()).Offer.Price;
            Assert.Null(purchase.Resume(1));
            Assert.Null(purchase.Result);
            var worlds = new[] { first.World, second.World, third.World };
            Until(() => worlds.All(world => world.Entities.Units.At(subject).Owner.Value == civ &&
                world.Civilizations[civ].Gold == treasury - cost), "first payment");
            Assert.True(original.ScheduleTransfer());
            Run(second, promoted, NetworkTurns.EndTurn);
            Run(third, remaining, NetworkTurns.EndTurn);
            Run(first, original, NetworkTurns.EndTurn);
            Until(() => original.Player!.ObserveSinglePlayer()!.CanAdvance, "finish simultaneous round");
            Run(first, original, NetworkTurns.Advance);
            Until(() => original.Stopped && second.World.Multiplayer.NetworkHost &&
                !promoted.Transferring && !remaining.Transferring && other.Lobby.LocalSlot == 1, "reconnect");
            Assert.Equal(promoteDecidingPlayer, deciding.World.Multiplayer.NetworkHost);
            Assert.Null(purchase.Resume());
            Assert.Equal(0, purchase.Result);
            Assert.Null(purchase.Resume());
            Assert.Equal(1, effects.Publications);
            Assert.Equal(1, effects.Redraws);
            Assert.Equal(cost, Assert.Single(effects.Recruitments));
            foreach (var world in worlds)
            {
                Assert.Equal(treasury - cost, world.Civilizations[civ].Gold);
                Assert.Equal(subversions + 1, world.Civilizations[civ].SubversionCount);
                Assert.Equal(civ, world.Entities.Units.At(subject).Owner.Value);
            }
            return;
        }
        if (simultaneous)
        {
            Run(second, promoted, NetworkTurns.EndTurn);
            Run(third, remaining, NetworkTurns.EndTurn);
        }
        int quote = 0;
        var requester = promoteDecidingPlayer ? remaining : promoted;
        var quoting = promoteDecidingPlayer ? third : second;
        var view = new RemoteQuotePresentation();
        using var mission = bribe ? new UnitEspionage(quoting.World, quoting.Process.Rules, requester.Gameplay.Stacks,
            requester.Gameplay.Lifecycle.Elimination, requester.Gameplay.Lifecycle.Incidents, view)
            .Bribe(subject.Value, civ, "transfer/quote") : null;
        Func<int?>? palaceResult = null;
        int responses = bystander.Inbox.Received(palace ? 119u : 123u);
        uint kind = palace || bribe ? 106u : political ? 161u : paidHelp ? 126u : 159u;
        int priorRequests = destination.Inbox.Received(kind), otherRequests = bystander.Inbox.Received(kind);
        if (palace)
        {
            palaceResult = quoting.World.NetworkDecisions!.AskPalace("Capital", new(civ, new(1), "Refuge", "Royal", 45));
            Assert.Null(palaceResult());
        }
        else if (bribe)
        {
            Assert.Null(mission!.Resume());
            Assert.Null(mission.Result);
        }
        else if (paidHelp)
        {
            var rivals = Enumerable.Range(1, 7).Where(id => first.World.Globals.CivsAlive.Contains(id) && !first.World.Globals.HumanPlayers.Contains(id)).ToArray();
            ally = rivals[0];
            enemy = rivals[1];
            if (political)
            {
                var source = first.World;
                source.Globals.Turn = (short)(4 * ally);
                source.Civilizations[ally].Gold = 200;
                source.Civilizations[ally].MilitaryStrength = 20;
                source.Civilizations[enemy].MilitaryStrength = 40;
                source.Civilizations[ally].Advances = source.Civilizations[enemy].Advances = default;
                source.Civilizations[ally].NumAdvances = source.Civilizations[enemy].NumAdvances = 0;
                source.Civilizations[ally].Treaties[enemy].Fighting = true;
                source.Civilizations[civ].Treaties[ally] = new() { Contact = true };
                source.Civilizations[civ].Treaties[enemy] = new() { Peace = true, Contact = true };
                original.Synchronize();
                Until(() => deciding.World.Civilizations[ally].Gold == 200, "offer terms");
                source.NetworkDecisions!.Politics(ally, civ, true);
            }
            else
            {
                foreach (var world in new[] { first.World, second.World, third.World })
                {
                    world.Civilizations[ally].Treaties[civ].Alliance = true;
                    world.Civilizations[civ].Treaties[ally].Alliance = true;
                    world.Civilizations[ally].Gold = 100;
                    world.Civilizations[ally].ContinentCities[1] = 2;
                    world.Civilizations[ally].ContinentMilitary[1] = 0;
                    world.Civilizations[enemy].ContinentAttack[1] = 10;
                }
                first.World.NetworkDecisions!.AskAlly(civ, ally, enemy);
            }
        }
        else
        { first.World.NetworkDecisions!.Government(civ, true); }
        Until(() => destination.Inbox.Received(kind) == priorRequests + 1, "private decision");
        var decision = participant.Submit(new(NetworkTurns.Advance, new([])));
        void AwaitPrompt(string label)
        {
            Until(() =>
            {
                deciding.AdvanceOne();
                decision = participant.Result(decision.Correlation.Command)!;
                Assert.False(decision.Status.Terminal(), decision.Code);
                return decision.Interaction != null;
            }, label);
        }
        AwaitPrompt("private request");
        if (palace)
        {
            var spec = decision.Interaction!.Spec;
            Assert.Equal(new PalaceDisplay("Royal", treasury), PalaceDisplay.Read(spec));
            Assert.Contains("Refuge", spec.Prompt);
            Assert.Contains("45", spec.Prompt);
        }
        if (bribe)
        {
            quote = MissionDisplay.Read(decision.Interaction!.Spec)!.Price!.Value;
            Assert.InRange(quote, 1, treasury);
        }
        if (paidHelp)
        {
            Assert.Contains("emissary", decision.Interaction!.Spec.Prompt);
            Assert.True(participant.Reply(decision.Interaction.Id, 0).Accepted);
            if (!political)
            {
                AwaitPrompt("call to arms");
                Assert.Contains("request help", decision.Interaction!.Spec.Prompt);
                Assert.True(participant.Reply(decision.Interaction.Id, 0).Accepted);
            }
            AwaitPrompt("payment");
            Assert.Contains("100 gold", decision.Interaction!.Spec.Prompt);
            // Increase the treasury before migration. Recalculating would offer more.
            first.World.Civilizations[ally].Gold = 300;
            original.Synchronize();
            Until(() => second.World.Civilizations[ally].Gold == 300 && third.World.Civilizations[ally].Gold == 300, "new treasury");
        }
        int expelled = political ? enemy : ally;
        UnitSlot intruder = default, escort = default;
        MapPoint border = new(12, 10), home = new(20, 20);
        if (refuse || afterLift)
        {
            foreach (var state in new[] { first.World, second.World, third.World })
            {
                PlaceDiplomaticCities(state, civ, expelled, new(10, 10), home);
                foreach (var site in new[] { new MapPoint(10, 10), border, home })
                {
                    state.Map.TileAt(site).Terrain = Terrain.Grassland;
                    state.Map.TileAt(site).Region = 61;
                }
                state.Civilizations[civ].ContinentCities[61] = 1;
                state.Civilizations[expelled].ContinentCities[1] = 0;
                state.Civilizations[expelled].ContinentCities[61] = 1;
            }
            intruder = PlaceWarrior(first, original, expelled, border);
            first.World.Entities.Units.At(intruder).Orders = UnitOrder.Fortified;
            if (afterLift)
            {
                escort = PlaceWarrior(first, original, expelled, border);
                first.World.Entities.Units.At(escort).Orders = UnitOrder.Fortified;
            }
            if (political)
            {
                first.World.Civilizations[civ].Treaties[enemy].Alliance = true;
                first.World.Civilizations[enemy].Treaties[civ].Alliance = true;
            }
            original.Synchronize();
            var lastIntruder = afterLift ? escort : intruder;
            Until(() => second.World.Entities.Units.Live(lastIntruder) && third.World.Entities.Units.Live(lastIntruder), "intruder");
            deciding.World.Diplomacy.Attitude = 51;
        }
        var pending = decision.Interaction!.Id;
        Assert.Equal(otherRequests, bystander.Inbox.Received(kind));
        var priorGovernment = deciding.World.Civilizations[civ].Government;
        Assert.NotEqual(2, (int)priorGovernment);
        // The callback can send a return as soon as its own rebind completes.
        int lifts = successor.Inbox.Received(75), moves = successor.Inbox.Received(69);
        Assert.True(original.ScheduleTransfer());
        if (afterLift)
        {
            int priorLifts = destination.Inbox.Received(76);
            int requests = host.Inbox.Received(75), returns = host.Inbox.Received(69);
            if (political)
            { paused = promoteDecidingPlayer ? promoted : remaining; }
            Assert.True(participant.Reply(pending, political ? 1 : 0).Accepted);
            Until(() =>
            {
                if (host.Inbox.Received(75) == requests)
                { deciding.AdvanceOne(); }
                return destination.Inbox.Received(76) > priorLifts;
            }, "original host lift");
            Assert.Equal(UnitStaging.Lifted(expelled), first.World.Entities.Units.At(intruder).Position);
            Assert.Equal(border, first.World.Entities.Units.At(escort).Position);
            Assert.Equal(requests + 1, host.Inbox.Received(75));
            Assert.Equal(returns, host.Inbox.Received(69));
        }
        Assert.True(promoted.Parley.Invite(c.LocalCivilization));
        Until(() => remaining.Parley.Stage == Meeting.Invited, "unanswered invitation");
        Run(first, original, NetworkTurns.EndTurn);
        if (simultaneous)
        {
            Until(() => original.Player!.ObserveSinglePlayer()!.CanAdvance, "finish simultaneous round");
            Run(first, original, NetworkTurns.Advance);
        }
        Until(() => promoted.Transferring && remaining.Transferring, "handoff started");
        Assert.False(remaining.Parley.Active);
        Assert.Equal("Player is busy.", remaining.Parley.Notice);
        if (timeout)
        {
            now += 20020;
            (promoteDecidingPlayer ? promoted : remaining).PumpClock();
        }
        int answer = refuse || timeout ? 0 : palace || paidHelp || bribe ? 1 : 2;
        Assert.Equal(!afterLift && !timeout, participant.Reply(pending, answer).Accepted);
        Assert.False(participant.Reply(pending, refuse ? 1 : paidHelp ? 0 : 3).Accepted);
        for (int i = 0; i < 3; i++)
        {
            deciding.AdvanceOne();
            Assert.Null(mission?.Result);
            Assert.Null(palaceResult?.Invoke());
            Assert.Equal(treasury, deciding.World.Civilizations[civ].Gold);
            Assert.Equal(priorGovernment, deciding.World.Civilizations[civ].Government);
            Assert.Equal(political && afterLift ? CommandStatus.Completed : CommandStatus.Pending,
                participant.Result(decision.Correlation.Command)!.Status);
        }
        Until(() => original.Stopped && second.World.Multiplayer.NetworkHost &&
            !promoted.Transferring && !remaining.Transferring && other.Lobby.LocalSlot == 1, "reconnect");
        Assert.False(promoted.Stopped);
        Assert.False(remaining.Stopped);
        Assert.Equal(2, successor.PlayerCount);
        Assert.Equal(1, successor.Lobby.Mappings[c.LocalCivilization]);
        Assert.Equal(0, other.Lobby.Mappings[b.LocalCivilization]);
        Assert.True(other.Lobby.Connection > 0);
        int ratePrompts = 0;
        Until(() =>
        {
            deciding.AdvanceOne();
            decision = participant.Result(decision.Correlation.Command)!;
            if (decision.Interaction is { } rates)
            {
                ratePrompts++;
                Assert.True(participant.Reply(rates.Id, 1).Accepted);
            }
            return decision.Status.Terminal();
        }, "resume private decision");
        Assert.Equal(CommandStatus.Completed, decision.Status);
        Assert.Equal(palace || paidHelp || bribe ? 0 : 1, ratePrompts);
        if (refuse || afterLift)
        {
            bool Returned(GameState world) => world.Entities.Units.At(intruder).Position == home &&
                world.Entities.Units.At(intruder).Orders == UnitOrder.None &&
                (!afterLift || world.Entities.Units.At(escort).Position == home && world.Entities.Units.At(escort).Orders == UnitOrder.None) &&
                !world.Civilizations[civ].Treaties[expelled].Alliance && !world.Civilizations[expelled].Treaties[civ].Alliance;
            Until(() => Returned(second.World) && Returned(third.World), "expulsion replicated");
            Assert.Equal(lifts + (promoteDecidingPlayer ? 0 : 1), successor.Inbox.Received(75));
            Assert.Equal(moves + (promoteDecidingPlayer ? 0 : afterLift ? 2 : 1), successor.Inbox.Received(69));
            Assert.Equal(afterLift ? UnitStaging.Lifted(expelled) : border, first.World.Entities.Units.At(intruder).Position);
            foreach (var world in new[] { second.World, third.World })
            {
                if (afterLift)
                {
                    Assert.Equal(intruder, world.Entities.Units.At(escort).Next);
                    Assert.Equal(escort, world.Entities.Units.At(intruder).Previous);
                }
                if (political) { continue; }
                Assert.Equal(300, world.Civilizations[ally].Gold);
                Assert.Equal(treasury, world.Civilizations[civ].Gold);
                Assert.False(world.Civilizations[civ].Treaties[enemy].War);
            }
        }
        if (palace)
        {
            Until(() => palaceResult!() != null, "palace reply");
            Assert.Equal(answer, palaceResult!());
            Assert.Equal(responses + 1, bystander.Inbox.Received(119));
            Assert.Equal(0, host.Inbox.Received(119));
        }
        else if (bribe)
        {
            Until(() => bystander.Inbox.Received(123) > responses, "bribe reply");
            int transfers = successor.Inbox.Received(99);
            void Replay(int price)
            {
                int previous = successor.Inbox.Received(99);
                Assert.True(other.Inbox.Send(0, Messages.EncodeArguments(99, [subject.Value, civ, price, 0, 0, 0], [], 0)));
                Until(() => successor.Inbox.Received(99) > previous, "replayed bribe");
            }
            if (promoteDecidingPlayer)
            {
                Replay(quote + 1);
                Assert.Equal(treasury, deciding.World.Civilizations[civ].Gold);
                Assert.NotEqual(civ, deciding.World.Entities.Units.At(subject).Owner.Value);
            }
            Until(() =>
            {
                Assert.Null(mission!.Resume());
                return mission.Result != null;
            }, "bribe transfer");
            Assert.Equal(0, mission!.Result);
            Assert.False(requester.Stopped, requester.ConnectionFailure);
            Assert.Null(mission.Resume());
            Assert.Equal(1, view.Publications);
            Assert.Equal(1, view.Redraws);
            Assert.Equal(responses + 1, bystander.Inbox.Received(123));
            Assert.Equal(0, host.Inbox.Received(123));
            Assert.Equal(transfers + (promoteDecidingPlayer ? 2 : 0), successor.Inbox.Received(99));
            if (promoteDecidingPlayer)
            { Replay(quote); }
            Until(() => deciding.World.Entities.Units.At(subject).Owner.Value == civ, "transferred target");
            foreach (var state in new[] { second.World, third.World })
            {
                Assert.Equal(treasury - quote, state.Civilizations[civ].Gold);
                Assert.Equal(subversions + 1, state.Civilizations[civ].SubversionCount);
                Assert.Equal(civ, state.Entities.Units.At(subject).Owner.Value);
            }
        }
        else if (paidHelp && !refuse)
        {
            bool Settled(GameState world) => world.Civilizations[ally].Gold == 200 &&
                world.Civilizations[civ].Gold == treasury + 100 && world.Civilizations[civ].Treaties[enemy].War;
            Until(() => Settled(second.World) && Settled(third.World), "paid war replicated");
            if (political)
            {
                Assert.True(second.World.Civilizations[ally].Treaties[civ].Alliance);
                Assert.True(third.World.Civilizations[ally].Treaties[civ].Alliance);
                Assert.Equal(afterLift, first.World.Civilizations[ally].Treaties[civ].Alliance);
            }
            Assert.Equal(300, first.World.Civilizations[ally].Gold);
            Assert.Equal(treasury, first.World.Civilizations[civ].Gold);
        }
        else if (!refuse)
        {
            Until(() => (int)second.World.Civilizations[civ].Government == 2 &&
                (int)third.World.Civilizations[civ].Government == 2, "government replicated");
            Assert.Equal(priorGovernment, first.World.Civilizations[civ].Government);
        }
        Assert.False(participant.Reply(pending, answer).Accepted);
        // The parley invitation also uses 106 and always goes to the third peer.
        int invitations = kind == 106 && promoteDecidingPlayer ? 1 : 0;
        Assert.Equal(otherRequests + invitations, bystander.Inbox.Received(kind));
        int handoffTurn = second.World.Globals.Turn;
        if (simultaneous)
        {
            second.World.Civilizations[b.LocalCivilization].Gold = 30001;
            second.World.Civilizations[c.LocalCivilization].Gold = 30001;
            promoted.Synchronize();
            Until(() => third.World.Civilizations[c.LocalCivilization].Gold == 30001, "simultaneous treasury");
        }
        if (introduceAfterPromotion)
        { promoted.ShowTurnPrompts = true; }
        StartRound(second, promoted, (third, remaining));
        if (simultaneous)
        {
            foreach (var state in new[] { second.World, third.World })
            {
                Assert.Equal(handoffTurn, state.Globals.Turn);
                Assert.Equal(b.LocalCivilization, state.Multiplayer.ResumeCiv);
            }
            Assert.Null(promoted.Player!.ObserveSinglePlayer()!.ActiveUnit);
            Assert.Null(remaining.Player!.ObserveSinglePlayer()!.ActiveUnit);
            Assert.Equal(30000, second.World.Civilizations[b.LocalCivilization].Gold);
            Assert.Equal(30001, third.World.Civilizations[c.LocalCivilization].Gold);
        }
        ApproveMovement(promoted, false, remaining);
        Assert.Equal(initialMovement, second.Process.Rules.Definitions.Units[0].Movement);
        Assert.Equal(initialMovement, third.Process.Rules.Definitions.Units[0].Movement);
        Assert.False(second.Process.Rules.DoubleMovementApplied);
        Assert.False(third.Process.Rules.DoubleMovementApplied);
        Assert.True(promoted.Player!.ObserveSinglePlayer()!.CanAct);
        if (scenario == TransferCase.Government)
        {
            if (introduceAfterPromotion)
            {
                Assert.Collection(promotionPrompts,
                    text => Assert.StartsWith("In the Beginning", text),
                    text => Assert.Contains("it is your turn.", text));
                Assert.Equal(1, third.World.Multiplayer.Saved.Introduced[b.LocalCivilization]);
                // N02 updates this field on section 11. The N03 loop retains its own resume seat.
                Assert.Equal(third.World.Globals.SavedCurrentCiv, third.World.Multiplayer.ResumeCiv);
            }
            else
            { Assert.Equal(b.LocalCivilization, third.World.Multiplayer.ResumeCiv); }
            second.World.Civilizations[c.LocalCivilization].Gold = 30001;
            promoted.Synchronize();
            Until(() => third.World.Civilizations[c.LocalCivilization].Gold == 30001, "reconnected treasury");
        }
        Run(second, promoted, NetworkTurns.EndTurn);
        if (!simultaneous)
        {
            Until(() => remaining.Player!.ObserveSinglePlayer()!.CanAdvance, "grant to reconnected peer");
            Run(third, remaining, NetworkTurns.Advance);
        }
        Assert.True(remaining.Player!.ObserveSinglePlayer()!.CanAct);
        if (scenario == TransferCase.Government)
        {
            // N03 §4 resets units for a different resume seat, but the
            // upkeep gate depends on a zero resume, regardless of the seat.
            Assert.NotNull(remaining.Player.ObserveSinglePlayer()!.ActiveUnit);
            Assert.Equal(30001, third.World.Civilizations[c.LocalCivilization].Gold);
        }
        Assert.True(remaining.Chat.Send([b.LocalCivilization], "Reconnected"));
        Until(() => promoted.Chat.Unread == 1, "chat after transfer");
    }

    [Fact]
    public void ScenarioHostRecognizesOnlyImmediateInstalledFolders()
    {
        var root = Directory.CreateTempSubdirectory();
        try
        {
            var outside = new ClassicStorage(root.CreateSubdirectory("Rivers").FullName);
            Assert.False(NetworkScenarioFolder.IsInstalled(root.FullName, outside));
            var folder = Directory.CreateDirectory(Path.Combine(NetworkScenarioFolder.Home(root.FullName), "Rivers"));
            Assert.True(NetworkScenarioFolder.IsInstalled(root.FullName, new(folder.FullName)));
            Assert.False(NetworkScenarioFolder.IsInstalled(root.FullName, outside));
            Assert.False(NetworkScenarioFolder.IsInstalled(root.FullName, new(folder.CreateSubdirectory("Nested").FullName)));
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public void ServerPathSelectsOnlyInstalledScenarioText()
    {
        var storage = Directory.CreateTempSubdirectory();
        try
        {
            var root = storage.FullName;
            var folder = Directory.CreateDirectory(Path.Combine(NetworkScenarioFolder.Home(root), "Two Rivers"));
            var request = new NetworkGamePath(2, "story.SCN", "TWO RIVERS");
            Assert.False(NetworkScenarioFolder.Find(root, request)!.HasBriefing);
            File.WriteAllText(Path.Combine(folder.FullName, "Story.txt"), "@SCENARIO\nHold both banks.\n");
            var found = NetworkScenarioFolder.Find(root, request)!;
            Assert.True(found.HasBriefing);
            Assert.Equal(folder.FullName, found.DirectoryPath);
            Assert.Equal("Story.SCN", Path.GetFileName(found.SelectedPath));
            var ordinary = new NetworkGamePath(1, "Network-1.NET", "");
            Assert.Same(ordinary, NetworkScenarioFolder.Advertise(ordinary));
            var packet = NetworkScenarioFolder.Advertise(ordinary with { Subdirectory = "Two Rivers" }).Packet();
            packet[539] = 0x55;
            var restored = NetworkGamePath.Decode(Messages.Decode(packet));
            Assert.Equal(@"\SCENARIO\Two Rivers", restored.Subdirectory);
            Assert.Equal(folder.FullName, NetworkScenarioFolder.Find(root, restored)!.DirectoryPath);
            Assert.Equal(packet, restored.Packet());
            Assert.Equal(found, NetworkScenarioFolder.Find(root, request with { Subdirectory = @"\scenario\TWO RIVERS" }));
            foreach (var invalid in new[] { @"\SCENARIO\", @"\SCENARIO\\Two Rivers", @"\SCENARIO\Nested\Two Rivers",
                                            @"\SCENARIO\..\Two Rivers", @"\OTHER\Two Rivers", @"\\SCENARIO\Two Rivers" })
            { Assert.Null(NetworkScenarioFolder.Find(root, restored with { Subdirectory = invalid })); }
            foreach (var invalid in new[] { "", "..\\Two Rivers", "Two Rivers/.", "Z:story", folder.FullName })
            {
                Assert.Null(NetworkScenarioFolder.Find(root, request with { Filename = invalid }));
                Assert.Null(NetworkScenarioFolder.Find(root, request with { Subdirectory = invalid }));
            }
        }
        finally { storage.Delete(true); }
    }

    private static void ReloadLastSurvivor(string directory, StoredSave saved, bool simultaneous)
    {
        int seat = saved.Multiplayer!.ResumeCiv;
        using var host = new DesktopLobby("127.0.0.1", "Ada", "Survivor", null, 0, 0, 0);
        using var runtime = new SessionRuntime(new(), new(19));
        var rules = NativeRules.Load(ClassicContent.Builtin.Load()).Input;
        using var setup = new NetworkStart(runtime, host.Inbox, host.Lobby, true, new(110, "reload/solo"), new(rules));
        var storage = new ClassicStorage(directory);
        var files = new ClassicFileState();
        files.Text.Home = files.Text.Working = files.Text.Search = ClassicStorage.ClassicPath(directory);
        CoreLoadServices services = new(storage, () => { }, storage.ChangeDirectory, storage.Exists, ClassicStorage.PathEqual, () => new(rules));
        string path = Path.Combine(directory, "survivor.NET");
        var survivor = saved with { CursorX = 3, CursorY = 1, Globals = saved.Globals with { CivsAlive = (byte)(1 | (1 << seat)) } };
        File.WriteAllBytes(path, ClassicFiles.EncodeStoredSave(survivor));
        Assert.False(setup.CanStart);
        setup.Load(ClassicStorage.ClassicPath(path), files, services);
        Assert.Equal(new MapPoint(3, 1), setup.RestoredCursor);
        Assert.True(setup.CanStart);
        setup.Start();
        Assert.Equal(seat, Assert.Single(setup.Choices()).Leader);
        setup.Choose(seat, "Ada");
        for (uint now = 0; now < 100 && !setup.Ready; now++)
        {
            host.Pump(now);
            setup.Poll(now);
            if (setup.CheckingPassword)
            { setup.ReplyPassword("Example"); }
        }
        Assert.Null(host.Error);
        Assert.True(setup.Ready);
        Assert.Equal(3, setup.Phase);
        Assert.Equal(seat, setup.LocalCivilization);
        Assert.Equal(1, runtime.World.Globals.HumanPlayers.Count);
        Assert.Equal(1, runtime.World.Multiplayer.PlayerCount);
        Assert.Equal(simultaneous, runtime.World.Multiplayer.Saved.Simultaneous);
    }

    private static void Reload(string directory, StoredSave saved, bool simultaneous, bool guestFile = false, bool scenario = false,
        bool sharedTribe = false)
    {
        using var host = new DesktopLobby("127.0.0.1", "Ada", "Restored game", null, 0, 0, 0);
        using var first = new SessionRuntime(new(), new(19));
        using var second = new SessionRuntime(new(), new(20));
        var rules = NativeRules.Load(ClassicContent.Builtin.Load()).Input;
        var random = new GameplayRandom(110, "reload/host");
        var other = new GameplayRandom(308, "reload/guest");
        using var a = new NetworkStart(first, host.Inbox, host.Lobby, true, random, new(rules));
        var files = new ClassicFileState();
        var storage = new ClassicStorage(directory);
        files.Text.Home = files.Text.Working = files.Text.Search = ClassicStorage.ClassicPath(directory);
        CoreLoadServices services = new(storage, () => { }, storage.ChangeDirectory, storage.Exists, ClassicStorage.PathEqual, () => new(rules));
        if (scenario)
        {
            byte[] name = new byte[80];
            "Two rivers"u8.CopyTo(name);
            byte[] tribe = new byte[24];
            "Riverfolk"u8.CopyTo(tribe);
            var names = saved.Names.ToArray();
            names[1] = names[1] with { Tribe = new(tribe) };
            var campaign = saved with
            {
                Globals = saved.Globals with
                {
                    Multiplayer = 0,
                    GameFlags = StateConversion.EncodeGameStatus(new() { ScenarioExport = true }),
                    SavedCurrentCiv = (sbyte)saved.Multiplayer!.ResumeCiv
                },
                Names = new(names),
                Scenario = new() { Name = new(name), TechnologyParadigm = 12 },
                Leaders = new([saved.Leaders[0]]),
                Multiplayer = null,
                Events = null
            };
            if (sharedTribe)
            {
                // M6 296. F06 visits tribe 1 twice and leaves its installed labels active.
                campaign = campaign with
                {
                    Civilizations = new(campaign.Civilizations.Select((c, i) =>
                        c with { Tribe = (short)(i is 1 or 2 ? 1 : 0) }))
                };
            }
            string path = Path.Combine(directory, "rivers.SCN");
            File.WriteAllBytes(path, ClassicFiles.EncodeStoredSave(campaign));
            File.WriteAllText(Path.Combine(directory, "rivers.txt"), "@SCENARIO\n^Hold both banks.\n\n");
            string award = sharedTribe ? "" : "ChangeMoney\nReceiver=Riverfolk\nAmount=19\n";
            File.WriteAllText(Path.Combine(directory, "EVENTS.TXT"),
                $"@BEGINEVENTS\n@IF\nTurn\nTurn=9\n@THEN\nJustOnce\nText\nHigh water\nENDTEXT\n@ENDIF\n@IF\nScenarioLoaded\n@THEN\nJustOnce\nText\nFlood warning\nENDTEXT\n{award}@ENDIF\n@ENDEVENTS\n");
            var workspace = new TextWorkspace();
            var source = new TextFiles(new ClassicTextFiles(storage).Open);
            first.Process.OrdinaryPreferences.GameOptions.Music = true;
            a.LoadScenario(ClassicStorage.ClassicPath(path), files, services, (_, _) => new([]),
                () => new(workspace, files.Text, source, TextCase.Ascii), () => TestGameplay(first));
            Assert.True(first.World.Events.Loaded);
            Assert.Contains("Hold both banks.", a.Briefing);
            Assert.Contains("Flood warning", a.Briefing);
            Assert.True(a.ScenarioSetup);
            host.Lobby.GamePath = NetworkScenarioFolder.Advertise(host.Lobby.GamePath with { Subdirectory = "Rivers" });
            string installed = Directory.CreateDirectory(Path.Combine(NetworkScenarioFolder.Home(directory), "rivers")).FullName;
            File.WriteAllText(Path.Combine(installed, "rivers.txt"), "@SCENARIO\n^Read the local briefing.\n\n");
            File.WriteAllText(Path.Combine(installed, "EVENTS.TXT"), "guest must not parse this");
            Assert.Contains("Two rivers", a.Briefing);
            Assert.Contains("12/10", a.Briefing);
            Assert.Equal(0, first.World.Globals.HumanPlayers.Count);
        }
        else
        { a.Load(ClassicStorage.ClassicPath(Path.Combine(directory, "network.NET")), files, services); }
        Assert.True(a.Restored);
        using var guest = new DesktopLobby("127.0.0.1", "Lee", "", "127.0.0.1", 0, host.Port, 0);
        NetworkScenarioContent? Resolve(NetworkGamePath request)
        {
            var folder = NetworkScenarioFolder.Find(directory, request);
            Assert.NotNull(folder);
            Assert.False(File.Exists(folder.SelectedPath));
            var local = new ClassicStorage(folder.DirectoryPath);
            var source = new TextFiles(new ClassicTextFiles(local).Open);
            string search = ClassicStorage.ClassicPath(folder.DirectoryPath);
            var input = rules with
            {
                Definitions = rules.Definitions with
                {
                    Cosmic = rules.Definitions.Cosmic with { FoodBoxRows = 17 },
                    Tribes = new(rules.Definitions.Tribes.Select((tribe, i) => i == 0
                        ? tribe with { Leaders = new(["River king", "River queen"]), Plural = "River folk", Adjective = "River" }
                        : tribe))
                }
            };
            return new(new(input), ClassicStorage.ClassicPath(folder.SelectedPath), "TXT",
                () => new(new(), new(search, search, search), source, TextCase.Ascii));
        }
        using var b = new NetworkStart(second, guest.Inbox, guest.Lobby, false, other, new(rules)) { ScenarioContent = Resolve };
        uint now = 0;
        void Until(Func<bool> done)
        {
            var watch = Stopwatch.StartNew();
            while (!done())
            {
                Assert.True(watch.ElapsedMilliseconds < 10000, $"Load stalled at {a.Phase}, {b.Phase}.");
                if (host.Pump(now) != null && !a.Ready) { a.Poll(now); }
                if (guest.Pump(now) != null && !b.Ready) { b.Poll(now); }
                Assert.Null(host.Error);
                Assert.Null(guest.Error);
                now++;
                Thread.Yield();
            }
        }
        Until(() => guest.Answer != null);
        a.Start(simultaneous, scenarioDifficulty: Difficulty.Prince);
        Until(() => b.Choosing);
        Assert.True(b.Restored);
        Assert.Equal(0, host.Lobby.Claimed);
        Assert.Equal(0, guest.Lobby.Claimed);
        if (scenario)
        {
            Assert.Contains("Read the local briefing.", b.JoiningProfile());
            Assert.DoesNotContain("Flood warning", b.JoiningProfile());
            Assert.Equal(17, second.Process.Rules.Definitions.Cosmic.FoodBoxRows);
            Assert.Equal(rules.Definitions.Tribes[0].Plural, second.Process.Rules.Leaders[0].Plural.Text);
            Assert.Equal(rules.Definitions.Cosmic.FoodBoxRows, first.Process.Rules.Definitions.Cosmic.FoodBoxRows);
            Assert.False(second.World.Globals.GameOptions.Tutorial);
            Assert.Contains("Two rivers", b.JoiningProfile());
            Assert.Contains("12/10", b.JoiningProfile());
            Assert.Contains(b.Choices(), choice => choice.Name.Contains("Riverfolk", StringComparison.Ordinal));
        }
        Assert.Equal(scenario ? 2 : 1, guest.Lobby.GamePath.Kind);
        Assert.Equal(scenario ? "rivers.SCN" : "network.NET", guest.Lobby.GamePath.Filename);
        Assert.Equal(scenario ? @"\SCENARIO\Rivers" : "", guest.Lobby.GamePath.Subdirectory);
        if (sharedTribe)
        {
            int owner = saved.Multiplayer!.ResumeCiv;
            var leader = first.Process.Rules.Leaders[1];
            Assert.False(leader.LeaderName.Custom);
            string installedName = leader.LeaderName.Text;
            a.Choose(owner, "River Two");
            Until(() => guest.Lobby.Claimed != 0);
            Assert.Equal("River Two", first.World.Names[owner].Leader);
            Assert.Equal(installedName, CivilizationText.Leader(first.World, first.Process.Rules, owner));
            int otherSeat = Assert.Single(b.Choices()).Leader;
            b.Choose(otherSeat, "River One");
            Until(() => a.Ready && b.Ready);
            foreach (var side in new[] { first, second })
            {
                Assert.Equal("River Two", CivilizationText.Leader(side.World, side.Process.Rules, owner));
                Assert.Equal("River One", CivilizationText.Leader(side.World, side.Process.Rules, otherSeat));
            }
            return;
        }
        a.Choose(saved.Multiplayer!.ResumeCiv, guestFile ? "Lee" : "Ada");
        if (!guestFile && !scenario)
        {
            Until(() => a.CheckingPassword);
            a.ReplyPassword("example");
            Assert.True(a.WrongPassword);
            a.ReplyPassword(null);
            Assert.True(a.Choosing);
            a.Choose(saved.Multiplayer!.ResumeCiv, "Ada");
            Until(() => a.CheckingPassword);
            a.ReplyPassword("Example");
            Assert.False(a.CheckingPassword);
        }
        Until(() => guest.Lobby.Claimed != 0);
        int guestCiv = b.Choices().First().Leader;
        byte portrait = first.World.Civilizations[guestCiv].LeaderPortrait;
        var savedName = first.World.Names[guestCiv];
        var takeover = b.RulerDefaults(guestCiv, true) with { Name = guestFile ? "Ada" : "Lee" };
        Assert.Throws<ArgumentException>(() => b.ChooseRuler(guestCiv, takeover with { Style = takeover.Style + 1 }));
        b.ChooseRuler(guestCiv, takeover);
        if (guestFile)
        {
            Until(() => b.CheckingPassword && (guest.Lobby.Claimed & (1 << guestCiv)) != 0);
            b.ReplyPassword(null);
            Assert.True(b.ReleasingChoice);
            Assert.False(b.CheckAvailability());
            Assert.Null(b.ChoiceFailure);
            Until(() => b.Choosing);
            Assert.True(b.CheckAvailability());
            Assert.Contains(b.Choices(), choice => choice.Leader == guestCiv);
            b.ChooseRuler(guestCiv, takeover);
            Until(() => b.CheckingPassword);
            b.ReplyPassword("Example");
            Assert.False(b.CheckingPassword);
        }
        Until(() => a.Ready && b.Ready);
        Assert.Equal(first.Process.Rules.Definitions.Cosmic.FoodBoxRows, second.Process.Rules.Definitions.Cosmic.FoodBoxRows);
        if (scenario)
        {
            var leader = second.Process.Rules.Leaders[0];
            Assert.Equal("River folk", leader.Plural.Text);
            Assert.Equal("River", leader.Adjective.Text);
            Assert.Equal(leader.Female ? "River queen" : "River king", leader.LeaderName.Text);
            Assert.Equal(first.Process.Rules.Leaders[0].Plural.Custom, leader.Plural.Custom);
        }
        foreach (var peer in new[] { first, second })
        {
            var civ = peer.World.Civilizations[guestCiv];
            Assert.Equal(portrait, civ.LeaderPortrait);
            Assert.Equal(takeover.Leader, civ.Tribe);
            Assert.True(civ.Flags.FemaleLeader);
            Assert.Equal(takeover.Name, CivilizationText.Leader(peer.World, peer.Process.Rules, guestCiv));
            Assert.Equal(savedName.CityStyle, peer.World.Names[guestCiv].CityStyle);
            Assert.Equal(savedName.Tribe, peer.World.Names[guestCiv].Tribe);
        }
        if (scenario)
        {
            foreach (var peer in new[] { first, second })
            {
                Assert.True(peer.World.Globals.Status.Scenario);
                Assert.Equal(Difficulty.Prince, peer.World.Globals.Difficulty);
                Assert.Equal(1, peer.World.Multiplayer.ResumeEvent);
                Assert.Equal("Two rivers", peer.World.Scenario.Name);
                Assert.Equal(saved.Civilizations[1].Gold + 19, peer.World.Civilizations[1].Gold);
                Assert.True(peer.World.Events.Loaded);
                Assert.Equal("High water", peer.World.Events.Collection.At(0).Strings[4].Value);
                Assert.True(peer.World.Events.Collection.At(1).Values.Actions.Consumed);
            }
        }
        else if (saved.Events != null)
        {
            Assert.True(second.World.Events.Loaded);
            Assert.True(second.World.Events.Collection.At(0).Values.Actions.Consumed);
            Assert.Equal("Café", second.World.Events.Collection.At(1).Strings[4].Value);
        }
        Assert.Equal(saved.Globals.Turn, second.World.Globals.Turn);
        Assert.Equal(saved.Units.Count, second.World.Entities.Units.End);
        Assert.Equal(simultaneous, second.World.Multiplayer.Saved.Simultaneous);
        Assert.Equal(a.Image.Data[5].Backing, b.Image.Data[5].Backing);
        Assert.Equal(a.Image.Data[22].Backing, b.Image.Data[22].Backing);
        a.Dispose();
        b.Dispose();
        foreach (var world in new[] { first.World, second.World })
        {
            world.Multiplayer.Saved.ShowHumanStarts = 1;
            world.Map.Tiles[0].RevealedTo = CivilizationSet.Only(a.LocalCivilization);
            world.Civilizations[a.LocalCivilization].Treaties[b.LocalCivilization].Contact = false;
        }
        using var local = Play(first, host, a, random, () => now);
        using var remote = Play(second, guest, b, other, () => now);
        foreach (var world in new[] { first.World, second.World })
        {
            Assert.False(world.Map.Tiles[0].RevealedTo.Contains(b.LocalCivilization));
            Assert.True(world.Civilizations[a.LocalCivilization].Treaties[b.LocalCivilization].Contact);
        }
        void Advance(SessionRuntime runtime, NetworkTurns owner, string command = NetworkTurns.Advance)
        {
            var player = owner.Player!;
            var result = player.Submit(new(command, new([])));
            Until(() =>
            {
                result = player.Result(result.Correlation.Command)!;
                Assert.NotEqual(CommandStatus.AwaitingInteraction, result.Status);
                if (result.Status.Terminal()) { return true; }
                runtime.AdvanceOne();
                return false;
            });
            Assert.Equal(CommandStatus.Completed, result.Status);
        }
        Advance(first, local);
        if (simultaneous)
        {
            Until(() => remote.Player!.ObserveSinglePlayer()!.CanAdvance);
            Advance(second, remote);
            Until(() => local.Player!.ObserveSinglePlayer()!.CanAdvance);
            Advance(first, local);
        }
        Assert.Equal(2, first.World.Globals.Turn);
        Assert.True(local.Player!.ObserveSinglePlayer()!.CanAct);
        Assert.Equal(saved.Multiplayer.ResumeCiv, first.World.Multiplayer.LocalHuman);

        // Resume both schedulers through the following round, including a
        // saved guest acting as the new host with the later civilization ID.
        Until(() =>
        {
            bool reached = true;
            foreach (var (runtime, owner) in new[] { (first, local), (second, remote) })
            {
                var view = owner.Player!.ObserveSinglePlayer()!;
                Assert.False(owner.Stopped);
                if (view.CanAct && runtime.World.Globals.Turn == 3)
                { continue; }
                reached = false;
                if (view.CanAct)
                { Advance(runtime, owner, NetworkTurns.EndTurn); }
                else if (view.CanAdvance)
                { Advance(runtime, owner); }
            }
            return reached || !simultaneous && first.World.Globals.Turn == 3 &&
                (local.CanSave || remote.CanSave);
        });
        Assert.Equal(3, first.World.Globals.Turn);
        if (simultaneous)
        { Assert.Equal(3, second.World.Globals.Turn); }
    }

    private static SinglePlayerGameplayContent TestGameplay(SessionRuntime runtime)
    {
        var pack = ClassicContent.Builtin.Load();
        var definitions = NativeRules.Load(pack).Input.Definitions;
        var names = NativeCityContent.LoadNames(pack, definitions, TextComparison.AsciiNameEqual).Catalog;
        var world = runtime.World;
        return new SinglePlayerGameplayContent(names, new(), new(), GameplayContent.Builtin.Values,
            new(world.Map), new SilentMedia(), lines => lines, () => NativeEspionageText.Missions(pack), () => NativeEspionageText.Revolt(pack), "Food");
    }

    // Leave the host unpumped and control the exact arrival of replies on the guest.
    private static void CheckServerWait(int attack, SessionRuntime second, NetworkTurns remote,
        DesktopLobby guest, int civ, uint tick, ref uint now)
    {
        var client = second.World.RemoteEntities!;
        Action? dismiss = null;
        int timeoutNotices = 0;
        remote.ShowServerTimeout = done => { timeoutNotices++; dismiss = done; };
        if (attack >= 96)
        {
            var movement = second.World.NetworkMovement!;
            void Grant()
            {
                Assert.True(guest.Inbox.Enqueue(0, Messages.EncodeArguments(83, [civ, 1, 0, 0, 0, 0], [], 0)));
                guest.Lobby.PollMessages!(1);
            }
            Func<bool> complete;
            if (attack == 98)
            {
                int actor = 1 + second.World.Entities.Units.Storage[0].Owner.Value % 7;
                complete = second.World.NetworkDecisions!.RequestBribe(0, actor, 10);
            }
            else if (attack == 97)
            {
                movement.RequestStack(new(0), new(civ, default, new(0, 0), new(2, 0), default, 2), () => { });
                complete = () => !movement.WaitingForStack;
            }
            else
            {
                bool? Acquire() => movement.Lock(civ, new(0, 0), new(2, 0));
                Assert.Null(Acquire());
                guest.Pump(tick++);
                if (attack == 99)
                {
                    Grant();
                    Assert.True(Acquire());
                    complete = () => movement.Cleanup(civ, new(0, 0));
                }
                else
                { complete = () => Acquire() == false; }
            }
            guest.Pump(tick++);
            Assert.False(complete());
            now += 61000;
            Assert.False(complete());
            Assert.NotNull(dismiss);
            if (attack == 96)
            { Grant(); }
            Assert.False(complete());
            Assert.True(second.World.TurnLoopActive);
            dismiss();
            bool finished = complete();
            Assert.True(remote.Stopped);
            Assert.Equal(1, timeoutNotices);
            if (attack != 99)
            { Assert.True(finished); }
            return;
        }
        int? RequestEntity() => attack switch
        {
            90 => client.CreateCity(new(2, 2), civ),
            91 => client.CheckCivilization(1, 0),
            92 => client.AcquireWonder(1, new(0), 0, 2, 39),
            93 => client.Gather(new(0), true),
            _ => client.NewCivilization(7)
        };
        void QueueReply(int value) =>
            Assert.True(guest.Inbox.Enqueue(0, Messages.EncodeArguments(97, [value, 0, 0, 0, 0, 0], [], 0)));
        Assert.Null(RequestEntity());
        if (attack == 95)
        {
            QueueReply(1);
            QueueReply(-27);
            guest.Lobby.PollMessages!(1);
            Assert.Null(RequestEntity());
            now += 61000;
            guest.Lobby.PollMessages!(1);
            Assert.Equal(-27, RequestEntity());
            Assert.Equal(0, timeoutNotices);
            Assert.False(remote.Stopped);
            return;
        }
        now += 59000;
        Assert.Null(RequestEntity());
        now += 2000;
        if (attack == 92)
        {
            Assert.Equal(0, RequestEntity());
            Assert.Equal(0, timeoutNotices);
            Assert.False(remote.Stopped);
            return;
        }
        Assert.Null(RequestEntity());
        Assert.NotNull(dismiss);
        Assert.Null(RequestEntity());
        Assert.True(second.World.TurnLoopActive);
        Assert.False(remote.Stopped);
        dismiss();
        if (attack == 94)
        {
            QueueReply(1);
            Assert.Null(RequestEntity());
            Assert.False(second.World.TurnLoopActive);
            Assert.False(remote.Stopped);
            guest.Lobby.PollMessages!(1);
            Assert.Equal(1, RequestEntity());
        }
        else
        { Assert.Equal(attack == 91 ? -27 : -2, RequestEntity()); }
        Assert.True(remote.Stopped);
        Assert.Equal(1, timeoutNotices);
        Assert.NotNull(remote.ConnectionFailure);
    }

    private static NetworkTurns Play(SessionRuntime runtime, DesktopLobby lobby, NetworkStart setup, GameplayRandom random, Func<uint> clock) =>
        Play(runtime, lobby.Inbox, lobby.Lobby, setup, random, clock);

    private static NetworkTurns Play(SessionRuntime runtime, MessageInbox inbox, NetworkLobby lobby, NetworkStart setup, GameplayRandom random, Func<uint> clock,
        Func<CitySlot?>? selected = null, Action<CitySlot>? invalidate = null,
        Func<AdvisorKind?>? displayed = null, Action? refresh = null)
    {
        var pack = ClassicContent.Builtin.Load();
        runtime.World.Globals.GameOptions.Tutorial = false;
        var content = TestGameplay(runtime);
        NetworkTurns? owner = null;
        SinglePlayerSessionPresentation Present(Func<OperationContext> current)
        {
            var windows = new SinglePlayerWindows(current, () => owner!.Gameplay, _ => new(1));
            var view = new SinglePlayerGameplayPresentation(current, () => setup.LocalCivilization,
                _ => 197, _ => throw new InvalidOperationException(), () => { });
            return new(view, view.Cities(() => false, (_, _) => { }, _ => { }, _ => { }),
                new(current, () => setup.LocalCivilization, () => selected?.Invoke(), () => { }, _ => { }),
                view.Turns.Civilization((_, _) => null, (_, _) => { }),
                view.Turns.Rounds(() => { }, _ => { }, _ => { }, () => { }, _ => { }, () => { }),
                () => new(new(0, 0), null), windows.Espionage, windows.Emissary,
                visit => new("City " + visit.Name, new(1), new CommandValue.City(visit.City), new([0])),
                _ => throw new InvalidOperationException())
            {
                InitializeShip = () => true,
                CityWindowOpen = () => selected?.Invoke() != null,
                InvalidateCity = city => invalidate?.Invoke(city),
                DisplayedAdvisor = () => displayed?.Invoke(),
                RefreshAdvisor = () => refresh?.Invoke()
            };
        }
        owner = new NetworkTurns(runtime, random, new(42, "presentation"), content,
            new(new(false), 0, 0, "", "Diplomat", ""), new NativeRansomText(pack), Present, _ => new(1),
            new(new BufferedHallStorage()), inbox, lobby, setup.Image, clock);
        owner.ShowTurnPrompts = false;
        owner.BindFrontend(runtime.AddParticipant(new((byte)setup.LocalCivilization)));
        return owner;
    }

    private sealed class SilentMedia : IScenarioMedia
    {
        public string ScenarioDirectory => "";
        public string HomeDirectory => "";
        public bool WaveExists(string path) => false;
        public void PlayWave(string path) { }
        public int CdTrackCount() => 0;
        public void CloseCd() { }
        public void PlayCdTrack(int track, bool forced) { }
    }
}
