using System.Buffers.Binary;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.IO;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

/// <summary>N02 §§5–7 and Appendix C. Session-owned classic bytes, separate from the diff mirror.
/// The live event pool is caller-supplied. Never substitute a serialized save or native runtime snapshot.</summary>
public sealed partial class NetworkWorldImage
{
    public StateSections Data { get; } = new();
    public StateMirror Mirror { get; } = new();

    // Use the F06 owner for N02 section 22 as well. A received map can
    // replace the allocation while the world lifetime stays the same.
    internal static MapCompatibility TileBytes(SessionRuntime runtime, MapCompatibility? initial = null)
    {
        var world = runtime.World;
        var records = RecordCompatibility.Find(world.Lifetime);
        if (records == null)
        {
            records = new(world.Lifetime);
            records.Attach(world.Lifetime);
        }
        if (records.Map?.BelongsTo(world.Map) != true)
        { records.Map = initial?.BelongsTo(world.Map) == true ? initial : new(world.Map); }
        return records.Map;
    }

    public Differences Changes { get; }

    public int SendTurnChanges(int players, bool priority, Action<byte[]> send)
    {
        // N02 full images omit unscanned records. A reused original process can
        // still hold an earlier game's bytes there. Only the host (full scan)
        // publishes the complete newly exposed range, including zero words.
        if (players > 1 && Mirror.ScanEnd != 0 && Mirror.ScanEnd == Mirror.Bytes.Length)
        {
            IncludeGrowth(5, 0x2e, 32);
            IncludeGrowth(6, 0x30, 88);
        }
        return Changes.Send(players, false, priority, 2, 0, () => 0, send, _ => { });

        void IncludeGrowth(int id, int bound, int stride)
        {
            int previous = BinaryPrimitives.ReadUInt16LittleEndian(Mirror.Bytes.AsSpan(Data[1].Descriptor.MirrorOffset + bound));
            int current = BinaryPrimitives.ReadUInt16LittleEndian(Data[1].Backing.AsSpan(bound));
            if (current <= previous)
            { return; }
            var section = Data[id];
            var live = section.Backing.AsSpan(previous * stride, (current - previous) * stride);
            var prior = Mirror.Bytes.AsSpan(section.Descriptor.MirrorOffset + previous * stride, live.Length);
            for (int i = 0; i < live.Length; i += 4)
            { prior[i] = unchecked((byte)~live[i]); }
        }
    }

    // N02 §7. An invalidated host scan starts at zero and visits every
    // mirrored word. Section 1 bytes 22..29 are protected, so the aligned
    // word at 24 is never emitted. A normal partial scan cannot start play.
    private int initialBytes;
    public bool InitialScanComplete => initialBytes == Mirror.Bytes.Length;

    private void TrackInitialScan(int id, int offset, int length)
    {
        int start = Data[id].Descriptor.MirrorOffset + offset;
        if (start > initialBytes)
        { return; }
        initialBytes = Math.Max(initialBytes, start + length);
        if (initialBytes == Data[1].Descriptor.MirrorOffset + 24)
        { initialBytes += 4; }
    }

    public void ReceiveDifferences(SessionRuntime runtime, Message packet, Action refreshCities, bool initial = false)
    {
        var world = runtime.World;
        // Difference processing protects the live local option and actor bytes. The
        // previous wire image can predate a settings edit or a local turn transition.
        ClassicRecords.Encode(StateConversion.ToStored(world.Globals)).CopyTo(Data[1].Backing, 0);
        Changes.Receive(packet, world.Multiplayer.NetworkHost, () => world.Globals.UnitEnd,
            id => Publish(runtime, id), refreshCities, () => world.Multiplayer.ResumeCiv = world.Globals.SavedCurrentCiv,
            initial ? TrackInitialScan : null);
        // Removing the last record can change only the global scan bound.
        // Keep unscanned wire bytes intact for the next delta on slot reuse.
        if (world.Entities.Units.End != world.Globals.UnitEnd)
        { Publish(runtime, 5); }
        if (world.Entities.Cities.End != world.Globals.CityEnd)
        { Publish(runtime, 6); }
    }

    public NetworkWorldImage(Geometry geometry, bool host)
    {
        var sizes = Sections.ClassicSizes(geometry);
        for (int id = 0; id < Sections.Count; id++)
        {
            Data[id].Descriptor = new(sizes[id]);
            Data[id].Backing = new byte[(sizes[id] + 3) & ~3];
        }
        Changes = new(Data, Mirror);
        Data[0].Backing[0] = 0x2c;
        Sections.Register(Data);
        Sections.AllocateMirror(Mirror, Data, host);
    }

    private bool Store(int id, ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length > Data[id].Descriptor.Size)
        {
            throw new InvalidOperationException("Network section exceeds registered extent");
        }
        if (id == 6)
        {
            for (int offset = 0; offset < bytes.Length; offset += 88)
            {
                StoreCity(bytes.Slice(offset, 88), Data[id].Backing.AsSpan(offset, 88));
            }
        }
        else
        { bytes.CopyTo(Data[id].Backing); }
        return true;
    }

    // F06 city text is a fixed 16-byte field. A peer may change just
    // the terminator. Recapturing the decoded string must not publish
    // an N02 difference for the bytes beyond it (M6 323).
    private static void StoreCity(ReadOnlySpan<byte> record, Span<byte> previous)
    {
        uint token = BinaryPrimitives.ReadUInt32LittleEndian(record[84..]);
        int end = record[32..48].IndexOf((byte)0);
        if (token != 0 && token == BinaryPrimitives.ReadUInt32LittleEndian(previous[84..]) &&
            end >= 0 && record.Slice(32, end + 1).SequenceEqual(previous.Slice(32, end + 1)))
        {
            record[..32].CopyTo(previous);
            record[48..].CopyTo(previous[48..]);
        }
        else
        { record.CopyTo(previous); }
    }

    public void CaptureJoin(SessionRuntime runtime, ReadOnlySpan<byte> eventPool, RecordCompatibility? imported = null)
    {
        if (eventPool.Length != Data[23].Descriptor.Size)
        {
            throw new ArgumentException("Expected the complete locked event pool", nameof(eventPool));
        }
        var world = runtime.World;
        int field = 0;
        ClassicLive.WritePersistentItems(bytes => Store(++field, bytes), world.Globals, world.Names, world.Civilizations, imported);
        var leaders = runtime.Process.Rules.Leaders;
        for (int i = 0; i < leaders.Length; i++)
        {
            var bytes = ClassicRecords.Encode(StateConversion.ToStored(leaders[i]));
            var destination = Data[7].Backing.AsSpan(48 * i, 48);
            Rules?.ProjectLeader(i, bytes, destination);
            bytes.CopyTo(destination);
        }
        Store(9, ClassicRecords.Encode(StateConversion.ToStored(world.Scenario)));
        var multiplayer = StateConversion.ToStored(world.Multiplayer.Saved);
        if (imported?.Multiplayer is { } previous)
        {
            multiplayer = StateConversion.PreserveOpaque(multiplayer, previous);
        }
        Store(11, ClassicRecords.Encode(multiplayer));
        Store(23, eventPool);
    }

    public void Capture(SessionRuntime runtime, ReadOnlySpan<byte> eventPool,
        RecordCompatibility? imported = null, MapCompatibility? map = null)
    {
        var world = runtime.World;
        if (world.Map.Geometry.Area != Data[15].Descriptor.Size ||
            world.Globals.UnitEnd != world.Entities.Units.End || world.Globals.CityEnd != world.Entities.Cities.End)
        {
            throw new InvalidOperationException("Map or entity scan bounds disagree with the registered world");
        }
        CaptureJoin(runtime, eventPool, imported);
        map ??= RecordCompatibility.Find(world.Lifetime)?.Map;
        int[] mapIds = [12, 15, 16, 17, 18, 19, 20, 21, 22, 13, 14, 4];
        int part = 0;
        bool MapItem(ReadOnlySpan<byte> bytes) => Store(mapIds[part++], bytes);
        ClassicLive.WriteMapItems(MapItem, MapStream.Embedded, world.Map, default, map);
        ClassicLive.WriteMapSummaryItems(MapItem, world.Map, map);
        int entity = world.Entities.Units.End == 0 ? 6 : 5;
        ClassicLive.WriteEntityItems(bytes => Store(entity++, bytes), world.Entities, imported);
        for (int sample = 0; sample < OpenCiv2.Core.State.GameState.PowerHistorySamples; sample++)
        {
            for (int civilization = 0; civilization < 8; civilization++)
            {
                Data[8].Backing[sample * 8 + civilization] = world.PowerHistory[sample][civilization];
            }
        }
        Store(10, ClassicRecords.Encode(StateConversion.ToStored(world.Eliminations)));
    }

    private byte[] Raw(ImageKind kind)
    {
        var globals = ClassicRecords.DecodeStoredGlobals(Data[1].Backing.AsSpan(0, 330));
        return Sections.BuildRawImage(Data, kind, globals.UnitEnd, globals.CityEnd);
    }

    public byte[] Packet(ImageKind kind) => EncodePacket(kind, Raw(kind));

    // N05 tests the rounded frame, including its 12-byte header, on receipt.
    private const int Capacity = ((50000 - 12) & ~63) - 12;

    // Section 23 is the last record of both images and is never mirrored.
    // Keep the entire pool in one record, including unused space. Before
    // the first Full receipt the receiver uses the byte codec for kind 8.
    private int EventOffset(byte[] raw) => raw.Length - Sections.PrefixSize - Data[23].Descriptor.Size;

    public byte[][] JoinPackets()
    {
        var raw = Raw(ImageKind.Join);
        var combined = EncodePacket(ImageKind.Join, raw);
        if (combined.Length <= Capacity)
        { return [combined]; }
        int offset = EventOffset(raw);
        var pool = EncodePacket(ImageKind.Delta, raw[offset..]);
        var profile = EncodePacket(ImageKind.Join, raw[..offset]);
        return pool.Length <= Capacity && profile.Length <= Capacity ? [pool, profile] : [];
    }

    // Section 23 has no ordinary difference records. A full receipt selects
    // the word decoder even if earlier receipt counts were cleared this turn.
    internal bool SendEventPool(MessageInbox inbox, byte[] pool)
    {
        var section = Data[23];
        var descriptor = section.Descriptor;
        if (pool.Length != descriptor.Size)
        { throw new ArgumentException("Expected the complete event pool.", nameof(pool)); }
        byte[] raw = [.. Sections.EncodeDescriptor(descriptor), .. pool];
        var packet = EncodePacket(ImageKind.Full, raw);
        if (packet.Length > Capacity || !inbox.Send(255, packet))
        { return false; }
        Store(23, pool);
        section.Descriptor = descriptor with { Checksum = Sections.Checksum(pool, pool.Length) };
        return true;
    }

    // For oversized worlds send the non-spatial image and then every map
    // word as N02 differences. Dense rosters can also require a second
    // reduction. Never send unused entity slots or disturb the live scan.
    public bool SendFull(MessageInbox inbox, ushort destination)
    {
        var raw = Raw(ImageKind.Full);
        var packet = EncodePacket(ImageKind.Full, raw);
        if (packet.Length <= Capacity)
        { return inbox.Send(destination, packet); }

        var baseline = new StateMirror();
        Sections.AllocateMirror(baseline, Data, true);
        using var reduced = new MemoryStream();
        for (int pass = 0; pass < 2; pass++)
        {
            reduced.SetLength(0);
            for (int offset = 0; offset < raw.Length;)
            {
                var descriptor = Sections.DecodeDescriptor(raw.AsSpan(offset, Sections.PrefixSize));
                int length = Sections.PrefixSize + descriptor.Size;
                bool map = descriptor.Id is >= 15 and <= 22;
                bool entities = pass == 1 && descriptor.Id is 5 or 6;
                if (!map && !entities)
                { reduced.Write(raw, offset, length); }
                else if (pass == 0 || entities)
                {
                    // Invert only the transmitted extent. A trimmed descriptor
                    // still carries the registered full-size PaddedSize.
                    int end = descriptor.MirrorOffset + ((descriptor.Size + 3) & ~3);
                    for (int i = descriptor.MirrorOffset; i < end; i++)
                    { baseline.Bytes[i] ^= 0xff; }
                }
                offset += length;
            }
            packet = EncodePacket(ImageKind.Full, reduced.ToArray());
            if (packet.Length <= Capacity)
            { break; }
        }
        byte[]? pool = null;
        if (packet.Length > Capacity)
        {
            // Both full records use the word codec. All sizes must fit
            // before queuing the first frame of a split publication.
            int offset = EventOffset(raw);
            pool = EncodePacket(ImageKind.Full, raw[offset..]);
            reduced.SetLength(reduced.Length - (raw.Length - offset));
            packet = EncodePacket(ImageKind.Full, reduced.ToArray());
            if (packet.Length > Capacity || pool.Length > Capacity)
            { return false; }
        }
        if (!inbox.Send(destination, packet) || pool != null && !inbox.Send(destination, pool))
        { return false; }

        bool accepted = true;
        new Differences(Data, baseline).Send(1, true, false, 0, 0, () => 0,
            bytes => accepted = accepted && inbox.Send(destination, bytes), _ => { });
        return accepted;
    }

    private static byte[] EncodePacket(ImageKind kind, byte[] bytes)
    {
        CodecResult result;
        if (kind == ImageKind.Full)
        {
            // N02 §6 retains the encoded prefix in the original allocation on failure.
            int length = 0;
            var raw = bytes;
            bytes = raw.ToArray();
            result = Compression.EncodeRuns(RunCode.Word, raw, bytes, ref length);
            if (result.Complete)
            {
                Array.Resize(ref bytes, length);
            }
            else if (result.Stop == CodecStop.OutputCapacity)
            {
                result = result with { Stop = CodecStop.NoGain };
            }
        }
        else
        {
            result = Compression.CompressByteImage(ref bytes);
        }
        if (result.Stop is not (CodecStop.Complete or CodecStop.NoGain))
        {
            throw new InvalidOperationException($"Image compression failed: {result.Stop}");
        }
        uint type = kind switch
        {
            ImageKind.Full => 7,
            ImageKind.Delta => 8,
            ImageKind.Join => 9,
            ImageKind.MapHeader => 10,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        return Messages.EncodeArguments(type, [result.Complete ? 1 : 0, 0, 0, 0, 0, 0], bytes, 0);
    }

    public ImageApplyResult ReceiveShared(ArgumentMessage message, uint fullReceiptCount,
        SessionRuntime? receiver = null) => ReceiveShared(message, fullReceiptCount, receiver, out _);

    internal ImageApplyResult ReceiveShared(ArgumentMessage message, uint fullReceiptCount,
        SessionRuntime? receiver, out bool standalonePool)
    {
        standalonePool = false;
        if (message.Header.Kind is not (7 or 8 or 9))
        {
            throw new ArgumentException("Expected shared state image", nameof(message));
        }
        var bytes = message.Payload.ToArray();
        var result = Compression.ExpandSharedImage(ref bytes, fullReceiptCount, message.Arguments[0] != 0);
        if (!result.Complete && fullReceiptCount != 0)
        {
            return new(ImageApplyStop.InvalidSize);
        }
        var game = Data[1].Backing;
        if (receiver != null)
        {
            var local = StateConversion.ToStored(receiver.World.Globals);
            BinaryPrimitives.WriteUInt32LittleEndian(game.AsSpan(2), local.GameOptions);
            BinaryPrimitives.WriteUInt16LittleEndian(game.AsSpan(10), local.MessageOptions);
        }
        uint options = BinaryPrimitives.ReadUInt32LittleEndian(game.AsSpan(2));
        ushort messages = BinaryPrimitives.ReadUInt16LittleEndian(game.AsSpan(10));
        var applied = Sections.ApplyRawImage(Data, bytes);
        if (applied.Stop == ImageApplyStop.Complete)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(game.AsSpan(10), messages);
            BinaryPrimitives.WriteUInt32LittleEndian(game.AsSpan(2), options);
        }
        if (receiver != null)
        {
            // Only publish sections in the accepted prefix. Do not replay a local command.
            int offset = 0;
            for (int i = 0; i < applied.Applied; i++)
            {
                var block = Sections.DecodeDescriptor(bytes.AsSpan(offset, Sections.PrefixSize));
                standalonePool = applied.Applied == 1 && block.Id == 23 && block.Size == Data[23].Descriptor.Size;
                Publish(receiver, block.Id);
                offset += Sections.PrefixSize + block.Size;
            }
        }
        return applied;
    }
}
