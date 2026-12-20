using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.IO;

namespace OpenCiv2.Network;

public enum OfferMode { Treaty = 6, Technology, Gold, Units, Cities, Maps, JointWar, ExchangeMaps, Barter, Demand }
public enum OfferKind { Treaty = 5, TreatyChoice = 6, Advances = 8, Gold, Units, War = 12, Maps, Cities = 17 }

/// <summary>V05 Appendix A. A city list contains alternating IDs and displayed unit counts.</summary>
public sealed record OfferItem(OfferKind Kind, int Value, OwnedList<int> Words)
{
    public OfferItem(OfferKind kind, int value) : this(kind, value, new([])) { }

    internal int Size => checked(12 + 4 * Words.Count);
    internal bool Valid => Kind switch
    {
        OfferKind.Treaty or OfferKind.TreatyChoice => Words.Count == 0 && Value is >= 0 and <= 3,
        OfferKind.Gold or OfferKind.Maps => Words.Count == 0,
        OfferKind.Cities => Value >= 0 && Value * 2L == Words.Count,
        OfferKind.Advances => Value == Words.Count && Words.All(v => v is >= 0 and < 100),
        OfferKind.War => Value == Words.Count && Words.All(v => v is >= 1 and <= 7),
        OfferKind.Units => Value == Words.Count,
        _ => false
    };

    internal void Write(Span<byte> output)
    {
        BinaryPrimitives.WriteInt32LittleEndian(output, (int)Kind);
        BinaryPrimitives.WriteInt32LittleEndian(output[4..], Size);
        BinaryPrimitives.WriteInt32LittleEndian(output[8..], Value);
        for (int i = 0; i < Words.Count; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(output[(12 + 4 * i)..], Words[i]);
        }
    }

    internal static OfferItem Read(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 12)
        { throw new DecodeException(0, "Missing parley item"); }
        int size = BinaryPrimitives.ReadInt32LittleEndian(bytes[4..]);
        if (size < 12 || size > bytes.Length || size % 4 != 0)
        {
            throw new DecodeException(4, "Invalid parley item size");
        }
        var values = new int[(size - 12) / 4];
        for (int i = 0; i < values.Length; i++)
        {
            values[i] = BinaryPrimitives.ReadInt32LittleEndian(bytes[(12 + 4 * i)..]);
        }
        return new((OfferKind)BinaryPrimitives.ReadInt32LittleEndian(bytes),
            BinaryPrimitives.ReadInt32LittleEndian(bytes[8..]), new(values));
    }
}

/// <summary>N02 and V05. The right item is packed first even when the left side executes first.</summary>
public sealed record ParleyOffer(OfferMode Mode, int Proposer, int Counterpart, int Kind, OfferItem Right, OfferItem? Left = null)
{
    public bool Valid => Proposer is >= 1 and <= 7 && Counterpart is >= 1 and <= 7 && Proposer != Counterpart &&
        (Mode == OfferMode.Barter) == (Left != null) && Left?.Valid != false && Right.Valid && Mode switch
        {
            OfferMode.Treaty => Right.Kind is OfferKind.Treaty or OfferKind.TreatyChoice,
            OfferMode.Technology => Right.Kind == OfferKind.Advances,
            OfferMode.Gold => Right.Kind == OfferKind.Gold,
            OfferMode.Units => Right.Kind == OfferKind.Units,
            OfferMode.Cities => Right.Kind == OfferKind.Cities,
            OfferMode.Maps or OfferMode.ExchangeMaps => Right.Kind == OfferKind.Maps,
            OfferMode.JointWar => Right.Kind == OfferKind.War,
            OfferMode.Barter or OfferMode.Demand => true,
            _ => false
        };

    public byte[] Packet(bool execute = false)
    {
        if (!Valid)
        { throw new InvalidOperationException("Invalid parley offer"); }
        byte[] bytes = new byte[checked(32 + Right.Size + (Left?.Size ?? 0))];
        Messages.InitializeHeader(bytes, execute ? 134u : 130u, (uint)bytes.Length);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(16), (int)Mode);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(20), Proposer);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(24), Counterpart);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(28), Kind);
        Right.Write(bytes.AsSpan(32));
        Left?.Write(bytes.AsSpan(32 + Right.Size));
        return bytes;
    }

    public static ParleyOffer Decode(Message message)
    {
        if (message.Header.Kind is not (130 or 134) || message.Body.Count < 28)
        {
            throw new DecodeException(0, "Expected a parley offer");
        }
        var bytes = message.Body.ToArray();
        int Field(int at) => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(at));
        var mode = (OfferMode)Field(0);
        var right = OfferItem.Read(bytes.AsSpan(16));
        var left = mode == OfferMode.Barter ? OfferItem.Read(bytes.AsSpan(16 + right.Size)) : null;
        var offer = new ParleyOffer(mode, Field(4), Field(8), Field(12), right, left);
        if (!offer.Valid || 16 + right.Size + (left?.Size ?? 0) != bytes.Length)
        {
            throw new DecodeException(16, "Invalid parley offer");
        }
        return offer;
    }
}
