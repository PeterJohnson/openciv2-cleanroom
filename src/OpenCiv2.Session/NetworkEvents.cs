using System.Buffers.Binary;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

/// <summary>F02 452-byte list nodes, F06 §8 and Appendix C compact strings.
/// References are opaque, never native pointers. Use one-based pool offsets on
/// output. Input uses the compact allocation order and presence, independent
/// of the sending process's address space.</summary>
internal static class NetworkEvents
{
    private const int Node = 452, Record = 444, Size = 50000;
    private static readonly int[] fields = [8,16,20,32,
        .. Enumerable.Range(0,20).Select(i=>56+i*4),
        0x88,0x90,0xc4,0xcc,0xd4,0xdc,0x13c,0x140,0x148,0x174,0x184];

    private static int Capacity(int field, int length) => Math.Max(length + 1, field switch
    {
        0 or 25 or 29 or 32 => 15,
        >= 4 and < 24 or 34 => 1,
        _ => 24
    });
    private static int Start(int count)
    {
        if (count < 0 || count > Size / Node)
        { throw new InvalidDataException("Invalid network event count."); }
        return count * Node;
    }
    public static void Capture(EventState state, Span<byte> pool)
    {
        pool.Clear();
        if (!state.Loaded)
        { return; }
        int count = state.Collection.Count;
        int cursor = Start(count);
        for (int i = 0; i < count; i++)
        {
            var entry = state.Collection.At(i);
            var node = pool.Slice(i * Node, Node);
            ClassicRecords.Encode(StateConversion.ToStored(entry)).CopyTo(node);
            if (i + 1 < count)
            { BinaryPrimitives.WriteInt32LittleEndian(node[Record..], (i + 1) * Node + 1); }
            if (i > 0)
            { BinaryPrimitives.WriteInt32LittleEndian(node[(Record + 4)..], (i - 1) * Node + 1); }
            for (int j = 0; j < fields.Length; j++)
            {
                var value = entry.Strings[j];
                if (!value.Present)
                { continue; }
                var bytes = ClassicText.EncodeField(value.Value);
                int length = Capacity(j, bytes.Length);
                if (length > Size - cursor || bytes.AsSpan().Contains((byte)0))
                { throw new InvalidDataException("Scenario text cannot fit the network event pool."); }
                BinaryPrimitives.WriteInt32LittleEndian(node[fields[j]..], cursor + 1);
                bytes.CopyTo(pool[cursor..]);
                cursor += length;
            }
        }
    }

    internal static byte[]? ReadPool(ArgumentMessage message)
    {
        var raw = message.Payload.ToArray();
        const int extent = Size + Sections.PrefixSize;
        if (!Compression.ExpandSharedImage(ref raw, 1, true, extent).Complete || raw.Length != extent)
        { return null; }
        var descriptor = Sections.DecodeDescriptor(raw.AsSpan(0, Sections.PrefixSize));
        return descriptor is { Id: 23, Size: Size } ? raw[Sections.PrefixSize..] : null;
    }

    // F06 §8 and S02 compact strings in field order. Compare presence and
    // content through the NUL, never sender addresses, list links or unused
    // allocation bytes. The locally captured pool supplies all bounds.
    private static bool SameDefinitions(ReadOnlySpan<byte> expected, ReadOnlySpan<byte> received, int count)
    {
        int cursor = Start(count);
        for (int i = 0; i < count; i++)
        {
            var local = expected.Slice(i * Node, Record);
            var remote = received.Slice(i * Node, Record);
            int start = 0;
            for (int j = 0; j < fields.Length; j++)
            {
                int field = fields[j];
                if (!local[start..field].SequenceEqual(remote[start..field]))
                { return false; }
                start = field + sizeof(int);
                bool present = BinaryPrimitives.ReadInt32LittleEndian(local[field..]) != 0;
                if (present != (BinaryPrimitives.ReadInt32LittleEndian(remote[field..]) != 0))
                { return false; }
                if (!present)
                { continue; }
                int length = expected[cursor..].IndexOf((byte)0);
                if (!expected.Slice(cursor, length + 1).SequenceEqual(received.Slice(cursor, length + 1)))
                { return false; }
                cursor += Capacity(j, length);
            }
            if (!local[start..].SequenceEqual(remote[start..]))
            { return false; }
        }
        return true;
    }

    // Simultaneous actions on different records can cross in flight. An
    // untouched selector pair is stale only if this very entry had that
    // wildcard pair when installed. Never infer a wildcard from a peer.
    internal sealed class Bindings
    {
        private readonly Dictionary<Event, (int Who, int Whom)> original = new();

        public void Remember(EventState state)
        {
            original.Clear();
            for (int i = 0; i < state.Collection.Count; i++)
            {
                var entry = state.Collection.At(i);
                if (entry.Values.WhoCiv == -2 || entry.Values.WhomCiv == -2)
                { original.Add(entry, (entry.Values.WhoCiv, entry.Values.WhomCiv)); }
            }
        }

        public bool Unbound(Event entry, int who, int whom) =>
            original.TryGetValue(entry, out var pair) && pair == (who, whom);
    }

    // Compare the complete event definitions before changing anything. Keep
    // local identities, active continuations and all previously consumed bits.
    internal static bool TryMergeReactive(EventState state, byte[] received, Bindings bindings)
    {
        byte[] expected = new byte[Size];
        Capture(state, expected);
        var updates = new List<(int Index, int Who, int Whom, bool Consumed)>();
        uint mask = StateConversion.EncodeEventActions(new() { Consumed = true });
        for (int i = 0; i < state.Collection.Count; i++)
        {
            var local = state.Collection.At(i).Values;
            if (local.Trigger is not (EventTrigger.CityTaken or EventTrigger.UnitKilled or
                EventTrigger.Negotiation or EventTrigger.DenyNegotiation or EventTrigger.NoSchism))
            { continue; }
            int offset = i * Node;
            var record = ClassicRecords.DecodeEventRecord(received.AsSpan(offset, Record));
            bool bind = local.Trigger is EventTrigger.CityTaken or EventTrigger.UnitKilled;
            int who = bind && local.WhoCiv == -2 && (uint)record.WhoCiv < 8 ? record.WhoCiv : local.WhoCiv;
            int whom = bind && local.WhomCiv == -2 && (uint)record.WhomCiv < 8 ? record.WhomCiv : local.WhomCiv;
            bool consumed = local.Actions.JustOnce && (record.Actions & mask) != 0;
            if (bind && !consumed && bindings.Unbound(state.Collection.At(i), record.WhoCiv, record.WhomCiv))
            { record = record with { WhoCiv = local.WhoCiv, WhomCiv = local.WhomCiv }; }
            if (bind && (consumed || who != local.WhoCiv || whom != local.WhomCiv) && (who == -2 || whom == -2))
            { return false; }
            updates.Add((i, who, whom, consumed));
            // Normalize only allowed S02 transitions. The following byte
            // comparison includes every other operand and string.
            var normalized = record with
            {
                Actions = local.Actions.JustOnce ? (record.Actions & ~mask) | (StateConversion.EncodeEventActions(local.Actions) & mask) : record.Actions,
                WhoCiv = record.WhoCiv == who ? local.WhoCiv : record.WhoCiv,
                WhomCiv = record.WhomCiv == whom ? local.WhomCiv : record.WhomCiv
            };
            ClassicRecords.Encode(normalized).CopyTo(received, offset);
        }
        if (!SameDefinitions(expected, received, state.Collection.Count))
        { return false; }
        foreach (var update in updates)
        {
            var entry = state.Collection.At(update.Index);
            entry.Values.WhoCiv = update.Who;
            entry.Values.WhomCiv = update.Whom;
            entry.Values.Actions.Consumed |= update.Consumed;
        }
        return true;
    }

    public static void Receive(EventState state, ReadOnlySpan<byte> pool, Message message, Bindings? standalone = null)
    {
        var args = Messages.DecodeArguments(Messages.Encode(message)).Arguments;
        int count = args[1];
        int cursor = Start(count);
        if (args[0] == 0)
        { state.Loaded = false; return; }
        if (standalone != null && state.Loaded && state.Collection.Count == count && TryMergeReactive(state, pool.ToArray(), standalone))
        { return; }
        var entries = new EventInput[count];
        for (int i = 0; i < count; i++)
        {
            var record = ClassicRecords.DecodeEventRecord(pool.Slice(i * Node, Record));
            var markers = ClassicFiles.EventMarkers(record);
            var strings = new string?[fields.Length];
            for (int j = 0; j < fields.Length; j++)
            {
                if (markers[j] == 0)
                { continue; }
                int length = pool[cursor..].IndexOf((byte)0);
                if (length < 0 || Capacity(j, length) > Size - cursor)
                { throw new InvalidDataException("Network scenario string exceeds the event pool."); }
                strings[j] = ClassicText.DecodeField(pool.Slice(cursor, length));
                cursor += Capacity(j, length);
            }
            entries[i] = new(StateConversion.ToLive(record), new(strings));
        }
        state.Collection.Install(new(entries));
        state.Loaded = true;
        standalone?.Remember(state);
    }
}
