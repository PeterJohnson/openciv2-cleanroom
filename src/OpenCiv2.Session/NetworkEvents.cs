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

    public static void Receive(EventState state, ReadOnlySpan<byte> pool, Message message)
    {
        var args = Messages.DecodeArguments(Messages.Encode(message)).Arguments;
        int count = args[1];
        int cursor = Start(count);
        if (args[0] == 0)
        { state.Loaded = false; return; }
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
    }
}
