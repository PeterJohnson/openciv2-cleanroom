using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Formats;

public static partial class SinglePlayerReplayCodec
{
    public static long AdvanceRuleInputCost(SinglePlayerReplayInput input)
    {
        if (input is not SinglePlayerReplayInput.AdvanceRules edit)
        { return 0; }
        var writer = new Writer(MaximumTapeBytes);
        WriteAdvanceRules(writer, edit);
        return writer.Bytes().LongLength * 2;
    }
    public static string AdvanceRuleDraftSha256(OwnedList<AdvanceRuleRow> rows)
    {
        var writer = new Writer(MaximumTapeBytes);
        writer.Count(rows.Count, RuleLimits.Advances);
        foreach (var row in rows)
        { writer.Text(row.Id); writer.Text(row.Name); writer.Bool(row.Enabled); WriteAdvanceRuleValues(writer, row.Fields); }
        return Convert.ToHexStringLower(SHA256.HashData(writer.Bytes()));
    }
    private static void WriteAdvanceRuleValues(Writer writer, AdvanceRuleValues fields)
    {
        writer.I32(fields.First);
        writer.I32(fields.Second);
        writer.I32(fields.Epoch);
        writer.I32(fields.Category);
        writer.I32(fields.AiValue);
        writer.I32(fields.CivilizedAiModifier);
    }
    private static AdvanceRuleValues ReadAdvanceRuleValues(ref Reader reader) => new(reader.I32(), reader.I32(), reader.I32(), reader.I32(), reader.I32(), reader.I32());
    private static void WriteAdvanceRules(Writer w, SinglePlayerReplayInput.AdvanceRules input)
    {
        var edit = input.Edit;
        w.I32((int)edit.Kind);
        w.U64(edit.Revision);
        w.U64(edit.Session);
        w.I32(edit.Row);
        w.Bool(edit.Fields is not null);
        if (edit.Fields is { } fields)
        { WriteAdvanceRuleValues(w, fields); }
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
    private static void WriteRuleFileOutput(Writer w, RuleFileOutput output, int maximumReads = 2)
    {
        w.Count(output.Reads.Count, maximumReads);
        foreach (var read in output.Reads)
        {
            w.Text(read.Path);
            w.Bool(read.Succeeded);
            w.Bool(read.Bytes is not null);
            if (read.Bytes is { } bytes)
            { w.Count(bytes.Count, MaximumEventFileBytes); w.Raw(bytes.ToArray()); }
        }
        OptionalBool(w, output.WriteSucceeded);
        OptionalText(w, output.Destination);
        OptionalText(w, output.Backup);
        w.Bool(output.AttemptedSha256 is not null);
        if (output.AttemptedSha256 is { } hash)
        { w.Hash(hash); }
    }
    private static SinglePlayerReplayInput.AdvanceRules ReadAdvanceRules(ref Reader r)
    {
        var kind = (AdvanceRuleEditKind)r.I32();
        ulong revision = r.U64(), session = r.U64();
        int row = r.I32();
        var fields = r.Bool() ? ReadAdvanceRuleValues(ref r) : null;
        var edit = new AdvanceRuleEdit(kind, revision, session, row, fields, OptionalText(ref r), OptionalText(ref r));
        var result = new AdvanceRuleResult(ReadReceipt(ref r), r.U64(), r.Bool(), r.Bool(), OptionalBool(ref r), r.Bool());
        return new(edit, result, ReadRuleFileOutput(ref r), r.Hash(), r.Hash());
    }
    private static RuleFileOutput ReadRuleFileOutput(ref Reader r, int maximumReads = 2)
    {
        int count = r.Count(maximumReads);
        var reads = new RuleFileRead[count];
        for (int i = 0; i < count; ++i)
        {
            string path = r.Text();
            bool success = r.Bool();
            OwnedList<byte>? bytes = r.Bool() ? new(r.Raw(r.Count(MaximumEventFileBytes)).ToArray()) : null;
            reads[i] = new(path, success, bytes);
        }
        return new(new(reads), OptionalBool(ref r), OptionalText(ref r), OptionalText(ref r), r.Bool() ? r.Hash() : null);
    }
}
