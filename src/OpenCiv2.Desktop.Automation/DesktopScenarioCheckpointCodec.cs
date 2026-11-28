using System.Security.Cryptography;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.IO;

internal sealed record DesktopScenarioCheckpoint(DeclaredScenarioCheckpoint Engine, SinglePlayerDesktopState View);
internal sealed record DesktopPlayerScenarioCheckpoint(PlayerScenarioCheckpoint Engine, SinglePlayerDesktopState View);

/// <summary>Desktop input state around the engine/task image. Decoding is inert.</summary>
internal static class DesktopScenarioCheckpointCodec
{
    internal const int MaximumBytes = DeclaredScenarioCheckpointCodec.MaximumBytes + 84;
    internal const int PlayerMaximumBytes = PlayerScenarioCheckpointCodec.MaximumBytes + 84;
    internal static bool Recognizes(ReadOnlySpan<byte> bytes) => bytes.StartsWith("OC2DSK01"u8);
    internal static bool RecognizesPlayer(ReadOnlySpan<byte> bytes) => bytes.StartsWith("OC2DSK02"u8);
    internal static byte[] Encode(byte[] engine, SinglePlayerDesktopState state)
        => EncodeEnvelope(engine, state, false);
    internal static byte[] EncodePlayer(byte[] engine, SinglePlayerDesktopState state)
        => EncodeEnvelope(engine, state, true);
    private static byte[] EncodeEnvelope(byte[] engine, SinglePlayerDesktopState state, bool player)
    {
        if (engine.Length > (player ? PlayerScenarioCheckpointCodec.MaximumBytes : DeclaredScenarioCheckpointCodec.MaximumBytes))
        { throw new InvalidDataException("Desktop engine image exceeds its budget"); }
        var output = new ByteWriter();
        output.Append(player ? "OC2DSK02"u8 : "OC2DSK01"u8);
        output.I32(engine.Length);
        output.Append(engine);
        output.I32(state.Cursor.X);
        output.I32(state.Cursor.Y);
        City(state.SelectedCity);
        City(state.PendingCity);
        Flag(state.ParadropUnit is not null);
        if (state.ParadropUnit is { } drop)
        { output.U16(drop.Value); }
        Flag(state.PendingShip is not null);
        if (state.PendingShip is { } ship)
        { output.I32(ship); }
        Flag(state.SuppressWonders);
        Flag(state.SelectedUnit is not null);
        if (state.SelectedUnit is { } unit)
        { output.U16(unit.Slot.Value); output.U32(unit.Token.Value); }
        Flag(state.CityOpen);
        Flag(state.CityDirty);
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
        void Flag(bool value) => output.U8(value ? (byte)1 : (byte)0);
        void City(CityTarget? city)
        { Flag(city is not null); if (city is { } value) { output.U16(value.Slot.Value); output.U32(value.Token.Value); } }
    }
    internal static DesktopScenarioCheckpoint Decode(ReadOnlySpan<byte> bytes)
    {
        var (engine, view) = DecodeEnvelope(bytes, false);
        return new(DeclaredScenarioCheckpointCodec.Decode(engine), view);
    }
    internal static DesktopPlayerScenarioCheckpoint DecodePlayer(ReadOnlySpan<byte> bytes)
    {
        var (engine, view) = DecodeEnvelope(bytes, true);
        return new(PlayerScenarioCheckpointCodec.Decode(engine), view);
    }
    private static (byte[] Engine, SinglePlayerDesktopState View) DecodeEnvelope(ReadOnlySpan<byte> bytes, bool player)
    {
        if (bytes.Length < 60 || bytes.Length > (player ? PlayerMaximumBytes : MaximumBytes)
            || !(player ? RecognizesPlayer(bytes) : Recognizes(bytes))
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Invalid desktop scenario image"); }
        try
        {
            var input = new ByteReader(bytes[..^32]);
            input.Take(8);
            int count = input.I32();
            if (count < 0 || count > (player ? PlayerScenarioCheckpointCodec.MaximumBytes : DeclaredScenarioCheckpointCodec.MaximumBytes))
            { throw new InvalidDataException("Invalid desktop engine length"); }
            var engine = input.Take(count).ToArray();
            var cursor = new MapPoint(input.I32(), input.I32());
            var selected = City(ref input);
            var pending = City(ref input);
            UnitSlot? drop = Flag(ref input) ? new(input.U16()) : null;
            int? ship = Flag(ref input) ? input.I32() : null;
            bool suppress = Flag(ref input);
            UnitTarget? unit = Flag(ref input) ? new(new(input.U16()), new(input.U32())) : null;
            bool open = Flag(ref input), dirty = Flag(ref input);
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing desktop image bytes"); }
            return (engine, new(cursor, selected, pending, drop, ship, suppress, unit, open, dirty));
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated desktop scenario image", error); }
    }
    private static bool Flag(ref ByteReader input) => input.U8() switch
    { 0 => false, 1 => true, _ => throw new InvalidDataException("Invalid desktop state flag") };
    private static CityTarget? City(ref ByteReader input) => Flag(ref input) ? new(new(input.U16()), new(input.U32())) : null;
}
