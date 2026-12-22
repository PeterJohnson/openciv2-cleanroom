using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;
using OpenCiv2.Network;

// One direction only. Counters, queue order and gameplay state belong to the live peer.
internal static class WireTrace
{
    public static int Write(byte[] bytes, bool state, bool popups, bool turns, bool profile)
    {
        using var stream = StandardOutput.Open();
        using var writer = new Utf8JsonWriter(stream);
        writer.WriteStartObject();
        writer.WriteStartArray("frames");
        var receiver = new FrameReceiver();
        int position = 0;
        bool valid = true;
        var result = receiver.Feed(bytes, frame =>
        {
            writer.WriteStartObject();
            writer.WriteNumber("offset", position);
            writer.WriteNumber("tag", frame.Tag);
            writer.WriteNumber("size", frame.Wire.Length);
            writer.WriteNumber("payload", frame.Payload.Length);
            position += frame.Wire.Length;
            if (frame.Payload.Length >= 4 && BinaryPrimitives.ReadUInt32LittleEndian(frame.Payload) == Messages.Magic)
            {
                try
                {
                    var message = Messages.Decode(frame.Payload);
                    var header = message.Header;
                    writer.WriteNumber("kind", header.Kind);
                    writer.WriteNumber("sequence", header.Sequence);
                    if (header.Kind is >= 7 and <= 10)
                    { Image(writer, Messages.DecodeArguments(frame.Payload), profile && header.Kind == 9); }
                    if (header.Kind == 6)
                    { writer.WriteNumber("fileKind", NetworkGamePath.Decode(message).Kind); }
                    if (state && header.Kind is 21 or 92)
                    { Changes(writer, message); }
                    if (popups && header.Kind == 106)
                    { Popup(writer, Messages.DecodeArguments(frame.Payload)); }
                    if (turns && header.Kind == 105)
                    {
                        if (header.Size != 20)
                        { throw new DecodeException(8, "Invalid StartWhoseTurn size"); }
                        int actor = BinaryPrimitives.ReadInt32LittleEndian(frame.Payload[Messages.HeaderSize..]);
                        writer.WriteNumber("civilizationWord", actor);
                        writer.WriteNumber("civilization", unchecked((sbyte)actor));
                    }
                    if (turns && header.Kind is 108 or 140 or 143 or 162)
                    {
                        int value = Messages.DecodeArguments(frame.Payload).Arguments[0];
                        writer.WriteNumber(header.Kind == 108 ? "timerLimitMs" : "civilization", value);
                    }
                    if (state && header.Kind == 51)
                    {
                        var args = Messages.DecodeArguments(frame.Payload).Arguments;
                        writer.WriteNumber("productionWord", unchecked((short)args[0]));
                        writer.WriteNumber("movementWord", unchecked((short)args[1]));
                        writer.WriteNumber("simultaneousWord", unchecked((short)args[2]));
                        writer.WriteNumber("simultaneousReceived", unchecked((sbyte)args[2]));
                    }
                }
                catch (DecodeException error)
                {
                    writer.WriteString("error", error.Message);
                    valid = false;
                }
            }
            writer.WriteEndObject();
        });
        writer.WriteEndArray();
        writer.WriteString("stop", result.Stop.ToString());
        writer.WriteNumber("unframed", bytes.Length - position);
        writer.WriteEndObject();
        writer.Flush();
        return valid && position > 0 && result.Stop == ReceiveStop.Exhausted && position == bytes.Length ? 0 : 1;
    }

    // N02 §10. Retain the declared shape even for an incomplete payload.
    // Never copy private string or numeric arguments to the report.
    private static void Popup(Utf8JsonWriter writer, ArgumentMessage packet)
    {
        var args = packet.Arguments;
        var bytes = packet.Payload.ToArray().AsSpan();
        writer.WriteNumber("popupKind", args[0]);
        writer.WriteNumber("stringCount", args[1]);
        writer.WriteNumber("numberCount", args[2]);
        writer.WriteNumber("auxA", args[3]);
        writer.WriteNumber("auxB", args[4]);
        writer.WriteNumber("extent", bytes.Length);
        if (args[1] < 0 || args[2] < 0)
        { throw new DecodeException(0, "Negative popup count"); }
        for (int i = 0; i < args[1]; ++i)
        {
            int end = bytes.IndexOf((byte)0);
            if (end < 0)
            { throw new DecodeException(packet.Payload.Count - bytes.Length, "Missing popup terminator"); }
            bytes = bytes[(end + 1)..];
        }
        if (args[2] > bytes.Length / 4)
        { throw new DecodeException(packet.Payload.Count - bytes.Length, "Truncated popup numbers"); }
        writer.WriteNumber("popupTrailing", bytes.Length - args[2] * 4);
    }

    private static void Changes(Utf8JsonWriter writer, Message message)
    {
        var reader = Differences.Open(message, out int count);
        writer.WriteNumber("recordCount", count);
        writer.WriteStartArray("changes");
        try
        {
            for (int i = 0; i < count; i++)
            {
                var encoded = Differences.ReadRecord(ref reader, out int id, out int offset, out bool compressed, out uint size);
                writer.WriteStartObject();
                writer.WriteNumber("id", id);
                writer.WriteNumber("offset", offset);
                writer.WriteString("codec", compressed ? "word" : "raw");
                writer.WriteNumber("encoded", encoded.Length);
                writer.WriteNumber("size", size);
                writer.WriteEndObject();
            }
        }
        finally { writer.WriteEndArray(); }
        writer.WriteNumber("trailing", reader.Remaining.Length);
    }

    private static void Image(Utf8JsonWriter writer, ArgumentMessage packet, bool profile)
    {
        // Inspect the producer encoding. A stream alone cannot show whether the
        // receiver reset its global full-image count before applying a delta.
        var bytes = packet.Payload.ToArray();
        bool full = packet.Header.Kind == 7;
        bool compressed = packet.Arguments[0] != 0;
        writer.WriteString("codec", full ? "word" : compressed ? "byte" : "raw");
        var result = Compression.ExpandSharedImage(ref bytes, full ? 1u : 0u, compressed);
        if (!result.Complete)
        { throw new DecodeException(0, $"Image expansion failed ({result.Stop})"); }

        writer.WriteStartArray("sections");
        try
        {
            for (int offset = 0; offset < bytes.Length;)
            {
                if (bytes.Length - offset < Sections.PrefixSize)
                { throw new DecodeException(offset, "Truncated descriptor"); }
                var section = Sections.DecodeDescriptor(bytes.AsSpan(offset, Sections.PrefixSize));
                offset += Sections.PrefixSize;
                if (section.Id is < 0 or >= Sections.Count || section.Size < 0 || section.Size > bytes.Length - offset)
                { throw new DecodeException(offset, "Invalid image section"); }
                writer.WriteStartObject();
                writer.WriteNumber("id", section.Id);
                writer.WriteNumber("size", section.Size);
                writer.WriteNumber("padded", section.PaddedSize);
                writer.WriteNumber("mirror", section.MirrorOffset);
                writer.WriteNumber("sent", section.Checksum);
                writer.WriteNumber("computed", Sections.Checksum(bytes.AsSpan(offset, section.Size), section.Size));
                // F06 section offsets in the join image before later LockData.
                // Slot extents include provisional records and holes.
                if (profile && section.Id == 1 && section.Size == 332)
                {
                    writer.WriteNumber("turn", BinaryPrimitives.ReadInt16LittleEndian(bytes.AsSpan(offset + 16)));
                    writer.WriteNumber("alive", bytes[offset + 34]);
                    writer.WriteNumber("human", bytes[offset + 35]);
                    writer.WriteNumber("unitSlots", BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 46)));
                    writer.WriteNumber("citySlots", BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 48)));
                }
                if (profile && section.Id is 2 or 3)
                {
                    writer.WriteString("sha256", Convert.ToHexStringLower(SHA256.HashData(bytes.AsSpan(offset, section.Size))));
                }
                if (profile && section.Id == 3 && section.Size == 8 * 0x594)
                {
                    // F06 civilization aggregates may lag the provisional city slot.
                    writer.WriteStartArray("civilizations");
                    for (int i = 0; i < 8; i++)
                    {
                        var row = bytes.AsSpan(offset + i * 0x594, 0x594);
                        writer.WriteStartObject();
                        writer.WriteNumber("cityCount", BinaryPrimitives.ReadInt16LittleEndian(row[0x68..]));
                        writer.WriteNumber("totalCitySize", BinaryPrimitives.ReadInt16LittleEndian(row[0x6c..]));
                        writer.WriteEndObject();
                    }
                    writer.WriteEndArray();
                }
                if (profile && section.Id == 11 && section.Size == 1172)
                {
                    writer.WriteNumber("claimed", BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(offset + 0x470)));
                }
                writer.WriteEndObject();
                offset += section.Size;
            }
        }
        finally
        { writer.WriteEndArray(); }
    }
}
