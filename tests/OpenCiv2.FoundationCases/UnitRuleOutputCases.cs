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
    private static RuleTables EditableUnits()
    {
        var rules = EditableAdvances();
        rules.Cosmic = rules.Cosmic with { RoadMovementMultiplier = 3 };
        for (int i = 0; i < RuleLimits.UnitTypes; ++i)
        {
            rules.Units[i] = new()
            {
                Identity = new("unit.test." + i, "Unit " + i),
                ObsoleteBy = AdvanceReference.None,
                Prerequisite = (AdvanceReference)(i % 100),
                Domain = (RuleDomain)(i % 3),
                Role = (RuleRole)(i % 8),
                Movement = (byte)(3 * (i % 40)),
                Range = (byte)i,
                Attack = (byte)i,
                Defense = (byte)i,
                HitPoints = (byte)(10 * (1 + i % 12)),
                Firepower = (byte)(i % 3),
                CostRows = (byte)(i + 1),
                Capacity = (byte)i,
                Abilities = StateConversion.DecodeUnitAbilities(1U << (i % 15))
            };
        }
        return rules;
    }

    // S04 §5 / S02 §2: logical aliases, stored strings and visit order matter.
    private static void UnitRuleEventNames()
    {
        var state = new EventState(); var events = state.Collection;
        var first = events.Append(); var second = events.Append(); var empty = events.Append();
        var shared = new EventString("Alpha");
        first.Values = new() { UnitType = 3, MoveUnitType = 4, CreateUnitType = 5 };
        var values = first.Values;
        first.SetString(0, shared); first.SetString(25, shared); first.SetString(1, shared);
        first.SetString(29, new("Alpha")); first.SetString(32, new("Alpha"));
        first.SetString(31, new("Alpha")); second.SetString(0, shared);
        second.SetString(25, new("Beta")); second.SetString(29, new("alpha")); second.SetString(32, new(""));
        Equal(3, ScenarioEventUnitNames.Rename(events, "Alpha", "Beta"));
        Equal("Beta", first.Strings[1].Value); Equal("Alpha", first.Strings[31].Value);
        Equal("alpha", second.Strings[29].Value); Equal("", second.Strings[32].Value);
        Equal(false, empty.Strings[0].Present); Equal(false, state.Loaded); Equal(values, first.Values);
        Equal(4, ScenarioEventUnitNames.Rename(events, "Beta", "Gamma"));
        Equal(true, first.Strings[0] == first.Strings[25]); Equal(true, first.Strings[0] == second.Strings[0]);
        Equal(false, first.Strings[29] == first.Strings[32]);
        Equal(6, ScenarioEventUnitNames.Rename(events, "Gamma", "Gamma"));
        Equal(0, ScenarioEventUnitNames.Rename(events, "GAMMA", "different"));
        Equal(4, ScenarioEventUnitNames.Rename(events, "Gamma", string.Concat(Enumerable.Repeat("𐐀", 15))));
        Equal(string.Concat(Enumerable.Repeat("𐐀", 14)), second.Strings[25].Value);
        var before = events.Capture();
        Throws<ArgumentException>(() => ScenarioEventUnitNames.Rename(events, "Alpha", "bad\0name"));
        Equal(before, events.Capture());
        Equal(0, ScenarioEventUnitNames.Rename(new EventCollection(), "Alpha", "Beta"));
    }

    // Output reads stored renamed text even for disabled/retained action fields;
    // propagation itself never turns those actions on or alters numeric selectors.
    private static void UnitRuleEventNameOutput()
    {
        var events = new EventCollection(); var entry = events.Append();
        entry.Values = new() { Trigger = EventTrigger.UnitKilled, UnitType = 17, MoveUnitType = 18, CreateUnitType = 19 };
        entry.SetString(0, new("Old")); entry.SetString(25, new("Old")); entry.SetString(29, new("Old")); entry.SetString(32, new("Old"));
        entry.SetString(2, new("Romans")); entry.SetString(3, new("Greeks"));
        Equal(4, ScenarioEventUnitNames.Rename(events, "Old", "Long replacement"));
        Equal("Long replaceme", entry.Strings[32].Value);
        string output = ClassicText.DecodeWindows1252(ClassicEventWriter.Encode(events, Enumerable.Repeat("Civ", 8).ToArray()));
        Equal(true, output.Contains("unit=Long replaceme\r\n", StringComparison.Ordinal));
        Equal(false, output.Contains("MOVEUNIT", StringComparison.Ordinal));
        Equal(false, output.Contains("CREATEUNIT", StringComparison.Ordinal));
        Equal(17, entry.Values.UnitType); Equal(18, entry.Values.MoveUnitType); Equal(19, entry.Values.CreateUnitType);
    }

    // S04 §8: exact text, signed-byte arithmetic, truncation and descending abilities.
    private static void UnitRuleClassicOutput()
    {
        var rules = EditableUnits();
        rules.Units[0] = rules.Units[0] with
        {
            Identity = new("stable", "Café"),
            ObsoleteBy = AdvanceReference.Never,
            Prerequisite = (AdvanceReference)99,
            Domain = (RuleDomain)255,
            Role = (RuleRole)128,
            Movement = 251,
            Range = 128,
            Attack = 255,
            Defense = 246,
            HitPoints = 127,
            Firepower = 255,
            CostRows = 128,
            Capacity = 255,
            Abilities = StateConversion.DecodeUnitAbilities(0xffffc001U)
        };
        var before = rules.Snapshot(); byte[] bytes;
        var culture = CultureInfo.CurrentCulture; var unusual = (CultureInfo)CultureInfo.InvariantCulture.Clone(); unusual.NumberFormat.NegativeSign = "minus";
        try { CultureInfo.CurrentCulture = unusual; bytes = ClassicRuleWriter.EncodeUnits(rules); }
        finally { CultureInfo.CurrentCulture = culture; }
        var rows = ClassicText.DecodeWindows1252(bytes).Split("\r\n"); Equal(63, rows.Length); Equal("", rows[^1]);
        Equal("Café," + new string(' ', 9) + "no, -1, -1.,-128, -1a,-10d, 12h,-1f, -128,-1, -128, X7,  100000000000001", rows[0]);
        Equal(before, rules.Snapshot());
        rules.Units[0] = rules.Units[0] with { Movement = 128, HitPoints = 128, Defense = 10, ObsoleteBy = AdvanceReference.None };
        string negative = ClassicText.DecodeWindows1252(ClassicRuleWriter.EncodeUnits(rules)).Split("\r\n")[0];
        Equal(true, negative.Contains("nil,-1, -42.,", StringComparison.Ordinal));
        Equal(true, negative.Contains("10d,-12h,", StringComparison.Ordinal));
        rules.Cosmic = rules.Cosmic with { RoadMovementMultiplier = 255 };
        Equal(true, ClassicText.DecodeWindows1252(ClassicRuleWriter.EncodeUnits(rules)).Contains("nil,-1,  0.,", StringComparison.Ordinal));
        rules.Cosmic = rules.Cosmic with { RoadMovementMultiplier = 0 };
        Throws<InvalidDataException>(() => ClassicRuleWriter.EncodeUnits(rules));
        rules.Cosmic = rules.Cosmic with { RoadMovementMultiplier = 3 };
        foreach (string name in new[] { "A,B", "A;B", "A\nB", "@RULES", " A", "世界" })
        {
            rules.Units[0] = rules.Units[0] with { Identity = new("stable", name) };
            if (name == "世界") { Throws<ContentException>(() => ClassicRuleWriter.EncodeUnits(rules)); }
            else { Throws<InvalidDataException>(() => ClassicRuleWriter.EncodeUnits(rules)); }
        }
    }

    private static void UnitRuleClassicReimport()
    {
        var rules = EditableUnits();
        var input = new ClassicTextInput();
        input.Files["scenario/RULES.TXT"] = "@UNITS\n" + ClassicText.DecodeWindows1252(ClassicRuleWriter.EncodeUnits(rules)) + "\n";
        using var reader = input.Reader(); Equal(true, reader.Open("rules", ByteText("UNITS")));
        var loader = new RuleLoader(reader, TextCase.Ascii); loader.Units(); var operands = loader.Snapshot();
        var state = new RuleState(); state.Definitions.Cosmic = rules.Cosmic;
        new RuleInstaller(operands, state).Units();
        for (int i = 0; i < 62; ++i)
        {
            var expected = rules.Units[i]; var actual = state.Definitions.Units[i];
            Equal(expected with { Identity = actual.Identity }, actual); Equal(expected.Identity.Name, actual.Identity.Name);
            Equal(0U, RuleCompatibility.RetainedUnitFlags(operands, i));
        }
    }

    private static void UnitRuleFilePublication()
    {
        var rules = EditableUnits(); byte[] rows = ClassicRuleWriter.EncodeUnits(rules);
        byte[] prefix = [0x81, .. ByteText("\r\n  @uNiTs \r\n")], tail = ByteText("\r\n@OTHER\r\nuntouched\r\n");
        byte[] original = [.. prefix, .. ByteText("old\r\n"), .. tail];
        byte[] expected = [.. prefix, .. rows, .. tail];
        BytesEqual(expected, ClassicRuleWriter.ReplaceUnits(original, rules));
        BytesEqual(expected, ClassicRuleWriter.ReplaceUnits(expected, rules));
        foreach (string bad in new[] { "", "@UNIT\nold\n\n", "@UNITS\nold\n" })
        { Throws<InvalidDataException>(() => ClassicRuleWriter.ReplaceUnits(ByteText(bad), rules)); }
        foreach (var kind in Enum.GetValues<ClassicRuleFileKind>())
        {
            var storage = new RuleExportStorage(); storage.Files["H\\RULES.FRE"] = original;
            string directory = kind == ClassicRuleFileKind.HomeBackup ? "H" : "S";
            if (kind == ClassicRuleFileKind.ReplaceScenario) { storage.Files["S\\RULES.FRE"] = original; }
            storage.Files[directory + "\\RULES.BAK"] = [1, 2];
            var prepared = ClassicRuleFile.PrepareUnits(storage, rules, directory, "H", "FRE"); Equal(kind, prepared.Kind);
            BytesEqual(expected, prepared.Bytes.ToArray()); BytesEqual([1, 2], storage.Files[directory + "\\RULES.BAK"]);
            storage.FailWrite = true; Throws<IOException>(() => ClassicRuleFile.Publish(storage, prepared));
            BytesEqual(original, storage.Files["H\\RULES.FRE"]);
            storage.FailWrite = false; ClassicRuleFile.Publish(storage, prepared);
            BytesEqual(expected, storage.Files[prepared.Destination]); BytesEqual(original, storage.Files["H\\RULES.FRE"]);
            if (kind != ClassicRuleFileKind.HomeBackup)
            { BytesEqual(kind == ClassicRuleFileKind.ReplaceScenario ? original : [1, 2], storage.Files[directory + "\\RULES.BAK"]); }
        }
    }
}
