using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static (ProcessContext Process, GameState World) TribeEditorFixture()
    {
        var process = new ProcessContext(); process.Rules.SwapContents(TribeWriterRules());
        var world = new GameState(process);
        for (int i = 0; i < EntityLimits.Civilizations; ++i)
        { world.Civilizations[i].Tribe = -1; world.Names[i].CityStyle = (short)(10 + i); }
        return (process, world);
    }
    // S04 §7: first matching slot includes dead civilizations and excludes barbarians.
    private static void TribeRuleDraftLoading()
    {
        var (process, world) = TribeEditorFixture(); var rules = process.Rules;
        world.Civilizations[0].Tribe = 3; world.Civilizations[1].Tribe = world.Civilizations[2].Tribe = 3;
        world.Names[1].Tribe = new string('p', 30); world.Names[1].Adjective = "Local adjective";
        world.Names[2].Tribe = "Second"; world.Globals.CivsAlive = CivilizationSet.Only(2);
        rules.Leaders[3].Plural = new("Default plural", true); rules.Leaders[3].Adjective = new("Default adjective");
        rules.Leaders[20].CityStyle = short.MinValue; rules.Leaders[20].Attack = sbyte.MinValue; rules.Leaders[20].Expand = sbyte.MaxValue;
        rules.Definitions.Governments[0] = rules.Definitions.Governments[0] with
        { Identity = new("gov0", new string('g', 30)), Titles = new(new string('m', 30), new string('f', 30)) };
        rules.Definitions.Commodities[0] = new("goods", new string('c', 30));
        byte[] before = NativeProcessCodec.Encode(process), worldBefore = NativeWorldRecordCodec.Encode(world);
        var editor = new TribeRuleEditor(world, rules);
        Equal(21, editor.Rows.Count); Equal(7, editor.Governments.Count); Equal(16, editor.Commodities.Count);
        Equal(new string('p', 23), editor.Rows[3].Plural); Equal("Default adjective", editor.Rows[3].Adjective);
        Equal(11, editor.Rows[3].Fields.CityStyle); Equal("Plural4", editor.Rows[4].Plural);
        Equal(new TribeRuleFields(short.MinValue, -127, 128, 2), editor.Rows[20].Fields);
        Equal(new string('g', 14), editor.Governments[0].Identity.Name); Equal(new TitlePair(new string('m', 14), new string('f', 14)), editor.Governments[0].Titles);
        Equal(new string('c', 9), editor.Commodities[0]);
        Equal(new TribeCityName(new string('p', 30), new string('p', 23)), editor.CityNames()[3]);
        BytesEqual(before, NativeProcessCodec.Encode(process)); BytesEqual(worldBefore, NativeWorldRecordCodec.Encode(world));
        var retained = editor.Rows; var governments = editor.Governments; var goods = editor.Commodities;
        editor.SetFields(3, new(2, 0, 1, 2)); editor.RenameGovernment(0, "Republic"); editor.RenameCommodity(0, "Silk");
        Equal(11, retained[3].Fields.CityStyle); Equal(new string('g', 14), governments[0].Identity.Name); Equal(new string('c', 9), goods[0]);
        editor.Cancel(); Equal(false, editor.IsOpen);
        BytesEqual(before, NativeProcessCodec.Encode(process)); BytesEqual(worldBefore, NativeWorldRecordCodec.Encode(world));
        Throws<InvalidOperationException>(editor.Apply); Throws<InvalidOperationException>(() => editor.CityNames());
    }
    private static void TribeRuleDraftPublication()
    {
        var (process, world) = TribeEditorFixture(); var rules = process.Rules;
        world.Civilizations[1].Tribe = 3; world.Civilizations[2].Tribe = 3;
        world.Names[1].Tribe = "Local raw"; rules.Leaders[3].Plural = new("Visible default");
        rules.Leaders[3].Titles[2][0] = new("Retained king", true);
        var before = rules.Definitions.Snapshot(); var leaders = rules.Leaders.Select(l => l.Snapshot()).ToArray();
        var editor = new TribeRuleEditor(world, rules);
        Equal(new TribeCityName("Local raw", "Visible default"), editor.CityNames()[3]);
        for (int i = 0; i < 21; ++i) { editor.SetFields(i, new(i % 4, i % 3, (i + 1) % 3, (i + 2) % 3)); }
        for (int i = 0; i < 7; ++i) { editor.RenameGovernment(i, "New gov " + i); }
        for (int i = 0; i < 14; ++i) { editor.RenameTitle(i, "Title " + i); }
        for (int i = 0; i < 16; ++i) { editor.RenameCommodity(i, "Goods " + i); }
        // Apply and CITY capture look up the matching slot again rather than retaining slot1.
        world.Civilizations[1].Tribe = -1; world.Names[2].Tribe = "Current raw";
        Equal(new TribeCityName("Current raw", "Visible default"), editor.CityNames()[3]);
        editor.Apply(); Equal(false, editor.IsOpen);
        Equal((short)11, world.Names[1].CityStyle); Equal((short)3, world.Names[2].CityStyle);
        for (int i = 0; i < 21; ++i)
        {
            Equal(leaders[i] with { CityStyle = (short)(i % 4), Attack = (sbyte)(i % 3 - 1), Expand = (sbyte)((i + 1) % 3 - 1), Civilize = (sbyte)((i + 2) % 3 - 1) }, rules.Leaders[i].Snapshot());
        }
        for (int i = 0; i < 7; ++i)
        { Equal(before.Governments[i].Identity.Id, rules.Definitions.Governments[i].Identity.Id); Equal("New gov " + i, rules.Definitions.Governments[i].Identity.Name); Equal(new TitlePair("Title " + i * 2, "Title " + (i * 2 + 1)), rules.Definitions.Governments[i].Titles); }
        for (int i = 0; i < 16; ++i)
        { Equal(before.Commodities[i].Id, rules.Definitions.Commodities[i].Id); Equal("Goods " + i, rules.Definitions.Commodities[i].Name); }
        Equal(before.Tribes, rules.Definitions.Snapshot().Tribes); Equal(before.Cosmic, rules.Definitions.Cosmic);
        var bytes = NativeProcessCodec.Encode(process); var restored = NativeProcessCodec.Decode(bytes);
        BytesEqual(bytes, NativeProcessCodec.Encode(restored)); Equal(rules.Leaders[3].Snapshot(), restored.Rules.Leaders[3].Snapshot());
        // Existing RULES output consumes accepted live values, not unchanged definition defaults.
        string row = TribeOutputLines(ClassicRuleWriter.ReplaceTribes(TribeRuleSource(), rules), "LEADERS")[3];
        Equal(true, row.Contains("0, 4, 3, Visible default,", StringComparison.Ordinal));
        Throws<InvalidOperationException>(() => editor.RenameTitle(0, "Closed")); Throws<InvalidOperationException>(editor.Cancel);
    }
    private static void TribeRuleDraftAdmission()
    {
        var (process, world) = TribeEditorFixture(); var rules = process.Rules;
        rules.Leaders[0].CityStyle = short.MinValue; rules.Leaders[20].CityStyle = short.MaxValue;
        rules.Leaders[0].Attack = sbyte.MinValue; rules.Leaders[20].Expand = sbyte.MaxValue;
        var editor = new TribeRuleEditor(world, rules); var before = editor.Rows;
        foreach (var fields in new[] { new TribeRuleFields(-1, 0, 0, 0), new(4, 0, 0, 0), new(0, -1, 0, 0), new(0, 3, 0, 0), new(0, 0, int.MaxValue, 0), new(0, 0, 0, int.MinValue) })
        { Throws<ArgumentException>(() => editor.SetFields(0, fields)); }
        foreach (string name in new[] { "", "bad\0name", new string('x', 15) })
        { Throws<ArgumentException>(() => editor.RenameGovernment(0, name)); Throws<ArgumentException>(() => editor.RenameTitle(0, name)); }
        Throws<ArgumentException>(() => editor.RenameCommodity(0, new string('x', 10)));
        Throws<ArgumentOutOfRangeException>(() => editor.SetFields(21, new(0, 0, 0, 0)));
        Throws<ArgumentOutOfRangeException>(() => editor.RenameGovernment(-1, "Name"));
        Throws<ArgumentOutOfRangeException>(() => editor.RenameTitle(14, "Name"));
        Throws<ArgumentOutOfRangeException>(() => editor.RenameCommodity(16, "Name"));
        Equal(before, editor.Rows);
        editor.RenameTitle(0, string.Concat(Enumerable.Repeat("𐐀", 14))); editor.RenameCommodity(0, " ");
        editor.Apply(); Equal((short)-32768, rules.Leaders[0].CityStyle); Equal((short)32767, rules.Leaders[20].CityStyle);
        Equal(sbyte.MinValue, rules.Leaders[0].Attack); Equal(sbyte.MaxValue, rules.Leaders[20].Expand);
        Equal(14, rules.Definitions.Governments[0].Titles.Male.EnumerateRunes().Count()); Equal(" ", rules.Definitions.Commodities[0].Name);
    }
    private static OwnedList<TribeCityName> CityRewriteNames()
        => new(Enumerable.Range(0, 21).Select(i => new TribeCityName("Old" + i, "New" + i)));
    private static void TribeCityHeaderRewrite()
    {
        var names = CityRewriteNames().ToArray(); names[0] = new("Rome", "Romans"); names[1] = new("Roman", "Later");
        byte[] source = [0x81, .. ByteText("keep\r\n@rOmE_more\r\nCity\r\n@stop_extra\r\n@Roman\n @Rome\r\n@Other\r\n")];
        byte[] expected = [0x81, .. ByteText("keep\r\n@ROMANS\r\nCity\r\n@stop_extra\r\n@LATER\r\n @Rome\r\n@Other\r\n")];
        BytesEqual(expected, ClassicCityNameFile.Rewrite(source, new(names), TextCase.Ascii));
        // Overlapping prefixes use the first tribe; a blank raw local name matches any header.
        names[0] = new("Rom", "First"); BytesEqual(ByteText("@FIRST\r\n"), ClassicCityNameFile.Rewrite(ByteText("@Roman\r\n"), new(names), TextCase.Ascii));
        names[0] = new("", "Empty"); BytesEqual(ByteText("@EMPTY\r\n@STOPMORE\r\n"), ClassicCityNameFile.Rewrite(ByteText("@Unmatched\r\n@STOPMORE\r\n"), new(names), TextCase.Ascii));
        names[0] = new("Rome", "Romans");
        byte[] longLine = ByteText("@Rome" + new string('x', 260) + "\r\n@Rome");
        BytesEqual(ByteText("@ROMANS\r\n" + new string('x', 10) + "\r\n@ROMANS\r\n"), ClassicCityNameFile.Rewrite(longLine, new(names), TextCase.Ascii));
        // A read chunk can begin in the middle of a physical line.
        BytesEqual(ByteText(new string('x', 255) + "@ROMANS\r\n"), ClassicCityNameFile.Rewrite(ByteText(new string('x', 255) + "@Rome\r\n"), new(names), TextCase.Ascii));
        Throws<ArgumentException>(() => ClassicCityNameFile.Rewrite([], new([]), TextCase.Ascii));
        names[0] = new("Rome", "bad\nname"); Throws<InvalidDataException>(() => ClassicCityNameFile.Rewrite(ByteText("@Rome\n"), new(names), TextCase.Ascii));
    }
    private static void TribeCityFilePublication()
    {
        var names = CityRewriteNames(); var storage = new RuleExportStorage();
        storage.Files["H\\CITY.FRE"] = ByteText("@Old0\r\nHome\r\n"); storage.Files["S\\CITY.FRE"] = ByteText("@Old0\r\nScenario\r\n");
        storage.Files["S\\CITY.TMP"] = [99];
        var home = ClassicCityNameFile.Prepare(storage, names, "H", "H", TextCase.Ascii, "FRE");
        Equal(ClassicCityFileKind.HomeSkipped, home.Kind); ClassicCityNameFile.Publish(storage, home); Equal(0, storage.Calls.Count);
        var absent = ClassicCityNameFile.Prepare(storage, names, "A", "H", TextCase.Ascii, "FRE");
        Equal(ClassicCityFileKind.Absent, absent.Kind); ClassicCityNameFile.Publish(storage, absent); Equal(false, storage.Files.ContainsKey("A\\CITY.FRE"));
        var prepared = ClassicCityNameFile.Prepare(storage, names, "S", "H", TextCase.Ascii, "FRE");
        Equal(ClassicCityFileKind.Replace, prepared.Kind); byte[] original = storage.Files["S\\CITY.FRE"].ToArray();
        storage.FailWrite = true; Throws<IOException>(() => ClassicCityNameFile.Publish(storage, prepared)); BytesEqual(original, storage.Files["S\\CITY.FRE"]);
        storage.FailWrite = false; ClassicCityNameFile.Publish(storage, prepared); BytesEqual(ByteText("@NEW0\r\nScenario\r\n"), storage.Files["S\\CITY.FRE"]);
        BytesEqual([99], storage.Files["S\\CITY.TMP"]); BytesEqual(ByteText("@Old0\r\nHome\r\n"), storage.Files["H\\CITY.FRE"]);
        Equal(ClassicCityFileKind.Absent, ClassicCityNameFile.Prepare(storage, names, "h", "H", TextCase.Ascii, "FRE").Kind);
        storage.FailRead = true; Throws<IOException>(() => ClassicCityNameFile.Prepare(storage, names, "S", "H", TextCase.Ascii)); storage.FailRead = false;
        foreach (var extension in new[] { "", "TMP", "../TXT", "TXT:bad" })
        { Throws<ArgumentException>(() => ClassicCityNameFile.Prepare(storage, names, "S", "H", TextCase.Ascii, extension)); }
    }
    // S04 ignores CITY failure and accepts tables before RULES export. This composition
    // exercises the ordering without claiming the pending session/UI integration.
    private static void TribeRuleFileFailureOrdering()
    {
        var (process, world) = TribeEditorFixture(); var rules = process.Rules;
        world.Civilizations[1].Tribe = 0; world.Names[1].Tribe = "Local";
        rules.Leaders[0].Plural = new("Default"); var editor = new TribeRuleEditor(world, rules);
        editor.SetFields(0, new(3, 2, 1, 0)); editor.RenameGovernment(0, "Edited");
        var storage = new RuleExportStorage { FailWrite = true }; storage.Files["S\\CITY.TXT"] = ByteText("@Local\r\nKeep\r\n"); storage.Files["H\\RULES.TXT"] = TribeRuleSource();
        var city = ClassicCityNameFile.Prepare(storage, editor.CityNames(), "S", "H", TextCase.Ascii);
        Throws<IOException>(() => ClassicCityNameFile.Publish(storage, city));
        editor.Apply(); Equal((short)3, world.Names[1].CityStyle); Equal((sbyte)1, rules.Leaders[0].Attack); Equal("Edited", rules.Definitions.Governments[0].Identity.Name);
        var output = ClassicRuleFile.PrepareTribes(storage, rules, "S", "H"); Throws<IOException>(() => ClassicRuleFile.Publish(storage, output));
        Equal("Edited", rules.Definitions.Governments[0].Identity.Name); Equal("Default", rules.Leaders[0].Plural.Text);
        BytesEqual(ByteText("@Local\r\nKeep\r\n"), storage.Files["S\\CITY.TXT"]);
        storage.FailWrite = false; ClassicCityNameFile.Publish(storage, city); BytesEqual(ByteText("@DEFAULT\r\nKeep\r\n"), storage.Files["S\\CITY.TXT"]);
    }
}
