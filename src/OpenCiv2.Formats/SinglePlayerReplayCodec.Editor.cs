using OpenCiv2.Contracts;

namespace OpenCiv2.Formats;

public static partial class SinglePlayerReplayCodec
{
    // v7 adds an explicit scenario-audit presence byte after the version. Editor inputs
    // retain rejected values too; semantic admission belongs to the host, not this codec.
    private static void WriteEdit(Writer writer, WorldEdit edit)
    {
        writer.I32((int)edit.Kind);
        writer.I32(edit.Value);
        writer.Bool(edit.Unit is not null);
        if (edit.Unit is { } unit)
        {
            writer.U16(unit.Slot.Value);
            writer.U32(unit.Token.Value);
        }
        WriteCity(writer, edit.City);
        WriteCity(writer, edit.Source);
        writer.Bool(edit.Owner is not null);
        if (edit.Owner is { } owner)
        {
            writer.U8(owner.Value);
        }
    }
    private static void WriteCity(Writer writer, CityTarget? city)
    {
        writer.Bool(city is not null);
        if (city is { } target)
        {
            writer.U16(target.Slot.Value);
            writer.U32(target.Token.Value);
        }
    }
    private static CityTarget? ReadCity(ref Reader reader) => reader.Bool()
        ? new(new(reader.U16()), new(reader.U32())) : null;
    private static WorldEdit ReadEdit(ref Reader reader)
    {
        var kind = (WorldEditKind)reader.I32();
        int value = reader.I32();
        UnitTarget? unit = reader.Bool() ? new(new(reader.U16()), new(reader.U32())) : null;
        var city = ReadCity(ref reader);
        var source = ReadCity(ref reader);
        CivilizationSlot? owner = reader.Bool() ? new(reader.U8()) : null;
        return new(kind, value, unit, city, source, owner);
    }
}
