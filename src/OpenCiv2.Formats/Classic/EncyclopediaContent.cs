using System.Globalization;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Formats.Classic;

public sealed record ClassicEncyclopediaEntry(EncyclopediaKind Kind, int Item, int Description, string Name);
public sealed record ClassicEncyclopediaSection(EncyclopediaKind Kind, string? Source);
public sealed record ClassicEncyclopediaCatalog(OwnedList<ClassicEncyclopediaEntry> Entries,
    OwnedList<ClassicEncyclopediaSection> Sections);
public sealed record ClassicEncyclopediaText(string? Text, string? Source);
public sealed record ClassicAdvanceFact(int Row, string Text);
public sealed record ClassicAdvanceFacts(OwnedList<ClassicAdvanceFact> Facts, string? ExpirationPrefix, string? Source);

/// <summary>P08 §§2/11/12/14 through the F03 section/fallback resolver. Results are owned
/// content, never world knowledge. The caller supplies captured resources, current rules,
/// the terrain abbreviation profile and label 704. Scenario presence gates belong to the reader's host.</summary>
public static class ClassicEncyclopediaContent
{
    private const int MaximumScanBytes = 16 * 1024 * 1024;
    public const int MaximumDescriptionCharacters = 4095;
    private static readonly (EncyclopediaKind Kind, string Section, int First, int End, bool SkipZero)[] Indices = [
        (EncyclopediaKind.Advance, "@ADVANCE_INDEX", 0, RuleLimits.Advances, false),
        (EncyclopediaKind.Improvement, "@IMPROVEMENT_INDEX", 1, 39, true),
        (EncyclopediaKind.Wonder, "@WONDER_INDEX", 39, RuleLimits.Improvements, false),
        (EncyclopediaKind.Unit, "@UNIT_INDEX", 0, RuleLimits.UnitTypes, false),
        (EncyclopediaKind.Government, "@GOVERNMENT_INDEX", 0, RuleLimits.Governments, false),
        (EncyclopediaKind.Terrain, "@TERRAIN_INDEX", 0, RuleLimits.Terrains, false)
    ];

    private static ContentException Invalid(string section, string message) => new("invalid-content", "DESCRIBE/PEDIA/" + section, message);
    private static bool Open(TextReader reader, string file, string section) => reader.Open(file, Encoding.ASCII.GetBytes(section));
    private static string Text(TextReader reader) => ClassicText.DecodeWindows1252(reader.Line, reader.SourcePath);
    private static bool Next(TextReader reader, ref int bytes)
    {
        bool found = reader.NextLine();
        if (found && (bytes += reader.Line.Length + 1) > MaximumScanBytes)
        { throw new ContentException("resource-limit", reader.SourcePath, "encyclopedia scan exceeds 16 MiB"); }
        return found;
    }

    public static ClassicEncyclopediaCatalog Load(TextReader reader, RuleDefinitions rules,
        Func<int, string> terrainAbbreviation, string shieldLabel)
    {
        ArgumentNullException.ThrowIfNull(terrainAbbreviation);
        ArgumentNullException.ThrowIfNull(shieldLabel);
        List<ClassicEncyclopediaEntry> entries = [];
        List<ClassicEncyclopediaSection> sections = [];
        try
        {
            foreach (var (kind, section, first, end, skipZero) in Indices)
            {
                if (!Open(reader, "DESCRIBE", section))
                { sections.Add(new(kind, null)); continue; }
                sections.Add(new(kind, reader.SourcePath));
                if (skipZero && !reader.NextLine())
                { throw Invalid(section, "missing improvement-zero row"); }
                int item = first;
                for (; ; ++item)
                {
                    if (!reader.NextLine() || reader.Line.StartsWith("@"u8))
                    { throw Invalid(section, "index has no -2 terminator"); }
                    int description = reader.NextInteger();
                    if (description == -2)
                    { break; }
                    if (item >= end || description < -1)
                    { throw Invalid(section, "index exceeds its rule domain or uses an invalid description identity"); }
                    bool eligible = kind switch
                    {
                        EncyclopediaKind.Advance => rules.Advances[item].Enabled,
                        EncyclopediaKind.Improvement or EncyclopediaKind.Wonder => rules.Improvements[item].Prerequisite >= AdvanceReference.None,
                        EncyclopediaKind.Unit => rules.Units[item].Prerequisite >= AdvanceReference.None,
                        EncyclopediaKind.Terrain => item != 24,
                        _ => true
                    };
                    if (!eligible)
                    { continue; }
                    string name = RuleText.Display(kind switch
                    {
                        EncyclopediaKind.Advance => rules.Advances[item].Identity.Name,
                        EncyclopediaKind.Improvement or EncyclopediaKind.Wonder => rules.Improvements[item].Identity.Name,
                        EncyclopediaKind.Unit => rules.Units[item].Identity.Name,
                        EncyclopediaKind.Terrain => rules.Terrain[item].Identity.Name,
                        _ => rules.Governments[item].Identity.Name
                    });
                    if (kind == EncyclopediaKind.Terrain && item >= 13 && terrainAbbreviation(item) == "Gls")
                    { name += " " + shieldLabel; }
                    entries.Add(new(kind, item, description, name));
                }
                reader.Close();
            }
            const string concepts = "CONCEPT_DESCRIPTIONS";
            if (!Open(reader, "DESCRIBE", concepts))
            { sections.Add(new(EncyclopediaKind.Concept, null)); }
            else
            {
                sections.Add(new(EncyclopediaKind.Concept, reader.SourcePath));
                int item = 0, bytes = 0;
                for (; ; )
                {
                    if (!Next(reader, ref bytes))
                    { throw Invalid(concepts, "concept list has no terminating marker"); }
                    if (reader.Line.StartsWith("@@"u8))
                    { entries.Add(new(EncyclopediaKind.Concept, item, item++, Text(reader)[2..])); }
                    else if (reader.Line.StartsWith("@"u8))
                    { break; }
                }
            }
            return new(new(entries), new(sections));
        }
        finally { reader.Close(); }
    }

    public static ClassicEncyclopediaText Description(TextReader reader, EncyclopediaKind kind, int description)
    {
        string section = kind == EncyclopediaKind.Concept ? "CONCEPT_DESCRIPTIONS"
            : Indices.FirstOrDefault(i => i.Kind == kind).Section
                ?? throw new ArgumentOutOfRangeException(nameof(kind));
        if (description == -1)
        { return new(null, null); }
        ArgumentOutOfRangeException.ThrowIfNegative(description);
        try
        {
            if (!Open(reader, "DESCRIBE", section))
            { return new(null, null); }
            string source = reader.SourcePath;
            int remaining = description, bytes = 0;
            while (Next(reader, ref bytes))
            {
                if (reader.Line.StartsWith("@@"u8))
                {
                    if (remaining-- == 0)
                    { return new(DescriptionBody(reader), source); }
                }
                else if (reader.Line.StartsWith("@"u8))
                { break; }
            }
            return new(null, source);
        }
        finally { reader.Close(); }
    }

    private static string DescriptionBody(TextReader reader)
    {
        var output = new StringBuilder();
        bool start = true, comment = false;
        int bytes = 0;
        while (output.Length < MaximumDescriptionCharacters)
        {
            var read = reader.ReadUntrimmed();
            if (read.Status == TextReadStatus.Failure)
            { throw Invalid("description", "description stream read failed"); }
            if (read.Status == TextReadStatus.End)
            { break; }
            if ((bytes += read.Characters.Count) > MaximumScanBytes)
            { throw new ContentException("resource-limit", reader.SourcePath, "description scan exceeds 16 MiB"); }
            var raw = read.Characters.ToArray();
            if (start && raw[0] == '@')
            { break; }
            if (start)
            { comment = raw[0] == ';'; }
            bool newline = raw[^1] == '\n';
            if (!comment)
            {
                string value = ClassicText.DecodeWindows1252(newline ? raw.AsSpan(0, raw.Length - 1) : raw, reader.SourcePath)
                    + (newline ? "\r\n" : "");
                output.Append(value.AsSpan(0, Math.Min(value.Length, MaximumDescriptionCharacters - output.Length)));
            }
            start = newline;
        }
        return output.ToString();
    }

    public static ClassicEncyclopediaText ImprovementFacts(TextReader reader, int item)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(item, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(item, RuleLimits.Improvements);
        string section = "PEDIAIMPROVE" + item.ToString(CultureInfo.InvariantCulture);
        try
        {
            if (!Open(reader, "PEDIA", section))
            { return new("", null); }
            string source = reader.SourcePath;
            var output = new StringBuilder();
            int bytes = 0;
            while (Next(reader, ref bytes))
            {
                string line = Text(reader);
                if (line.StartsWith('@'))
                { return new(output.ToString(), source); }
                if (line.Length == 0 || line.StartsWith(';'))
                { continue; }
                line = line.TrimStart('^', '*').Trim(' ', '\t');
                if (output.Length != 0)
                { output.Append(' '); }
                output.Append(line);
            }
            throw Invalid(section, "facts have no terminating marker");
        }
        finally { reader.Close(); }
    }

    public static ClassicEncyclopediaText UnitFacts(TextReader reader, UnitAbilities abilities)
    {
        try
        {
            if (!Open(reader, "PEDIA", "PEDIAUNITFACTS"))
            { return new("", null); }
            string source = reader.SourcePath;
            var output = new StringBuilder();
            uint flags = StateConversion.EncodeUnitAbilities(abilities);
            for (int bit = 0; bit < 15; ++bit)
            {
                if (!reader.NextLine())
                { throw Invalid("PEDIAUNITFACTS", "requires all fifteen fact rows"); }
                if ((flags & (1 << bit)) == 0)
                { continue; }
                string line = Text(reader);
                if (line.Length == 0)
                { throw Invalid("PEDIAUNITFACTS", "selected empty fact has no established character-one text"); }
                output.Append(line.AsSpan(1)).Append(' ');
            }
            return new(output.ToString(), source);
        }
        finally { reader.Close(); }
    }

    public static ClassicAdvanceFacts AdvanceFacts(TextReader reader, int advance, bool showStandardFacts)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(advance);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(advance, RuleLimits.Advances);
        try
        {
            if (!Open(reader, "PEDIA", "PEDIACIVFACTS"))
            { return new(new([]), null, null); }
            string source = reader.SourcePath;
            List<ClassicAdvanceFact> facts = [];
            for (int row = 0; row < 12; ++row)
            {
                if (!reader.NextLine())
                { throw Invalid("PEDIACIVFACTS", "requires twelve facts and an expiration prefix"); }
                bool applies = row switch
                {
                    0 => advance is 54 or 15 or 31 or 71 or 21,
                    1 => advance == 18,
                    2 => advance == 66,
                    3 => advance == 67,
                    4 => advance == 70,
                    5 => advance == 56,
                    6 => advance == 24,
                    7 => advance == 89,
                    8 => advance == 59,
                    9 => advance == 32,
                    10 => advance == 60,
                    _ => advance == 15
                };
                if (!showStandardFacts || !applies)
                { continue; }
                string line = Text(reader);
                facts.Add(new(row, line.StartsWith('^') ? line[1..] : line));
            }
            if (!reader.NextLine())
            { throw Invalid("PEDIACIVFACTS", "missing expiration prefix"); }
            string prefix = Text(reader) + " ";
            if (prefix.StartsWith('^'))
            { prefix = prefix[1..] + " "; }
            return new(new(facts), prefix, source);
        }
        finally { reader.Close(); }
    }
}
