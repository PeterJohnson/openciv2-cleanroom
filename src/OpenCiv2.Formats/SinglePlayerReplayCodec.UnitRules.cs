using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Formats;

public static partial class SinglePlayerReplayCodec
{
    public static long UnitRuleInputCost(SinglePlayerReplayInput input)
    {
        if (input is not SinglePlayerReplayInput.UnitRules edit)
        { return 0; }
        var writer = new Writer(MaximumTapeBytes);
        WriteUnitRules(writer, edit);
        return writer.Bytes().LongLength * 2;
    }
    public static string UnitRuleDraftSha256(OwnedList<UnitRuleRow> rows)
    {
        var writer = new Writer(MaximumTapeBytes);
        writer.Count(rows.Count, RuleLimits.UnitTypes);
        foreach (var row in rows)
        { writer.Text(row.Id); writer.Text(row.Name); WriteUnitRuleValues(writer, row.Fields); writer.U32(row.Flags); }
        return Convert.ToHexStringLower(SHA256.HashData(writer.Bytes()));
    }
    private static void WriteUnitRuleValues(Writer writer, UnitRuleValues fields)
    {
        writer.I32(fields.Prerequisite);
        writer.I32(fields.ObsoleteBy);
        writer.I32(fields.Role);
        writer.I32(fields.Domain);
        writer.I32(fields.Cost);
        writer.I32(fields.Holds);
        writer.I32(fields.Movement);
        writer.I32(fields.Range);
        writer.I32(fields.Attack);
        writer.I32(fields.Defense);
        writer.I32(fields.HitPoints);
        writer.I32(fields.Firepower);
    }
    private static UnitRuleValues ReadUnitRuleValues(ref Reader reader) => new(reader.I32(), reader.I32(), reader.I32(), reader.I32(),
        reader.I32(), reader.I32(), reader.I32(), reader.I32(), reader.I32(), reader.I32(), reader.I32(), reader.I32());
    private static void WriteUnitRules(Writer w, SinglePlayerReplayInput.UnitRules input)
    {
        var edit = input.Edit;
        w.I32((int)edit.Kind);
        w.U64(edit.Revision);
        w.U64(edit.Session);
        w.I32(edit.Row);
        w.Bool(edit.Fields is not null);
        if (edit.Fields is { } fields)
        { WriteUnitRuleValues(w, fields); }
        OptionalText(w, edit.Name);
        OptionalText(w, edit.Language);
        w.Bool(edit.Abilities is not null);
        if (edit.Abilities is { } abilities)
        { w.I32(abilities.Reply); w.U32(abilities.Flags); }
        var result = input.Result;
        WriteReceipt(w, result.Receipt);
        w.U64(result.Session);
        w.Bool(result.Open);
        w.Bool(result.ClampNotice);
        OptionalBool(w, result.Exported);
        OptionalBool(w, result.EventsExported);
        w.I32(result.RenamedReferences);
        w.Bool(result.HomeBackup);
        WriteRuleFileOutput(w, input.Output);
        WriteRuleFileOutput(w, input.EventsOutput);
        w.Hash(input.WorldSha256);
        w.Hash(input.DraftSha256);
        w.Hash(input.MediaSha256);
    }
    private static SinglePlayerReplayInput.UnitRules ReadUnitRules(ref Reader r)
    {
        var kind = (UnitRuleEditKind)r.I32();
        ulong revision = r.U64(), session = r.U64();
        int row = r.I32();
        var fields = r.Bool() ? ReadUnitRuleValues(ref r) : null;
        string? name = OptionalText(ref r), language = OptionalText(ref r);
        var abilities = r.Bool() ? new UnitRuleAbilityReply(r.I32(), r.U32()) : null;
        var edit = new UnitRuleEdit(kind, revision, session, row, fields, name, abilities, language);
        var result = new UnitRuleResult(ReadReceipt(ref r), r.U64(), r.Bool(), r.Bool(), OptionalBool(ref r), OptionalBool(ref r), r.I32(), r.Bool());
        return new(edit, result, ReadRuleFileOutput(ref r), ReadRuleFileOutput(ref r), r.Hash(), r.Hash(), r.Hash());
    }
}
