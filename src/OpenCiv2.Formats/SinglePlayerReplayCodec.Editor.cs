using OpenCiv2.Contracts;

namespace OpenCiv2.Formats;

public static partial class SinglePlayerReplayCodec
{
    private static void WriteCivilizationEdit(Writer writer, CivilizationWorldEdit edit, bool names)
    {
        writer.I32((int)edit.Kind);
        writer.U64(edit.Revision);
        writer.Bool(edit.Civilization is not null);
        if (edit.Civilization is { } civilization)
        { writer.U8(civilization.Value); }
        writer.I32(edit.Value);
        writer.Bool(edit.Other is not null);
        if (edit.Other is { } other)
        { writer.U8(other.Value); }
        writer.Bool(edit.Treaties is not null);
        if (edit.Treaties is { } treaties)
        {
            writer.Bool(treaties.Contact);
            writer.Bool(treaties.Ceasefire);
            writer.Bool(treaties.Peace);
            writer.Bool(treaties.Alliance);
            writer.Bool(treaties.War);
            writer.Bool(treaties.Vendetta);
            writer.Bool(treaties.Embassy);
        }
        if (names)
        {
            writer.Bool(edit.Names is not null);
            if (edit.Names is { } value)
            { writer.Text(value.Leader); writer.Text(value.Plural); writer.Text(value.Adjective); }
        }
    }
    private static CivilizationWorldEdit ReadCivilizationEdit(ref Reader reader, bool names)
    {
        var kind = (CivilizationWorldEditKind)reader.I32();
        ulong revision = reader.U64();
        CivilizationSlot? civilization = reader.Bool() ? new(reader.U8()) : null;
        int value = reader.I32();
        CivilizationSlot? other = reader.Bool() ? new(reader.U8()) : null;
        EditorTreatyChoices? treaties = reader.Bool() ? new(reader.Bool(), reader.Bool(), reader.Bool(), reader.Bool(), reader.Bool(), reader.Bool(), reader.Bool()) : null;
        CivilizationNameValues? text = names && reader.Bool() ? new(reader.Text(), reader.Text(), reader.Text()) : null;
        return new(kind, revision, civilization, value, other, treaties, text);
    }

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
