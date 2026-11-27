using System.Security.Cryptography;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.IO;
using City = OpenCiv2.Core.State.City;

namespace OpenCiv2.Formats;

/// <summary>Owned full entity backing and scan bounds. Installation preserves every token;
/// the enclosing continuation must install matching process token counters before play.</summary>
public sealed class NativeEntities
{
    private readonly Unit[] units;
    private readonly City[] cities;
    private readonly int unitEnd, cityEnd;
    internal NativeEntities(Unit[] units, City[] cities, int unitEnd, int cityEnd)
    { this.units = units; this.cities = cities; this.unitEnd = unitEnd; this.cityEnd = cityEnd; }
    public void Apply(EntityPools target)
    {
        ArgumentNullException.ThrowIfNull(target);
        units.AsSpan().CopyTo(target.Units.Storage);
        cities.AsSpan().CopyTo(target.Cities.Storage);
        target.Units.SetEnd(unitEnd);
        target.Cities.SetEnd(cityEnd);
    }
}

/// <summary>Native logical unit/city backing, independent of F06's narrowing and load
/// transformations. Structural admission is separate from the complete owner's invariants.</summary>
public static class NativeEntityCodec
{
    public const int MaximumNameUnits = 65536, MaximumBytes = 40 * 1024 * 1024;
    private static ReadOnlySpan<byte> Magic => "OC2ENT01"u8;
    public static byte[] Encode(EntityPools entities)
    {
        ArgumentNullException.ThrowIfNull(entities);
        var output = new ByteWriter();
        output.Append(Magic);
        output.I32(entities.Units.End);
        output.I32(entities.Cities.End);
        foreach (ref readonly var unit in entities.Units.Storage)
        { Write(output, unit); }
        foreach (ref readonly var city in entities.Cities.Storage)
        { Write(output, city); }
        if (output.Count + 32 > MaximumBytes)
        { throw new InvalidDataException("Native entity budget exceeded"); }
        output.Append(SHA256.HashData(output.ToArray()));
        return output.ToArray();
    }
    public static NativeEntities Decode(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length is < 48 or > MaximumBytes || !bytes.StartsWith(Magic))
        { throw new InvalidDataException("Unsupported native entity component"); }
        if (!SHA256.HashData(bytes[..^32]).AsSpan().SequenceEqual(bytes[^32..]))
        { throw new InvalidDataException("Native entity integrity failure"); }
        try
        {
            var input = new ByteReader(bytes[..^32]);
            input.Take(8);
            int unitEnd = input.I32(), cityEnd = input.I32();
            if (unitEnd is < 0 or > EntityLimits.Units || cityEnd is < 0 or > EntityLimits.Cities)
            { throw new InvalidDataException("Native entity scan exceeds backing"); }
            var units = new Unit[EntityLimits.Units];
            var cities = new City[EntityLimits.Cities];
            for (int i = 0; i < units.Length; ++i)
            { units[i] = ReadUnit(ref input); }
            for (int i = 0; i < cities.Length; ++i)
            { cities[i] = ReadCity(ref input); }
            if (!input.Remaining.IsEmpty)
            { throw new InvalidDataException("Trailing native entity bytes"); }
            return new(units, cities, unitEnd, cityEnd);
        }
        catch (DecodeException error) { throw new InvalidDataException("Truncated native entity component", error); }
    }
    private static void Write(ByteWriter output, in Unit value)
    {
        output.U32(value.Token.Value);
        Point(output, value.Position);
        output.U16(StateConversion.EncodeUnitStatus(value.Flags));
        output.U8(value.Type.Value);
        output.U8(value.Owner.Value);
        output.U8(StateConversion.EncodeCivilizations(value.Visibility));
        output.U8(value.MovesUsed);
        output.U8(value.Damage);
        output.U8(value.LastDirection);
        output.U8(value.AiTask);
        output.U8(value.Counter);
        output.U8(value.AuxiliaryTimer);
        output.I8((sbyte)value.Orders);
        Slot(output, value.Home?.Value);
        Point(output, value.Destination);
        Slot(output, value.Carrier?.Value);
        Slot(output, value.Previous?.Value);
        Slot(output, value.Next?.Value);
    }
    private static Unit ReadUnit(ref ByteReader input)
    {
        var value = new Unit();
        value.Token = new(input.U32());
        value.Position = Point(ref input);
        value.Flags = StateConversion.DecodeUnitStatus(input.U16());
        value.Type = new(input.U8());
        value.Owner = new(input.U8());
        value.Visibility = StateConversion.DecodeCivilizations(input.U8());
        value.MovesUsed = input.U8();
        value.Damage = input.U8();
        value.LastDirection = input.U8();
        value.AiTask = input.U8();
        value.Counter = input.U8();
        value.AuxiliaryTimer = input.U8();
        value.Orders = (UnitOrder)input.I8();
        value.Home = CitySlot(ref input);
        value.Destination = Point(ref input);
        value.Carrier = UnitSlot(ref input);
        value.Previous = UnitSlot(ref input);
        value.Next = UnitSlot(ref input);
        return value;
    }

    private static void Write(ByteWriter output, in City value)
    {
        output.U32(value.Token.Value);
        Point(output, value.Position);
        output.U32(StateConversion.EncodeCityStatus(value.Flags));
        output.U8(value.Owner.Value);
        output.U8(value.Founder.Value);
        output.I8(value.Size);
        output.U8(value.TurnsCaptured);
        output.U8(StateConversion.EncodeCivilizations(value.KnownTo));
        for (int i = 0; i < 8; ++i)
        { output.U8(value.RememberedSize[i]); }
        for (int i = 0; i < 16; ++i)
        { output.I32((int)value.Specialists[i]); }
        output.U8(value.SpecialistCount);
        output.I16(value.FoodBox);
        output.I16(value.ShieldBox);
        output.I16(value.BaseTrade);
        Text(output, value.Name);
        for (int tile = 0; tile < 21; ++tile)
        { Flag(output, value.WorkedTiles.Contains(tile)); }
        for (int item = 0; item < 40; ++item)
        { Flag(output, value.Improvements.Contains(item)); }
        output.I8(value.Production);
        output.U8(value.RouteCount);
        for (int i = 0; i < 3; ++i)
        { output.I8(value.Supplies[i]); }
        for (int i = 0; i < 3; ++i)
        { output.I8(value.Demands[i]); }
        for (int i = 0; i < 3; ++i)
        { output.I8(value.RouteGoods[i]); }
        for (int i = 0; i < 3; ++i)
        { Slot(output, value.RoutePartners[i]?.Value); }
        output.I16(value.Science);
        output.I16(value.Tax);
        output.I16(value.Trade);
        output.U8(value.TotalFood);
        output.U8(value.TotalShields);
        output.U8(value.Happy);
        output.U8(value.Unhappy);
    }
    private static City ReadCity(ref ByteReader input)
    {
        var value = new City();
        value.Token = new(input.U32());
        value.Position = Point(ref input);
        value.Flags = CityFlags(ref input);
        value.Owner = new(input.U8());
        value.Founder = new(input.U8());
        value.Size = input.I8();
        value.TurnsCaptured = input.U8();
        value.KnownTo = StateConversion.DecodeCivilizations(input.U8());
        for (int i = 0; i < 8; ++i)
        { value.RememberedSize[i] = input.U8(); }
        for (int i = 0; i < 16; ++i)
        { value.Specialists[i] = (SpecialistKind)input.I32(); }
        value.SpecialistCount = input.U8();
        value.FoodBox = input.I16();
        value.ShieldBox = input.I16();
        value.BaseTrade = input.I16();
        value.Name = Text(ref input)!;
        value.WorkedTiles = Work(ref input);
        value.Improvements = Improvements(ref input);
        value.Production = input.I8();
        value.RouteCount = input.U8();
        for (int i = 0; i < 3; ++i)
        { value.Supplies[i] = input.I8(); }
        for (int i = 0; i < 3; ++i)
        { value.Demands[i] = input.I8(); }
        for (int i = 0; i < 3; ++i)
        { value.RouteGoods[i] = input.I8(); }
        for (int i = 0; i < 3; ++i)
        { value.RoutePartners[i] = CitySlot(ref input); }
        value.Science = input.I16();
        value.Tax = input.I16();
        value.Trade = input.I16();
        value.TotalFood = input.U8();
        value.TotalShields = input.U8();
        value.Happy = input.U8();
        value.Unhappy = input.U8();
        return value;
    }

    private static void Flag(ByteWriter output, bool value) => output.U8(value ? (byte)1 : (byte)0);
    private static bool Flag(ref ByteReader input) => input.U8() switch
    { 0 => false, 1 => true, _ => throw new InvalidDataException("Noncanonical native entity flag") };
    private static void Point(ByteWriter output, MapPoint value) { output.I32(value.X); output.I32(value.Y); }
    private static MapPoint Point(ref ByteReader input) => new(input.I32(), input.I32());
    private static void Slot(ByteWriter output, ushort? value)
    { Flag(output, value.HasValue); if (value is { } slot) { output.U16(slot); } }
    private static UnitSlot? UnitSlot(ref ByteReader input) => Flag(ref input) ? new(input.U16()) : null;
    private static CitySlot? CitySlot(ref ByteReader input) => Flag(ref input) ? new(input.U16()) : null;
    private static CityStatus CityFlags(ref ByteReader input)
    {
        uint flags = input.U32();
        if ((flags & ~StateConversion.CityStatusMask) != 0)
        { throw new InvalidDataException("Unassigned native city status bits"); }
        return StateConversion.DecodeCityStatus(flags);
    }
    private static CityWorkSet Work(ref ByteReader input)
    {
        CityWorkSet result = default;
        for (int i = 0; i < 21; ++i)
        { result = result.With(i, Flag(ref input)); }
        return result;
    }
    private static ImprovementSet Improvements(ref ByteReader input)
    {
        ImprovementSet result = default;
        for (int i = 0; i < 40; ++i)
        { result = result.With(i, Flag(ref input)); }
        return result;
    }
    private static void Text(ByteWriter output, string? value)
    {
        if (value is null)
        { output.I32(-1); return; }
        if (value.Length > MaximumNameUnits)
        { throw new InvalidDataException("Native city name exceeds text budget"); }
        output.I32(value.Length);
        foreach (char unit in value)
        { output.U16(unit); }
    }
    private static string? Text(ref ByteReader input)
    {
        int count = input.I32();
        if (count == -1)
        { return null; }
        if (count is < 0 or > MaximumNameUnits)
        { throw new InvalidDataException("Invalid native city name length"); }
        var bytes = input.Take(count * 2);
        var reader = new ByteReader(bytes);
        var chars = new char[count];
        for (int i = 0; i < chars.Length; ++i)
        { chars[i] = (char)reader.U16(); }
        return new(chars);
    }
}
