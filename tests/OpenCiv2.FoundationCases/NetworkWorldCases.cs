using OpenCiv2.Formats;
using OpenCiv2.IO;
using OpenCiv2.Network;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // N02 §§5–7, Appendix C. Local F06 projection and independent receiver, no shared state.
    private static void NetworkWorldImages()
    {
        using var source = new SessionRuntime(new(), new(905));
        using var target = new SessionRuntime(new(), new(906));
        var world = source.World;
        world.Map.Allocate(new(8, 6));
        target.World.Map.Allocate(new(8, 6));
        world.Map.CoarseGrid(0).Fill(41);
        world.Map.CoarseGrid(1).Fill(42);
        for (int civ = 1; civ < 8; civ++)
        {
            world.Map.RememberedLayer(civ).Fill(StateConversion.DecodeMapFeatures((byte)(civ + 10)));
        }
        world.Globals.Turn = 123;
        world.Multiplayer.Saved.TurnTimeLimit = 42;
        world.PowerHistory[149][7] = 89;
        var host = new NetworkWorldImage(world.Map.Geometry, true);
        var guest = new NetworkWorldImage(target.World.Map.Geometry, false);
        var events = new byte[50000];
        events[^1] = 72;
        host.Capture(source, events);
        guest.Data[1].Backing[2] = 14;
        guest.Data[1].Backing[10] = 17;
        var join = Messages.DecodeArguments(host.Packet(ImageKind.Join));
        Equal(9u, join.Header.Kind);
        var result = guest.ReceiveShared(join, 0);
        Equal(7, result.Applied);
        Equal((byte)14, guest.Data[1].Backing[2]);
        Equal((byte)17, guest.Data[1].Backing[10]);
        Equal((byte)123, guest.Data[1].Backing[16]);
        Equal((byte)72, guest.Data[23].Backing[^1]);
        Equal(42, ClassicRecords.DecodeMultiplayerRecord(guest.Data[11].Backing).TurnTimeLimit);
        Equal((byte)0, guest.Data[8].Backing[^1]);
        var full = Messages.DecodeArguments(host.Packet(ImageKind.Full));
        Equal(7u, full.Header.Kind);
        guest = guest.ReceiveMap(Messages.DecodeArguments(host.Packet(ImageKind.MapHeader)), target);
        Equal(24, guest.ReceiveShared(full, 1, target).Applied);
        Equal((short)123, target.World.Globals.Turn);
        Equal((byte)89, target.World.PowerHistory[149][7]);
        Equal((byte?)42, target.World.Map.CoarseGrid(1)[0]);
        Equal((byte)89, guest.Data[8].Backing[^1]);
        Equal((byte)41, guest.Data[13].Backing[0]);
        Equal((byte)42, guest.Data[14].Backing[0]);
        Equal((byte)17, guest.Data[21].Backing[0]);
        world.Globals.Turn++;
        host.Capture(source, events);
        var delta = Messages.DecodeArguments(host.Packet(ImageKind.Delta));
        Equal(8u, delta.Header.Kind);
        Equal(1, guest.ReceiveShared(delta, 0, target).Applied);
        Equal((short)124, target.World.Globals.Turn);
        Equal((byte)124, guest.Data[1].Backing[16]);
    }

    // N02 §7. Mirror advancement is independent of transport success and local identities.
    private static void NetworkDifferences()
    {
        var source = new NetworkWorldImage(new(8, 6), true);
        var target = new NetworkWorldImage(new(8, 6), false);
        var packets = new List<byte[]>();
        int Send(int flags = 0, uint limit = 0) => source.Changes.Send(2, false, true, flags, limit,
            () => 0, packets.Add, _ => { });
        source.Data[1].Backing[2] = 71;
        source.Data[1].Backing[26] = 3;
        Equal(0, Send());
        source.Data[1].Backing[16] = 10;
        source.Data[5].Backing.AsSpan(0, 32).Fill(0x33);
        source.Data[6].Backing[0] = 9;
        source.Data[11].Backing[0] = 8;
        source.Data[22].Backing[1] = 12;
        source.Changes.RetainedArguments.Fill(0xda);
        Equal(4, Send(8, 1));
        Equal(44, Send());
        Equal(0, Send());
        Equal(2, packets.Count);
        var reader = Differences.Open(Messages.Decode(packets[1]), out int records);
        Equal(4, records);
        var encoded = Differences.ReadRecord(ref reader, out int section, out int offset, out bool compressed, out uint size);
        Equal(5, section);
        Equal(0, offset);
        Equal(true, compressed);
        Equal(32u, size);
        Equal(true, encoded.Length < size);
        var first = Messages.Decode(packets[0]);
        Throws<DecodeException>(() =>
        {
            var truncated = Differences.Open(first with { Body = new(first.Body.ToArray()[..^1]) }, out _);
            Differences.ReadRecord(ref truncated, out _, out _, out _, out _);
        });
        target.Data[1].Backing[2] = 22;
        target.Data[1].Backing[26] = 5;
        List<int> trace = [];
        foreach (var packet in packets)
        {
            var decoded = Messages.Decode(packet);
            Equal(92u, decoded.Header.Kind);
            Equal((byte)0xda, packet[40]);
            target.Changes.Receive(decoded, true, () => 1, trace.Add, () => trace.Add(24), () => trace.Add(25));
        }
        Equal(true, trace.SequenceEqual([1, 5, 6, 11, 22, 24, 5, 25]));
        Equal((byte)22, target.Data[1].Backing[2]);
        Equal((byte)5, target.Data[1].Backing[26]);
        Equal((byte)10, target.Data[1].Backing[16]);
        Equal((byte)0, target.Data[5].Backing[0]);
        Equal((byte)0, target.Data[5].Backing[22]);
        Equal((byte)0x33, target.Data[5].Backing[8]);
        Equal((byte)0x33, target.Mirror.Bytes[target.Data[5].Descriptor.MirrorOffset]);
        Equal((byte)12, target.Data[22].Backing[1]);
        source.Data[2].Backing[12] = 5;
        Equal(4, Send(16));
        Equal(4, Send());
        Equal(0, Send());
        packets.Clear();
        new Random(43).NextBytes(source.Data[5].Backing);
        Equal(true, Send() > 60000);
        Equal(true, packets.Count > 60);
        foreach (var packet in packets)
        {
            Equal(true, packet.Length <= 1040);
            target.Changes.Receive(Messages.Decode(packet), false, () => 0, _ => { }, () => { }, () => { });
        }
        BytesEqual(source.Data[5].Backing, target.Data[5].Backing);
    }
}
