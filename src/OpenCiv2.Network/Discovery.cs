using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using OpenCiv2.IO;

namespace OpenCiv2.Network;

/// <summary>N01 §5 and N02 Appendix A. Text values carry classic single-byte strings.</summary>
public sealed record GameAdvertisement(string Address, string Game, string Host)
{
    public const string ClassicVersion = "5.4.0f Multiplayer 26-March-99";
    public string Version { get; init; } = ClassicVersion;
    public string Scenario { get; init; } = "";
    public short Open { get; init; }
    public byte Difficulty { get; init; }
    public byte Barbarians { get; init; }
    public byte Alive { get; init; }
    public byte Players { get; init; }
    public int Timer { get; init; }
    public short DoubleMovement { get; init; }
    public short DoubleProduction { get; init; }
    public ushort Flags { get; init; }
    public short FirstLaunch { get; init; }
    public short Increment { get; init; }
    public short StartYear { get; init; }
    public short Turn { get; init; }
    public short Width { get; init; }
    public short Height { get; init; }
    public short Simultaneous { get; init; }
    public short Phase { get; init; }

    public static byte Mask(int count) => count is >= 0 and <= 8
        ? (byte)((1 << count) - 1) : throw new ArgumentOutOfRangeException(nameof(count));

    public bool Selectable(int maximum = 7) => Open != 0 &&
        BitOperations.PopCount(Players) < Math.Min(maximum, BitOperations.PopCount(Alive));

    internal static string ReadText(ReadOnlySpan<byte> bytes, int offset, int width = 32)
    {
        var field = bytes.Slice(offset, width);
        int end = field.IndexOf((byte)0);
        if (end < 0)
        {
            throw new DecodeException(offset, "Unterminated discovery field");
        }
        return Encoding.Latin1.GetString(field[..end]);
    }

    internal static void WriteText(Span<byte> bytes, int offset, string text, int width = 32)
    {
        if (text.Length >= width || text.Any(c => c is '\0' or > '\xff'))
        {
            throw new ArgumentException("Invalid classic discovery field", nameof(text));
        }
        var field = bytes.Slice(offset, width);
        field.Clear();
        Encoding.Latin1.GetBytes(text, field);
    }

    public byte[] Encode()
    {
        var bytes = new byte[292];
        void Word(int offset, short value) => BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(offset), value);
        WriteText(bytes, 0, Address);
        WriteText(bytes, 0x30, Version, 64);
        WriteText(bytes, 0x70, Game);
        WriteText(bytes, 0x90, Host);
        Word(0xb0, Open);
        bytes[0xb2] = Difficulty;
        bytes[0xb3] = Barbarians;
        bytes[0xb4] = Alive;
        bytes[0xb5] = Players;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(0xb8), Timer);
        WriteText(bytes, 0xbc, Scenario, 80);
        Word(0x10c, DoubleMovement);
        Word(0x10e, DoubleProduction);
        Word(0x110, unchecked((short)Flags));
        Word(0x112, FirstLaunch);
        Word(0x114, Increment);
        Word(0x116, StartYear);
        Word(0x118, Turn);
        Word(0x11a, Width);
        Word(0x11c, Height);
        Word(0x11e, Simultaneous);
        Word(0x120, Phase);
        return bytes;
    }

    public static GameAdvertisement Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length != 292)
        {
            throw new DecodeException(0, "Expected 292-byte game information");
        }
        static short Word(ReadOnlySpan<byte> value) => BinaryPrimitives.ReadInt16LittleEndian(value);
        return new(ReadText(bytes, 0), ReadText(bytes, 0x70), ReadText(bytes, 0x90))
        {
            Version = ReadText(bytes, 0x30, 64),
            Open = Word(bytes[0xb0..]),
            Difficulty = bytes[0xb2],
            Barbarians = bytes[0xb3],
            Alive = bytes[0xb4],
            Players = bytes[0xb5],
            Timer = BinaryPrimitives.ReadInt32LittleEndian(bytes[0xb8..]),
            Scenario = ReadText(bytes, 0xbc, 80),
            DoubleMovement = Word(bytes[0x10c..]),
            DoubleProduction = Word(bytes[0x10e..]),
            Flags = BinaryPrimitives.ReadUInt16LittleEndian(bytes[0x110..]),
            FirstLaunch = Word(bytes[0x112..]),
            Increment = Word(bytes[0x114..]),
            StartYear = Word(bytes[0x116..]),
            Turn = Word(bytes[0x118..]),
            Width = Word(bytes[0x11a..]),
            Height = Word(bytes[0x11c..]),
            Simultaneous = Word(bytes[0x11e..]),
            Phase = Word(bytes[0x120..])
        };
    }
}

/// <summary>N01 §5 and N02 §2. Discovery list owned by one local lobby.</summary>
public sealed class Discovery(string address, MessageSendState sequence, BroadcastSend send)
{
    public sealed record Entry(int Id, uint Seen, GameAdvertisement Info);
    private readonly List<Entry> entries = [];
    private int nextId = 1;
    public IReadOnlyList<Entry> Games => entries.AsReadOnly();
    public bool Listing { get; set; }
    public bool Dirty { get; set; }
    public Func<GameAdvertisement?>? Advertise { get; set; }

    public bool Search() => Send("", null);

    private bool Send(string target, GameAdvertisement? info)
    {
        var bytes = new byte[info == null ? 116 : 408];
        Messages.InitializeHeader(bytes, 0, (uint)bytes.Length);
        GameAdvertisement.WriteText(bytes, 16, address);
        GameAdvertisement.WriteText(bytes, 48, target);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(112), info == null ? 1u : 2u);
        info?.Encode().CopyTo(bytes, 116);
        return Messages.SendBroadcast(bytes, sequence, send);
    }

    public void Receive(ReadOnlySpan<byte> bytes, uint now)
    {
        if (bytes.Length is not (116 or 408))
        {
            return;
        }
        string sender;
        GameAdvertisement? advertisement = null;
        try
        {
            var header = Messages.DecodeHeader(bytes);
            if (header.Size != bytes.Length || header.Kind != 0)
            {
                return;
            }
            sender = GameAdvertisement.ReadText(bytes, 16);
            var target = GameAdvertisement.ReadText(bytes, 48);
            var excluded = GameAdvertisement.ReadText(bytes, 80);
            if ((target.Length != 0 && target != address) || (excluded.Length != 0 && excluded == address))
            {
                return;
            }
            var kind = BinaryPrimitives.ReadUInt32LittleEndian(bytes[112..]);
            if (kind == 2 && bytes.Length == 408)
            {
                advertisement = GameAdvertisement.Decode(bytes[116..]);
            }
            else if (kind != 1 || bytes.Length != 116)
            {
                return;
            }
        }
        catch (DecodeException)
        {
            return;
        }
        if (advertisement == null)
        {
            if (Advertise?.Invoke() is { } info)
            {
                Send(sender, info);
            }
            return;
        }
        Dirty = true;
        if (!Listing)
        {
            return;
        }
        var old = entries.Find(e => e.Info.Address == advertisement.Address);
        if (old != null)
        {
            entries.Remove(old);
        }
        var comparer = StringComparer.OrdinalIgnoreCase;
        int index = entries.FindIndex(e =>
        {
            int order = comparer.Compare(advertisement.Game, e.Info.Game);
            return order < 0 || (order == 0 && comparer.Compare(advertisement.Address, e.Info.Address) <= 0);
        });
        entries.Insert(index < 0 ? entries.Count : index, new(old?.Id ?? nextId++, now, advertisement));
    }

    public void Expire(uint now, int timeoutSeconds)
    {
        if (entries.RemoveAll(e => unchecked((int)(now - e.Seen)) > unchecked(timeoutSeconds * 60)) != 0)
        {
            Dirty = true;
        }
    }
}

public interface IGameSearch : IDisposable
{
    /// <summary>Returns a new snapshot only when the game list changed.</summary>
    IReadOnlyList<Discovery.Entry>? Poll(uint now);
}
