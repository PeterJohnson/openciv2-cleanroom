using System.Globalization;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static RuleState TribeWriterRules()
    {
        var state = new RuleState();
        for (int i = 0; i < RuleLimits.Governments; ++i)
        { state.Definitions.Governments[i] = new() { Identity = new("gov." + i, "Gov" + i), Titles = new("M" + i, "F" + i) }; }
        for (int i = 0; i < RuleLimits.Commodities; ++i)
        { state.Definitions.Commodities[i] = new("commodity." + i, "Goods" + i); }
        for (int i = 0; i < RuleLimits.Tribes; ++i)
        {
            var live = state.Leaders[i]; live.Names[0] = new("Male" + i, true); live.Names[1] = new("Female" + i);
            live.LeaderName = new("Selected " + i); live.Plural = new("Plural" + i, true); live.Adjective = new("Adj" + i, true);
            live.Female = i % 2 != 0; live.Color = (short)(i % 7 + 1); live.CityStyle = (short)(i % 4);
            live.Attack = -1; live.Expand = 0; live.Civilize = 1; live.CityNameIndex = (byte)i; live.TimesUsed = (byte)(i + 1);
            // Definition defaults and installed leader state are deliberately distinct.
            state.Definitions.Tribes[i] = new() { Id = "tribe." + i, Plural = "Definition", Adjective = "Definition", CityStyle = 3 };
        }
        return state;
    }
    private static byte[] TribeRuleSource(Func<int, string>? tail = null)
    {
        string leaders = string.Concat(Enumerable.Range(0, 21).Select(i => "Old male,Old female," + (i % 2 == 0 ? "7" : "-4")
            + ",7,3,Old plural,Old adjective,-1,1,0," + (tail?.Invoke(i) ?? " 2,King,Queen, 6,Chief,Lady, ; retained " + i) + "\r\n"));
        return ByteText("keep header\r\n@GOVERNMENTS\r\nold governments\r\n\r\nkeep between\r\n@LEADERS\r\n" + leaders
            + "\r\n@CARAVAN\r\nold goods\r\n\r\n@NEXT\r\nkeep tail\r\n");
    }
    private static string[] TribeOutputLines(byte[] bytes, string section)
        => ClassicText.DecodeWindows1252(bytes).Split("@" + section + "\r\n", StringSplitOptions.None)[1].Split("\r\n\r\n", StringSplitOptions.None)[0].Split("\r\n");

    // S04 §8: exact name widths, current values, and source-owned gender/title suffixes.
    private static void TribeRuleOutputText()
    {
        var state = TribeWriterRules(); var definitions = state.Definitions.Snapshot();
        var leaders = new OwnedList<LeaderSnapshot>(state.Leaders.Select(l => l.Snapshot()));
        byte[] source = TribeRuleSource(), copy = source.ToArray();
        byte[] output = ClassicRuleWriter.ReplaceTribes(source, state);
        var governments = TribeOutputLines(output, "GOVERNMENTS"); Equal(7, governments.Length);
        Equal("Gov0,           M0,          F0", governments[0]);
        var rows = TribeOutputLines(output, "LEADERS"); Equal(21, rows.Length);
        Equal("Male0,        Female0,             1, 1, 0, Plural0,     Adj0,       -1,  0,  1, 2,King,Queen, 6,Chief,Lady, ; retained 0", rows[0]);
        Equal(true, rows[1].StartsWith("Male1,        Female1,             0, 2, 1,", StringComparison.Ordinal));
        var goods = TribeOutputLines(output, "CARAVAN"); Equal(16, goods.Length); Equal("Goods0,", goods[0]); Equal("Goods15,", goods[15]);
        Equal(definitions, state.Definitions.Snapshot()); Equal(leaders, new(state.Leaders.Select(l => l.Snapshot()))); BytesEqual(copy, source);
        var culture = CultureInfo.CurrentCulture;
        try { CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-SA"); BytesEqual(output, ClassicRuleWriter.ReplaceTribes(source, state)); }
        finally { CultureInfo.CurrentCulture = culture; }
        // Minimum widths never truncate. Color and style are live signed16 values, traits signed8.
        state.Leaders[0].Names[0] = new(new string('X', 20)); state.Leaders[0].Color = short.MinValue; state.Leaders[0].CityStyle = short.MaxValue;
        state.Leaders[0].Attack = sbyte.MinValue; state.Leaders[0].Expand = sbyte.MaxValue;
        string wide = TribeOutputLines(ClassicRuleWriter.ReplaceTribes(source, state), "LEADERS")[0];
        Equal(true, wide.StartsWith(new string('X', 20) + ",Female0,", StringComparison.Ordinal));
        Equal(true, wide.Contains("1, -32768, 32767,", StringComparison.Ordinal)); Equal(true, wide.Contains("-128, 127,  1,", StringComparison.Ordinal));
        state.Definitions.Governments[0] = state.Definitions.Governments[0] with { Identity = new("gov.0", new string('G', 20)), Titles = new(new string('M', 20), "Female") };
        Equal(true, ClassicText.DecodeWindows1252(ClassicRuleWriter.EncodeGovernments(state.Definitions)).StartsWith(new string('G', 20) + "," + new string('M', 20) + ",Female\r\n", StringComparison.Ordinal));
    }
    private static void TribeRuleOutputTails()
    {
        var state = TribeWriterRules();
        var output = ClassicRuleWriter.ReplaceTribes(TribeRuleSource(i => i switch
        { 0 => "", 1 => "   2,Old,Old,2,New,New ; exact  ", 2 => "; comment only", _ => " 0" }), state);
        var rows = TribeOutputLines(output, "LEADERS");
        Equal(true, rows[0].EndsWith("-1,  0,  1,", StringComparison.Ordinal));
        Equal(true, rows[1].EndsWith("-1,  0,  1,   2,Old,Old,2,New,New ; exact", StringComparison.Ordinal));
        Equal(true, rows[2].EndsWith("-1,  0,  1,; comment only", StringComparison.Ordinal));
        // Old title bytes remain bytes, not a decode/re-encode through the live title defaults.
        byte[] source = TribeRuleSource(_ => "TAIL"), needle = "TAIL"u8.ToArray();
        for (int i = 0; i < source.Length - needle.Length; ++i)
        { if (source.AsSpan(i, needle.Length).SequenceEqual(needle)) { source[i] = 0x81; } }
        byte[] changed = ClassicRuleWriter.ReplaceTribes(source, state); Equal(21, changed.Count(b => b == 0x81));
        // F03 reads 254 text-mode characters, even across a longer physical row.
        string longSource = ClassicText.DecodeWindows1252(TribeRuleSource());
        int start = longSource.IndexOf("@LEADERS\r\n", StringComparison.Ordinal) + 10;
        int end = longSource.IndexOf("\r\n", start, StringComparison.Ordinal);
        longSource = longSource[..start] + "A,B,1,1,0,P,A,0,0,0," + new string('t', 260) + longSource[end..];
        var split = TribeOutputLines(ClassicRuleWriter.ReplaceTribes(ByteText(longSource), state), "LEADERS");
        Equal(true, split[0].EndsWith("," + new string('t', 234), StringComparison.Ordinal));
        Equal(true, split[1].StartsWith("Male1,        Female1,             0,", StringComparison.Ordinal));
        Equal(true, split[1].EndsWith("-1,  0,  1,", StringComparison.Ordinal));
        // Each row uses F03's line/token reader; leading/trailing whitespace is trimmed.
        string text = ClassicText.DecodeWindows1252(TribeRuleSource()).Replace("Old male,", " \tOld male,", StringComparison.Ordinal);
        BytesEqual(ClassicRuleWriter.ReplaceTribes(TribeRuleSource(), state), ClassicRuleWriter.ReplaceTribes(ByteText(text), state));
    }
    private static void TribeRuleOutputSections()
    {
        var state = TribeWriterRules(); byte[] source = TribeRuleSource();
        byte[] output = ClassicRuleWriter.ReplaceTribes(source, state); string text = ClassicText.DecodeWindows1252(output);
        Equal(true, text.StartsWith("keep header\r\n@GOVERNMENTS\r\n", StringComparison.Ordinal));
        Equal(true, text.Contains("\r\n\r\nkeep between\r\n@LEADERS\r\n", StringComparison.Ordinal));
        Equal(true, text.EndsWith("\r\n\r\n@NEXT\r\nkeep tail\r\n", StringComparison.Ordinal));
        BytesEqual(output, ClassicRuleWriter.ReplaceTribes(output, state));
        // Search uses 255-character text-mode chunks and preserves physical outer bytes.
        byte[] outer = [0x81, .. ByteText(new string('p', 254) + "\r\n"), .. source];
        byte[] outerResult = ClassicRuleWriter.ReplaceTribes(outer, state); BytesEqual(outer[..258], outerResult[..258]);
        string original = ClassicText.DecodeWindows1252(source);
        foreach (string malformed in new[]
        {
            original.Replace("@GOVERNMENTS", "@MISSING", StringComparison.Ordinal),
            original.Replace("@LEADERS", "@MISSING", StringComparison.Ordinal),
            original.Replace("@CARAVAN", "@MISSING", StringComparison.Ordinal),
            "@LEADERS\r\n\r\n@GOVERNMENTS\r\nold\r\n\r\n@CARAVAN\r\nold\r\n\r\n",
            original[..original.IndexOf("\r\n\r\n@NEXT", StringComparison.Ordinal)] + "\r\n",
            original.Replace("\r\n\r\n@CARAVAN", "\r\n   \r\n@CARAVAN", StringComparison.Ordinal)
        }) { Throws<InvalidDataException>(() => ClassicRuleWriter.ReplaceTribes(ByteText(malformed), state)); }
        // LEADERS consumes exactly its 21 rows; the later common scan discards surplus rows.
        byte[] extra = ByteText(original.Replace("\r\n\r\n@CARAVAN", "\r\ndiscard extra row\r\n\r\n@CARAVAN", StringComparison.Ordinal));
        BytesEqual(output, ClassicRuleWriter.ReplaceTribes(extra, state));
    }
    private static void TribeRuleOutputAdmission()
    {
        var state = TribeWriterRules(); string prefix = "@GOVERNMENTS\r\nold\r\n\r\n@LEADERS\r\n";
        foreach (int count in new[] { 0, 1, 20 })
        { Throws<InvalidDataException>(() => ClassicRuleWriter.ReplaceTribes(ByteText(prefix + string.Concat(Enumerable.Repeat("old,old,1,1,0,old,old,0,0,0,\r\n", count))), state)); }
        byte[] source = TribeRuleSource(); source[Array.IndexOf(source, (byte)'O')] = 0;
        Throws<InvalidDataException>(() => ClassicRuleWriter.ReplaceTribes(source, state));
        foreach (string invalid in new[] { "bad,name", "bad\nname", "bad\0name", "bad\u001aname" })
        {
            state.Leaders[0].Names[0] = new(invalid);
            Throws<InvalidDataException>(() => ClassicRuleWriter.ReplaceTribes(TribeRuleSource(), state));
        }
        state = TribeWriterRules(); state.Leaders[20].Names[1] = new("世界");
        Throws<ContentException>(() => ClassicRuleWriter.ReplaceTribes(TribeRuleSource(), state));
        state = TribeWriterRules(); state.Definitions.Governments[0] = state.Definitions.Governments[0] with { Titles = new("世界", "Female") };
        Throws<ContentException>(() => ClassicRuleWriter.EncodeGovernments(state.Definitions));
        state = TribeWriterRules(); state.Definitions.Commodities[15] = new("last", "世界");
        Throws<ContentException>(() => ClassicRuleWriter.EncodeCommodities(state.Definitions));
    }
    private static void TribeRuleOutputReimport()
    {
        var state = TribeWriterRules(); byte[] output = ClassicRuleWriter.ReplaceTribes(TribeRuleSource(), state);
        var stream = new MemoryTextStream(output); var workspace = new TextWorkspace();
        using var reader = new OpenCiv2.Formats.Classic.TextReader(workspace, new("", "", ""), new((_, _) => new("RULES.TXT", stream)), TextCase.Ascii);
        Equal(true, reader.Open("RULES", "GOVERNMENTS"u8.ToArray())); var loader = new RuleLoader(reader, TextCase.Ascii); loader.Governments();
        Equal(true, reader.Open(null, "LEADERS"u8.ToArray())); loader.Leaders();
        Equal(true, reader.Open(null, "CARAVAN"u8.ToArray())); loader.Commodities();
        var loaded = loader.Snapshot();
        for (int i = 0; i < 7; ++i) { Equal(state.Definitions.Governments[i] with { Identity = loaded.Definitions.Governments[i].Identity }, loaded.Definitions.Governments[i]); Equal(state.Definitions.Governments[i].Identity.Name, loaded.Definitions.Governments[i].Identity.Name); }
        for (int i = 0; i < 16; ++i) { Equal(state.Definitions.Commodities[i].Name, loaded.Definitions.Commodities[i].Name); }
        for (int i = 0; i < 21; ++i)
        {
            var live = state.Leaders[i]; var row = loaded.Definitions.Tribes[i];
            Equal(live.Names[0].Text, row.Leaders[0]); Equal(live.Names[1].Text, row.Leaders[1]); Equal(live.Plural.Text, row.Plural); Equal(live.Adjective.Text, row.Adjective);
            Equal((Gender)(i % 2 == 0 ? 1 : 0), row.PreferredGender); Equal((byte)live.Color, row.PreferredColor); Equal((byte)live.CityStyle, row.CityStyle);
            Sequence(new[] { live.Attack, live.Expand, live.Civilize }, row.Personality);
            Equal(new OwnedList<LeaderTitleOverride>([new((Government)2, new("King", "Queen")), new((Government)6, new("Chief", "Lady"))]), loaded.TitleOverrides[i]);
        }
    }
    // F03 tokens retain semicolons and @ literally. S04 writes spaces exactly;
    // F03 subsequently trims and converts an empty padded token to one space.
    private static void TribeRuleOutputNames()
    {
        foreach (string name in new[] { " ", "A;B", "@RULES", " padded ", "Café", "" })
        {
            var state = TribeWriterRules();
            state.Definitions.Governments[0] = new() { Identity = new("gov", name), Titles = new(name, name) };
            state.Definitions.Commodities[0] = new("goods", name);
            state.Leaders[0].Names[0] = state.Leaders[0].Names[1] = state.Leaders[0].Plural = state.Leaders[0].Adjective = new(name);
            var output = ClassicRuleWriter.ReplaceTribes(TribeRuleSource(), state);
            Equal(true, TribeOutputLines(output, "GOVERNMENTS")[0].StartsWith(name + ",", StringComparison.Ordinal));
            Equal(name + ",", TribeOutputLines(output, "CARAVAN")[0]);
            var stream = new MemoryTextStream(output);
            using var reader = new OpenCiv2.Formats.Classic.TextReader(new(), new("", "", ""), new((_, _) => new("RULES.TXT", stream)), TextCase.Ascii);
            Equal(true, reader.Open("RULES", "GOVERNMENTS"u8.ToArray())); var loader = new RuleLoader(reader, TextCase.Ascii); loader.Governments();
            Equal(true, reader.Open(null, "LEADERS"u8.ToArray())); loader.Leaders();
            Equal(true, reader.Open(null, "CARAVAN"u8.ToArray())); loader.Commodities();
            string expected = name.Trim().Length == 0 ? " " : name.Trim(); var loaded = loader.Snapshot().Definitions;
            Equal(expected, loaded.Governments[0].Identity.Name); Equal(new TitlePair(expected, expected), loaded.Governments[0].Titles);
            Equal(expected, loaded.Commodities[0].Name); Equal(expected, loaded.Tribes[0].Leaders[0]); Equal(expected, loaded.Tribes[0].Plural);
            // The same token admission serves the previously implemented rule writers.
            var advances = EditableAdvances(); advances.Advances[0] = advances.Advances[0] with { Identity = new("advance", name) };
            var improvements = EditableImprovements(); improvements.Improvements[0] = improvements.Improvements[0] with { Identity = new("improvement", name) };
            var units = EditableUnits(); units.Units[0] = units.Units[0] with { Identity = new("unit", name) };
            var terrain = EditableTerrainRules(); terrain.Terrain[0] = terrain.Terrain[0] with { Identity = new("terrain", name) };
            foreach (var bytes in new[] { ClassicRuleWriter.EncodeAdvances(advances), ClassicRuleWriter.EncodeImprovements(improvements),
                ClassicRuleWriter.EncodeUnits(units), ClassicRuleWriter.EncodeTerrain(terrain) })
            { Equal(true, ClassicText.DecodeWindows1252(bytes).StartsWith(name + ",", StringComparison.Ordinal)); }
        }
    }

    private static void TribeRuleOutputFiles()
    {
        var state = TribeWriterRules(); byte[] original = TribeRuleSource();
        foreach (var kind in Enum.GetValues<ClassicRuleFileKind>())
        {
            var storage = new RuleExportStorage(); storage.Files["H\\RULES.FRE"] = original; string directory = kind == ClassicRuleFileKind.HomeBackup ? "H" : "S";
            if (kind == ClassicRuleFileKind.ReplaceScenario) { storage.Files["S\\RULES.FRE"] = original; }
            var prepared = ClassicRuleFile.PrepareTribes(storage, state, directory, "H", "FRE"); Equal(kind, prepared.Kind);
            var expected = prepared.Bytes.ToArray(); state.Leaders[0].Names[0] = new("Changed later");
            storage.FailWrite = true; Throws<IOException>(() => ClassicRuleFile.Publish(storage, prepared)); BytesEqual(original, storage.Files["H\\RULES.FRE"]);
            storage.FailWrite = false; ClassicRuleFile.Publish(storage, prepared); BytesEqual(expected, storage.Files[prepared.Destination]);
            if (kind == ClassicRuleFileKind.ReplaceScenario) { BytesEqual(original, storage.Files["S\\RULES.BAK"]); }
            Equal("Changed later", state.Leaders[0].Names[0].Text);
        }
    }
}
