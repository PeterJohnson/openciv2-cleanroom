using System.Globalization;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static RuleTables EditableImprovements()
    {
        var rules = EditableAdvances();
        for (int i = 0; i < RuleLimits.Improvements; ++i)
        { rules.Improvements[i] = new() { Identity = new("building.test." + i, "Building " + i), CostRows = 3, Upkeep = 2, Prerequisite = AdvanceReference.None }; }
        Array.Fill(rules.WonderObsolescence, AdvanceReference.None);
        return rules;
    }

    // S04 §§2,4: all rows publish scalars/names; row39 never publishes expiry.
    private static void ImprovementRuleDraftPublication()
    {
        var rules = EditableImprovements();
        rules.Improvements[0] = rules.Improvements[0] with { Identity = new("stable.id", new string('x', 45)) };
        rules.WonderObsolescence[0] = (AdvanceReference)7;
        rules.Advances[3] = rules.Advances[3] with { Enabled = false, Prerequisites = new([(AdvanceReference)4, AdvanceReference.None]) };
        var before = rules.Snapshot(); var cancelled = new ImprovementRuleEditor(rules); var retained = cancelled.Rows;
        Equal(67, retained.Count); Equal(new string('x', 39), retained[0].Name);
        Equal((AdvanceReference)7, retained[39].Fields.Expiry);
        var extreme = new ImprovementRuleFields(int.MinValue, int.MaxValue, (AdvanceReference)3, AdvanceReference.Never);
        Equal(true, cancelled.SetFields(0, extreme)); Equal(0, cancelled.Rows[0].Fields.Cost); Equal(255, cancelled.Rows[0].Fields.Upkeep);
        Equal(false, cancelled.SetFields(0, cancelled.Rows[0].Fields));
        cancelled.Rename(66, "Last wonder"); Equal("Building 66", retained[66].Name);
        cancelled.Cancel(); Equal(false, cancelled.IsOpen); Equal(before, rules.Snapshot());
        Throws<InvalidOperationException>(cancelled.Apply); Throws<InvalidOperationException>(() => cancelled.Rename(1, "Closed"));
        var editor = new ImprovementRuleEditor(rules);
        for (int i = 0; i < 67; ++i)
        {
            editor.SetFields(i, new(i, 255 - i, (AdvanceReference)3, (AdvanceReference)(i % 28)));
            if (i != 0) { editor.Rename(i, "Edited " + i); }
        }
        editor.Rename(66, string.Concat(Enumerable.Repeat("𐐀", 24)));
        Equal(before, rules.Snapshot()); editor.Apply(); Equal(false, editor.IsOpen);
        Equal("stable.id", rules.Improvements[0].Identity.Id); Equal(new string('x', 24), rules.Improvements[0].Identity.Name);
        Equal(24, rules.Improvements[66].Identity.Name.EnumerateRunes().Count());
        for (int i = 0; i < 67; ++i)
        {
            Equal(before.Improvements[i].Identity.Id, rules.Improvements[i].Identity.Id);
            Equal((byte)i, rules.Improvements[i].CostRows); Equal((byte)(255 - i), rules.Improvements[i].Upkeep);
            Equal((AdvanceReference)3, rules.Improvements[i].Prerequisite); // No F03 disabled-advance normalization.
            if (i > 39) { Equal((AdvanceReference)(i % 28), rules.WonderObsolescence[i - 39]); }
        }
        Equal((AdvanceReference)7, rules.WonderObsolescence[0]);
        Equal(before.Advances, rules.Snapshot().Advances); Equal(before.Units, rules.Snapshot().Units);
        Equal(before.Terrain, rules.Snapshot().Terrain); Equal(before.EnabledAdvanceCount, rules.EnabledAdvanceCount);
        Throws<InvalidOperationException>(editor.Cancel); Throws<InvalidOperationException>(() => editor.SetFields(1, extreme));
    }

    private static void ImprovementRuleAdmission()
    {
        var rules = EditableImprovements(); var editor = new ImprovementRuleEditor(rules); var before = editor.Rows;
        foreach (int reference in new[] { -3, 100, short.MinValue, short.MaxValue })
        {
            // Validate every unsupported portion of the signed reference domain.
            var invalid = (AdvanceReference)reference;
            Throws<ArgumentException>(() => editor.SetFields(40, before[40].Fields with { Prerequisite = invalid }));
            Throws<ArgumentException>(() => editor.SetFields(39, before[39].Fields with { Expiry = invalid }));
        }
        foreach (string name in new[] { "", "bad\0name", new string('x', 25) })
        { Throws<ArgumentException>(() => editor.Rename(1, name)); }
        Throws<ArgumentOutOfRangeException>(() => editor.SetFields(-1, before[0].Fields));
        Throws<ArgumentOutOfRangeException>(() => editor.Rename(67, "Name"));
        Equal(before, editor.Rows);
        editor.SetFields(66, new(256, -1, AdvanceReference.Never, AdvanceReference.None));
        editor.Apply(); Equal((byte)255, rules.Improvements[66].CostRows); Equal((byte)0, rules.Improvements[66].Upkeep);
        rules.Improvements[0] = rules.Improvements[0] with { Prerequisite = AdvanceReference.Invalid };
        Throws<ArgumentException>(() => new ImprovementRuleEditor(rules));
    }

    private static void ImprovementRuleConsumers()
    {
        var f = new BuildingEffectsFixture(); f.Facilities(4); f.Own(1); f.Know(5);
        f.Rules.WonderObsolescence[1] = AdvanceReference.None;
        f.World.Civilizations[1].Gold = 100;
        var city = f.City; int gold = f.World.Civilizations[1].Gold;
        var wonders = Enumerable.Range(0, RuleLimits.Wonders).Select(i => f.World.Globals.WonderCity[i]).ToArray();
        Equal(1, f.Maintenance.Quote(1, 4)); Equal(false, BuildingQueries.Expired(f.World, f.Rules, 1));
        var editor = new ImprovementRuleEditor(f.Rules);
        editor.SetFields(4, editor.Rows[4].Fields with { Cost = 255, Upkeep = 17, Prerequisite = AdvanceReference.None });
        editor.SetFields(40, editor.Rows[40].Fields with { Expiry = (AdvanceReference)5 });
        Equal(1, f.Maintenance.Quote(1, 4)); Equal(false, BuildingQueries.Expired(f.World, f.Rules, 1));
        editor.Apply();
        Equal(17, f.Maintenance.Quote(1, 4)); Equal(true, BuildingQueries.Expired(f.World, f.Rules, 1));
        Equal(city, f.City); Equal(gold, f.World.Civilizations[1].Gold);
        Sequence(wonders, Enumerable.Range(0, RuleLimits.Wonders).Select(i => f.World.Globals.WonderCity[i]));
        Equal(0, f.Losses.Count); Equal(0, f.Upgrades.Count); Equal(0, f.Redraws.Count);
    }

    private static void ImprovementRuleClassicOutput()
    {
        var rules = EditableImprovements(); var editor = new ImprovementRuleEditor(rules);
        rules.WonderObsolescence[0] = (AdvanceReference)23;
        editor.Rename(0, "Café"); editor.Rename(39, "First wonder");
        editor.SetFields(0, new(255, 0, AdvanceReference.Never, AdvanceReference.None));
        editor.SetFields(39, new(7, 255, (AdvanceReference)99, (AdvanceReference)5));
        editor.SetFields(66, new(0, 255, (AdvanceReference)23, AdvanceReference.Never)); editor.Apply();
        byte[] improvements, expiry; var before = rules.Snapshot();
        var culture = CultureInfo.CurrentCulture; var unusual = (CultureInfo)CultureInfo.InvariantCulture.Clone(); unusual.NumberFormat.NegativeSign = "minus";
        try
        {
            CultureInfo.CurrentCulture = unusual;
            improvements = ClassicRuleWriter.EncodeImprovements(rules); expiry = ClassicRuleWriter.EncodeWonderExpiry(rules);
        }
        finally { CultureInfo.CurrentCulture = culture; }
        var rows = ClassicText.DecodeWindows1252(improvements).Split("\r\n"); Equal(68, rows.Length); Equal("", rows[^1]);
        Equal("Café," + new string(' ', 21) + "255, 0,    no, ", rows[0]);
        Equal("First wonder," + new string(' ', 13) + " 7,255,    X7, ", rows[39]);
        var ends = ClassicText.DecodeWindows1252(expiry).Split("\r\n"); Equal(29, ends.Length); Equal("", ends[^1]);
        Equal("E1,         ; First wonder", ends[0]); Equal("no,         ; Building 66", ends[27]);
        var input = new ClassicTextInput();
        input.Files["scenario/RULES.TXT"] = "@IMPROVE\n" + ClassicText.DecodeWindows1252(improvements) + "\n@ENDWONDER\n" + ClassicText.DecodeWindows1252(expiry) + "\n";
        using var reader = input.Reader(); Equal(true, reader.Open("rules", ByteText("IMPROVE")));
        var loader = new RuleLoader(reader, TextCase.Ascii); loader.Improvements();
        Equal(true, reader.Open("rules", ByteText("ENDWONDER"))); loader.WonderExpiry();
        var actual = loader.Snapshot().Definitions;
        for (int i = 0; i < 67; ++i)
        {
            Equal(before.Improvements[i].Identity.Name, actual.Improvements[i].Identity.Name);
            Equal(before.Improvements[i].CostRows, actual.Improvements[i].CostRows);
            Equal(before.Improvements[i].Upkeep, actual.Improvements[i].Upkeep);
            Equal(before.Improvements[i].Prerequisite, actual.Improvements[i].Prerequisite);
        }
        Equal(before.WonderObsolescence, actual.WonderObsolescence); Equal(before, rules.Snapshot());
        foreach (string name in new[] { "A,B", "A;B", "A\nB", "@RULES", " A", "世界" })
        {
            rules.Improvements[0] = rules.Improvements[0] with { Identity = rules.Improvements[0].Identity with { Name = name } };
            if (name == "世界") { Throws<ContentException>(() => ClassicRuleWriter.EncodeImprovements(rules)); }
            else { Throws<InvalidDataException>(() => ClassicRuleWriter.EncodeImprovements(rules)); }
            Equal(name, rules.Improvements[0].Identity.Name);
        }
    }

    private static byte[] ImprovementRuleSource(string note) => ByteText(note + "\r\n@IMPROVE\r\nold\r\n\r\n;between\r\n@ENDWONDER\r\nold expiry\r\n\r\n@NEXT\r\nuntouched\r\n");
    private static void ImprovementRuleSectionReplacement()
    {
        var rules = EditableImprovements();
        byte[] improvements = ClassicRuleWriter.EncodeImprovements(rules), expiry = ClassicRuleWriter.EncodeWonderExpiry(rules);
        byte[] prefix = [0x81, .. ByteText("\r\n" + new string('p', 254) + "\r\n  @iMpRoVe \r\n")];
        byte[] between = ByteText("\r\n; retain comment\r\n@OTHER\r\nunchanged\r\n\r\n@ENDWONDER\r\n"), tail = ByteText("\r\n@TAIL\r\nkeep\r\n");
        byte[] source = [.. prefix, .. ByteText("old\r\n \r\nmore old\r\n"), .. between, .. ByteText("old expiry\r\n"), .. tail];
        byte[] expected = [.. prefix, .. improvements, .. between, .. expiry, .. tail];
        BytesEqual(expected, ClassicRuleWriter.ReplaceImprovements(source, rules));
        BytesEqual(expected, ClassicRuleWriter.ReplaceImprovements(expected, rules));
        foreach (string bad in new[] { "", "@IMPROVE\nold\n", "@IMPROVE\nold\n\n", "@IMPROVE\nold\n\n@ENDWONDER\nold\n", "@ENDWONDER\nold\n\n@IMPROVE\nold\n\n" })
        { Throws<InvalidDataException>(() => ClassicRuleWriter.ReplaceImprovements(ByteText(bad), rules)); }
        byte[] lf = ByteText("@IMPROVE\nold\n\n@ENDWONDER\nold\n\ntail\n");
        BytesEqual([.. ByteText("@IMPROVE\n"), .. improvements, .. ByteText("\n@ENDWONDER\n"), .. expiry, .. ByteText("\ntail\n")], ClassicRuleWriter.ReplaceImprovements(lf, rules));
    }

    private static void ImprovementRuleFilePublication()
    {
        foreach (var kind in Enum.GetValues<ClassicRuleFileKind>())
        {
            var rules = EditableImprovements(); var editor = new ImprovementRuleEditor(rules);
            editor.Rename(66, "Accepted wonder"); editor.Apply(); var accepted = rules.Snapshot();
            var storage = new RuleExportStorage();
            byte[] home = ImprovementRuleSource("home"), scenario = ImprovementRuleSource("scenario"), backup = [4, 5];
            storage.Files["H\\RULES.FRE"] = home;
            string directory = kind == ClassicRuleFileKind.HomeBackup ? "H" : "S";
            if (kind == ClassicRuleFileKind.ReplaceScenario) { storage.Files["S\\RULES.FRE"] = scenario; }
            storage.Files[directory + "\\RULES.BAK"] = backup;
            var prepared = ClassicRuleFile.PrepareImprovements(storage, rules, directory, "H", "FRE"); Equal(kind, prepared.Kind);
            BytesEqual(backup, storage.Files[directory + "\\RULES.BAK"]);
            storage.FailWrite = true; Throws<IOException>(() => ClassicRuleFile.Publish(storage, prepared)); Equal(accepted, rules.Snapshot());
            storage.FailWrite = false; ClassicRuleFile.Publish(storage, prepared);
            BytesEqual(prepared.Bytes.ToArray(), storage.Files[prepared.Destination]); BytesEqual(home, storage.Files["H\\RULES.FRE"]);
            if (kind != ClassicRuleFileKind.HomeBackup)
            { BytesEqual(kind == ClassicRuleFileKind.ReplaceScenario ? scenario : backup, storage.Files[directory + "\\RULES.BAK"]); }
            var invalid = new RuleExportStorage(); invalid.Files["H\\RULES.TXT"] = ByteText("@IMPROVE\nold\n\n"); invalid.Files["H\\RULES.BAK"] = backup;
            Throws<InvalidDataException>(() => ClassicRuleFile.PrepareImprovements(invalid, rules, "H", "H"));
            Sequence(new[] { "read:H\\RULES.TXT" }, invalid.Calls); BytesEqual(backup, invalid.Files["H\\RULES.BAK"]); Equal(accepted, rules.Snapshot());
            var unicode = new ImprovementRuleEditor(rules); unicode.Rename(40, "世界"); unicode.Apply();
            storage.Calls.Clear(); Throws<ContentException>(() => ClassicRuleFile.PrepareImprovements(storage, rules, directory, "H", "FRE"));
            Equal(true, storage.Calls.All(c => c.StartsWith("read:", StringComparison.Ordinal))); Equal("世界", rules.Improvements[40].Identity.Name);
        }
    }
}
