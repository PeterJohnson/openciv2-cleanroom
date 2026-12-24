using System.Buffers.Binary;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Network;
using OpenCiv2.Session;
using Xunit;

namespace OpenCiv2.Base.Tests;

public sealed partial class DesktopNetworkTests
{
    [Fact]
    public void FreshCityBackingRetainsInactivePartnerBytesAcrossReuse()
    {
        using var runtime = new SessionRuntime(new(), new(332));
        var entities = runtime.World.Entities;
        var cities = entities.Cities;
        cities.SetEnd(2);
        ref var city = ref cities.Scanned[1];
        city.Token = new(2);
        byte[] Partners() => ClassicRecords.Encode(StateConversion.ToStored(cities.Scanned[1]))[68..74];
        Assert.Equal(new byte[6], Partners());
        city.RoutePartners[1] = new(0x1234);
        city.RoutePartners[2] = null;
        Assert.True(cities.FinishDeletion(1));
        entities.InvalidateForNewSession();
        cities.SetEnd(2);
        Assert.Equal(new byte[] { 0, 0, 0x34, 0x12, 0xff, 0xff }, Partners());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReceivedCityNameTerminatorDoesNotEraseTheWireTail(bool priority)
    {
        using var server = new SessionRuntime(new(), new(323));
        using var client = new SessionRuntime(new(), new(324));
        var events = new byte[50000];
        NetworkWorldImage Create(SessionRuntime runtime, bool host)
        {
            var world = runtime.World;
            world.Map.Allocate(new(8, 6));
            world.Map.CoarseGrid(0).Fill(0);
            world.Map.CoarseGrid(1).Fill(0);
            world.Multiplayer.NetworkHost = host;
            world.Globals.CityEnd = 2;
            world.Entities.Cities.SetEnd(2);
            world.Entities.Cities.Scanned[1] = new() { Token = new(2), Name = "Babylon", Size = 1 };
            var image = new NetworkWorldImage(world.Map.Geometry, host);
            image.Capture(runtime, events);
            Sections.AllocateMirror(image.Mirror, image.Data, host);
            return image;
        }

        var host = Create(server, true);
        var guest = Create(client, false);
        // Original guest in 323 sent a zero at the start of the second
        // name. The rest of the field is still part of the N02 image.
        const int name = 88 + 32;
        guest.Data[6].Backing[name] = 0;
        Assert.Equal(4, guest.SendTurnChanges(2, priority, bytes =>
            host.ReceiveDifferences(server, Messages.Decode(bytes), () => { })));
        byte[] SavedCities()
        {
            byte[] result = [];
            ClassicLive.WriteEntityItems(bytes => { result = bytes.ToArray(); return true; },
                server.World.Entities, RecordCompatibility.Find(server.World.Lifetime));
            return result;
        }

        ref var city = ref server.World.Entities.Cities.Scanned[1];
        Assert.Equal("", city.Name);
        host.Capture(server, events);
        Assert.Equal(guest.Data[6].Backing, host.Data[6].Backing);
        Assert.Equal(0, host.SendTurnChanges(2, priority, _ => Assert.Fail()));
        Assert.Equal(guest.Data[6].Backing[name..(name + 16)], SavedCities()[name..(name + 16)]);

        // A rebuilt network image starts without a preceding section.
        var reloaded = new NetworkWorldImage(server.World.Map.Geometry, true);
        reloaded.Capture(server, events);
        Assert.Equal(host.Data[6].Backing, reloaded.Data[6].Backing);

        city.ShieldBox++;
        host.Capture(server, events);
        Assert.Equal(guest.Data[6].Backing[name..(name + 16)], host.Data[6].Backing[name..(name + 16)]);
        if (priority)
        { city.Token = new(3); }
        else
        { city.Name = "Ur"; }
        host.Capture(server, events);
        Assert.Equal(new byte[14], host.Data[6].Backing[(name + 2)..(name + 16)]);
        Assert.Equal(host.Data[6].Backing[name..(name + 16)], SavedCities()[name..(name + 16)]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReceivedOpenGameWordDoesNotEchoOnRecapture(bool priority)
    {
        using var runtime = new SessionRuntime(new(), new(293));
        runtime.World.Map.Allocate(new(8, 6));
        runtime.World.Map.CoarseGrid(0).Fill(0);
        runtime.World.Map.CoarseGrid(1).Fill(0);
        runtime.World.Multiplayer.NetworkHost = true;
        runtime.World.Multiplayer.Saved.OpenGame = true;
        var host = new NetworkWorldImage(runtime.World.Map.Geometry, true);
        var guest = new NetworkWorldImage(runtime.World.Map.Geometry, false);
        var events = new byte[50000];
        foreach (var image in new[] { host, guest })
        {
            image.Capture(runtime, events);
            Sections.AllocateMirror(image.Mirror, image.Data, image == host);
        }
        // M6 293. The guest replaces the signed word in the aligned section 11 update.
        BinaryPrimitives.WriteInt16LittleEndian(guest.Data[11].Backing.AsSpan(0x134), -5088);
        Assert.Equal(4, guest.SendTurnChanges(2, priority, bytes =>
            host.ReceiveDifferences(runtime, Messages.Decode(bytes), () => { })));
        Assert.True(runtime.World.Multiplayer.Saved.OpenGame);
        host.Capture(runtime, events);
        Assert.Equal(-5088, BinaryPrimitives.ReadInt16LittleEndian(host.Data[11].Backing.AsSpan(0x134)));
        Assert.Equal(0, host.SendTurnChanges(2, true, _ => Assert.Fail()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NewlyScannedRecordsReplacePreviousGameBytes(bool priority)
    {
        var host = new NetworkWorldImage(new(8, 6), true);
        var guest = new NetworkWorldImage(new(8, 6), false);
        // Full images end at the scan bounds. The original can retain a prior
        // game's records beyond them, including bytes the host believes are zero.
        "Persepolis"u8.CopyTo(guest.Data[6].Backing.AsSpan(88 + 32));
        guest.Data[5].Backing.AsSpan(32, 32).Fill(0x55);
        foreach (var image in new[] { host, guest })
        {
            image.Data[1].Backing[0x2e] = image.Data[1].Backing[0x30] = 1;
            Sections.AllocateMirror(image.Mirror, image.Data, image == host);
        }
        host.Data[1].Backing[0x2e] = host.Data[1].Backing[0x30] = 2;
        "Rome"u8.CopyTo(host.Data[6].Backing.AsSpan(88 + 32));
        host.Data[5].Backing[32] = 65;
        void Deliver(byte[] bytes)
        {
            var message = Messages.Decode(bytes);
            Assert.Equal(priority ? 92u : 21u, message.Header.Kind);
            guest.Changes.Receive(message, false, () => 1, _ => { }, () => { }, () => { });
        }
        host.SendTurnChanges(2, priority, Deliver);
        Assert.Equal(host.Data[6].Backing, guest.Data[6].Backing);
        Assert.Equal(host.Data[5].Backing, guest.Data[5].Backing);
        Assert.Equal(0, host.SendTurnChanges(2, priority, Deliver));
    }

    // A provider event moves only the prefix accepted by the sending socket.
    // The receiver gets separate events even for the split length and ID fields.
    private sealed class SimulatedStream : ISocketTransport
    {
        private readonly Queue<byte[]> accepted = new();
        private int calls;
        public int Blocks { get; private set; }
        public int Partial { get; private set; }
        public bool Held { get; set; }
        public bool BreakAfterPrefix { get; set; }
        public bool Broken { get; set; }
        public bool DelayedStack { get; private set; }
        public uint? RejectKind { get; set; }
        private byte[]? rejectedFrame;
        public void DeliverRejectedFrame() => accepted.Enqueue(rejectedFrame!);
        public int? RejectActor { get; set; }
        public int Refusals { get; set; } = 1;
        public bool Immediate { get; set; }

        public SocketResult Transmit(ReadOnlySpan<byte> bytes)
        {
            if (RejectKind is { } kind && bytes.Length >= 28 &&
                BinaryPrimitives.ReadUInt32LittleEndian(bytes[12..]) == Messages.Magic &&
                BinaryPrimitives.ReadUInt32LittleEndian(bytes[16..]) == kind &&
                (RejectActor == null || bytes.Length >= 32 && BinaryPrimitives.ReadInt32LittleEndian(bytes[28..]) == RejectActor))
            {
                rejectedFrame = bytes.ToArray();
                if (Refusals > 1)
                { --Refusals; }
                else
                { RejectKind = null; }
                return new(0, SocketError.IsConnected);
            }
            // Stall the first kind 90 send, even if unrelated traffic changes.
            if (!DelayedStack && bytes.Length >= 28 &&
                BinaryPrimitives.ReadUInt32LittleEndian(bytes[12..]) == Messages.Magic &&
                BinaryPrimitives.ReadUInt32LittleEndian(bytes[16..]) == 90)
            {
                DelayedStack = true;
                return new(0, SocketError.WouldBlock);
            }
            if (Broken)
            { return new(0, SocketError.Fatal); }
            if (Immediate && !Held)
            {
                accepted.Enqueue(bytes.ToArray());
                return new(bytes.Length);
            }
            if (Held || ++calls % 7 == 0)
            {
                Blocks++;
                return new(0, SocketError.WouldBlock);
            }
            Broken = BreakAfterPrefix;
            int count = Math.Min(bytes.Length, Broken ? 5 : 997);
            if (count != bytes.Length)
            { Partial++; }
            accepted.Enqueue(bytes[..count].ToArray());
            return new(count);
        }

        public void Deliver(PeerTransport to, int id, uint now)
        {
            if (accepted.TryDequeue(out var bytes))
            {
                int split = Math.Min(bytes.Length, 3);
                Assert.Equal(ReceiveStop.Exhausted, to.Receive(id, bytes.AsSpan(0, split), now).Stop);
                if (split < bytes.Length)
                { Assert.Equal(ReceiveStop.Exhausted, to.Receive(id, bytes.AsSpan(split), now).Stop); }
            }
        }
    }

    private sealed class SimulatedPeer
    {
        public PeerTransport Transport { get; }
        public SimulatedStream Output { get; } = new();
        public MessageInbox Inbox { get; }
        public NetworkLobby Lobby { get; }
        public SimulatedPeer(bool host, string address = "127.0.0.2", string name = "Lee", bool wholeFrames = false)
        {
            Transport = wholeFrames ? new(host, 50000) : new(host);
            Inbox = new(Transport, new());
            var services = new PollServices(() => false, () => Transport.InFlush, () => false,
                () => { }, () => { }, () => { }, () => { }, () => { });
            Lobby = new(Inbox, host, host ? "127.0.0.1" : address, host ? "Ada" : name)
            {
                Reopen = (address, _) =>
                {
                    if (address != null)
                    { return false; }
                    Transport.Initialize(true);
                    return true;
                },
                PollMessages = count => Inbox.Poll(count, false, services),
                Information = () => new("127.0.0.1", "Simulated game", "Ada") { Open = 1, Width = 80, Height = 50 }
            };
            Inbox.Dispatch += Lobby.Dispatch;
            Transport.Secure += Inbox.Secure;
            Transport.Lost += id => Lobby.PlayingLoss?.Invoke(id);
            Transport.Connected += id =>
            {
                Lobby.Connected(id);
                Assert.True(Lobby.Query());
            };
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void FailedBroadcastRetainsMirrorAndDrainsSurvivor(bool priority, bool afterPrefix)
    {
        var server = new PeerTransport(true);
        var state = new MessageSendState { NextSequence = uint.MaxValue };
        var inbox = new MessageInbox(server, state);
        var lost = new SimulatedStream();
        var survivor = new SimulatedStream();
        var guest = new SimulatedPeer(false);
        guest.Inbox.SetupComplete = true;
        guest.Transport.Connect(guest.Output, 0, 60000);
        Assert.Equal(1, server.BeginAccept(lost, 0));
        server.FinishAccept(500);
        Assert.Equal(2, server.BeginAccept(survivor, 500));
        server.FinishAccept(1000);
        survivor.Deliver(guest.Transport, 0, 1000);
        Assert.Equal(2, guest.Transport.LocalId);
        var source = new NetworkWorldImage(new(8, 6), true);
        var target = new NetworkWorldImage(new(8, 6), false);
        var failures = new List<int>();
        server.Lost += failures.Add;
        lost.Broken = !afterPrefix;
        lost.BreakAfterPrefix = afterPrefix;
        survivor.Held = true;
        source.Data[2].Backing[12] = 47;
        int Send() => source.Changes.Send(3, false, priority, 2, 0, () => 0,
            packet =>
            {
                Assert.Equal(afterPrefix, inbox.Send(255, packet));
                Assert.Equal(afterPrefix ? packet.Length : -13, state.LastResult);
            }, _ => Assert.Fail());
        Assert.Equal(4, Send());
        if (afterPrefix)
        {
            Assert.Empty(failures);
            Assert.True(server.Pending(1));
            server.Writable(1);
        }
        Assert.Equal([1], failures);
        Assert.False(server.Pending(1));
        Assert.Equal(0u, state.NextSequence);
        Assert.True(server.Pending(2));
        Assert.Equal(0, Send());
        Assert.Equal(0u, state.NextSequence);
        Assert.True(inbox.Header(2, 22));
        var received = new List<MessageHeader>();
        guest.Inbox.Dispatch += (_, packet) =>
        {
            received.Add(packet.Header);
            if (packet.Header.Kind is 21 or 92)
            { target.Changes.Receive(packet, false, () => 0, _ => { }, () => { }, () => { }); }
        };
        using var flush = inbox.BeginFlush(1000, 5000);
        Assert.Null(flush.Poll(1001));
        survivor.Held = false;
        for (uint tick = 1002; tick < 1100 && received.Count < 2; tick++)
        {
            server.Writable(2);
            survivor.Deliver(guest.Transport, 0, tick);
            guest.Lobby.PollMessages!(1);
        }
        Assert.Equal(0, flush.Poll(1100));
        Assert.Collection(received,
            diff => { Assert.Equal(priority ? 92u : 21u, diff.Kind); Assert.Equal(uint.MaxValue, diff.Sequence); },
            turn => { Assert.Equal(22u, turn.Kind); Assert.Equal(0u, turn.Sequence); });
        Assert.Equal(source.Data[2].Backing, target.Data[2].Backing);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DenseWorldUsesTrimmedEntityRunsAfterMapReduction(bool splitPool)
    {
        var host = new SimulatedPeer(true);
        var guest = new SimulatedPeer(false);
        using var source = new SessionRuntime(new(), new(150));
        using var target = new SessionRuntime(new(), new(151));
        var world = source.World;
        world.Map.Allocate(new(8, 6));
        world.Map.CoarseGrid(0).Fill(41);
        world.Map.CoarseGrid(1).Fill(42);
        target.World.Map.Allocate(world.Map.Geometry);
        world.Globals.UnitEnd = 1900;
        world.Globals.CityEnd = 200;
        world.Entities.Units.SetEnd(world.Globals.UnitEnd);
        world.Entities.Cities.SetEnd(world.Globals.CityEnd);
        var sent = new NetworkWorldImage(world.Map.Geometry, true);
        var received = new NetworkWorldImage(world.Map.Geometry, false);
        sent.Capture(source, new byte[50000]);
        // Stress publication with opaque record fields. Do not run gameplay
        // on them. Both unused tails must retain receiver bytes.
        var random = new Random(451);
        foreach (int id in new[] { 5, 6, 22 })
        { random.NextBytes(sent.Data[id].Backing); }
        if (splitPool)
        {
            random.NextBytes(sent.Data[23].Backing.AsSpan(0, 48600));
            random.NextBytes(sent.Data[2].Backing);
            random.NextBytes(sent.Data[8].Backing);
            var profile = sent.JoinPackets();
            Assert.Equal(2, profile.Length);
            var preview = new NetworkWorldImage(world.Map.Geometry, false);
            foreach (var encoded in profile)
            {
                Assert.InRange(encoded.Length, 1, 49972);
                var message = Messages.DecodeArguments(encoded);
                Assert.Equal(ImageApplyStop.Complete, preview.ReceiveShared(message, 0).Stop);
            }
            Assert.Equal(8u, Messages.DecodeArguments(profile[0]).Header.Kind);
            Assert.Equal(9u, Messages.DecodeArguments(profile[1]).Header.Kind);
            Assert.Equal(sent.Data[23].Backing, preview.Data[23].Backing);
            Assert.Equal(sent.Data[2].Backing, preview.Data[2].Backing);
        }
        Array.Fill(received.Data[5].Backing, (byte)0x72);
        Array.Fill(received.Data[6].Backing, (byte)0x73);
        Assert.True(sent.Packet(ImageKind.Full).Length > 49972);
        var before = sent.Mirror.Bytes.ToArray();
        guest.Transport.Connect(guest.Output, 0, 60000);
        Assert.Equal(1, host.Transport.BeginAccept(host.Output, 0));
        host.Transport.FinishAccept(500);
        Assert.True(sent.SendFull(host.Inbox, 1));
        Assert.Equal(before, sent.Mirror.Bytes);
        Assert.Equal(0, sent.Changes.SentScans);
        Assert.True(host.Inbox.Header(1, 22));
        int images = 0, runs = 0;
        guest.Inbox.Dispatch += (_, packet) =>
        {
            switch (packet.Header.Kind)
            {
                case 7:
                    var args = Messages.DecodeArguments(Messages.Encode(packet));
                    images++;
                    int expected = !splitPool ? 14 : images == 1 ? 13 : 1;
                    Assert.Equal(expected, received.ReceiveShared(args, (uint)images, target).Applied);
                    break;
                case 21:
                    Assert.Equal(splitPool ? 2 : 1, images);
                    received.ReceiveDifferences(target, packet, () => { });
                    runs++;
                    break;
            }
        };
        for (uint tick = 501; tick < 5000 && guest.Inbox.Received(22) == 0; tick++)
        {
            host.Transport.Writable(1);
            host.Output.Deliver(guest.Transport, 0, tick);
            guest.Lobby.PollMessages!(1);
        }
        Assert.Equal(1, guest.Inbox.Received(22));
        Assert.True(runs > 50);
        Assert.Equal(1900, target.World.Globals.UnitEnd);
        Assert.Equal(200, target.World.Globals.CityEnd);
        Assert.Equal(1900, target.World.Entities.Units.End);
        Assert.Equal(200, target.World.Entities.Cities.End);
        Assert.Equal(sent.Data[22].Backing, received.Data[22].Backing);
        Assert.Equal(sent.Data[23].Backing, received.Data[23].Backing);
        foreach (var (id, end, tail) in new[] { (5, 1900 * 32, 0x72), (6, 200 * 88, 0x73) })
        {
            Assert.Equal(sent.Data[id].Backing[..end], received.Data[id].Backing[..end]);
            Assert.All(received.Data[id].Backing[end..], value => Assert.Equal((byte)tail, value));
        }
        // Section 23 has no difference representation. An image that still
        // cannot fit must fail before any partial publication.
        random.NextBytes(sent.Data[23].Backing);
        host.Output.Held = true;
        Assert.Empty(sent.JoinPackets());
        Assert.False(sent.SendFull(host.Inbox, 1));
        Assert.False(host.Transport.Pending(1));
        Assert.Equal(before, sent.Mirror.Bytes);
    }

    [Fact]
    public void ServerPathRetainsClassicTails()
    {
        var bytes = new NetworkGamePath(-1, "Campaign.NET", "Scenarios").Packet();
        bytes[277] = 0xaa;
        bytes[539] = 0x55;
        var path = NetworkGamePath.Decode(Messages.Decode(bytes));
        Assert.Equal(-1, path.Kind);
        Assert.Equal("Campaign.NET", path.Filename);
        Assert.Equal("Scenarios", path.Subdirectory);
        Assert.Equal(bytes, path.Packet());
        var renamed = path with { Filename = "A" };
        Assert.Equal((byte)'m', renamed.Packet()[20]);
        Assert.Throws<ArgumentException>(() => (path with { Filename = new string('a', 260) }).Packet());
        bytes.AsSpan(278).Fill(1);
        Assert.Throws<OpenCiv2.IO.DecodeException>(() => NetworkGamePath.Decode(Messages.Decode(bytes)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [InlineData(false, true)]
    [InlineData(false, false, true)]
    [InlineData(false, false, false, WorldSize.Normal)]
    [InlineData(true, false, false, WorldSize.Large)]
    [InlineData(true, false, false, null, true)]
    [InlineData(false, false, false, null, true)]
    [InlineData(false, false, false, null, false, 1)]
    [InlineData(false, false, false, null, false, 2)]
    [InlineData(false, false, false, null, false, 3)]
    [InlineData(false, false, false, null, false, 0, true)]
    [InlineData(true, false, false, null, false, 0, true)]
    [InlineData(false, false, false, null, false, 0, false, true)]
    [InlineData(false, false, false, null, false, 0, false, false, true)]
    [InlineData(true, false, false, null, false, 0, false, false, true)]
    public void FragmentedProviderHandlesClaimAndPlay(bool simultaneous, bool timeout = false, bool missingScenario = false, WorldSize? preset = null, bool autoplay = false, int cancelAt = 0, bool heartbeatLoss = false, bool wonder = false, bool political = false) =>
        RunProvider(simultaneous, timeout, missingScenario, preset, autoplay, cancelAt, heartbeatLoss, wonder, political);

    [Theory]
    [InlineData(48)]
    [InlineData(46)]
    [InlineData(4)]
    [InlineData(40)]
    [InlineData(10)]
    [InlineData(7)]
    [InlineData(37)]
    [InlineData(22)]
    [InlineData(51)]
    [InlineData(23)]
    [InlineData(27)]
    [InlineData(36)]
    [InlineData(156)]
    public void RejectLaunchPacket(int kind) => RunProvider(false, rejectLaunch: (uint)kind);

    [Theory]
    [InlineData(101)]
    [InlineData(51)]
    [InlineData(4)]
    [InlineData(10)]
    [InlineData(7)]
    [InlineData(37)]
    [InlineData(27)]
    [InlineData(40)]
    [InlineData(22)]
    [InlineData(156)]
    public void RejectRunningJoinPacket(int kind) => RunProvider(false, rejectJoin: new((uint)kind));

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void RunningJoinReleasedSeatNeedsBothClaimAndRosterUpdates(bool rosterFirst)
    {
        var lobby = new SimulatedPeer(false).Lobby;
        void Claims(byte mask)
        {
            var bytes = new byte[28];
            bytes[0] = mask;
            lobby.Dispatch(0, new(new(42, 44), new(bytes)));
        }
        void Roster(bool assigned)
        {
            var bytes = new byte[624];
            bytes[0] = (byte)(assigned ? 3 : 2);
            new LobbyPlayer(0, "127.0.0.1", "Titan", 1) { Host = 1, Active = 1 }.Write(bytes.AsSpan(4));
            if (assigned)
            {
                new LobbyPlayer(1, "127.0.0.1", "Player", 3) { Active = 1 }.Write(bytes.AsSpan(88));
            }
            new LobbyPlayer(1, "127.0.0.1", "Player") { Active = 1 }.Write(bytes.AsSpan(172));
            BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(592 + 3 * 4), assigned ? 1 : -1);
            lobby.Dispatch(0, new(new(4, 640), new(bytes)));
        }
        Claims(14);
        Roster(true);
        Assert.False(lobby.SeatReleased(3));
        if (rosterFirst) { Roster(false); } else { Claims(2); }
        Assert.False(lobby.SeatReleased(3));
        if (rosterFirst) { Claims(2); } else { Roster(false); }
        Assert.True(lobby.SeatReleased(3));
        Assert.False(lobby.SeatReleased(1));
        Roster(true);
        Assert.False(lobby.SeatReleased(3));
    }

    [Fact]
    public void RejectRunningDuplicateKeepsAssignedPlayer()
    {
        var lobby = new SimulatedPeer(true).Lobby;
        var body = new byte[84];
        new LobbyPlayer(1, "127.0.0.2", "Lee").Write(body);
        var registration = new Message(new(47, 100), new(body));
        lobby.Dispatch(1, registration);
        Assert.True(lobby.Assign(1, 3));
        int awaited = lobby.Awaited;
        var original = lobby.Players.ToArray();
        lobby.Registered = id =>
        {
            Assert.Equal(1, id);
            Assert.Equal(3, lobby.Count);
            return false;
        };
        lobby.Dispatch(1, registration);
        Assert.Equal(original, lobby.Players.ToArray());
        Assert.Equal(1, lobby.Mappings[3]);
        Assert.Equal(awaited, lobby.Awaited);
        Assert.Equal(2, lobby.Count);
    }

    [Fact]
    public void CancelReusedConnectionRemovesFirstAssignmentButRetainsClaim()
    {
        // M6 266. Registration succeeded before the prior transport loss was reconciled.
        var lobby = new SimulatedPeer(true).Lobby;
        void Register(string name)
        {
            var body = new byte[84];
            new LobbyPlayer(1, "127.0.0.1", name).Write(body);
            lobby.Dispatch(1, new(new(47, 100), new(body)));
        }

        Assert.True(lobby.RequestNation(1, 0));
        Assert.True(lobby.Assign(0, 1));
        Register("Player");
        var request = new byte[28];
        BinaryPrimitives.WriteInt32LittleEndian(request.AsSpan(4), 3);
        lobby.Dispatch(1, new(new(48, 44), new(request)));
        Assert.True(lobby.Assign(1, 3));
        lobby.Humans = 0x0a;

        Register("M6Profile");
        Assert.Equal(3, lobby.Count);
        Assert.Equal(1, lobby.Mappings[3]);
        Assert.Equal("Player", lobby.Players[1].Name);
        var observer = lobby.Players[2];
        Assert.Equal("M6Profile", observer.Name);
        lobby.Dispatch(1, new(new(50, 16), new(Array.Empty<byte>())));
        Assert.Equal(2, lobby.Count);
        Assert.Equal(0, lobby.Players[1].Active);
        Assert.Equal(observer, lobby.Players[2]);
        Assert.Equal(-1, lobby.Mappings[3]);
        Assert.Equal(0x02, lobby.Humans);
        Assert.Equal(0x0a, lobby.Claimed);

        Register("M6Profile");
        Assert.Equal(3, lobby.Count);
        Assert.Equal(observer, lobby.Players[1]);
        Assert.Equal(observer, lobby.Players[2]);
        Assert.Equal(0, lobby.Mappings[1]);
        Assert.Equal(1, lobby.Players[0].Civilization);
        Assert.Equal(0, 0x0a & ~(lobby.Humans | lobby.Claimed));
    }

    private sealed record RejectedJoin(uint Kind, bool Profile = false, bool Existing = false, bool Successor = false, bool DisconnectDuringFlush = false);

    [Theory]
    [InlineData(40)]
    [InlineData(4)]
    [InlineData(6)]
    [InlineData(9)]
    public void RejectRunningProfilePacket(int kind) =>
        RunProvider(false, rejectJoin: new((uint)kind, Profile: true));

    [Theory]
    [InlineData(51)]
    [InlineData(4)]
    [InlineData(0)]
    public void RejectSuccessorPublication(int kind) =>
        RunProvider(false, rejectJoin: new((uint)kind, Successor: true));

    [Fact]
    public void ClaimPublicationReportsRefusalAndRetainsLocalNotification()
    {
        var host = new SimulatedPeer(true);
        var output = new SimulatedStream { Immediate = true };
        Assert.Equal(1, host.Transport.BeginAccept(output, 0));
        host.Transport.FinishAccept(500);
        output.RejectKind = 42;
        Assert.False(host.Lobby.PublishClaims());
        Assert.Equal(1, host.Inbox.Received(42));
        Assert.Null(output.RejectKind);
        Assert.True(host.Lobby.PublishClaims());
        Assert.Equal(2, host.Inbox.Received(42));
    }

    [Fact]
    public void SuccessorLosesLastGuestWhileSendingRoster() =>
        RunProvider(false, rejectJoin: new(0, Successor: true, DisconnectDuringFlush: true));

    [Fact]
    public void RepeatedJoinReleaseRefusalDropsOnlyTheUnreachableLink()
    {
        var host = new PeerTransport(true);
        var sequence = new MessageSendState { NextSequence = uint.MaxValue };
        var inbox = new MessageInbox(host, sequence);
        var refused = new SimulatedStream { RejectKind = 102, Refusals = 2 };
        var blocked = new SimulatedStream();
        Assert.Equal(1, host.BeginAccept(refused, 0));
        host.FinishAccept(500);
        Assert.Equal(2, host.BeginAccept(blocked, 500));
        host.FinishAccept(1000);
        var guest = new SimulatedPeer(false);
        guest.Transport.Connect(guest.Output, 0, 60000);
        blocked.Deliver(guest.Transport, 0, 1000);
        guest.Inbox.SetupComplete = true;
        var losses = new List<int>();
        host.Lost += losses.Add;
        blocked.Held = true;
        inbox.BroadcastControl(Messages.Encode(new(new(102), new([]))));
        Assert.Equal([1], losses);
        Assert.Null(refused.RejectKind);
        Assert.True(host.Pending(2));
        Assert.Equal(1u, sequence.NextSequence);
        blocked.Held = false;
        host.Writable(2);
        blocked.Deliver(guest.Transport, 0, 1001);
        guest.Lobby.PollMessages!(10);
        Assert.Equal(1, guest.Inbox.Received(102));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RejectedJoinReleaseResumesExistingPeer(bool simultaneous) =>
        RunProvider(simultaneous, rejectJoin: new(102, Existing: true));

    [Fact]
    public void JoinSucceedsWhenExistingPeerRejectsReady() =>
        RunProvider(false, rejectJoin: new(156, Existing: true));

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public void RejectEventRelink(bool simultaneous, bool resync) =>
        RunProvider(simultaneous, rejectRelink: resync);

    [Theory]
    [InlineData(false, 14)]
    [InlineData(false, 16)]
    [InlineData(false, 15)]
    [InlineData(false, 21)]
    [InlineData(false, 22)]
    [InlineData(false, 4)]
    [InlineData(false, 0)]
    [InlineData(true, 14)]
    [InlineData(true, 16)]
    [InlineData(true, 15)]
    [InlineData(true, 21)]
    [InlineData(true, 22)]
    [InlineData(true, 4)]
    [InlineData(true, 0)]
    public void RejectTransferPacket(bool simultaneous, int kind) =>
        RunProvider(simultaneous, rejectTransfer: (uint)kind);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetryRejectedVoteReply(bool simultaneous) => RunProvider(simultaneous, rejectReply: true);

    [Theory]
    [InlineData(false, 27)]
    [InlineData(true, 51)]
    [InlineData(false, 108)]
    [InlineData(true, 108)]
    [InlineData(false, 106)]
    [InlineData(true, 106)]
    public void RefusedVotePublication(bool simultaneous, int kind) =>
        RunProvider(simultaneous, rejectPublication: (uint)kind);

    [Theory]
    [InlineData(false, 22)]
    [InlineData(false, 105)]
    [InlineData(false, 162)]
    [InlineData(true, 139)]
    [InlineData(true, 140)]
    [InlineData(true, 141)]
    [InlineData(true, 142)]
    [InlineData(true, 143)]
    public void RefusedTurnSignal(bool simultaneous, int kind) =>
        RunProvider(simultaneous, rejectSignal: (uint)kind);

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void EndSequenceAtClientWait(int gate, bool refuseCompletion) =>
        RunProvider(gate != 0, endAt: gate, rejectSignal: refuseCompletion ? gate == 0 ? 162u : 143u : null);

    [Theory]
    [InlineData(false, 107)]
    [InlineData(true, 107)]
    [InlineData(false, 45)]
    [InlineData(true, 45)]
    public void RefusedFinalReportSignal(bool simultaneous, int kind) =>
        RunProvider(simultaneous, rejectEnding: (uint)kind);

    [Theory]
    [InlineData(false, 0, 0, false, false)]
    [InlineData(true, 0, 0, false, false)]
    [InlineData(false, 2, 2, false, false)]
    [InlineData(true, 2, 2, false, false)]
    [InlineData(false, 7, 1, false, false)]
    [InlineData(true, 7, 1, false, false)]
    [InlineData(false, 7, 0, true, false)]
    [InlineData(true, 7, 0, true, false)]
    [InlineData(false, 255, 1, false, false)]
    [InlineData(true, 32, 33, false, false)]
    [InlineData(false, 3, 3, false, true)]
    [InlineData(true, 3, 3, false, true)]
    public void HostResumeScan(bool simultaneous, int saved, int expected, bool barbarians, bool extinct) =>
        RunProvider(simultaneous, resumeScan: ((byte)saved, expected, barbarians, extinct));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OriginalHostWorldScan(bool missing) =>
        RunProvider(false, dropWorldPacket: missing);

    private static void ReplayWorldScan(SimulatedPeer guest, NetworkStart setup, SessionRuntime target, bool missing)
    {
        // Observed MGE host order. The N02 invalidated scan replaces kind 7.
        // Do not poll between the map and the first priority turn update.
        using var sender = new SessionRuntime(new(), new(152));
        var world = sender.World;
        world.Globals.Multiplayer = GameMode.Tcp;
        world.Map.Allocate(new(100, 80));
        world.Map.CoarseGrid(0).Fill(41);
        world.Map.CoarseGrid(1).Fill(42);
        world.Map.TileAt(new(2, 2)).Terrain = Terrain.Forest;
        var image = new NetworkWorldImage(world.Map.Geometry, true);
        byte[] events = new byte[50000];
        image.Capture(sender, events);
        void Queue(byte[] bytes) => Assert.True(guest.Inbox.Enqueue(0, bytes));
        Queue(image.Packet(ImageKind.MapHeader));
        List<byte[]> packets = [];
        image.Changes.Send(2, true, false, 3, 0, () => 0, packets.Add, _ => { });
        Assert.True(packets.Count > 2);
        for (int i = 0; i < packets.Count; i++)
        {
            if (!missing || i != 1)
            { Queue(packets[i]); }
        }
        Queue(Messages.EncodeArguments(37, [0, 0, 0, 0, 0, 0], [], 0));
        Queue(Messages.Encode(new(new(22), new([]))));
        Queue(Messages.Encode(new(new(156), new([]))));
        world.Globals.Turn = 1;
        image.Capture(sender, events);
        image.Changes.Send(2, false, true, 2, 0, () => 0, Queue, _ => { });
        Assert.True(guest.Inbox.Priority > 0);
        for (int i = 0; i < packets.Count + 10; i++)
        { guest.Lobby.PollMessages!(1); }
        Assert.Equal(!missing, setup.Ready);
        Assert.Equal(!missing, guest.Inbox.SetupComplete);
        Assert.Equal(0, guest.Inbox.Received(7));
        if (missing)
        { return; }
        Assert.Equal(1, target.World.Globals.Turn);
        Assert.Equal((byte?)41, target.World.Map.CoarseGrid(0)[0]);
        Assert.Equal(Terrain.Forest, target.World.Map.TileAt(new(2, 2)).Terrain);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public void WorkedTilePublishesChangedFieldsOnce(bool onHost, bool occupied) =>
        RunProvider(true, workedTile: (onHost, occupied));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CityRadiusBatchesUseClassicTileRecords(bool deleting) =>
        RunProvider(true, deleteRadius: deleting);

    [Fact]
    public void SequentialPromotionDuringGuestMovement() =>
        RunProvider(false, activeTransfer: true);

    [Fact]
    public void SequentialPromotionAfterCityAllocation() =>
        RunProvider(false, activeTransfer: true, foundingTransfer: true);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SequentialPromotionWithoutCityReply(bool lateReply) =>
        RunProvider(false, activeTransfer: true, foundingTransfer: true, lateReply: lateReply);

    private static void RunProvider(bool simultaneous, bool timeout = false, bool missingScenario = false,
        WorldSize? preset = null, bool autoplay = false, int cancelAt = 0, bool heartbeatLoss = false,
        bool wonder = false, bool political = false, uint? rejectLaunch = null, RejectedJoin? rejectJoin = null,
        bool? rejectRelink = null, uint? rejectTransfer = null, bool rejectReply = false, uint? rejectPublication = null,
        uint? rejectSignal = null, int? endAt = null, uint? rejectEnding = null,
        (byte Saved, int Expected, bool Barbarians, bool Extinct)? resumeScan = null, bool? dropWorldPacket = null,
        (bool OnHost, bool Occupied)? workedTile = null, bool? deleteRadius = null, bool activeTransfer = false, bool foundingTransfer = false,
        bool? lateReply = null)
    {
        // Keep 37 on the immediate send path even after a large world
        // image. A queued IsConnected has separate N05 retirement semantics.
        var host = new SimulatedPeer(true, wholeFrames: rejectRelink.HasValue || rejectPublication.HasValue);
        var guest = new SimulatedPeer(false);
        using var first = new SessionRuntime(new(), new(9));
        using var second = new SessionRuntime(new(), new(10));
        Assert.NotSame(first.Process, second.Process);
        var hostRandom = new GameplayRandom(45, "host");
        var guestRandom = new GameplayRandom(96, "guest");
        using var a = new NetworkStart(first, host.Inbox, host.Lobby, true, hostRandom,
            new(NativeRules.Load(ClassicContent.Builtin.Load()).Input));
        using var b = new NetworkStart(second, guest.Inbox, guest.Lobby, false, guestRandom,
            new(NativeRules.Load(ClassicContent.Builtin.Load()).Input));
        int mapUpdates = 0;
        guest.Inbox.Dispatch += (_, message) =>
        {
            if (message.Header.Kind == 21)
            { mapUpdates++; }
        };
        if (preset.HasValue)
        {
            Assert.Throws<InvalidOperationException>(() => b.ConfigureWorld(preset.Value, Difficulty.Prince, 2, true, true));
            a.ConfigureWorld(preset.Value, Difficulty.Prince, 2, true, true);
        }
        uint tick = 0;
        if (cancelAt == 1)
        {
            b.Leave(tick);
            Assert.False(b.Canceling);
            Assert.False(guest.Transport.InFlush);
            return;
        }
        guest.Transport.Connect(guest.Output, tick, 60000);
        Assert.Equal(1, host.Transport.BeginAccept(host.Output, tick));
        host.Transport.FinishAccept(499);
        Assert.True(host.Transport.AcceptPending);
        tick = 500;
        host.Transport.FinishAccept(tick);

        void Pump()
        {
            tick++;
            host.Transport.Writable(1);
            guest.Transport.Writable(0);
            host.Output.Deliver(guest.Transport, 0, tick);
            guest.Output.Deliver(host.Transport, 1, tick);
            host.Lobby.PollMessages!(1);
            guest.Lobby.PollMessages!(1);
        }
        void Until(Func<bool> done)
        {
            var start = tick;
            while (!done())
            {
                Assert.True(tick - start < 10000, $"Stalled at tick {tick}, phases {a.Phase}/{b.Phase}, ready {a.Ready}/{b.Ready}, map {guest.Inbox.Received(10)}, full {guest.Inbox.Received(7)}, start {guest.Inbox.Received(22)}, ready {guest.Inbox.Received(156)}, partial {host.Output.Partial}");
                Pump();
                if (!a.Ready) { a.Poll(tick); }
                if (!b.Ready) { b.Poll(tick); }
            }
        }

        Until(() => guest.Lobby.Answer != null);
        Assert.True(a.CanStart);
        if (missingScenario)
        { host.Lobby.GamePath = new(2, "Campaign.SCN", "Missing"); }
        if (autoplay)
        {
            Assert.Null(a.CustomTimer("-32768"));
            Assert.Equal(short.MinValue, first.World.Multiplayer.Saved.AutoplayTurns);
            Assert.Null(a.CustomTimer("-1"));
            Assert.False(first.World.Multiplayer.Saved.AutoplayActive);
            Assert.Null(a.CustomTimer("-3"));
            Assert.Null(a.CustomTimer("9"));
            Assert.Null(a.CustomTimer("3601"));
            Assert.Equal(10, a.CustomTimer("10"));
            Assert.Equal(3600, a.CustomTimer("3600"));
        }
        a.Start(simultaneous, computerPlayers: political ? 2 : rejectJoin != null ? 1 : 0, chatFromStart: true, showHumanStarts: preset == WorldSize.Large);
        if (missingScenario)
        {
            Until(() => b.ChoiceFailure != null && !b.Canceling && host.Lobby.Count == 1);
            Assert.Contains("Missing", b.ChoiceFailure);
            Assert.False(b.Choosing);
            Assert.Equal(0, host.Lobby.Claimed);
            return;
        }
        Until(() => b.Choosing);
        if (cancelAt > 1)
        {
            if (cancelAt == 3)
            {
                b.Choose(b.Choices().First().Leader, "Lee");
                Until(() => b.LocalCivilization > 0 && host.Lobby.Players[1].Civilization > 0);
                Assert.True(first.World.Globals.HumanPlayers.Contains(b.LocalCivilization));
            }
            var order = new List<uint>();
            host.Inbox.Dispatch += (_, packet) =>
            {
                if (packet.Header.Kind is 49 or 50)
                { order.Add(packet.Header.Kind); }
            };
            guest.Output.Held = true;
            b.Leave(tick);
            b.Leave(tick);
            for (int i = 0; i < 20; i++)
            {
                Pump();
                b.Poll(tick);
                Assert.True(b.Canceling);
                Assert.True(guest.Transport.InFlush);
                Assert.Empty(order);
            }
            guest.Output.Held = false;
            Until(() => !b.Canceling && order.Count >= cancelAt - 1);
            Assert.Equal(cancelAt == 3 ? new uint[] { 50, 49 } : new uint[] { 50 }, order);
            Assert.False(guest.Transport.InFlush);
            Assert.Equal(1, host.Lobby.Count);
            Assert.Equal(0, first.World.Globals.HumanPlayers.Count);
            Assert.Equal(0, host.Lobby.Claimed);
            return;
        }
        if (preset.HasValue)
        {
            Assert.Throws<InvalidOperationException>(() => a.ConfigureWorld(WorldSize.Small, Difficulty.King, 0, false, false));
            var summary = b.JoiningProfile();
            Assert.Contains("Prince", summary);
            Assert.Contains("Flat · Barbarian activity 2", summary);
            Assert.Contains(simultaneous ? "Map 75 × 120" : "Map 50 × 80", summary);
        }
        int shared = a.Choices().First().Leader;
        a.Choose(shared, "Ada");
        b.Choose(shared, "Lee");
        if (timeout)
        {
            // Withhold the reply through the exact N01 civilization deadline.
            b.Poll(tick + 59980);
            Assert.Null(b.ChoiceFailure);
            tick += 60000;
            b.Poll(tick);
            Assert.Equal("The host did not answer the civilization request.", b.ChoiceFailure);
            Until(() => !b.Canceling && host.Lobby.Count == 1);
            Assert.False(b.Ready);
            return;
        }
        Until(() => b.AlreadyClaimed && guest.Lobby.Claimed != 0);
        Assert.DoesNotContain(b.Choices(), candidate => candidate.Leader == shared);
        Assert.True(b.CheckAvailability());
        var choice = b.Choices().First().Leader;
        var defaults = b.RulerDefaults(choice, true, true);
        var ruler = defaults with
        {
            Name = "Lenore",
            Style = 3,
            Plural = "Rangers",
            Adjective = "Forest",
            Titles = simultaneous ? null : new(Enumerable.Range(0, 7).Select(i => $"Chief {i}"))
        };
        Assert.Throws<ArgumentException>(() => b.ChooseRuler(choice, ruler with { Style = 4 }));
        Assert.Throws<ArgumentException>(() => b.ChooseRuler(choice, ruler with { Plural = new string('x', 24) }));
        a.OfferSimultaneousTutorial = b.OfferSimultaneousTutorial = true;
        if (rejectLaunch != null)
        {
            // Fail the named send itself, independently of earlier writable events.
            bool fromGuest = rejectLaunch is 46 or 48;
            var output = (fromGuest ? guest : host).Output;
            output.Immediate = true;
            output.RejectKind = rejectLaunch;
            var failure = Assert.Throws<IOException>(() =>
            {
                b.ChooseRuler(choice, ruler);
                Until(() => a.Ready);
            });
            Assert.Equal(failure.Message, (fromGuest ? b : a).ChoiceFailure);
            for (int i = 0; i < 100; i++)
            {
                Pump();
                a.Poll(tick);
                b.Poll(tick);
            }
            Assert.Null(output.RejectKind);
            Assert.False(a.Ready);
            Assert.False(b.Ready);
            Assert.False(host.Inbox.SetupComplete);
            Assert.Equal(0, guest.Inbox.Received(156));
            return;
        }
        b.ChooseRuler(choice, ruler);
        if (dropWorldPacket is bool missing)
        {
            Until(() => b.LocalCivilization > 0);
            ReplayWorldScan(guest, b, second, missing);
            return;
        }
        if (simultaneous && !preset.HasValue)
        {
            Until(() => a.TutorialPending && b.TutorialPending);
            Assert.False(host.Inbox.SetupComplete);
            Assert.False(guest.Inbox.SetupComplete);
            a.AcknowledgeTutorial();
            Until(() => a.Ready);
            for (int i = 0; i < 150; i++)
            { Pump(); }
            Assert.False(b.Ready);
            Assert.Equal(0, guest.Inbox.Received(156));
            b.AcknowledgeTutorial();
        }
        Until(() => a.Ready && b.Ready);
        foreach (var peer in new[] { first, second })
        {
            int civ = b.LocalCivilization;
            var nation = peer.World.Civilizations[civ];
            Assert.False(nation.Flags.FemaleLeader);
            Assert.True(peer.Process.Rules.Leaders[choice].Female);
            Assert.Equal(choice + 21, nation.LeaderPortrait);
            Assert.Equal(3, peer.World.Names[civ].CityStyle);
            Assert.Equal("Lenore", CivilizationText.Leader(peer.World, peer.Process.Rules, civ));
            Assert.Equal("Rangers", CivilizationText.Plural(peer.World, peer.Process.Rules, civ));
            Assert.Equal("Forest", CivilizationText.Adjective(peer.World, peer.Process.Rules, civ));
            var titles = ruler.Titles ?? defaults.Titles!;
            Assert.Equal(titles.ToArray(), peer.World.Names[civ].Titles.ToArray());
            Assert.All(peer.Process.Rules.Leaders[choice].Titles, row => Assert.True(row[1].Custom));
        }
        Assert.True(host.Output.Partial > 0);
        Assert.True(host.Output.Blocks > 0);
        Assert.Equal(a.Image.Data[5].Backing, b.Image.Data[5].Backing);
        ushort claimed = (ushort)((1 << a.LocalCivilization) | (1 << b.LocalCivilization));
        Assert.Equal(claimed, host.Lobby.Claimed);
        Assert.Equal(claimed, guest.Lobby.Claimed);
        Assert.Equal(claimed, BinaryPrimitives.ReadUInt16LittleEndian(b.Image.Data[11].Backing.AsSpan(0x470)));
        if (preset.HasValue)
        {
            Assert.Equal(simultaneous ? 9000 : 4000, second.World.Map.Geometry.Area);
            Assert.Equal(simultaneous, second.World.Globals.Status.LargeMap);
            Assert.True(second.World.Globals.Rules.FlatWorld);
            Assert.Equal(Difficulty.Prince, second.World.Globals.Difficulty);
            if (preset == WorldSize.Large)
            { Assert.True(mapUpdates > 0); }
            for (int id = 15; id <= 22; id++)
            { Assert.Equal(a.Image.Data[id].Backing, b.Image.Data[id].Backing); }
            return;
        }
        a.Dispose();
        b.Dispose();
        uint releaseAt = 0;
        int requests = 0, acknowledgments = 0;
        int lifts = 0, relocations = 0;
        if (autoplay)
        {
            host.Inbox.Dispatch += (_, message) =>
            {
                if (message.Header.Kind == 75) { lifts++; }
                if (message.Header.Kind == 69) { relocations++; }
            };
        }
        host.Inbox.Dispatch += (_, message) =>
        {
            if (message.Header.Kind == 90)
            {
                requests++;
                host.Output.Held = true;
                releaseAt = tick + 25;
            }
        };
        guest.Inbox.Dispatch += (_, message) =>
        {
            if (message.Header.Kind == 91)
            { acknowledgments++; }
        };
        bool shareStarts = preset != WorldSize.Normal;
        foreach (var world in new[] { first.World, second.World })
        {
            Assert.Equal(preset == WorldSize.Large, world.Multiplayer.Saved.ShowHumanStarts != 0);
            world.Map.Tiles[0].RevealedTo = CivilizationSet.Only(a.LocalCivilization);
            world.Map.Tiles[1].RevealedTo = CivilizationSet.Only(0);
            world.Civilizations[a.LocalCivilization].Treaties[b.LocalCivilization].Contact = false;
        }
        if (resumeScan is { } scan)
        {
            first.World.Globals.CivsAlive = scan.Extinct ? default : CivilizationSet.Only(1).With(2).With(0, scan.Barbarians);
            foreach (var world in new[] { first.World, second.World })
            { world.Multiplayer.ResumeCiv = world.Multiplayer.Saved.ResumeCiv = scan.Saved; }
        }
        using var local = Play(first, host.Inbox, host.Lobby, a, hostRandom, () => tick);
        using var remote = Play(second, guest.Inbox, guest.Lobby, b, guestRandom, () => tick);
        if (deleteRadius is { } deleting)
        {
            // Drain the launch visibility records before observing the radius pass.
            for (int i = 0; i < 200; ++i)
            { Pump(); }
            var owner = (byte)second.World.Multiplayer.LocalHuman;
            MapPoint center = new(10, 10);
            CitySlot city = new(0);
            foreach (var world in new[] { first.World, second.World })
            {
                world.Globals.CityEnd = 1;
                world.Entities.Cities.SetEnd(1);
                world.Civilizations[owner].CityCount = 1;
                ref var record = ref world.Entities.Cities.At(city);
                record.Token = new(100);
                record.Owner = new(owner);
                record.Position = center;
                for (int y = 5; y <= 15; y++)
                {
                    for (int x = 6 - (y & 1); x <= 15; x += 2)
                    {
                        ref var tile = ref world.Map.TileAt(new(x, y));
                        tile.Features = default;
                        tile.Terrain = Terrain.Grassland;
                        tile.Fertility = deleting ? (byte)3 : (byte)11;
                        tile.Claimant = deleting ? owner : (byte)0;
                    }
                }
                world.Map.TileAt(center).Features = MapFeatures.CitySite;
            }
            var batches = new List<int[]>();
            host.Inbox.Dispatch += (_, packet) =>
            {
                if (packet.Header.Kind != 89) { return; }
                var payload = Messages.DecodeArguments(Messages.Encode(packet)).Payload.ToArray();
                batches.Add(Enumerable.Range(0, payload.Length / 4).Select(index =>
                    BinaryPrimitives.ReadInt32LittleEndian(payload.AsSpan(index * 4))).ToArray());
            };
            if (deleting)
            {
                new CityRemoval(second.World, second.Process.Rules.Definitions, remote.Gameplay.Stacks,
                    remote.Gameplay.Lifecycle.Loss, _ => { }).Delete(0);
            }
            else
            {
                CityArea.Refresh(second.World, city);
                CityArea.Refresh(second.World, city);
            }
            for (int i = 0; i < 200; ++i)
            { Pump(); }
            Assert.Equal(deleting ? new[] { 63, 4 } : [63, 3], batches.Select(words => words[0]));
            var records = batches.SelectMany(words => words.Skip(1)).ToArray();
            int start = deleting ? 5 : 0;
            if (deleting)
            { Assert.Equal([0, 10, 10, StateConversion.EncodeMapFeatures(MapFeatures.CitySite), 0], records[..5]); }
            int value = deleting ? 11 : 3;
            int claim = deleting ? 0 : owner;
            Assert.Equal([3, 11, 9, value, 6, 11, 9, claim], records[start..(start + 8)]);
            Assert.Equal([3, 9, 5, value], records[^4..]);
            ref var observed = ref first.World.Map.TileAt(center);
            Assert.Equal(value, observed.Fertility);
            Assert.Equal(claim, observed.Claimant);
            Assert.Equal(!deleting, observed.Features.HasFlag(MapFeatures.CitySite));
            Assert.Equal(value, first.World.Map.TileAt(new(9, 5)).Fertility);
            return;
        }
        if (workedTile is { } test)
        {
            var producer = test.OnHost ? first : second;
            var observer = test.OnHost ? second : first;
            var working = new CityWorking(producer.World, producer.Process.Rules.Definitions,
                (test.OnHost ? local : remote).Gameplay.Stacks);
            var owner = (byte)producer.World.Multiplayer.LocalHuman;
            var other = (byte)observer.World.Multiplayer.LocalHuman;
            CitySlot city = new(0);
            producer.World.Globals.CityEnd = 1;
            producer.World.Entities.Cities.SetEnd(1);
            ref var record = ref producer.World.Entities.Cities.At(city);
            record.Token = new(100);
            record.Owner = new(owner);
            record.Position = new(10, 10);
            var point = working.TilePosition(city, 0);
            foreach (var world in new[] { producer.World, observer.World })
            {
                ref var tile = ref world.Map.TileAt(point);
                tile.Terrain = Terrain.Grassland;
                tile.Features = test.Occupied ? MapFeatures.Unit : default;
                tile.Owner = test.Occupied ? other : null;
                tile.Claimant = 0;
            }
            var changes = new List<(uint Kind, ArgumentMessage Message)>();
            (test.OnHost ? guest : host).Inbox.Dispatch += (_, packet) =>
            {
                if (packet.Header.Kind is 148 or 150)
                { changes.Add((packet.Header.Kind, Messages.DecodeArguments(Messages.Encode(packet)))); }
            };
            working.Accumulate(city, 0, false);
            Assert.Equal(0, producer.World.Map.TileAt(point).Claimant);
            working.Accumulate(city, 0, true);
            working.Accumulate(city, 0, true);
            for (int i = 0; i < 100; ++i)
            { Pump(); }
            Assert.Equal(test.Occupied ? new uint[] { 150 } : [150, 148], changes.Select(c => c.Kind));
            foreach (var change in changes)
            { Assert.Equal([point.X, point.Y, owner, test.OnHost ? 0 : 1, 0, 0], change.Message.Arguments); }
            Assert.Equal(owner, observer.World.Map.TileAt(point).Claimant);
            Assert.Equal(test.Occupied ? other : owner, observer.World.Map.TileAt(point).Owner);
            return;
        }
        if (resumeScan is { } check)
        {
            Assert.Equal(check.Expected, first.World.Multiplayer.ResumeCiv);
            Assert.Equal(check.Saved, first.World.Multiplayer.Saved.ResumeCiv);
            Assert.Equal(check.Extinct ? EndReason.LocalSpace : EndReason.None, first.World.PendingEndReason);
            Assert.Equal(check.Saved, second.World.Multiplayer.ResumeCiv);
            Assert.Equal(EndReason.None, second.World.PendingEndReason);
            return;
        }
        if (rejectJoin != null)
        {
            var candidate = new SimulatedPeer(false, "127.0.0.3", "Pat");
            using var third = new SessionRuntime(new(), new(11));
            using var setup = new NetworkStart(third, candidate.Inbox, candidate.Lobby, false,
                new(184, "third"), new(NativeRules.Load(ClassicContent.Builtin.Load()).Input));
            var link = new SimulatedStream { Immediate = true };
            candidate.Transport.Connect(candidate.Output, tick, 60000);
            Assert.Equal(2, host.Transport.BeginAccept(link, tick));
            tick += 500;
            host.Transport.FinishAccept(tick);

            void JoinUntil(Func<bool> done)
            {
                uint start = tick;
                while (!done())
                {
                    Assert.True(tick - start < 10000, $"Join stalled during {rejectJoin}, held {local.Joining}/{remote.Joining}");
                    Pump();
                    host.Transport.Writable(2);
                    candidate.Transport.Writable(0);
                    link.Deliver(candidate.Transport, 0, tick);
                    candidate.Output.Deliver(host.Transport, 2, tick);
                    candidate.Lobby.PollMessages!(1);
                    setup.Poll(tick);
                    local.PumpClock();
                    remote.PumpClock();
                }
            }

            if (rejectJoin.Profile)
            {
                int awaited = host.Lobby.Awaited;
                int before = guest.Inbox.Received(101), lists = guest.Inbox.Received(4);
                link.RejectKind = rejectJoin.Kind;
                JoinUntil(() => setup.Choosing || candidate.Inbox.Received(11) != 0);
                Assert.False(setup.Choosing);
                Assert.False(setup.Ready);
                Assert.Null(link.RejectKind);
                Assert.Equal(1, candidate.Inbox.Received(11));
                Assert.Equal(2, host.Lobby.Count);
                Assert.Equal(awaited, host.Lobby.Awaited);
                JoinUntil(() => guest.Inbox.Received(4) > lists && guest.Lobby.Count == 2);
                Assert.Equal(before, guest.Inbox.Received(101));
                Assert.False(local.Joining || local.Stopped || remote.Stopped);
                Assert.Equal(claimed, host.Lobby.Claimed);
                return;
            }
            JoinUntil(() => setup.Choosing);
            int seat = Assert.Single(setup.Choices()).Leader;
            int holds = guest.Inbox.Received(101), releases = guest.Inbox.Received(102);
            int ready = guest.Inbox.Received(156);
            var failing = rejectJoin.Existing ? host.Output : link;
            failing.Immediate = true;
            if (!rejectJoin.Successor)
            { failing.RejectKind = rejectJoin.Kind; }
            setup.Choose(seat, "Pat");
            JoinUntil(() => failing.RejectKind == null && !local.Joining &&
                guest.Inbox.Received(102) > releases && (setup.Ready || candidate.Inbox.Received(11) > 0));
            bool admitted = rejectJoin.Existing || rejectJoin.Successor;
            Assert.Equal(admitted, setup.Ready);
            Assert.Equal(admitted ? 1 : 0, candidate.Inbox.Received(156));
            Assert.Equal(holds + 1, guest.Inbox.Received(101));
            Assert.Equal(releases + 1, guest.Inbox.Received(102));
            Assert.False(remote.Joining);
            Assert.False(local.Stopped || remote.Stopped);
            Assert.False(host.Transport.InFlush);
            if (rejectJoin.Successor)
            {
                // Drive the successor through the old host's N01 control
                // sequence, then reconnect the third peer on its new stream.
                Assert.True(host.Inbox.Header(1, 14));
                JoinUntil(() => remote.Transferring);
                Assert.True(host.Inbox.Header(1, 15));
                Assert.True(host.Lobby.PromoteFirstRemote());
                Assert.True(host.Inbox.Header(1, 22));
                Assert.True(host.Lobby.PublishList());
                JoinUntil(() => second.World.Multiplayer.NetworkHost);
                Assert.Equal(1, guest.Lobby.Awaited);
                var renewed = new SimulatedStream { Immediate = true };
                candidate.Transport.Initialize(false);
                candidate.Transport.Connect(candidate.Output, tick, 60000);
                Assert.Equal(1, guest.Transport.BeginAccept(renewed, tick));
                tick += 500;
                guest.Transport.FinishAccept(tick);
                if (rejectJoin.Kind == 0)
                {
                    renewed.Immediate = false;
                    renewed.Held = true;
                }
                else
                { renewed.RejectKind = rejectJoin.Kind; }
                for (int i = 0; i < 100 && remote.Transferring; i++)
                {
                    tick++;
                    renewed.Deliver(candidate.Transport, 0, tick);
                    candidate.Transport.Writable(0);
                    candidate.Output.Deliver(guest.Transport, 1, tick);
                    guest.Lobby.PollMessages!(1);
                    remote.PumpClock();
                    if (guest.Transport.InFlush)
                    {
                        if (rejectJoin.DisconnectDuringFlush)
                        {
                            Assert.True(guest.Transport.Pending(1));
                            guest.Transport.Disconnect(1);
                            remote.PumpClock();
                            break;
                        }
                        else
                        { tick += 60000; }
                    }
                }
                Assert.Equal(rejectJoin.DisconnectDuringFlush ? 1 : 0, guest.Lobby.Awaited);
                Assert.Equal(rejectJoin.DisconnectDuringFlush ? 1 : 2, guest.Lobby.Count);
                Assert.Null(renewed.RejectKind);
                Assert.True(remote.Stopped);
                Assert.False(remote.Transferring || guest.Transport.InFlush);
                Assert.Contains("failed", remote.TransferMessage);
                return;
            }
            if (rejectJoin.Existing)
            {
                if (rejectJoin.Kind == 102)
                {
                    JoinUntil(() => candidate.Inbox.Received(102) != 0);
                    Assert.Equal(1, candidate.Inbox.Received(102));
                    Assert.Equal(ready + 1, guest.Inbox.Received(156));
                }
                else
                { Assert.Equal(ready, guest.Inbox.Received(156)); }
                Assert.Equal(0, candidate.Inbox.Received(11));
                Assert.Equal(3, host.Lobby.Count);
                Assert.Equal(2, host.Lobby.Mappings[seat]);
                return;
            }
            Assert.Equal(2, host.Lobby.Count);
            Assert.Equal(-1, host.Lobby.Mappings[seat]);
            Assert.Equal(0, host.Lobby.Claimed & (1 << seat));
            Assert.False(first.World.Globals.HumanPlayers.Contains(seat));
            return;
        }
        if (political)
        {
            int partner = b.LocalCivilization;
            var alive = Enumerable.Range(1, 7).Where(c => second.World.Globals.CivsAlive.Contains(c)).ToArray();
            int sender = alive.First(c => !second.World.Globals.HumanPlayers.Contains(c));
            var enemies = alive.Where(c => c != sender && c != partner).ToArray();
            Assert.Equal(2, enemies.Length);
            foreach (var state in new[] { first.World, second.World })
            {
                state.Globals.Turn = (short)(4 * sender);
                state.Civilizations[partner].Reputation = 0;
                state.Civilizations[partner].Treaties[sender].Contact = false;
                foreach (int enemy in enemies)
                { state.Civilizations[sender].Treaties[enemy].Fighting = true; }
            }
            bool Fighting(SessionRuntime peer, int index) =>
                peer.World.Civilizations[sender].Treaties[enemies[index]].Fighting;
            remote.Synchronize();
            int markers = host.Inbox.Received(120);
            Assert.True(guest.Inbox.Header(0, 120));
            Until(() => host.Inbox.Received(120) > markers);
            guest.Output.Held = true;
            first.World.NetworkDecisions!.Politics(sender, partner, true);
            Until(() => guest.Inbox.Received(161) == 1);
            for (int i = 0; i < 20; i++)
            {
                Pump();
                remote.PumpClock();
                Assert.True(guest.Transport.InFlush);
                Assert.False(Fighting(second, 0));
                Assert.True(Fighting(second, 1));
                Assert.True(Fighting(first, 0));
            }
            guest.Output.Held = false;
            Until(() =>
            {
                remote.PumpClock();
                return !Fighting(first, 0);
            });
            Assert.True(Fighting(first, 1));
            Until(() =>
            {
                remote.PumpClock();
                return !Fighting(first, 1) && !guest.Transport.InFlush;
            });
            Assert.False(Fighting(second, 1));

            // No contact makes A08's final attitude adjustment zero. Publish
            // the retained attitude and keep the following message queued.
            second.World.Civilizations[sender].Treaties[partner].Contact = false;
            second.World.Civilizations[sender].Attitude[partner] = 37;
            guest.Output.Held = true;
            first.World.NetworkDecisions.Politics(sender, partner, false);
            int redraws = guest.Inbox.Received(121);
            Assert.True(host.Inbox.Header(1, 121));
            Until(() => guest.Inbox.Received(160) == 1);
            for (int i = 0; i < 20; i++)
            {
                Pump();
                remote.PumpClock();
                Assert.True(guest.Transport.InFlush);
                Assert.Equal(redraws, guest.Inbox.Received(121));
            }
            guest.Output.Held = false;
            Until(() =>
            {
                remote.PumpClock();
                return first.World.Civilizations[sender].Attitude[partner] == 37 &&
                    guest.Inbox.Received(121) > redraws;
            });
            Assert.False(guest.Transport.InFlush);
            return;
        }

        foreach (var world in new[] { first.World, second.World })
        {
            Assert.Equal(shareStarts, world.Map.Tiles[0].RevealedTo.Contains(b.LocalCivilization));
            Assert.Equal(CivilizationSet.Only(0), world.Map.Tiles[1].RevealedTo);
            Assert.Equal(shareStarts, world.Civilizations[a.LocalCivilization].Treaties[b.LocalCivilization].Contact);
            if (shareStarts)
            { Assert.True(world.Civilizations[b.LocalCivilization].Treaties[b.LocalCivilization].Contact); }
        }
        if (wonder)
        {
            host.Output.Held = true;
            first.World.Civilizations[a.LocalCivilization].Gold += 10;
            FoundationCases.FoundationSuite.ExerciseBlockedWonder(local, local, () =>
            {
                Assert.True(host.Transport.InFlush);
                host.Output.Held = false;
                Until(() => second.World.Civilizations[a.LocalCivilization].Gold == first.World.Civilizations[a.LocalCivilization].Gold);
            });
            Assert.False(host.Transport.InFlush);
            return;
        }
        if (!autoplay && !heartbeatLoss)
        {
            // N02 §10. Both prompts arrive before either is shown. Only the
            // head ages, and a queued reply wins even if the next pump is late.
            var replies = new List<int>();
            host.Inbox.Dispatch += (_, packet) =>
            {
                if (packet.Header.Kind == 119)
                { replies.Add(Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0]); }
            };
            foreach (string city in new[] { "Alpha", "Beta" })
            {
                byte[] payload = System.Text.Encoding.ASCII.GetBytes($"Capital\0{city}\0Coastal\0d\0\0\0");
                Assert.True(host.Inbox.Send(1, Messages.EncodeArguments(106,
                    [23, 3, 1, a.LocalCivilization, 0, 0], payload, 0)));
            }
            Until(() => guest.Inbox.Received(106) == 2);
            var client = remote.Player!;
            for (int i = 0; i < 2; i++)
            {
                var id = client.Submit(new(NetworkTurns.Advance, new([]))).Correlation.Command;
                Until(() =>
                {
                    second.AdvanceOne();
                    return client.Result(id)!.Interaction != null;
                });
                var prompt = client.Result(id)!.Interaction!;
                Assert.Contains(i == 0 ? "Alpha" : "Beta", prompt.Spec.Prompt);
                tick += 20000;
                remote.PumpClock();
                Assert.Equal(prompt.Id, client.Result(id)!.Interaction!.Id);
                if (i == 1)
                { Assert.True(client.Reply(prompt.Id, 1).Accepted); }
                tick += 17;
                remote.PumpClock();
                remote.PumpClock();
                Assert.False(client.Reply(prompt.Id, 1).Accepted);
                Until(() =>
                {
                    second.AdvanceOne();
                    return client.Result(id)!.Status.Terminal() && replies.Count > i;
                });
                Assert.Equal(CommandStatus.Completed, client.Result(id)!.Status);
            }
            Assert.Equal([0, 1], replies);
        }

        if (heartbeatLoss)
        {
            // N03 §9. Keep both transports connected but withhold delivery
            // of the heartbeat until the waiting client checks for loss.
            remote.PumpClock();
            tick += 59970;
            remote.PumpClock();
            Assert.False(remote.Stopped);
            tick += 60;
            remote.PumpClock();
            Assert.True(remote.Stopped);
            Assert.Equal(1, remote.LostHeartbeats);
            Assert.Equal("Lost connection to the host.", remote.ConnectionFailure);
            Assert.False(second.World.TurnLoopActive);
            Assert.False(local.Stopped);
            return;
        }

        int productionChecks = 0, movementChecks = 0;
        var signals = new HashSet<uint>();
        int aborted = 0;
        remote.Draw += drawing => { if (drawing.Kind == 163) { aborted++; } };
        void Advance(SessionRuntime runtime, NetworkTurns turns, string command, params NamedValue[] args)
        {
            var player = turns.Player!;
            string? waiting = turns.WaitingFor;
            bool barrier = simultaneous && !autoplay && turns == local && waiting is "production" or "other players";
            uint receipt = waiting == "production" ? 140u : 143u;
            uint signal = 0;
            if (!autoplay && turns == remote && command == NetworkTurns.Advance)
            {
                signal = new uint[] { 22, 139, 141, 142 }.FirstOrDefault(k => guest.Inbox.Received(k) != 0);
                if (signal != 0)
                {
                    signals.Add(signal);
                    guest.Inbox.ResetCount(signal);
                    Assert.False(player.ObserveSinglePlayer()!.CanAdvance);
                    guest.Inbox.Increment(signal);
                    guest.Inbox.Increment(signal);
                    Assert.True(player.ObserveSinglePlayer()!.CanAdvance);
                }
            }
            if (barrier)
            {
                Assert.Equal(1, host.Inbox.Received(receipt));
                host.Inbox.ResetCount(receipt);
                Assert.False(player.ObserveSinglePlayer()!.CanAdvance);
                host.Inbox.Increment(receipt);
                Assert.True(player.ObserveSinglePlayer()!.CanAdvance);
            }
            var step = player.Submit(new(command, new(args)));
            if (barrier)
            {
                if (receipt == 140) { productionChecks++; } else { movementChecks++; }
                for (int i = 0; i < 3; i++)
                { runtime.AdvanceOne(); }
                Assert.False(player.Result(step.Correlation.Command)!.Status.Terminal());
                Assert.Equal(1, host.Inbox.Received(receipt));
                // Change the live completion set between the idle wait and its
                // required poll. The original two acknowledgments no longer suffice.
                var humans = first.World.Globals.HumanPlayers;
                var alive = first.World.Globals.CivsAlive;
                int extra = Enumerable.Range(1, 7).First(i => !humans.Contains(i));
                first.World.Globals.CivsAlive = alive.With(extra);
                first.World.Globals.HumanPlayers = humans.With(extra);
                Pump();
                runtime.AdvanceOne();
                Assert.False(player.Result(step.Correlation.Command)!.Status.Terminal());
                Assert.Equal(1, host.Inbox.Received(receipt));
                first.World.Globals.CivsAlive = alive;
                first.World.Globals.HumanPlayers = humans;
            }
            Until(() =>
            {
                step = player.Result(step.Correlation.Command)!;
                if (releaseAt != 0 && tick <= releaseAt)
                {
                    Assert.False(step.Status.Terminal());
                    Assert.Equal(0, acknowledgments);
                    if (tick == releaseAt)
                    { host.Output.Held = false; }
                }
                if (step.Status.Terminal()) { return true; }
                if (autoplay && step.Interaction is { } question && runtime.World.Globals.Turn == 3)
                { Assert.True(player.Reply(question.Id, question.Spec.Choices[0]).Accepted); }
                else { Assert.Null(step.Interaction); }
                if (autoplay)
                {
                    local.PumpClock();
                    remote.PumpClock();
                }
                runtime.AdvanceOne();
                return false;
            });
            Assert.True(step.Status == CommandStatus.Completed, step.Code);
            if (signal != 0)
            { Assert.Equal(0, guest.Inbox.Received(signal)); }
            turns.Synchronize();
        }
        if (activeTransfer)
        {
            Until(() =>
            {
                local.PumpClock();
                remote.PumpClock();
                if (remote.Player!.ObserveSinglePlayer()!.CanAct)
                { return true; }
                foreach (var (runtime, turns) in new[] { (first, local), (second, remote) })
                {
                    var view = turns.Player!.ObserveSinglePlayer()!;
                    if (view.CanAct && turns == local)
                    { Advance(runtime, turns, NetworkTurns.EndTurn); }
                    else if (view.CanAdvance)
                    { Advance(runtime, turns, NetworkTurns.Advance); }
                }
                return false;
            });
            var turn = second.World.Globals.Turn;
            var active = remote.Player!.ObserveSinglePlayer()!.ActiveUnit;
            Assert.True(remote.CanSave);
            var player = remote.Player!;
            var cityCount = second.World.Entities.Cities.End;
            if (lateReply.HasValue)
            {
                host.Output.Immediate = true;
                host.Output.RejectKind = 60;
            }
            var founding = foundingTransfer ? player.Submit(new(NetworkTurns.Found,
                new([new("unit", new CommandValue.Unit(active!.Value))]))) : null;
            if (founding != null)
            {
                // Deliver the old host's allocation, but hold the command continuation.
                Until(() =>
                {
                    if (lateReply.HasValue ? host.Output.RejectKind == null : guest.Inbox.Received(60) != 0) { return true; }
                    local.PumpClock();
                    second.AdvanceOne();
                    Assert.False(player.Result(founding.Correlation.Command)!.Status.Terminal());
                    return false;
                });
                Assert.Equal(cityCount + 1, first.World.Entities.Cities.End);
                if (!lateReply.HasValue)
                { Assert.Equal(cityCount + 1, second.World.Entities.Cities.End); }
            }
            Action? dismiss = null;
            void WaitForNotice()
            {
                remote.ShowServerTimeout = done => { Assert.Null(dismiss); dismiss = done; };
                Assert.Equal(0, guest.Inbox.Received(60));
                tick += 59000;
                second.AdvanceOne();
                Assert.Null(dismiss);
                tick += 1100;
                second.AdvanceOne();
                Assert.NotNull(dismiss);
            }
            if (lateReply == true)
            {
                // The old connection closes at promotion. Only the client can
                // receive its delayed result, while the notice is still open.
                WaitForNotice();
                host.Output.DeliverRejectedFrame();
                Until(() => guest.Inbox.Received(60) == 1);
            }
            // The original can quit during a sequential client's movement.
            Assert.True(host.Inbox.Header(1, 14));
            Until(() => remote.Transferring);
            Assert.True(host.Inbox.Header(1, 15));
            Assert.True(host.Lobby.PromoteFirstRemote());
            Assert.True(host.Inbox.Header(1, 22));
            Assert.True(host.Lobby.PublishList());
            Until(() => { remote.PumpClock(); return !remote.Transferring; });
            Assert.True(second.World.Multiplayer.NetworkHost);
            if (founding != null)
            {
                var id = founding.Correlation.Command;
                if (lateReply.HasValue)
                {
                    if (!lateReply.Value)
                    { WaitForNotice(); }
                    second.AdvanceOne();
                    Assert.Null(remote.ConnectionFailure);
                    Assert.True(second.World.TurnLoopActive);
                    Assert.False(player.Result(id)!.Status.Terminal());
                    dismiss!();
                    second.AdvanceOne();
                    if (lateReply.Value)
                    { Assert.NotNull(player.Result(id)!.Interaction); }
                    else
                    { Assert.True(player.Result(id)!.Status.Terminal()); }
                    Assert.NotNull(remote.ConnectionFailure);
                    Assert.False(second.World.TurnLoopActive);
                    Assert.Null(second.World.RemoteEntities);
                    Assert.Equal(1, host.Inbox.Received(59));
                    Assert.True(second.World.Entities.Cities.End <= cityCount + 1);
                    return;
                }
                Until(() =>
                {
                    second.AdvanceOne();
                    var result = player.Result(id)!;
                    if (result.Interaction is { } prompt)
                    {
                        Assert.Equal(cityCount + 1, second.World.Entities.Cities.End);
                        var reply = prompt.Spec.TextInput == null ? player.Reply(prompt.Id, 0) : player.Reply(prompt.Id, 0, "Reed");
                        Assert.True(reply.Accepted, reply.Code);
                    }
                    return result.Status.Terminal();
                });
                Assert.Equal(CommandStatus.Completed, player.Result(id)!.Status);
                Assert.Equal(cityCount + 1, second.World.Entities.Cities.End);
                Assert.Null(second.World.RemoteEntities);
                return;
            }
            Assert.True(remote.CanSave);
            Assert.Equal(active, remote.Player.ObserveSinglePlayer()!.ActiveUnit);
            Advance(second, remote, NetworkTurns.EndTurn);
            Until(() =>
            {
                remote.PumpClock();
                var view = remote.Player.ObserveSinglePlayer()!;
                if (view.CanAct)
                { return true; }
                if (view.CanAdvance)
                { Advance(second, remote, NetworkTurns.Advance); }
                return false;
            });
            Assert.Equal(turn + 1, second.World.Globals.Turn);
            Assert.True(remote.CanSave);
            return;
        }
        if (rejectEnding is uint rejected)
        {
            host.Output.Immediate = guest.Output.Immediate = true;
            var failing = rejected == 107 ? host.Output : guest.Output;
            failing.RejectKind = rejected;
            first.World.Globals.Status.Scenario = true;
            first.World.Scenario.MaximumTurns = 1;
            int Reports(SessionRuntime machine, NetworkTurns owner)
            {
                int count = 0;
                var player = owner.Player!;
                var command = player.Submit(new(NetworkTurns.Advance, new([])));
                Until(() =>
                {
                    machine.AdvanceOne();
                    command = player.Result(command.Correlation.Command)!;
                    if (command.Interaction is { } report)
                    {
                        count++;
                        Assert.True(player.Reply(report.Id, report.Spec.Choices[0]).Accepted);
                    }
                    return command.Status.Terminal();
                });
                Assert.Equal(CommandStatus.Completed, command.Status);
                return count;
            }
            Assert.True(Reports(first, local) > 2);
            Assert.True(local.GameClosed);
            for (int i = 0; i < 100; i++) { Pump(); }
            Assert.Equal(1, guest.Inbox.Received(107));
            Assert.Equal(EndReason.Retirement, second.World.PendingEndReason);
            Assert.Equal(1, Reports(second, remote));
            Assert.True(Reports(second, remote) > 1);
            Assert.True(remote.GameClosed);
            Assert.Null(failing.RejectKind);
            for (int i = 0; i < 100; i++) { Pump(); }
            Assert.Equal(1, host.Inbox.Received(simultaneous ? 143u : 162u));
            Assert.Equal(1, host.Inbox.Received(45));
            return;
        }
        if (endAt is int gate)
        {
            // Sequential grant, simultaneous production, AI and human movement
            // waits respectively. Keep the host back so the next grant cannot
            // release the client before EndSequence arrives.
            if (gate >= 2)
            {
                Advance(first, local, NetworkTurns.Advance);
                Until(() => guest.Inbox.Received(139) != 0);
                Advance(second, remote, NetworkTurns.Advance);
                Until(() => host.Inbox.Received(140) != 0);
                if (gate == 3)
                {
                    Assert.True(host.Inbox.Header(1, 141));
                    Until(() => guest.Inbox.Received(141) != 0);
                    Advance(second, remote, NetworkTurns.Advance);
                    Assert.Equal("AI movement", remote.WaitingFor);
                }
            }
            uint completion = simultaneous ? 143u : 162u;
            int completions = 0;
            host.Inbox.Dispatch += (_, message) =>
            {
                if (message.Header.Kind == completion)
                {
                    Assert.Equal(b.LocalCivilization, Messages.DecodeArguments(Messages.Encode(message)).Arguments[0]);
                    completions++;
                }
            };
            guest.Output.Immediate = true;
            guest.Output.RejectKind = rejectSignal;
            Assert.True(host.Inbox.Send(1, Messages.EncodeArguments(107, [0, 0, 0, 0, 0, 0], [], 0)));
            Until(() => guest.Inbox.Received(107) == 1);
            var client = remote.Player!;
            var end = client.Submit(new(NetworkTurns.Advance, new([])));
            Until(() =>
            {
                second.AdvanceOne();
                end = client.Result(end.Correlation.Command)!;
                return end.Status.Terminal();
            });
            Assert.Equal(CommandStatus.Completed, end.Status);
            Assert.Null(guest.Output.RejectKind);
            for (int i = 0; i < 20; i++) { Pump(); }
            Assert.Equal(1, completions);
            Assert.Equal(gate == 3 ? 0 : 1, guest.Inbox.Received(107));
            Assert.False(remote.Stopped);
            Assert.Equal(gate != 3, client.ObserveSinglePlayer()!.CanAdvance);
            return;
        }
        if (rejectTransfer is { } kind)
        {
            var failing = kind == 16 ? guest.Output : host.Output;
            var owner = kind == 16 ? remote : local;
            bool scheduled = false, armed = false;
            Until(() =>
            {
                if (!armed && (kind is 14 or 16 ? scheduled : local.Transferring))
                {
                    armed = true;
                    if (kind == 0)
                    { failing.Held = true; }
                    else
                    {
                        failing.Immediate = true;
                        failing.RejectKind = kind;
                    }
                }
                if (kind == 0 && armed && host.Transport.InFlush)
                { tick += 60000; }
                foreach (var (runtime, turns) in new[] { (first, local), (second, remote) })
                {
                    turns.PumpClock();
                    if (owner.Stopped)
                    { return true; }
                    if (scheduled && (local.Transferring || remote.Transferring))
                    { continue; }
                    var view = turns.Player!.ObserveSinglePlayer()!;
                    if (view.CanAct)
                    {
                        if (turns == local && !scheduled)
                        {
                            Assert.True(local.ScheduleTransfer());
                            scheduled = true;
                            if (kind is 14 or 16)
                            { return false; }
                        }
                        Advance(runtime, turns, NetworkTurns.EndTurn);
                    }
                    else if (view.CanAdvance)
                    { Advance(runtime, turns, NetworkTurns.Advance); }
                }
                return false;
            });
            Assert.True(armed);
            Assert.Null(failing.RejectKind);
            Assert.False(owner.Transferring);
            Assert.False(host.Transport.InFlush || guest.Transport.InFlush);
            Assert.Contains("failed", owner.TransferMessage);
            Assert.False(second.World.Multiplayer.NetworkHost);
            return;
        }
        if (rejectRelink is { } resync)
        {
            host.Output.Immediate = true;
            host.Output.RejectKind = 37;
            void Install()
            {
                first.World.Events.Collection.Install(new([
                    new(new(){Trigger=EventTrigger.Turn,Turn=resync ? 999 : 1,
                        Actions=new(){ChangeMoney=true,JustOnce=true},
                        MoneyReceiverCiv=a.LocalCivilization,MoneyAmount=37},new(new string?[35]))
                ]));
                first.World.Events.Loaded = true;
            }
            if (!resync)
            { Install(); }
            int attempts = 0;
            Until(() =>
            {
                foreach (var (runtime, owner) in new[] { (first, local), (second, remote) })
                {
                    owner.PumpClock();
                    if (local.Stopped)
                    { return true; }
                    var view = owner.Player!.ObserveSinglePlayer()!;
                    Assert.True(view.Turn <= 3);
                    if (owner == local && local.CanResynchronize)
                    {
                        Assert.True(resync);
                        if (attempts == 0)
                        { Install(); }
                        else
                        {
                            Assert.Null(host.Output.RejectKind);
                            Assert.False(second.World.Events.Loaded);
                            Assert.Equal(simultaneous, local.ResynchronizationFailure != null);
                        }
                        Assert.Equal(simultaneous || attempts == 1, local.Resynchronize());
                        attempts++;
                        if (!simultaneous)
                        { return attempts == 2; }
                    }
                    if (view.CanAct)
                    { Advance(runtime, owner, NetworkTurns.EndTurn); }
                    else if (view.CanAdvance)
                    { Advance(runtime, owner, NetworkTurns.Advance); }
                    if (attempts == 2 && !local.ResynchronizationPending)
                    { return true; }
                }
                return false;
            });
            Assert.Null(host.Output.RejectKind);
            Assert.Equal(!resync, local.Stopped);
            if (resync)
            {
                Assert.Equal(2, attempts);
                Assert.Null(local.ResynchronizationFailure);
                Until(() => second.World.Events.Loaded);
                Assert.Equal(999, second.World.Events.Collection.At(0).Values.Turn);
            }
            else
            { Assert.True(first.World.Events.Collection.At(0).Values.Actions.Consumed); }
            return;
        }
        if (autoplay)
        {
            Assert.True(second.World.Multiplayer.Saved.AutoplayActive);
            var humans = first.World.Globals.HumanPlayers;
            foreach (var runtime in new[] { first, second })
            {
                var world = runtime.World;
                var units = world.Entities.Units;
                int guestSlot = Array.FindIndex(units.Scanned.ToArray(), u => u.Owner.Value == b.LocalCivilization);
                units.SetEnd(3);
                world.Globals.UnitEnd = 3;
                ref var original = ref units.Scanned[guestSlot];
                ref var secondSettler = ref units.Scanned[2];
                secondSettler = original;
                secondSettler.Token = runtime.Process.Tokens.AssignUnit();
                secondSettler.Previous = new((ushort)guestSlot);
                original.Next = new(2);
                world.UnitTotals[b.LocalCivilization]++;
                world.Civilizations[b.LocalCivilization].UnitsActive[0]++;
            }
            Until(() =>
            {
                foreach (var (runtime, owner) in new[] { (first, local), (second, remote) })
                {
                    owner.PumpClock();
                    Assert.False(owner.Stopped);
                    var view = owner.Player!.ObserveSinglePlayer()!;
                    if (view.Turn == 2 && runtime.World.Multiplayer.NetworkHost)
                    { owner.AutoplayEscape(); }
                    if (view.CanAct)
                    { Assert.True(view.Turn >= 2, $"Unexpected input for host={runtime.World.Multiplayer.NetworkHost}"); }
                    else if (view.CanAdvance)
                    { Advance(runtime, owner, NetworkTurns.Advance); }
                }
                return local.CanSave || remote.CanSave && !simultaneous;
            });
            Assert.True(lifts > 0);
            Assert.Equal(lifts, relocations);
            Assert.Equal(0, requests);
            Assert.Equal(3, first.World.Globals.Turn);
            Assert.False(first.World.Multiplayer.Saved.AutoplayActive);
            Assert.Equal(0, first.World.Multiplayer.Saved.AutoplayTurns);
            Assert.Equal(humans, first.World.Globals.HumanPlayers);
            Assert.Equal(humans, second.World.Globals.HumanPlayers);
            return;
        }
        int deliveries = 0;
        bool returning = rejectSignal is 140 or 143 or 162;
        var source = returning ? guest : host;
        var target = returning ? host : guest;
        if (rejectSignal.HasValue)
        {
            source.Output.Immediate = true;
            source.Output.RejectKind = rejectSignal;
            if (rejectSignal == 105)
            { source.Output.RejectActor = b.LocalCivilization; }
            target.Inbox.Dispatch += (_, packet) =>
            {
                if (packet.Header.Kind == rejectSignal &&
                    (rejectSignal != 105 || packet.Body[0] == b.LocalCivilization))
                { deliveries++; }
            };
        }
        var ended = new int[2];
        Until(() =>
        {
            int index = 0;
            foreach (var (runtime, owner) in new[] { (first, local), (second, remote) })
            {
                owner.PumpClock();
                Assert.False(owner.Stopped);
                var view = owner.Player!.ObserveSinglePlayer()!;
                if (view.CanAct && view.Turn < 3)
                {
                    Assert.Equal(++ended[index], view.Turn);
                    if (index == 1 && view.Turn == 1)
                    {
                        var unit = view.ActiveUnit!.Value;
                        var world = runtime.World;
                        var from = world.Entities.Units.At(unit.Slot).Position;
                        var tiles = Enumerable.Range(0, 8).Select(i => MovementRelocation.Destination(world, from, i)).ToArray();
                        int direction = Array.FindIndex(tiles, p => world.Map.Geometry.InBounds(p) &&
                            world.Map.TileAt(p).Terrain != Terrain.Ocean && !world.Map.Hut(p) && world.Map.UnitOwner(p) == null);
                        Assert.True(direction >= 0);
                        Advance(runtime, owner, PlayerMovementCommands.Move, new("unit", new CommandValue.Unit(unit)),
                            new("direction", new CommandValue.Integer(direction)));
                        Assert.True(guest.Output.DelayedStack);
                        Assert.Equal(1, requests);
                        Assert.Equal(1, acknowledgments);
                        Assert.Equal(tiles[direction], first.World.Entities.Units.At(unit.Slot).Position);
                        Assert.Equal(tiles[direction], second.World.Entities.Units.At(unit.Slot).Position);
                    }
                    Advance(runtime, owner, NetworkTurns.EndTurn);
                }
                else if (view.CanAdvance)
                { Advance(runtime, owner, NetworkTurns.Advance); }
                index++;
            }
            return first.World.Globals.Turn == 3 && local.CanSave && (!simultaneous || remote.CanSave);
        });
        Assert.Equal(new[] { 2, 2 }, ended);
        Assert.Equal(simultaneous ? 3 : 0, productionChecks);
        Assert.Equal(simultaneous ? 2 : 0, movementChecks);
        Assert.Equal(simultaneous ? new uint[] { 139, 141, 142 } : [22], signals.Order());
        Assert.Equal(simultaneous, aborted == 0);
        Assert.True(guest.Output.Blocks > 0);
        if (rejectSignal.HasValue)
        {
            Assert.Null(source.Output.RejectKind);
            Assert.Equal(rejectSignal is 139 or 140 or 141 or 142 ? 3 : 2, deliveries);
            return;
        }
        if (rejectPublication is { } publication)
        {
            host.Output.Immediate = true;
            bool clock = publication == 108;
            byte movement = first.Process.Rules.Definitions.Units[0].Movement;
            if (clock)
            { Assert.True(local.ProposeTimer(60)); }
            else
            { Assert.True(local.ProposeOptions(local.CurrentOptions with { DoubleMovement = true }, new BufferedHallStorage())); }
            Until(() => remote.Question != null);
            int count = guest.Inbox.Received(publication);
            host.Output.RejectKind = publication;
            Assert.True(remote.ReplyVote(remote.Question!, true));
            Until(() => { local.PumpClock(); return !local.Voting; });
            Assert.Null(host.Output.RejectKind);
            int marker = guest.Inbox.Received(121);
            Assert.True(host.Inbox.Header(1, 121));
            Until(() => guest.Inbox.Received(121) > marker);
            Assert.Equal(count + 1, guest.Inbox.Received(publication));
            Assert.Contains("approved", remote.VoteNotice);
            Assert.Equal(clock ? 60 : local.TimerSeconds, remote.TimerSeconds);
            Assert.Equal(!clock, remote.CurrentOptions.DoubleMovement);
            Assert.Equal(!clock, second.Process.Rules.DoubleMovementApplied);
            Assert.Equal(clock ? movement : 2 * movement, second.Process.Rules.Definitions.Units[0].Movement);
            Assert.False(local.Stopped || remote.Stopped);
            return;
        }
        if (rejectReply)
        {
            guest.Output.Immediate = true;
            foreach (bool timer in new[] { true, false })
            {
                uint reply = timer ? 86u : 87u;
                int previous = host.Inbox.Received(reply);
                Assert.True(timer ? local.ProposeTimer(60) :
                    local.ProposeOptions(local.CurrentOptions with { DoubleMovement = true }, new BufferedHallStorage()));
                Until(() => remote.Question != null);
                var pending = remote.Question!;
                guest.Output.RejectKind = reply;
                Assert.False(remote.ReplyVote(pending, false));
                Assert.Null(guest.Output.RejectKind);
                Assert.Same(pending, remote.Question);
                Assert.Contains("vote", remote.VoteNotice);
                guest.Output.Immediate = timer;
                guest.Output.Held = !timer;
                Assert.True(remote.ReplyVote(pending, true));
                Assert.Null(remote.Question);
                Assert.Null(remote.VoteNotice);
                Assert.False(remote.ReplyVote(pending, false));
                guest.Output.Held = false;
                Until(() =>
                {
                    local.PumpClock();
                    return !local.Voting && remote.VoteNotice != null &&
                        (timer ? remote.TimerSeconds == 60 : remote.CurrentOptions.DoubleMovement);
                });
                Assert.Equal(previous + 1, host.Inbox.Received(reply));
                Assert.Contains("approved", remote.VoteNotice);
            }
            return;
        }
        // A fragmented Units packet arrives on its own provider event, before
        // the priority option message can overtake it in the receive queue.
        byte standard = first.Process.Rules.Definitions.Units[0].Movement;
        foreach (bool enabled in new[] { true, false })
        {
            var settings = local.CurrentOptions with { DoubleMovement = enabled };
            Assert.True(local.ProposeOptions(settings, new BufferedHallStorage()));
            Until(() => remote.Question != null);
            Assert.True(remote.ReplyVote(remote.Question!, true));
            Until(() =>
            {
                local.PumpClock();
                return !local.Voting && remote.VoteNotice == "Multiplayer options approved.";
            });
            Assert.Equal(enabled, remote.CurrentOptions.DoubleMovement);
            Assert.Equal(enabled ? 2 * standard : standard, second.Process.Rules.Definitions.Units[0].Movement);
            Assert.Equal(enabled, second.Process.Rules.DoubleMovementApplied);
        }
        Assert.True(local.BeginTimerChange());
        Assert.False(local.SubmitTimer("-3"));
        Assert.True(first.World.PlayerPhaseActive);
        if (simultaneous)
        {
            Assert.True(local.SubmitTimer("60"));
            Until(() => remote.Question != null);
            Assert.True(remote.ReplyVote(remote.Question!, false));
            Until(() => { local.PumpClock(); return !local.Voting; });
        }
        else
        { local.CancelTimerChange(); }
        Assert.True(first.World.Multiplayer.Saved.AutoplayActive);
        Assert.Equal(3, first.World.Multiplayer.Saved.AutoplayTurns);
        Assert.False(first.World.PlayerPhaseActive);
        Assert.Equal(0, local.TimerSeconds);
        // Backpressure must retain exactly one pending delivery.
        guest.Output.Held = true;
        Assert.True(remote.Chat.Send([a.LocalCivilization], "held packet"));
        for (int i = 0; i < 20; i++) { Pump(); }
        Assert.Equal(0, local.Chat.Unread);
        guest.Output.Held = false;
        Until(() => local.Chat.Unread != 0);
        for (int i = 0; i < 20; i++) { Pump(); }
        Assert.Equal(1, local.Chat.Unread);
        Assert.Contains("held packet", local.Chat.History);

        // Cancellation is applied even on a failed transaction send. The
        // following difference must still converge without an acceptance.
        int left = a.LocalCivilization, right = b.LocalCivilization;
        DiplomaticRelations.Set(first.World, left, right, new() { Ceasefire = true, Peace = true, Alliance = true });
        local.Synchronize();
        Until(() => second.World.Civilizations[left].Treaties[right].Alliance);
        Assert.True(local.Parley.Invite(right));
        Until(() => remote.Parley.Stage == Meeting.Invited);
        remote.Parley.Answer(true);
        Until(() => local.Parley.Stage == Meeting.Accepted);
        local.Parley.Compose();
        int transactions = guest.Inbox.Received(130);
        host.Output.RejectKind = 130;
        Assert.False(local.Parley.Offer(OfferMode.Treaty, new(OfferKind.Treaty, 3)));
        Assert.Null(host.Output.RejectKind);
        Assert.False(first.World.Civilizations[left].Treaties[right].Alliance);
        Until(() => !second.World.Civilizations[left].Treaties[right].Alliance);
        Assert.Equal(transactions, guest.Inbox.Received(130));
        Assert.True(second.World.Civilizations[right].Treaties[left].Peace);
        Assert.True(local.Parley.Offer(OfferMode.Treaty, new(OfferKind.Treaty, 3)));
        Until(() => remote.Parley.Notice == "Treaty cancelled.");
        for (int i = 0; i < 20; i++) { Pump(); }
        Assert.Equal(Meeting.Compose, local.Parley.Stage);
        Assert.Equal(Meeting.AwaitOffer, remote.Parley.Stage);
        foreach (var state in new[] { first.World, second.World })
        {
            Assert.False(state.Civilizations[left].Treaties[right].Peace);
            Assert.True(state.Civilizations[right].Treaties[left].Ceasefire);
        }
        int gold = local.Parley.Balance;
        host.Output.RejectKind = 130;
        Assert.False(local.Parley.Offer(OfferMode.Gold, new(OfferKind.Gold, 1)));
        Assert.Equal(Meeting.AwaitResponse, local.Parley.Stage);
        Assert.NotNull(local.Parley.Notice);
        local.Parley.Close();
        Until(() => !remote.Parley.Active);
        Assert.Equal(gold, local.Parley.Balance);

        // A fatal writable event after five accepted bytes must never publish the body.
        guest.Output.BreakAfterPrefix = true;
        Assert.True(remote.Chat.Send([a.LocalCivilization], "incomplete"));
        Until(() =>
        {
            remote.PumpClock();
            return remote.Stopped;
        });
        host.Transport.Disconnect(1);
        local.PumpClock();
        Assert.Equal("Lee", local.LostPlayer);
        Assert.False(first.World.Globals.HumanPlayers.Contains(b.LocalCivilization));
        Assert.Equal(1, local.Chat.Unread);
        Assert.DoesNotContain("incomplete", local.Chat.History);
    }
}
