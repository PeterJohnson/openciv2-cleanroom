using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.IO;

namespace OpenCiv2.Formats;

public sealed record NativeEventState(bool Loaded, EventCollectionSnapshot Collection)
{
    public void Apply(EventState target)
    {
        ArgumentNullException.ThrowIfNull(target);
        target.Collection.Restore(Collection);
        target.Loaded = Loaded;
    }
}

/// <summary>Exact event identities, raw semantic operands and shared mutable text topology.
/// No classic record conversion, native media binding or pending S02 action stack is implied.</summary>
public static class NativeEventStateCodec
{
    public const int MaximumBytes = 64 * 1024 * 1024, MaximumEvents = 4096, MaximumTextUnits = 1024 * 1024;
    private static ReadOnlySpan<byte> Magic => "OC2EST01"u8;
    public static byte[] Encode(EventState events)
    {
        ArgumentNullException.ThrowIfNull(events);
        var saved = events.Collection.Capture();
        EventCollection.ValidateSnapshot(saved);
        if (saved.Events.Count > MaximumEvents || saved.Text.Count > MaximumEvents * Event.StringCount)
        { throw new InvalidDataException("Native event state exceeds its record budget"); }
        var output = new ByteWriter();
        output.Append(Magic);
        Flag(output, events.Loaded);
        output.U64(saved.NextIdentity);
        output.I32(saved.Text.Count);
        foreach (var text in saved.Text)
        {
            if (text.Length > MaximumTextUnits || output.Count > MaximumBytes - 36 - text.Length * 2)
            { throw new InvalidDataException("Native event text exceeds its budget"); }
            output.I32(text.Length);
            foreach (char unit in text)
            { output.U16(unit); }
        }
        output.I32(saved.Events.Count);
        foreach (var entry in saved.Events)
        {
            output.U64(entry.Identity);
            WriteValues(output, entry.Values);
            foreach (var index in entry.Strings)
            { output.I32(index ?? -1); }
        }
        if (output.Count > MaximumBytes - 32)
        { throw new InvalidDataException("Native event byte budget exceeded"); }
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }
    public static NativeEventState Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 57 or > MaximumBytes || !bytes.StartsWith(Magic))
        { throw new InvalidDataException("Unsupported native event state"); }
        if (!SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Native event state integrity failure"); }
        try
        {
            var input = new ByteReader(bytes[..^32]);
            input.Take(8);
            bool loaded = Flag(ref input);
            ulong next = input.U64();
            int count = input.I32();
            if (count is < 0 or > MaximumEvents * Event.StringCount || count > input.Remaining.Length / 4)
            { throw new InvalidDataException("Invalid native event text count"); }
            var text = new string[count];
            for (int i = 0; i < count; ++i)
            {
                int length = input.I32();
                if (length is < 0 or > MaximumTextUnits)
                { throw new InvalidDataException("Invalid native event text length"); }
                var reader = new ByteReader(input.Take(length * 2));
                var chars = new char[length];
                for (int c = 0; c < length; ++c)
                { chars[c] = (char)reader.U16(); }
                // The span constructor avoids observed WASM char[] constructor loss
                // after empty pool entries; preserve every raw UTF-16 code unit.
                text[i] = new(chars.AsSpan());
            }
            count = input.I32();
            if (count is < 0 or > MaximumEvents)
            { throw new InvalidDataException("Invalid native event count"); }
            var records = new EventCollectionRecord[count];
            for (int i = 0; i < count; ++i)
            {
                ulong identity = input.U64();
                var values = ReadValues(ref input);
                var references = new int?[Event.StringCount];
                for (int c = 0; c < references.Length; ++c)
                {
                    int index = input.I32();
                    references[c] = index == -1 ? null : index;
                }
                records[i] = new(identity, values, new(references));
            }
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing native event state bytes"); }
            var result = new NativeEventState(loaded, new(next, new(text), new(records)));
            EventCollection.ValidateSnapshot(result.Collection);
            return result;
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated native event state", error); }
        catch (ArgumentException error) { throw new InvalidDataException("Invalid native event identities or aliases", error); }
    }
    private static void Flag(ByteWriter output, bool value) => output.U8(value ? (byte)1 : (byte)0);
    private static bool Flag(ref ByteReader input) => input.U8() switch
    { 0 => false, 1 => true, _ => throw new InvalidDataException("Noncanonical native event flag") };
    private static void Point(ByteWriter output, MapPoint value) { output.I32(value.X); output.I32(value.Y); }
    private static MapPoint Point(ref ByteReader input) => new(input.I32(), input.I32());
    private static void WriteValues(ByteWriter output, in EventValues value)
    {
        output.I32((int)value.Trigger);
        Flag(output, value.Actions.Text);
        Flag(output, value.Actions.MoveUnit);
        Flag(output, value.Actions.CreateUnit);
        Flag(output, value.Actions.ChangeMoney);
        Flag(output, value.Actions.PlayWaveFile);
        Flag(output, value.Actions.MakeAggression);
        Flag(output, value.Actions.JustOnce);
        Flag(output, value.Actions.PlayCdTrack);
        Flag(output, value.Actions.SuppressWonderMovies);
        Flag(output, value.Actions.ChangeTerrain);
        Flag(output, value.Actions.DestroyCivilization);
        Flag(output, value.Actions.GiveTechnology);
        Flag(output, value.Actions.Consumed);
        output.I32(value.UnitType);
        output.I32(value.WhoCiv);
        output.I32(value.TalkerType);
        output.I32(value.WhomCiv);
        output.I32(value.ListenerType);
        output.I32(value.Turn);
        output.I32(value.Denominator);
        output.I32(value.Technology);
        output.I32(value.MoveOwnerCiv);
        output.I32(value.MoveUnitType);
        output.I32(value.MoveCount);
        for (int i = 0; i < 4; ++i)
        { Point(output, value.MoveRectangle[i]); }
        Point(output, value.MoveTo);
        output.I32(value.AggressionWhomCiv);
        output.I32(value.AggressionWhoCiv);
        output.I32(value.CreateOwnerCiv);
        output.I32(value.CreateUnitType);
        for (int i = 0; i < 10; ++i)
        { Point(output, value.CreateLocations[i]); }
        output.I32(value.CreateLocationCount);
        Flag(output, value.CreateVeteran);
        output.I32(value.AuxiliaryScalar);
        output.I32(value.MoneyReceiverCiv);
        output.I32(value.MoneyAmount);
        Flag(output, value.DenyNegotiation);
        output.I32(value.CdTrack);
        output.I32(value.TerrainType);
        for (int i = 0; i < 4; ++i)
        { Point(output, value.TerrainRectangle[i]); }
        output.I32(value.DestroyCiv);
        output.I32(value.GiveTech);
        output.I32(value.GiveTechCiv);
    }

    private static EventValues ReadValues(ref ByteReader input)
    {
        var value = new EventValues();
        value.Trigger = (EventTrigger)input.I32();
        value.Actions.Text = Flag(ref input);
        value.Actions.MoveUnit = Flag(ref input);
        value.Actions.CreateUnit = Flag(ref input);
        value.Actions.ChangeMoney = Flag(ref input);
        value.Actions.PlayWaveFile = Flag(ref input);
        value.Actions.MakeAggression = Flag(ref input);
        value.Actions.JustOnce = Flag(ref input);
        value.Actions.PlayCdTrack = Flag(ref input);
        value.Actions.SuppressWonderMovies = Flag(ref input);
        value.Actions.ChangeTerrain = Flag(ref input);
        value.Actions.DestroyCivilization = Flag(ref input);
        value.Actions.GiveTechnology = Flag(ref input);
        value.Actions.Consumed = Flag(ref input);
        value.UnitType = input.I32();
        value.WhoCiv = input.I32();
        value.TalkerType = input.I32();
        value.WhomCiv = input.I32();
        value.ListenerType = input.I32();
        value.Turn = input.I32();
        value.Denominator = input.I32();
        value.Technology = input.I32();
        value.MoveOwnerCiv = input.I32();
        value.MoveUnitType = input.I32();
        value.MoveCount = input.I32();
        for (int i = 0; i < 4; ++i)
        { value.MoveRectangle[i] = Point(ref input); }
        value.MoveTo = Point(ref input);
        value.AggressionWhomCiv = input.I32();
        value.AggressionWhoCiv = input.I32();
        value.CreateOwnerCiv = input.I32();
        value.CreateUnitType = input.I32();
        for (int i = 0; i < 10; ++i)
        { value.CreateLocations[i] = Point(ref input); }
        value.CreateLocationCount = input.I32();
        value.CreateVeteran = Flag(ref input);
        value.AuxiliaryScalar = input.I32();
        value.MoneyReceiverCiv = input.I32();
        value.MoneyAmount = input.I32();
        value.DenyNegotiation = Flag(ref input);
        value.CdTrack = input.I32();
        value.TerrainType = input.I32();
        for (int i = 0; i < 4; ++i)
        { value.TerrainRectangle[i] = Point(ref input); }
        value.DestroyCiv = input.I32();
        value.GiveTech = input.I32();
        value.GiveTechCiv = input.I32();
        return value;
    }
}
