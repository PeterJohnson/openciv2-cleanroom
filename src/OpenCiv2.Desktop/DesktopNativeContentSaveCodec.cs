using System.Security.Cryptography;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.IO;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal sealed record DesktopNativeContentSave(NativeScenarioOwnerState Engine, SinglePlayerDesktopState View, ClassicGameplayResources Resources);

/// <summary>OC2DNC01 desktop native-content owner without scripts or automation authority. Decode never starts a game.</summary>
internal static class DesktopNativeContentSaveCodec
{
    internal const int MaximumBytes = NativeScenarioOwnerStateCodec.MaximumBytes + ClassicGameplayResourcesCodec.MaximumBytes + 128;
    internal static bool Recognizes(ReadOnlySpan<byte> bytes) => bytes.StartsWith("OC2DNC01"u8);
    internal static byte[] Encode(DesktopNativeContentSave saved)
    {
        Validate(saved);
        byte[] engine = NativeScenarioOwnerStateCodec.Encode(saved.Engine);
        byte[] resources = ClassicGameplayResourcesCodec.Encode(saved.Resources);
        var output = new ByteWriter();
        output.Append("OC2DNC01"u8);
        output.I32(engine.Length);
        output.Append(engine);
        output.I32(resources.Length);
        output.Append(resources);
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
    internal static DesktopNativeContentSave Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 48 or > MaximumBytes || !Recognizes(bytes)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Invalid desktop native-content save"); }
        try
        {
            var input = new ByteReader(bytes[8..^32]);
            var engine = NativeScenarioOwnerStateCodec.Decode(Blob(ref input, NativeScenarioOwnerStateCodec.MaximumBytes));
            var resources = ClassicGameplayResourcesCodec.Decode(Blob(ref input, ClassicGameplayResourcesCodec.MaximumBytes));
            var cursor = new MapPoint(input.I32(), input.I32());
            var selected = City(ref input);
            var pending = City(ref input);
            UnitSlot? drop = Flag(ref input) ? new(input.U16()) : null;
            int? ship = Flag(ref input) ? input.I32() : null;
            bool suppress = Flag(ref input);
            UnitTarget? unit = Flag(ref input) ? new(new(input.U16()), new(input.U32())) : null;
            bool open = Flag(ref input), dirty = Flag(ref input);
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing desktop native-content bytes"); }
            var saved = new DesktopNativeContentSave(engine, new(cursor, selected, pending, drop, ship, suppress, unit, open, dirty), resources);
            Validate(saved);
            return saved;
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated desktop native-content save", error); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid desktop native-content state", error); }
    }
    private static ReadOnlySpan<byte> Blob(ref ByteReader input, int maximum)
    {
        int count = input.I32();
        if (count < 0 || count > maximum)
        { throw new InvalidDataException("Invalid desktop native-content component length"); }
        return input.Take(count);
    }
    private static bool Flag(ref ByteReader input) => input.U8() switch
    { 0 => false, 1 => true, _ => throw new InvalidDataException("Invalid desktop native-content flag") };
    private static CityTarget? City(ref ByteReader input) => Flag(ref input) ? new(new(input.U16()), new(input.U32())) : null;
    private static void Validate(DesktopNativeContentSave saved)
    {
        if (saved.Engine.RequiresTaskState)
        { throw new InvalidDataException("Scripted owners require the task-aware checkpoint and approval workflow"); }
    }
}
