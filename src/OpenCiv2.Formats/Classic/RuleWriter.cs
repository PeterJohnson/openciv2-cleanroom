using System.Globalization;
using System.Text;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Formats.Classic;

/// <summary>S04 §§3–8 rule rows and sequential section replacement. Produces an
/// unpublished image; the host owns RULES/BAK selection, replacement and failure reporting.</summary>
public static partial class ClassicRuleWriter
{
    public static byte[] EncodeAdvances(RuleTables rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var output = new StringBuilder();
        for (int i = 0; i < RuleLimits.Advances; ++i)
        {
            var row = rules.Advances[i];
            string name = row.Identity.Name;
            ValidateName(name);
            output.Append(name).Append(',').Append(' ', Math.Max(0, 19 - name.Length));
            output.Append(Number(row.AiValue)).Append(',').Append(Number(row.CivilizedAiModifier).PadLeft(2)).Append(",  ");
            output.Append(Advance(row.Prerequisites[0], true)).Append(' ').Append(Advance(row.Prerequisites[1], true)).Append(' ');
            output.Append(Number(unchecked((sbyte)row.Epoch))).Append(", ").Append(Number(unchecked((sbyte)row.Category)));
            output.Append("    ; ").Append(Advance((AdvanceReference)i, false)).Append("\r\n");
        }
        return ClassicText.EncodeWindows1252(output.ToString(), "CIVILIZE");
    }

    public static byte[] ReplaceAdvances(byte[] source, RuleTables rules)
        => ReplaceSections(source, [("CIVILIZE", EncodeAdvances(rules))]);

    public static byte[] EncodeImprovements(RuleTables rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var output = new StringBuilder();
        foreach (var row in rules.Improvements)
        {
            string name = row.Identity.Name;
            ValidateName(name);
            output.Append(name).Append(',').Append(' ', Math.Max(0, 25 - name.Length));
            output.Append(Number(row.CostRows).PadLeft(2)).Append(',').Append(Number(row.Upkeep).PadLeft(2)).Append(",    ");
            output.Append(Advance(row.Prerequisite, true)).Append("\r\n");
        }
        return ClassicText.EncodeWindows1252(output.ToString(), "IMPROVE");
    }

    public static byte[] EncodeWonderExpiry(RuleTables rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var output = new StringBuilder();
        for (int i = 0; i < RuleLimits.Wonders; ++i)
        {
            string name = rules.Improvements[i + 39].Identity.Name;
            if (name.IndexOfAny(['\0', '\r', '\n']) >= 0)
            { throw new InvalidDataException("Wonder name cannot be represented in a classic rule comment"); }
            output.Append(Advance(rules.WonderObsolescence[i], true)).Append("        ; ").Append(name).Append("\r\n");
        }
        return ClassicText.EncodeWindows1252(output.ToString(), "ENDWONDER");
    }

    public static byte[] ReplaceImprovements(byte[] source, RuleTables rules)
        => ReplaceSections(source, [("IMPROVE", EncodeImprovements(rules)), ("ENDWONDER", EncodeWonderExpiry(rules))]);

    public static byte[] EncodeTerrain(RuleTables rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var output = new StringBuilder();
        for (int i = 0; i < RuleLimits.Terrains; ++i)
        {
            var row = rules.Terrain[i];
            string name = row.Identity.Name;
            ValidateName(name);
            output.Append(name).Append(',').Append(' ', Math.Max(0, 11 - name.Length));
            output.Append(Signed(row.MovementCost)).Append(',').Append(Signed(row.DefenseFactor)).Append(",  ");
            output.Append(Signed(row.Food)).Append(',').Append(Signed(row.Shields)).Append(',').Append(Signed(row.Trade)).Append(',');
            if (i < RuleLimits.BaseTerrains)
            {
                var work = row.Work ?? throw new InvalidDataException("TERRAIN base rows require work definitions");
                Improvement(work.Irrigation, false);
                Improvement(work.Mining, true);
                output.Append("  ").Append(Terrain(work.Transformation, true)).Append("   ; ").Append(Terrain((TerrainResult)i, false));
            }
            output.Append("\r\n");
        }
        return ClassicText.EncodeWindows1252(output.ToString(), "TERRAIN");
        void Improvement(TerrainWork work, bool mining)
        {
            output.Append("   ").Append(Terrain(work.Result, true)).Append(Signed(work.YieldBonus).PadLeft(2)).Append(',');
            output.Append(Signed(work.WorkTurns).PadLeft(2)).Append(',');
            if (mining)
            { output.Append(' '); }
            output.Append(Signed(work.AiGovernmentThreshold).PadLeft(2)).Append(',');
        }
    }
    public static byte[] ReplaceTerrain(byte[] source, RuleTables rules)
        => ReplaceSections(source, [("TERRAIN", EncodeTerrain(rules))]);
    private static string Terrain(TerrainResult result, bool comma)
        => RuleLoader.TerrainCode(result) + (comma ? "," : "") + (result == TerrainResult.NoResult ? " " : "");

    public static byte[] EncodeUnits(RuleTables rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        int road = rules.Cosmic.RoadMovementMultiplier;
        if (road == 0)
        { throw new InvalidDataException("UNITS output requires a nonzero road movement multiplier"); }
        var output = new StringBuilder();
        foreach (var row in rules.Units)
        {
            string name = row.Identity.Name;
            ValidateName(name);
            output.Append(name).Append(',').Append(' ', Math.Max(0, 13 - name.Length));
            output.Append(Advance(row.ObsoleteBy, true)).Append(Signed((byte)row.Domain).PadLeft(2)).Append(", ");
            output.Append(Number(unchecked((sbyte)row.Movement) / road).PadLeft(2)).Append(".,").Append(Signed(row.Range)).Append(", ");
            output.Append(Signed(row.Attack).PadLeft(2)).Append("a,").Append(Signed(row.Defense)).Append("d,");
            if (unchecked((sbyte)row.Defense) < 10)
            { output.Append(' '); }
            output.Append(Number(unchecked((sbyte)row.HitPoints) / 10).PadLeft(2)).Append("h,").Append(Signed(row.Firepower)).Append("f, ");
            output.Append(Signed(row.CostRows).PadLeft(2)).Append(',').Append(Signed(row.Capacity)).Append(", ");
            output.Append(Signed((byte)row.Role).PadLeft(2)).Append(", ").Append(Advance(row.Prerequisite, true)).Append(' ');
            uint flags = StateConversion.EncodeUnitAbilities(row.Abilities);
            for (int bit = 14; bit >= 0; --bit)
            { output.Append((flags & (1U << bit)) != 0 ? '1' : '0'); }
            output.Append("\r\n");
        }
        return ClassicText.EncodeWindows1252(output.ToString(), "UNITS");
    }

    public static byte[] ReplaceUnits(byte[] source, RuleTables rules)
        => ReplaceSections(source, [("UNITS", EncodeUnits(rules))]);

    private sealed record SectionContent(byte[] Rows, int Offset);
    private sealed record SectionReplacement(string Header, Func<byte[], int, SectionContent> Write);
    private static byte[] ReplaceSections(byte[] source, (string Header, byte[] Rows)[] sections)
        => ReplaceSections(source, sections.Select(section => new SectionReplacement(section.Header,
            (_, offset) => new(section.Rows, offset))).ToArray());

    private static byte[] ReplaceSections(byte[] source, SectionReplacement[] sections)
    {
        ArgumentNullException.ThrowIfNull(source);
        using var output = new MemoryStream();
        int offset = 0;
        foreach (var section in sections)
        {
            bool found = false;
            byte[] header = Encoding.ASCII.GetBytes("@" + section.Header);
            while (offset < source.Length)
            {
                int start = offset;
                ReadChunk(source, ref offset);
                var chunk = source.AsSpan(start, offset - start);
                output.Write(chunk);
                if (!chunk.IsEmpty && chunk[^1] == '\n')
                { chunk = chunk[..^1]; }
                if (!chunk.IsEmpty && chunk[^1] == '\r')
                { chunk = chunk[..^1]; }
                if (TextCase.Ascii.Equal(TextReader.Trim(chunk), header))
                { found = true; break; }
            }
            if (!found)
            { throw new InvalidDataException("RULES has no subsequent " + section.Header + " section"); }
            var replacement = section.Write(source, offset);
            output.Write(replacement.Rows);
            offset = replacement.Offset;
            found = false;
            while (offset < source.Length)
            {
                int start = offset;
                if (ReadChunk(source, ref offset) <= 1)
                { output.Write(source.AsSpan(start, offset - start)); found = true; break; }
            }
            if (!found)
            { throw new InvalidDataException(section.Header + " section has no terminating separator"); }
        }
        output.Write(source.AsSpan(offset));
        return output.ToArray();
    }

    private static void ValidateName(string name)
    {
        // F03 splits tokens on commas, not semicolons or @. Preserve blanks and
        // surrounding spaces exactly; the reader applies its documented trimming.
        if (name.IndexOfAny(['\0', '\u001a', '\r', '\n', ',']) >= 0)
        { throw new InvalidDataException("Name cannot be represented as a classic rule token"); }
    }

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    private static string Signed(byte value) => Number(unchecked((sbyte)value));
    private static string Advance(AdvanceReference reference, bool comma)
    {
        string code = RuleLoader.AdvanceCode(reference);
        return code + (comma ? "," : "") + new string(' ', Math.Max(0, 3 - code.Length));
    }

    // The classic text-mode view collapses CRLF before its 255-character reads.
    // Return the logical count while keeping physical offsets for exact outer bytes.
    private static int ReadChunk(ReadOnlySpan<byte> source, ref int offset)
    {
        int count = 0;
        while (offset < source.Length && count < 255)
        {
            byte value = source[offset++];
            ++count;
            if (value == '\r' && offset < source.Length && source[offset] == '\n')
            { ++offset; value = (byte)'\n'; }
            if (value == '\n')
            { break; }
        }
        return count;
    }
}
