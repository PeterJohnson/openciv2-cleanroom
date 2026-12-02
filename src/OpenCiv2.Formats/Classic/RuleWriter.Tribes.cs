using System.Text;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Formats.Classic;

public static partial class ClassicRuleWriter
{
    public static byte[] EncodeGovernments(RuleTables rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var output = new StringBuilder();
        foreach (var row in rules.Governments)
        {
            AppendName(output, row.Identity.Name, 15);
            AppendName(output, row.Titles.Male, 12);
            ValidateName(row.Titles.Female);
            output.Append(row.Titles.Female).Append("\r\n");
        }
        return ClassicText.EncodeWindows1252(output.ToString(), "GOVERNMENTS");
    }
    public static byte[] EncodeCommodities(RuleTables rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var output = new StringBuilder();
        foreach (var row in rules.Commodities)
        { ValidateName(row.Name); output.Append(row.Name).Append(",\r\n"); }
        return ClassicText.EncodeWindows1252(output.ToString(), "CARAVAN");
    }

    /// <summary>S04 §§7–8: registration order is significant; LEADERS consumes 21
    /// source rows before the shared separator scan. It retains old gender and title tails.</summary>
    public static byte[] ReplaceTribes(byte[] source, RuleState rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return ReplaceSections(source, new SectionReplacement[]
        {
            new("GOVERNMENTS", (_, offset) => new(EncodeGovernments(rules.Definitions), offset)),
            new("LEADERS", (bytes, offset) => EncodeLeaderRows(bytes, offset, rules)),
            new("CARAVAN", (_, offset) => new(EncodeCommodities(rules.Definitions), offset))
        });
    }
    private static SectionContent EncodeLeaderRows(byte[] source, int offset, RuleState rules)
    {
        var stream = new MemoryTextStream(source);
        if (!stream.Seek(offset))
        { throw new InvalidDataException("Invalid LEADERS source offset"); }
        var workspace = new TextWorkspace();
        using var reader = new TextReader(workspace, new("", "", ""), new((_, _) => new("RULES.TXT", stream)), TextCase.Ascii);
        if (!reader.OpenSource("", "RULES.TXT"))
        { throw new InvalidDataException("LEADERS source unavailable"); }
        using var output = new MemoryStream();
        try
        {
            for (int i = 0; i < RuleLimits.Tribes; ++i)
            {
                if (!reader.NextLine())
                { throw new InvalidDataException("LEADERS requires 21 source rows"); }
                reader.NextToken();
                reader.NextToken();
                int gender = Math.Clamp(reader.NextInteger(), 0, 1);
                reader.NextInteger();
                reader.NextInteger();
                reader.NextToken();
                reader.NextToken();
                reader.NextInteger();
                reader.NextInteger();
                reader.NextInteger();
                // F03 trims the line, but the remaining cursor retains its exact bytes,
                // including spacing, comments and repeated custom-title triples.
                byte[] tail = workspace.Line[workspace.Cursor!.Value..].ToArray();
                var live = rules.Leaders[i];
                var row = new StringBuilder();
                AppendName(row, live.Names[0].Text, 13);
                AppendName(row, live.Names[1].Text, 20);
                row.Append(Number(gender)).Append(", ").Append(Number(live.Color)).Append(", ").Append(Number(live.CityStyle)).Append(", ");
                AppendName(row, live.Plural.Text, 12);
                AppendName(row, live.Adjective.Text, 11);
                row.Append(Number(live.Attack).PadLeft(2)).Append(", ").Append(Number(live.Expand).PadLeft(2)).Append(", ");
                row.Append(Number(live.Civilize).PadLeft(2)).Append(',');
                output.Write(ClassicText.EncodeWindows1252(row.ToString(), "LEADERS"));
                output.Write(tail);
                output.Write("\r\n"u8);
            }
        }
        catch (TextException error) { throw new InvalidDataException("Invalid LEADERS source text", error); }
        return new(output.ToArray(), stream.Position);
    }
    private static void AppendName(StringBuilder output, string name, int width)
    { ValidateName(name); output.Append(name).Append(',').Append(' ', Math.Max(0, width - name.Length)); }
}
