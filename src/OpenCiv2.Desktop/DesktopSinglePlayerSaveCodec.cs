using System.Security.Cryptography;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.IO;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal sealed record DesktopSinglePlayerSave(NativeSinglePlayerOwnerState Engine, SinglePlayerDesktopState View, ClassicGameplayResources Resources, bool PrepareScenarioText, OwnedList<byte> PlayerTask);

/// <summary>OC2DSP01 settled desktop single-player continuation. Decode never starts a game.</summary>
internal static class DesktopSinglePlayerSaveCodec
{
    internal const int MaximumBytes = NativeSinglePlayerOwnerStateCodec.MaximumBytes + ClassicGameplayResourcesCodec.MaximumBytes + MaximumTaskBytes + 128;
    internal const int MaximumTaskBytes = 128 * 1024;
    internal static bool Recognizes(ReadOnlySpan<byte> bytes) => bytes.StartsWith("OC2DSP01"u8);
    internal static byte[] Encode(DesktopSinglePlayerSave saved)
    {
        Validate(saved);
        byte[] engine = NativeSinglePlayerOwnerStateCodec.Encode(saved.Engine);
        byte[] resources = ClassicGameplayResourcesCodec.Encode(saved.Resources);
        var output = new ByteWriter();
        output.Append("OC2DSP01"u8);
        output.I32(engine.Length);
        output.Append(engine);
        output.I32(resources.Length);
        output.Append(resources);
        output.I32(saved.PlayerTask.Count);
        output.Append(saved.PlayerTask.ToArray());
        Flag(saved.PrepareScenarioText);
        var view = saved.View;
        output.I32(view.Cursor.X);
        output.I32(view.Cursor.Y);
        City(view.SelectedCity);
        City(view.PendingCity);
        Flag(view.ParadropUnit is not null);
        if (view.ParadropUnit is { } drop)
        { output.U16(drop.Value); }
        Flag(view.PendingShip is not null);
        if (view.PendingShip is { } ship)
        { output.I32(ship); }
        Flag(view.SuppressWonders);
        Flag(view.SelectedUnit is not null);
        if (view.SelectedUnit is { } unit)
        { output.U16(unit.Slot.Value); output.U32(unit.Token.Value); }
        Flag(view.CityOpen);
        Flag(view.CityDirty);
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
        void Flag(bool value) => output.U8(value ? (byte)1 : (byte)0);
        void City(CityTarget? city)
        { Flag(city is not null); if (city is { } value) { output.U16(value.Slot.Value); output.U32(value.Token.Value); } }
    }
    internal static DesktopSinglePlayerSave Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 48 or > MaximumBytes || !Recognizes(bytes)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Invalid desktop single-player save"); }
        try
        {
            var input = new ByteReader(bytes[8..^32]);
            var engine = NativeSinglePlayerOwnerStateCodec.Decode(Blob(ref input, NativeSinglePlayerOwnerStateCodec.MaximumBytes));
            var resources = ClassicGameplayResourcesCodec.Decode(Blob(ref input, ClassicGameplayResourcesCodec.MaximumBytes));
            var task = new OwnedList<byte>(Blob(ref input, MaximumTaskBytes).ToArray());
            bool prepare = Flag(ref input);
            var cursor = new MapPoint(input.I32(), input.I32());
            var selected = City(ref input);
            var pending = City(ref input);
            UnitSlot? drop = Flag(ref input) ? new(input.U16()) : null;
            int? ship = Flag(ref input) ? input.I32() : null;
            bool suppress = Flag(ref input);
            UnitTarget? unit = Flag(ref input) ? new(new(input.U16()), new(input.U32())) : null;
            bool open = Flag(ref input), dirty = Flag(ref input);
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing desktop single-player bytes"); }
            var saved = new DesktopSinglePlayerSave(engine, new(cursor, selected, pending, drop, ship, suppress, unit, open, dirty), resources, prepare, task);
            Validate(saved);
            return saved;
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated desktop single-player save", error); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid desktop single-player state", error); }
    }
    private static ReadOnlySpan<byte> Blob(ref ByteReader input, int maximum)
    {
        int count = input.I32();
        if (count < 0 || count > maximum)
        { throw new InvalidDataException("Invalid desktop single-player component length"); }
        return input.Take(count);
    }
    private static bool Flag(ref ByteReader input) => input.U8() switch
    { 0 => false, 1 => true, _ => throw new InvalidDataException("Invalid desktop single-player flag") };
    private static CityTarget? City(ref ByteReader input) => Flag(ref input) ? new(new(input.U16()), new(input.U32())) : null;
    private static void Validate(DesktopSinglePlayerSave saved)
    {
        if (saved.PlayerTask.Count > MaximumTaskBytes || saved.PlayerTask.Count == 0 && saved.Engine.PlayerAuthorizations.Count != 0)
        { throw new InvalidDataException("Saved player authority requires its bounded task metadata"); }
    }
}
