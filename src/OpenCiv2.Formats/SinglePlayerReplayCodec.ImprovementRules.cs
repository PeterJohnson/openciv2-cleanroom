using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Formats;

public static partial class SinglePlayerReplayCodec
{
    public static long ImprovementRuleInputCost(SinglePlayerReplayInput input)
    {
        if (input is not SinglePlayerReplayInput.ImprovementRules edit)
        { return 0; }
        var writer = new Writer(MaximumTapeBytes);
        WriteImprovementRules(writer, edit);
        return writer.Bytes().LongLength * 2;
    }
    public static string ImprovementRuleDraftSha256(OwnedList<ImprovementRuleRow> rows)
    {
        var writer = new Writer(MaximumTapeBytes);
        writer.Count(rows.Count, RuleLimits.Improvements);
        foreach (var row in rows)
        {
            writer.Text(row.Id);
            writer.Text(row.Name);
            writer.Bool(row.Wonder);
            writer.Bool(row.EditableExpiry);
            WriteImprovementRuleValues(writer, row.Fields);
        }
        return Convert.ToHexStringLower(SHA256.HashData(writer.Bytes()));
    }
    private static void WriteImprovementRuleValues(Writer writer, ImprovementRuleValues fields)
    { writer.I32(fields.Cost); writer.I32(fields.Upkeep); writer.I32(fields.Prerequisite); writer.I32(fields.Expiry); }
    private static ImprovementRuleValues ReadImprovementRuleValues(ref Reader reader)
        => new(reader.I32(), reader.I32(), reader.I32(), reader.I32());
    private static void WriteImprovementRules(Writer w, SinglePlayerReplayInput.ImprovementRules input)
    {
        var edit = input.Edit;
        w.I32((int)edit.Kind);
        w.U64(edit.Revision);
        w.U64(edit.Session);
        w.I32(edit.Row);
        w.Bool(edit.Fields is not null);
        if (edit.Fields is { } fields)
        { WriteImprovementRuleValues(w, fields); }
        OptionalText(w, edit.Name);
        OptionalText(w, edit.Language);
        var result = input.Result;
        WriteReceipt(w, result.Receipt);
        w.U64(result.Session);
        w.Bool(result.Open);
        w.Bool(result.ClampNotice);
        OptionalBool(w, result.Exported);
        w.Bool(result.HomeBackup);
        WriteRuleFileOutput(w, input.Output);
        w.Hash(input.WorldSha256);
        w.Hash(input.DraftSha256);
    }
    private static SinglePlayerReplayInput.ImprovementRules ReadImprovementRules(ref Reader r)
    {
        var kind = (ImprovementRuleEditKind)r.I32();
        ulong revision = r.U64(), session = r.U64();
        int row = r.I32();
        var fields = r.Bool() ? ReadImprovementRuleValues(ref r) : null;
        var edit = new ImprovementRuleEdit(kind, revision, session, row, fields, OptionalText(ref r), OptionalText(ref r));
        var result = new ImprovementRuleResult(ReadReceipt(ref r), r.U64(), r.Bool(), r.Bool(), OptionalBool(ref r), r.Bool());
        return new(edit, result, ReadRuleFileOutput(ref r), r.Hash(), r.Hash());
    }
}
