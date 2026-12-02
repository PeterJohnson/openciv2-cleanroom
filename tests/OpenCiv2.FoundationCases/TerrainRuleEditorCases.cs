using System.Globalization;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static RuleTables EditableTerrainRules()
    {
        var rules = EditableAdvances();
        for (int i = 0; i < RuleLimits.Terrains; ++i)
        {
            rules.Terrain[i] = new()
            {
                Identity = new("terrain.test." + i, "Terrain " + i),
                MovementCost = (byte)(i + 1),
                DefenseFactor = (byte)i,
                Food = (byte)(i + 2),
                Shields = (byte)(i + 3),
                Trade = (byte)(i + 4),
                Work = i < 11 ? new(new((TerrainResult)(i % 13 - 2), (byte)(i + 5), (byte)(i + 6), (byte)(i % 7)),
                    new((TerrainResult)(i % 13 - 2), (byte)(i + 7), (byte)(i + 8), (byte)(i % 7)), (TerrainResult)(i % 12 - 1)) : null
            };
        }
        return rules;
    }
    // S04 §6 picker omissions are presentation only; storage and publication still contain 33 rows.
    private static void TerrainRuleDraftMapping()
    {
        var expected = Enumerable.Range(0, 33).Where(i => i is not (13 or 24)).ToArray(); Sequence(expected, TerrainRuleEditor.SelectableRows);
        for (int i = 0; i < 31; ++i) { Equal(expected[i], TerrainRuleEditor.RowFromSelection(i)); Equal(i, TerrainRuleEditor.SelectionFromRow(expected[i])); }
        Equal(12, TerrainRuleEditor.SelectionFromRow(13)); Equal(22, TerrainRuleEditor.SelectionFromRow(24));
        Equal(-1, TerrainRuleEditor.RowFromSelection(-1)); Equal(33, TerrainRuleEditor.RowFromSelection(31));
        Equal(-1, TerrainRuleEditor.SelectionFromRow(-1)); Equal(31, TerrainRuleEditor.SelectionFromRow(33));
        var rules = EditableTerrainRules(); rules.Terrain[13] = rules.Terrain[13] with { Identity = new("hidden.id", new string('x', 50)) };
        var editor = new TerrainRuleEditor(rules); Equal(33, editor.Rows.Count); Equal(new string('x', 39), editor.Rows[13].Name);
        editor.Apply(); Equal("hidden.id", rules.Terrain[13].Identity.Id); Equal(new string('x', 14), rules.Terrain[13].Identity.Name);
    }
    private static void TerrainRuleDraftSignedLoading()
    {
        var rules = EditableTerrainRules(); var other = rules.Snapshot();
        for (int value = 0; value < 256; ++value)
        {
            byte b = (byte)value;
            rules.Terrain[0] = rules.Terrain[0] with
            {
                MovementCost = b,
                DefenseFactor = b,
                Food = b,
                Shields = b,
                Trade = b,
                Work = new(new(TerrainResult.ImproveInPlace, b, b, b), new(TerrainResult.NoResult, b, b, b), TerrainResult.ImproveInPlace)
            };
            var editor = new TerrainRuleEditor(rules); var f = editor.Rows[0].Fields; int signed = unchecked((sbyte)b);
            Sequence(Enumerable.Repeat(signed, 11), new[] { f.Movement, f.Defense, f.Food, f.Shields, f.Trade, f.Irrigation.Bonus, f.Irrigation.Time, f.Irrigation.Government, f.Mining.Bonus, f.Mining.Time, f.Mining.Government });
            // Imported government bytes and transformation=yes survive untouched drafts; new choices are nominal.
            var before = rules.Snapshot(); editor.Apply(); Equal(before, rules.Snapshot());
        }
        Equal(other.Advances, rules.Snapshot().Advances); Equal(other.Units, rules.Snapshot().Units);
    }
    private static void TerrainRuleDraftPublication()
    {
        var rules = EditableTerrainRules(); var retained = new BaseTerrainWork(new(TerrainResult.Invalid, 255, 128, 255), new(), TerrainResult.Invalid);
        rules.Terrain[12] = rules.Terrain[12] with { Work = retained };
        var before = rules.Snapshot(); var cancel = new TerrainRuleEditor(rules); var old = cancel.Rows;
        cancel.Rename(32, "Cancelled"); cancel.Cancel(); Equal(before, rules.Snapshot()); Equal("Terrain 32", old[32].Name);
        Throws<InvalidOperationException>(cancel.Apply); Throws<InvalidOperationException>(() => cancel.Rename(1, "Closed"));
        var editor = new TerrainRuleEditor(rules);
        for (int i = 0; i < 33; ++i)
        {
            if (i is 13 or 24) { continue; }
            var fields = editor.Rows[i].Fields with
            {
                Movement = i,
                Defense = 127 - i,
                Food = 7,
                Shields = 8,
                Trade = 9,
                Irrigation = new(TerrainResult.ImproveInPlace, 10, 11, 6),
                Mining = new(TerrainResult.NoResult, 12, 13, 0),
                Transformation = (TerrainResult)10
            };
            Equal(false, editor.SetFields(i, fields)); editor.Rename(i, "Changed " + i);
        }
        editor.Rename(32, string.Concat(Enumerable.Repeat("𐐀", 14))); Equal(before, rules.Snapshot()); editor.Apply();
        for (int i = 0; i < 33; ++i)
        {
            Equal(before.Terrain[i].Identity.Id, rules.Terrain[i].Identity.Id);
            if (i is 13 or 24) { Equal(before.Terrain[i], rules.Terrain[i]); continue; }
            Equal((byte)i, rules.Terrain[i].MovementCost); Equal((byte)(127 - i), rules.Terrain[i].DefenseFactor); Equal((byte)7, rules.Terrain[i].Food);
            Equal((byte)8, rules.Terrain[i].Shields); Equal((byte)9, rules.Terrain[i].Trade);
            if (i < 11) { Equal(new BaseTerrainWork(new(TerrainResult.ImproveInPlace, 10, 11, 6), new(TerrainResult.NoResult, 12, 13, 0), (TerrainResult)10), rules.Terrain[i].Work); }
            else { Equal(before.Terrain[i].Work, rules.Terrain[i].Work); }
        }
        Equal(14, rules.Terrain[32].Identity.Name.EnumerateRunes().Count()); Equal(true, ReferenceEquals(retained, rules.Terrain[12].Work));
        Equal(before.Advances, rules.Snapshot().Advances); Equal(before.Cosmic, rules.Cosmic); Throws<InvalidOperationException>(editor.Cancel);
    }
    private static void TerrainRuleDraftAdmission()
    {
        var rules = EditableTerrainRules(); var editor = new TerrainRuleEditor(rules); var before = editor.Rows;
        var fields = before[0].Fields with
        {
            Movement = -1,
            Defense = 128,
            Food = int.MinValue,
            Shields = int.MaxValue,
            Trade = 255,
            Irrigation = new(TerrainResult.NoResult, -999, 999, 6),
            Mining = new((TerrainResult)10, 999, -999, 0),
            Transformation = TerrainResult.NoResult
        };
        Equal(true, editor.SetFields(0, fields)); var corrected = editor.Rows[0].Fields;
        Sequence(new[] { 0, 127, 0, 127, 127, 0, 127, 127, 0 }, new[] { corrected.Movement, corrected.Defense, corrected.Food, corrected.Shields, corrected.Trade, corrected.Irrigation.Bonus, corrected.Irrigation.Time, corrected.Mining.Bonus, corrected.Mining.Time });
        Equal(false, editor.SetFields(0, corrected));
        foreach (int invalid in new[] { -3, 11, short.MinValue, short.MaxValue })
        {
            Throws<ArgumentException>(() => editor.SetFields(0, corrected with { Irrigation = corrected.Irrigation with { Result = (TerrainResult)invalid } }));
            Throws<ArgumentException>(() => editor.SetFields(32, corrected with { Mining = corrected.Mining with { Result = (TerrainResult)invalid } }));
            Throws<ArgumentException>(() => editor.SetFields(0, corrected with { Transformation = (TerrainResult)invalid }));
        }
        Throws<ArgumentException>(() => editor.SetFields(0, corrected with { Transformation = TerrainResult.ImproveInPlace }));
        foreach (int invalid in new[] { -1, 7, 256 })
        { Throws<ArgumentException>(() => editor.SetFields(0, corrected with { Irrigation = corrected.Irrigation with { Government = invalid } })); }
        foreach (string name in new[] { "", "bad\0name", new string('x', 15) }) { Throws<ArgumentException>(() => editor.Rename(0, name)); }
        Throws<ArgumentOutOfRangeException>(() => editor.Rename(33, "Invalid")); Throws<ArgumentOutOfRangeException>(() => editor.SetFields(-1, corrected));
        Equal(corrected, editor.Rows[0].Fields); Equal(before[32], editor.Rows[32]); editor.Cancel();
        rules.Terrain[0] = rules.Terrain[0] with { Work = null }; Throws<ArgumentException>(() => new TerrainRuleEditor(rules));
    }
    private static void TerrainRuleLiveConsumers()
    {
        var f = new WorkFixture(); var tile = f.World.Map.TileAt(f.Point); var unit = f.Data.Unit(0);
        Equal((RuleRejection?)null, f.Check(UnitOrder.Mine));
        var editor = new TerrainRuleEditor(f.Rules); var fields = editor.Rows[(int)tile.Terrain].Fields;
        editor.SetFields((int)tile.Terrain, fields with { Mining = fields.Mining with { Result = TerrainResult.NoResult }, Transformation = TerrainResult.NoResult });
        Equal((RuleRejection?)null, f.Check(UnitOrder.Mine)); editor.Apply();
        Equal((RuleRejection?)new RuleRejection("cannot_improve"), f.Check(UnitOrder.Mine));
        Equal(tile, f.World.Map.TileAt(f.Point)); Equal(unit, f.Data.Unit(0)); Equal(0, f.Effects.Count);
    }
    private static void TerrainRuleClassicOutput()
    {
        var rules = EditableTerrainRules(); rules.Terrain[0] = new()
        {
            Identity = new("dune", "Dune"),
            MovementCost = 1,
            DefenseFactor = 2,
            Food = 3,
            Shields = 4,
            Trade = 5,
            Work = new(new(TerrainResult.ImproveInPlace, 6, 7, 2), new(TerrainResult.NoResult, 8, 9, 6), (TerrainResult)1)
        };
        string first = ClassicText.DecodeWindows1252(ClassicRuleWriter.EncodeTerrain(rules)).Split("\r\n")[0];
        Equal("Dune,       1,2,  3,4,5,   yes, 6, 7, 2,   no,  8, 9,  6,  Pln,   ; Drt", first);
        var culture = CultureInfo.CurrentCulture;
        try { CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ar-SA"); Equal(first, ClassicText.DecodeWindows1252(ClassicRuleWriter.EncodeTerrain(rules)).Split("\r\n")[0]); }
        finally { CultureInfo.CurrentCulture = culture; }
        rules.Terrain[11] = rules.Terrain[11] with { Identity = new("resource", "Resource"), MovementCost = 255, DefenseFactor = 128, Food = 129, Shields = 254, Trade = 0, Work = new(new(TerrainResult.Invalid), new()) };
        var lines = ClassicText.DecodeWindows1252(ClassicRuleWriter.EncodeTerrain(rules)).Split("\r\n"); Equal(34, lines.Length); Equal("", lines[^1]);
        Equal("Resource,   -1,-128,  -127,-2,0,", lines[11]);
        foreach (var result in new[] { TerrainResult.NoResult, TerrainResult.ImproveInPlace, (TerrainResult)11, (TerrainResult)10 })
        {
            rules.Terrain[0] = rules.Terrain[0] with { Work = rules.Terrain[0].Work! with { Transformation = result } };
            string code = result switch { TerrainResult.NoResult => "no, ", TerrainResult.ImproveInPlace => "yes,", (TerrainResult)11 => "err,", _ => "Oce," };
            Equal(true, ClassicText.DecodeWindows1252(ClassicRuleWriter.EncodeTerrain(rules)).Contains("  " + code + "   ; Drt", StringComparison.Ordinal));
        }
        rules.Terrain[0] = rules.Terrain[0] with { Work = rules.Terrain[0].Work! with { Transformation = TerrainResult.Invalid } }; Throws<ArgumentException>(() => ClassicRuleWriter.EncodeTerrain(rules));
        rules.Terrain[0] = rules.Terrain[0] with { Work = null }; Throws<InvalidDataException>(() => ClassicRuleWriter.EncodeTerrain(rules));
        rules = EditableTerrainRules(); rules.Terrain[32] = rules.Terrain[32] with { Identity = new("unicode", "世界") }; Throws<ContentException>(() => ClassicRuleWriter.EncodeTerrain(rules));
    }
    private static void TerrainRuleClassicReimport()
    {
        var rules = EditableTerrainRules(); var input = new ClassicTextInput();
        input.Files["scenario/RULES.TXT"] = "@TERRAIN\n" + ClassicText.DecodeWindows1252(ClassicRuleWriter.EncodeTerrain(rules)) + "\n";
        using var reader = input.Reader(); Equal(true, reader.Open("rules", ByteText("TERRAIN")));
        var loader = new RuleLoader(reader, TextCase.Ascii); loader.Terrain(); var state = new RuleState(); new RuleInstaller(loader.Snapshot(), state).Terrain();
        for (int i = 0; i < 33; ++i)
        { Equal(rules.Terrain[i] with { Identity = state.Definitions.Terrain[i].Identity }, state.Definitions.Terrain[i]); Equal(rules.Terrain[i].Identity.Name, state.Definitions.Terrain[i].Identity.Name); }
    }
    private static void TerrainRuleFilePublication()
    {
        var rules = EditableTerrainRules(); byte[] prefix = [0x81, .. ByteText("\r\n@tErRaIn\r\n")], tail = ByteText("\r\n@NEXT\r\nkeep\r\n");
        byte[] original = [.. prefix, .. ByteText("old rows\r\n"), .. tail], expected = [.. prefix, .. ClassicRuleWriter.EncodeTerrain(rules), .. tail];
        BytesEqual(expected, ClassicRuleWriter.ReplaceTerrain(original, rules)); BytesEqual(expected, ClassicRuleWriter.ReplaceTerrain(expected, rules));
        foreach (string bad in new[] { "@OTHER\nold\n\n", "@TERRAIN\nold\n", "@TERRAIN\nold\n   \n" }) { Throws<InvalidDataException>(() => ClassicRuleWriter.ReplaceTerrain(ByteText(bad), rules)); }
        foreach (var kind in Enum.GetValues<ClassicRuleFileKind>())
        {
            var storage = new RuleExportStorage(); storage.Files["H\\RULES.GER"] = original; string directory = kind == ClassicRuleFileKind.HomeBackup ? "H" : "S";
            if (kind == ClassicRuleFileKind.ReplaceScenario) { storage.Files["S\\RULES.GER"] = original; }
            var editor = new TerrainRuleEditor(rules); editor.Rename(0, "Applied"); editor.Apply(); var accepted = rules.Snapshot();
            var prepared = ClassicRuleFile.PrepareTerrain(storage, rules, directory, "H", "GER"); Equal(kind, prepared.Kind);
            storage.FailWrite = true; Throws<IOException>(() => ClassicRuleFile.Publish(storage, prepared)); Equal(accepted, rules.Snapshot()); BytesEqual(original, storage.Files["H\\RULES.GER"]);
            storage.FailWrite = false; ClassicRuleFile.Publish(storage, prepared); BytesEqual(prepared.Bytes.ToArray(), storage.Files[prepared.Destination]);
            BytesEqual(original, storage.Files["H\\RULES.GER"]);
            if (kind == ClassicRuleFileKind.ReplaceScenario) { BytesEqual(original, storage.Files["S\\RULES.BAK"]); }
        }
    }
}
