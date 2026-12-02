using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Formats;

public static partial class SinglePlayerReplayCodec
{
    public static long TerrainRuleInputCost(SinglePlayerReplayInput input)
    {
        if (input is not SinglePlayerReplayInput.TerrainRules edit)
        { return 0; }
        var writer = new Writer(MaximumTapeBytes);
        WriteTerrainRules(writer, edit);
        return writer.Bytes().LongLength * 2;
    }
    public static string TerrainRuleDraftSha256(OwnedList<TerrainRuleRow> rows)
    {
        var writer = new Writer(MaximumTapeBytes);
        writer.Count(rows.Count, RuleLimits.Terrains);
        foreach (var row in rows)
        {
            writer.Text(row.Id);
            writer.Text(row.Name);
            writer.Bool(row.BaseTerrain);
            writer.Bool(row.Selectable);
            WriteTerrainRuleValues(writer, row.Fields);
        }
        return Convert.ToHexStringLower(SHA256.HashData(writer.Bytes()));
    }
    private static void WriteTerrainRuleValues(Writer writer, TerrainRuleValues fields)
    {
        writer.I32(fields.Movement);
        writer.I32(fields.Defense);
        writer.I32(fields.Food);
        writer.I32(fields.Shields);
        writer.I32(fields.Trade);
        writer.I32(fields.IrrigationResult);
        writer.I32(fields.IrrigationBonus);
        writer.I32(fields.IrrigationTime);
        writer.I32(fields.IrrigationGovernment);
        writer.I32(fields.MiningResult);
        writer.I32(fields.MiningBonus);
        writer.I32(fields.MiningTime);
        writer.I32(fields.MiningGovernment);
        writer.I32(fields.Transformation);
    }
    private static TerrainRuleValues ReadTerrainRuleValues(ref Reader reader)
        => new(reader.I32(), reader.I32(), reader.I32(), reader.I32(), reader.I32(), reader.I32(), reader.I32(), reader.I32(), reader.I32(), reader.I32(), reader.I32(), reader.I32(), reader.I32(), reader.I32());
    private static void WriteTerrainRules(Writer w, SinglePlayerReplayInput.TerrainRules input)
    {
        var edit = input.Edit;
        w.I32((int)edit.Kind);
        w.U64(edit.Revision);
        w.U64(edit.Session);
        w.I32(edit.Row);
        w.Bool(edit.Fields is not null);
        if (edit.Fields is { } fields)
        { WriteTerrainRuleValues(w, fields); }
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
    private static SinglePlayerReplayInput.TerrainRules ReadTerrainRules(ref Reader r)
    {
        var kind = (TerrainRuleEditKind)r.I32();
        ulong revision = r.U64(), session = r.U64();
        int row = r.I32();
        var fields = r.Bool() ? ReadTerrainRuleValues(ref r) : null;
        var edit = new TerrainRuleEdit(kind, revision, session, row, fields, OptionalText(ref r), OptionalText(ref r));
        var result = new TerrainRuleResult(ReadReceipt(ref r), r.U64(), r.Bool(), r.Bool(), OptionalBool(ref r), r.Bool());
        return new(edit, result, ReadRuleFileOutput(ref r), r.Hash(), r.Hash());
    }
}
