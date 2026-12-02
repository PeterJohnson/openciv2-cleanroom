using System.Security.Cryptography;
using OpenCiv2.Contracts;

namespace OpenCiv2.Formats;

public static partial class SinglePlayerReplayCodec
{
    public static long TribeRuleInputCost(SinglePlayerReplayInput input)
    {
        if (input is not SinglePlayerReplayInput.TribeRules edit)
        { return 0; }
        var writer = new Writer(MaximumTapeBytes);
        WriteTribeRules(writer, edit);
        return writer.Bytes().LongLength * 2;
    }
    public static string TribeRuleDraftSha256(TribeRuleInspection inspection)
    {
        var w = new Writer(MaximumTapeBytes);
        w.Count(inspection.Rows.Count, RuleLimits.Tribes);
        foreach (var row in inspection.Rows)
        { w.Text(row.Id); w.Text(row.Plural); w.Text(row.Adjective); WriteTribeRuleValues(w, row.Fields); }
        w.Count(inspection.Governments.Count, RuleLimits.Governments);
        foreach (var row in inspection.Governments)
        { w.Text(row.Id); w.Text(row.Name); w.Text(row.MaleTitle); w.Text(row.FemaleTitle); }
        w.Count(inspection.Commodities.Count, RuleLimits.Commodities);
        foreach (var row in inspection.Commodities)
        { w.Text(row.Id); w.Text(row.Name); }
        return Convert.ToHexStringLower(SHA256.HashData(w.Bytes()));
    }
    private static void WriteTribeRuleValues(Writer w, TribeRuleValues fields)
    { w.I32(fields.CityStyle); w.I32(fields.Attack); w.I32(fields.Expansion); w.I32(fields.Civilization); }
    private static TribeRuleValues ReadTribeRuleValues(ref Reader r) => new(r.I32(), r.I32(), r.I32(), r.I32());
    private static void WriteTribeRules(Writer w, SinglePlayerReplayInput.TribeRules input)
    {
        var edit = input.Edit;
        w.I32((int)edit.Kind);
        w.U64(edit.Revision);
        w.U64(edit.Session);
        w.I32(edit.Row);
        w.Bool(edit.Fields is not null);
        if (edit.Fields is { } fields)
        { WriteTribeRuleValues(w, fields); }
        OptionalText(w, edit.Name);
        OptionalText(w, edit.Language);
        var result = input.Result;
        WriteReceipt(w, result.Receipt);
        w.U64(result.Session);
        w.Bool(result.Open);
        w.I32((int)result.CityOutput);
        OptionalBool(w, result.Exported);
        w.Bool(result.HomeBackup);
        WriteRuleFileOutput(w, input.Output);
        WriteRuleFileOutput(w, input.CityOutput);
        w.Hash(input.WorldSha256);
        w.Hash(input.DraftSha256);
    }
    private static SinglePlayerReplayInput.TribeRules ReadTribeRules(ref Reader r)
    {
        var kind = (TribeRuleEditKind)r.I32();
        ulong revision = r.U64(), session = r.U64();
        int row = r.I32();
        var fields = r.Bool() ? ReadTribeRuleValues(ref r) : null;
        var edit = new TribeRuleEdit(kind, revision, session, row, fields, OptionalText(ref r), OptionalText(ref r));
        var result = new TribeRuleResult(ReadReceipt(ref r), r.U64(), r.Bool(), (CityNameOutput)r.I32(), OptionalBool(ref r), r.Bool());
        return new(edit, result, ReadRuleFileOutput(ref r), ReadRuleFileOutput(ref r), r.Hash(), r.Hash());
    }
}
