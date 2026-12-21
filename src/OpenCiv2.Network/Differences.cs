using System.Buffers.Binary;
using OpenCiv2.IO;

namespace OpenCiv2.Network;

/// <summary>N02 §7 and Appendix C. Persistent scan position and retained raw envelope fields.</summary>
public sealed class Differences(StateSections data, StateMirror mirror)
{
    private readonly byte[] packet = new byte[1040];
    public Span<byte> RetainedArguments => packet.AsSpan(20, 24);
    public int SentScans { get; private set; }

    private static void CopyLocal(ReadOnlySpan<byte> from, Span<byte> to)
    {
        from.Slice(2, 4).CopyTo(to[2..]);
        from.Slice(10, 2).CopyTo(to[10..]);
        from.Slice(22, 8).CopyTo(to[22..]);
    }

    public int Send(int players, bool force, bool priority, int flags, uint limit,
        Func<uint> clock, Action<byte[]> send, Action<int> flush)
    {
        if ((!force && players == 1) || mirror.ScanEnd == 0)
        {
            return 0;
        }
        int start = mirror.Scan;
        SentScans++;
        if ((flags & 1) != 0)
        {
            Sections.InvalidateMirror(mirror, data);
        }
        uint deadline = (flags & 4) != 0 ? unchecked(clock() + limit) : 0;
        uint remaining = (flags & 12) == 8 ? limit : 0;
        int count = 0, position = 44, changed = 0;
        void Submit()
        {
            Messages.InitializeHeader(packet, priority ? 92u : 21u, (uint)position);
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(16), count);
            send(packet[..position]);
            if ((flags & 1) != 0)
            {
                flush(5000);
            }
            count = 0;
            position = 44;
        }
        do
        {
            int id = mirror.Section;
            var section = data[id];
            var descriptor = section.Descriptor;
            var live = section.Backing.AsSpan();
            var prior = mirror.Bytes.AsSpan(descriptor.MirrorOffset, descriptor.PaddedSize);
            if (id == 1)
            {
                CopyLocal(live, prior);
            }
            int offset = mirror.SectionOffset;
            int end = offset;
            while (end < live.Length && !live.Slice(end, 4).SequenceEqual(prior.Slice(end, 4)))
            {
                end += 4;
                if (position + end - offset >= 1024 || descriptor.MirrorOffset + end == start)
                {
                    break;
                }
            }
            int length = end - offset;
            if (length == 0)
            {
                end += 4;
            }
            mirror.Scan = descriptor.MirrorOffset + end;
            mirror.SectionOffset = end;
            if (mirror.Scan == mirror.ScanEnd)
            {
                mirror.Scan = mirror.Section = mirror.SectionOffset = 0;
            }
            else if (end == descriptor.PaddedSize)
            {
                mirror.Section++;
                mirror.SectionOffset = 0;
            }
            if (length == 0)
            {
                continue;
            }
            var raw = live.Slice(offset, length);
            if ((flags & 16) == 0)
            {
                raw.CopyTo(prior[offset..]);
            }
            var output = packet.AsSpan(position + 12, length);
            int size = 0;
            bool compressed = Compression.EncodeRuns(RunCode.Word, raw, output, ref size).Complete;
            if (!compressed)
            {
                raw.CopyTo(output);
                size = length;
            }
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(position), compressed ? id | 0x8000 : id);
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(position + 4), offset);
            BinaryPrimitives.WriteInt32LittleEndian(packet.AsSpan(position + 8), size);
            position += size + 12;
            count++;
            changed += length;
            if (position >= 1024)
            {
                Submit();
            }
            if (((flags & 4) != 0 && clock() > deadline) ||
                ((flags & 8) != 0 && (remaining = unchecked(remaining - 1)) == 0))
            {
                break;
            }
        } while (mirror.Scan != start);
        if (count != 0)
        {
            Submit();
        }
        return changed;
    }

    /// <summary>N02 §7. Open the envelope without touching the receiver's mirror.</summary>
    public static ByteReader Open(Message message, out int records)
    {
        if (message.Header.Kind is not (21 or 92))
        {
            throw new ArgumentException("Expected a difference packet", nameof(message));
        }
        var reader = new ByteReader(message.Body.ToArray());
        records = reader.I32();
        reader.Take(24);
        return reader;
    }

    /// <summary>Consume one record. Bounds against live sections belong to the receiving process.</summary>
    public static ReadOnlySpan<byte> ReadRecord(ref ByteReader reader, out int id, out int offset, out bool compressed, out uint size)
    {
        int tag = reader.I32();
        offset = reader.I32();
        int encodedSize = reader.I32();
        compressed = (tag & 0x8000) != 0;
        id = compressed ? tag & 0x7fff : tag;
        if (id is < 0 or >= 23 || offset < 0 || encodedSize < 0)
        {
            throw new DecodeException(reader.Position, "Difference outside mirrored sections");
        }
        var input = reader.Take(encodedSize);
        size = (uint)encodedSize;
        if (compressed && !Compression.MeasureWordRuns(input, ref size).Complete)
        {
            throw new DecodeException(reader.Position, "Invalid compressed difference");
        }
        return input;
    }

    /// <summary>Caller supplies live unit counts and publishes accepted data before refreshing windows.</summary>
    public void Receive(Message message, bool host, Func<int> unitCount, Action<int> publish,
        Action refreshCities, Action resume, Action<int, int, int>? received = null)
    {
        var reader = Open(message, out int records);
        if (mirror.Bytes.Length == 0)
        {
            return;
        }
        bool cities = false, views = false;
        byte[]? saved = null;
        Span<byte> local = stackalloc byte[30];
        for (int record = 0; record < records; record++)
        {
            var input = ReadRecord(ref reader, out int id, out int offset, out bool compressed, out uint size);
            var section = data[id];
            var bytes = section.Backing.AsSpan();
            if (id == 1)
            {
                CopyLocal(bytes, local);
            }
            else if (id == 5 && host && saved == null)
            {
                int units = unitCount();
                if (units < 0 || units > bytes.Length / 32)
                {
                    throw new DecodeException(reader.Position, "Invalid host unit scan");
                }
                saved = bytes[..(units * 32)].ToArray();
            }
            views |= id == 11;
            if (offset > bytes.Length || size > bytes.Length - offset)
            {
                throw new DecodeException(reader.Position, "Difference exceeds section");
            }
            var destination = bytes.Slice(offset, (int)size);
            if (compressed)
            {
                int written = 0;
                Compression.DecodeWordRuns(input, destination, ref written);
            }
            else
            {
                input.CopyTo(destination);
            }
            destination.CopyTo(mirror.Bytes.AsSpan(section.Descriptor.MirrorOffset + offset));
            if (id == 1)
            {
                CopyLocal(local, bytes);
            }
            cities |= id == 6;
            publish(id);
            received?.Invoke(id, offset, destination.Length);
        }
        if (cities)
        {
            refreshCities();
        }
        if (saved != null)
        {
            for (int i = 0; i < unitCount(); i++)
            {
                if (i >= saved.Length / 32)
                {
                    throw new DecodeException(reader.Position, "Missing pre-difference host unit position");
                }
                int offset = i * 32;
                saved.AsSpan(offset, 4).CopyTo(data[5].Backing.AsSpan(offset));
                saved.AsSpan(offset + 22, 4).CopyTo(data[5].Backing.AsSpan(offset + 22));
            }
            publish(5);
        }
        if (views)
        {
            resume();
        }
    }
}
