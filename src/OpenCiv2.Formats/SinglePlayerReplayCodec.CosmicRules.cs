using System.Security.Cryptography;
using OpenCiv2.Contracts;

namespace OpenCiv2.Formats;

public static partial class SinglePlayerReplayCodec
{
    public static long CosmicRuleInputCost(SinglePlayerReplayInput input)
    {
        if (input is not SinglePlayerReplayInput.CosmicRules edit)
        { return 0; }
        var writer = new Writer(MaximumTapeBytes);
        WriteCosmicRules(writer, edit);
        return writer.Bytes().LongLength * 2;
    }
    public static string CosmicRuleDraftSha256(CosmicRuleInspection inspection)
    {
        var w = new Writer(MaximumTapeBytes);
        w.Count(inspection.Rows.Count, CosmicConversion.Count);
        foreach (var row in inspection.Rows)
        { w.I32((int)row.Parameter); OptionalText(w, row.Description); w.I32(row.Saved); w.I32(row.Value); w.I32(row.Minimum); w.I32(row.Maximum); }
        return Convert.ToHexStringLower(SHA256.HashData(w.Bytes()));
    }
    private static void WriteCosmicRules(Writer w, SinglePlayerReplayInput.CosmicRules input)
    {
        var edit = input.Edit;
        w.I32((int)edit.Kind);
        w.U64(edit.Revision);
        w.U64(edit.Session);
        w.Bool(edit.Parameter.HasValue);
        if (edit.Parameter is { } parameter)
        { w.I32((int)parameter); }
        w.Bool(edit.Value.HasValue);
        if (edit.Value is { } value)
        { w.I32(value); }
        OptionalText(w, edit.Language);
        var result = input.Result;
        WriteReceipt(w, result.Receipt);
        w.U64(result.Session);
        w.Bool(result.Open);
        OptionalBool(w, result.Exported);
        w.Bool(result.HomeBackup);
        // Begin can open RULES and DEBUG through F03's search/home retries.
        WriteRuleFileOutput(w, input.Output, 8);
        w.Hash(input.WorldSha256);
        w.Hash(input.DraftSha256);
    }
    private static SinglePlayerReplayInput.CosmicRules ReadCosmicRules(ref Reader r)
    {
        var kind = (CosmicRuleEditKind)r.I32();
        ulong revision = r.U64(), session = r.U64();
        CosmicRuleParameter? parameter = r.Bool() ? (CosmicRuleParameter)r.I32() : null;
        int? value = r.Bool() ? r.I32() : null;
        var edit = new CosmicRuleEdit(kind, revision, session, parameter, value, OptionalText(ref r));
        var result = new CosmicRuleResult(ReadReceipt(ref r), r.U64(), r.Bool(), OptionalBool(ref r), r.Bool());
        return new(edit, result, ReadRuleFileOutput(ref r, 8), r.Hash(), r.Hash());
    }
}
