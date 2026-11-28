using System.Security.Cryptography;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.IO;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal sealed record DesktopHotseatSave(HotseatDesktopState State, ClassicGameplayResources Resources, bool PrepareScenarioText);

/// <summary>OC2DHT01 settled desktop hotseat continuation. Decode never starts a game.</summary>
internal static class DesktopHotseatSaveCodec
{
    internal const int MaximumBytes = NativeHotseatOwnerStateCodec.MaximumBytes + ClassicGameplayResourcesCodec.MaximumBytes + 128;
    internal static bool Recognizes(ReadOnlySpan<byte> bytes) => bytes.StartsWith("OC2DHT01"u8);
    internal static byte[] Encode(DesktopHotseatSave saved)
    {
        Validate(saved.State);
        byte[] engine = NativeHotseatOwnerStateCodec.Encode(saved.State.Engine);
        byte[] resources = ClassicGameplayResourcesCodec.Encode(saved.Resources);
        var output = new ByteWriter();
        output.Append("OC2DHT01"u8);
        output.I32(engine.Length);
        output.Append(engine);
        output.I32(resources.Length);
        output.Append(resources);
        Flag(saved.PrepareScenarioText);
        var view = saved.State.View;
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
        var timer = saved.State.Timer;
        output.I32(timer.Seconds);
        output.U32(timer.Blink);
        output.U32(timer.ElapsedTicks);
        Flag(timer.Shown);
        Flag(timer.Registered);
        Flag(timer.CallbackPending);
        output.I32(timer.RemainingMilliseconds);
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
        void Flag(bool value) => output.U8(value ? (byte)1 : (byte)0);
        void City(CityTarget? city)
        { Flag(city is not null); if (city is { } value) { output.U16(value.Slot.Value); output.U32(value.Token.Value); } }
    }
    internal static DesktopHotseatSave Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 48 or > MaximumBytes || !Recognizes(bytes)
            || !SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Invalid desktop hotseat save"); }
        try
        {
            var input = new ByteReader(bytes[8..^32]);
            var engine = NativeHotseatOwnerStateCodec.Decode(Blob(ref input, NativeHotseatOwnerStateCodec.MaximumBytes));
            var resources = ClassicGameplayResourcesCodec.Decode(Blob(ref input, ClassicGameplayResourcesCodec.MaximumBytes));
            bool prepare = Flag(ref input);
            var cursor = new MapPoint(input.I32(), input.I32());
            var selected = City(ref input);
            var pending = City(ref input);
            UnitSlot? drop = Flag(ref input) ? new(input.U16()) : null;
            int? ship = Flag(ref input) ? input.I32() : null;
            bool suppress = Flag(ref input);
            UnitTarget? unit = Flag(ref input) ? new(new(input.U16()), new(input.U32())) : null;
            bool open = Flag(ref input), dirty = Flag(ref input);
            var timer = new TurnTimerState(input.I32(), input.U32(), input.U32(), Flag(ref input), Flag(ref input), Flag(ref input), input.I32());
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing desktop hotseat bytes"); }
            var state = new HotseatDesktopState(engine, new(cursor, selected, pending, drop, ship, suppress, unit, open, dirty), timer);
            Validate(state);
            return new(state, resources, prepare);
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated desktop hotseat save", error); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid desktop hotseat state", error); }
    }
    private static ReadOnlySpan<byte> Blob(ref ByteReader input, int maximum)
    {
        int count = input.I32();
        if (count < 0 || count > maximum)
        { throw new InvalidDataException("Invalid desktop hotseat component length"); }
        return input.Take(count);
    }
    private static bool Flag(ref ByteReader input) => input.U8() switch
    { 0 => false, 1 => true, _ => throw new InvalidDataException("Invalid desktop hotseat flag") };
    private static CityTarget? City(ref ByteReader input) => Flag(ref input) ? new(new(input.U16()), new(input.U32())) : null;
    private static void Validate(HotseatDesktopState state)
    {
        TurnTimer.Validate(state.Timer);
        if (state.Engine.PlayerAuthorizations.Count != 0 || state.Engine.PendingPlayerCommand is not null)
        { throw new InvalidDataException("Hotseat player tasks require a complete task save profile"); }
        if (state.View.Cursor != state.Engine.View.Cursor || state.View.SelectedCity?.Slot != state.Engine.View.SelectedCity)
        { throw new InvalidDataException("Desktop hotseat view does not match its engine"); }
    }
}
