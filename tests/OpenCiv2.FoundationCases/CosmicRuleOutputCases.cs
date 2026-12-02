using System.Globalization;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static readonly int[] CosmicOutputValues = [3, 2, 2, 10, 10, 1, 2, 4, 14, 8, 12, 10, 20, 3, 3, 10, 10, 50, 50, 10, 100, 5];
    private static CosmicRules CosmicOutputDraft() => CosmicConversion.Decode(CosmicOutputValues) with { FundamentalismFreeSupport = 8 };
    private static byte[] CosmicOutputSource(Func<int, string>? row = null)
        => ByteText("keep header\r\n@COSMIC\r\n" + string.Concat(Enumerable.Range(0, 22).Select(i => row?.Invoke(i) ?? $"999 ; comment {i}\r\n"))
            + "\r\n@NEXT\r\nkeep tail\r\n");

    // S04 §§7–8: staged parameters, not live values, and minimum right-padding.
    private static void CosmicRuleOutputText()
    {
        var staged = CosmicOutputDraft(); byte[] source = CosmicOutputSource(), before = source.ToArray();
        byte[] result = ClassicRuleWriter.ReplaceCosmic(source, staged);
        string[] expected = ["3", "2", "2", "10", "10", "1", "2", "4", "14", "8", "12", "10", "20", "3", "3", "8", "10", "50", "50", "10", "100", "5"];
        string rows = string.Concat(expected.Select((v, i) => v + new string(' ', 8 - v.Length) + $"; comment {i}\r\n"));
        BytesEqual(ByteText("keep header\r\n@COSMIC\r\n" + rows + "\r\n@NEXT\r\nkeep tail\r\n"), result); BytesEqual(before, source);
        var culture = CultureInfo.CurrentCulture;
        try { CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-SA"); BytesEqual(result, ClassicRuleWriter.ReplaceCosmic(source, staged)); }
        finally { CultureInfo.CurrentCulture = culture; }
        // Export does not run F03's clamp or odd-food-box correction.
        var raw = staged with { RoadMovementMultiplier = 255, FoodBoxRows = 7, SpaceshipMassThrustParadigm = 0 };
        string text = ClassicText.DecodeWindows1252(ClassicRuleWriter.ReplaceCosmic(source, raw));
        Equal(true, text.Contains("255     ; comment 0\r\n", StringComparison.Ordinal));
        Equal(true, text.Contains("7       ; comment 3\r\n", StringComparison.Ordinal));
        Equal(true, text.Contains("0       ; comment 20\r\n", StringComparison.Ordinal));
        Equal(7, raw.FoodBoxRows);
    }
    private static void CosmicRuleOutputComments()
    {
        var staged = CosmicOutputDraft();
        byte[] result = ClassicRuleWriter.ReplaceCosmic(CosmicOutputSource(i => i switch
        {
            0 => "1 ; first; second\r\n",
            1 => "2 without comment\r\n",
            2 => "   ; comment only\r\n",
            _ => " 9 ; keep  \r\n"
        }), staged);
        string text = ClassicText.DecodeWindows1252(result);
        Equal(true, text.StartsWith("keep header\r\n@COSMIC\r\n3       ; first; second\r\n2       (null)2       ; comment only\r\n10      ; keep  \r\n", StringComparison.Ordinal));
        // Suffixes stay bytes; undefined CP1252 values are not normalized or rejected.
        byte[] source = CosmicOutputSource(_ => "0 ;raw\r\n");
        for (int i = 0; i < source.Length; ++i) { if (source[i] == (byte)';') { source[i + 1] = 0x81; } }
        Equal(22, ClassicRuleWriter.ReplaceCosmic(source, staged).Count(b => b == 0x81));
        // Reading LF and CRLF sources through text mode emits the same CRLF suffix.
        BytesEqual(ClassicRuleWriter.EncodeCosmic(ByteText("0 ;suffix\r\n"), staged), ClassicRuleWriter.EncodeCosmic(ByteText("0 ;suffix\n"), staged));
        string none = ClassicText.DecodeWindows1252(ClassicRuleWriter.EncodeCosmic(ByteText("1\r\n"), staged));
        Equal(22, none.Split("(null)", StringSplitOptions.None).Length - 1); Equal(false, none.Contains('\n'));
    }
    private static void CosmicRuleOutputChunks()
    {
        var staged = CosmicOutputDraft();
        // A CRLF is one logical character: 126 content bytes plus CRLF fit one read.
        byte[] first = ByteText("0;" + new string('x', 124) + "\r\n0;next\r\n");
        string text = ClassicText.DecodeWindows1252(ClassicRuleWriter.EncodeCosmic(first, staged));
        Equal(true, text.StartsWith("3       ;" + new string('x', 124) + "\r\n2       ;next\r\n", StringComparison.Ordinal));
        // Semicolon at logical position127 belongs to row0; the newline alone is row1.
        string longRow = new string('x', 126) + ";\r\n";
        string rows = string.Concat(Enumerable.Range(0, 22).Select(i => $"0;c{i}\r\n"));
        byte[] source = ByteText("@COSMIC\r\n" + longRow + rows + "\r\n@AFTER\r\nkeep\r\n");
        text = ClassicText.DecodeWindows1252(ClassicRuleWriter.ReplaceCosmic(source, staged));
        Equal(true, text.StartsWith("@COSMIC\r\n3       ;2       (null)2       ;c0\r\n", StringComparison.Ordinal));
        Equal(true, text.EndsWith("5       ;c19\r\n\r\n@AFTER\r\nkeep\r\n", StringComparison.Ordinal));
        Equal(false, text.Contains(";c20", StringComparison.Ordinal));
        // A semicolon in the second chunk cannot become a comment for the first row.
        text = ClassicText.DecodeWindows1252(ClassicRuleWriter.EncodeCosmic(ByteText(new string('x', 127) + ";tail\r\n"), staged));
        Equal(true, text.StartsWith("3       (null)2       ;tail\r\n2       ;tail\r\n", StringComparison.Ordinal));
    }
    private static void CosmicRuleOutputEofAdmission()
    {
        var staged = CosmicOutputDraft();
        Throws<InvalidDataException>(() => ClassicRuleWriter.EncodeCosmic([], staged));
        Throws<ArgumentNullException>(() => ClassicRuleWriter.EncodeCosmic(null!, staged));
        Throws<ArgumentNullException>(() => ClassicRuleWriter.EncodeCosmic("0;c\n"u8.ToArray(), null!));
        foreach (byte invalid in new byte[] { 0, 26 })
        { Throws<InvalidDataException>(() => ClassicRuleWriter.EncodeCosmic([(byte)';', invalid], staged)); }
        // EOF retains the preceding chunk, including its missing newline; it does not
        // invent an empty comment or a row break. The first read still requires data.
        string text = ClassicText.DecodeWindows1252(ClassicRuleWriter.EncodeCosmic("old;last"u8.ToArray(), staged));
        Equal(22, text.Split(";last", StringSplitOptions.None).Length - 1); Equal(false, text.Contains('\n'));
        Equal(true, text.StartsWith("3       ;last2       ;last", StringComparison.Ordinal));
        Equal(true, text.EndsWith("5       ;last", StringComparison.Ordinal));
        // The enclosing replacement still requires a separator after the 22 reads.
        Throws<InvalidDataException>(() => ClassicRuleWriter.ReplaceCosmic("@COSMIC\r\n0;c\r\n"u8.ToArray(), staged));
        Throws<InvalidDataException>(() => ClassicRuleWriter.ReplaceCosmic("@OTHER\r\n0;c\r\n\r\n"u8.ToArray(), staged));
        string full = ClassicText.DecodeWindows1252(CosmicOutputSource());
        Throws<InvalidDataException>(() => ClassicRuleWriter.ReplaceCosmic(ByteText(full.Replace("\r\n\r\n@NEXT", "\r\n@NEXT", StringComparison.Ordinal)), staged));
        // The first section is consumed; later sections and physical outer bytes stay exact.
        byte[] duplicate = [.. CosmicOutputSource(), .. CosmicOutputSource()];
        byte[] replaced = ClassicRuleWriter.ReplaceCosmic(duplicate, staged);
        Equal(true, replaced.AsSpan(replaced.Length - CosmicOutputSource().Length).SequenceEqual(CosmicOutputSource()));
    }
    private static void CosmicRuleOutputReimport()
    {
        var live = new RuleTables { Cosmic = CosmicOutputDraft() with { RoadMovementMultiplier = 7 } };
        var before = live.Snapshot(); var staged = CosmicOutputDraft() with { FoodBoxRows = 7, RoadMovementMultiplier = 2 };
        byte[] output = ClassicRuleWriter.ReplaceCosmic(CosmicOutputSource(), staged);
        var workspace = new TextWorkspace(); using var reader = new OpenCiv2.Formats.Classic.TextReader(workspace, new("H", "H", "H"),
            new((_, _) => new("RULES.TXT", new MemoryTextStream(output))), TextCase.Ascii);
        Equal(true, reader.Open("RULES", "COSMIC"u8.ToArray())); var loader = new RuleLoader(reader, TextCase.Ascii); loader.Cosmic();
        Equal(staged with { FoodBoxRows = 8 }, loader.Snapshot().Definitions.Cosmic);
        Equal(before, live.Snapshot()); Equal(7, staged.FoodBoxRows);
    }
    private static void CosmicRuleOutputFiles()
    {
        var staged = CosmicOutputDraft(); byte[] original = CosmicOutputSource();
        foreach (var kind in Enum.GetValues<ClassicRuleFileKind>())
        {
            var storage = new RuleExportStorage(); storage.Files["H\\RULES.FRE"] = original;
            string directory = kind == ClassicRuleFileKind.HomeBackup ? "H" : "S";
            if (kind == ClassicRuleFileKind.ReplaceScenario) { storage.Files["S\\RULES.FRE"] = original; }
            var prepared = ClassicRuleFile.PrepareCosmic(storage, staged, directory, "H", "FRE"); Equal(kind, prepared.Kind);
            var expected = prepared.Bytes.ToArray(); var accepted = staged; staged = staged with { FoodBoxRows = 7 };
            storage.FailWrite = true; Throws<IOException>(() => ClassicRuleFile.Publish(storage, prepared)); BytesEqual(original, storage.Files["H\\RULES.FRE"]);
            if (kind == ClassicRuleFileKind.ReplaceScenario) { BytesEqual(original, storage.Files["S\\RULES.FRE"]); }
            storage.FailWrite = false; ClassicRuleFile.Publish(storage, prepared); BytesEqual(expected, storage.Files[prepared.Destination]);
            BytesEqual(ClassicRuleWriter.ReplaceCosmic(original, accepted), expected);
            if (kind == ClassicRuleFileKind.ReplaceScenario) { BytesEqual(original, storage.Files["S\\RULES.BAK"]); }
        }
        var missing = new RuleExportStorage(); Throws<FileNotFoundException>(() => ClassicRuleFile.PrepareCosmic(missing, staged, "S", "H"));
        foreach (string bad in new[] { "BAK", "", "../TXT" })
        { Throws<ArgumentException>(() => ClassicRuleFile.PrepareCosmic(missing, staged, "S", "H", bad)); }
        var failed = new RuleExportStorage { FailRead = true }; Throws<IOException>(() => ClassicRuleFile.PrepareCosmic(failed, staged, "S", "H"));
    }
}
