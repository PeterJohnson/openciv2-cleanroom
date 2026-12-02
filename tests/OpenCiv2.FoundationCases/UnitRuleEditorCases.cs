using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static OwnedList<uint> UnitEditorRetainedFlags() => new(Enumerable.Range(0, 62).Select(i => i == 0 ? 0xffff8000U : 0x8000U));

    // S04 §5: signed loads are distinct from capture correction. Cancel changes nothing.
    private static void UnitRuleDraftLoading()
    {
        var rules = EditableUnits(); var events = new EventState(); var flags = UnitEditorRetainedFlags();
        rules.Units[0] = rules.Units[0] with
        {
            Identity = new("stable", new string('x', 45)),
            Role = (RuleRole)128,
            Domain = (RuleDomain)255,
            CostRows = 200,
            Capacity = 255,
            Movement = 251,
            Range = 128,
            Attack = 255,
            Defense = 254,
            HitPoints = 130,
            Firepower = 255
        };
        var before = rules.Snapshot(); var editor = new ClassicUnitRuleEditor(rules, events, flags); var rows = editor.Rows;
        Equal(62, rows.Count); Equal(42, editor.MaximumMovement); Equal(new string('x', 39), rows[0].Name);
        Equal(-56, rows[0].Fields.Cost); Equal(-1, rows[0].Fields.Holds); Equal(-1, rows[0].Fields.Movement);
        Equal(-128, rows[0].Fields.Range); Equal(-1, rows[0].Fields.Attack); Equal(-2, rows[0].Fields.Defense);
        Equal(-12, rows[0].Fields.HitPoints); Equal(-1, rows[0].Fields.Firepower); Equal(0xffff8001U, rows[0].Flags);
        editor.Rename(61, "Last unit"); editor.Abilities(0, 0, new() { Alpine = true });
        Equal("Unit 61", rows[61].Name); Equal(0xffff8001U, rows[0].Flags);
        editor.Cancel(); Equal(false, editor.IsOpen); Equal(before, rules.Snapshot()); Equal(0xffff8000U, flags[0]);
        Throws<InvalidOperationException>(() => editor.Apply(() => { })); Throws<InvalidOperationException>(editor.Cancel);
        Throws<InvalidOperationException>(() => editor.Rename(0, "Closed"));
        var accepted = new ClassicUnitRuleEditor(rules, events, flags).Apply(() => throw new Exception("No referenced rename"));
        Equal(null, accepted.EventsExported); Equal(0, accepted.RenamedReferences); Equal(flags, accepted.RetainedFlags);
        Equal(new string('x', 14), rules.Units[0].Identity.Name); Equal("stable", rules.Units[0].Identity.Id);
        Equal((byte)200, rules.Units[0].CostRows); Equal((byte)253, rules.Units[0].Movement); Equal((byte)136, rules.Units[0].HitPoints);
        Equal((RuleRole)128, rules.Units[0].Role); Equal((RuleDomain)255, rules.Units[0].Domain);
        Equal(before.Advances, rules.Snapshot().Advances); Equal(before.Improvements, rules.Snapshot().Improvements);
    }

    private static void UnitRuleDraftCapture()
    {
        var rules = EditableUnits(); var editor = new ClassicUnitRuleEditor(rules, new(), UnitEditorRetainedFlags());
        var first = editor.Rows[0].Fields;
        Equal(true, editor.SetFields(0, first with
        {
            Cost = int.MinValue,
            Holds = int.MaxValue,
            Movement = int.MaxValue,
            Range = int.MinValue,
            Attack = int.MaxValue,
            Defense = int.MinValue,
            HitPoints = int.MaxValue,
            Firepower = int.MinValue
        }));
        Equal(first with { Cost = 1, Holds = 127, Movement = 42, Range = 0, Attack = 127, Defense = 0, HitPoints = 12, Firepower = 0 }, editor.Rows[0].Fields);
        Equal(false, editor.SetFields(0, editor.Rows[0].Fields));
        rules.Cosmic = rules.Cosmic with { RoadMovementMultiplier = 7 };
        Equal(42, editor.MaximumMovement); // Bound belongs to setup, not current cosmic values.
        var hidden = editor.Rows[0].Fields with { Holds = 11, Range = 19 };
        foreach (var domain in new[] { RuleDomain.Air, RuleDomain.Sea, RuleDomain.Land })
        {
            editor.SetFields(0, hidden with { Domain = domain });
            Equal(11, editor.Rows[0].Fields.Holds); Equal(19, editor.Rows[0].Fields.Range);
        }
        editor.Apply(() => { }); Equal((byte)38, rules.Units[0].Movement); Equal((byte)120, rules.Units[0].HitPoints);
        Equal((byte)11, rules.Units[0].Capacity); Equal((byte)19, rules.Units[0].Range);
        var small = new ClassicUnitRuleEditor(rules, new(), UnitEditorRetainedFlags()); Equal(18, small.MaximumMovement);
        Equal(5, small.Rows[0].Fields.Movement); // New load divides by the new live multiplier.
        rules.Cosmic = rules.Cosmic with { RoadMovementMultiplier = 255 };
        var zeroBound = new ClassicUnitRuleEditor(rules, new(), UnitEditorRetainedFlags()); Equal(0, zeroBound.MaximumMovement);
        Equal(true, zeroBound.SetFields(0, zeroBound.Rows[0].Fields with { Movement = 1 })); Equal(0, zeroBound.Rows[0].Fields.Movement);
        rules.Cosmic = rules.Cosmic with { RoadMovementMultiplier = 0 };
        small.Apply(() => { }); Equal((byte)0, rules.Units[0].Movement);
        Throws<InvalidDataException>(() => ClassicRuleWriter.EncodeUnits(rules)); // Apply multiplies; export divides.
    }

    private static void UnitRuleDraftAdmission()
    {
        var rules = EditableUnits(); var flags = UnitEditorRetainedFlags(); var editor = new ClassicUnitRuleEditor(rules, new(), flags);
        var before = editor.Rows; var first = before[0].Fields;
        foreach (int value in new[] { -3, 100, short.MinValue, short.MaxValue })
        {
            Throws<ArgumentException>(() => editor.SetFields(0, first with { Prerequisite = (AdvanceReference)value }));
            Throws<ArgumentException>(() => editor.SetFields(0, first with { ObsoleteBy = (AdvanceReference)value }));
        }
        Throws<ArgumentException>(() => editor.SetFields(0, first with { Role = (RuleRole)8 }));
        Throws<ArgumentException>(() => editor.SetFields(0, first with { Domain = (RuleDomain)3 }));
        foreach (string name in new[] { "", "bad\0name", new string('x', 15) })
        { Throws<ArgumentException>(() => editor.Rename(0, name)); }
        Throws<ArgumentOutOfRangeException>(() => editor.SetFields(-1, first));
        Throws<ArgumentOutOfRangeException>(() => editor.Abilities(62, 0, default));
        Throws<ArgumentNullException>(() => editor.Apply(null!)); Equal(true, editor.IsOpen); Equal(before, editor.Rows);
        editor.Rename(0, string.Concat(Enumerable.Repeat("𐐀", 14)));
        editor.Apply(() => { }); Equal(14, rules.Units[0].Identity.Name.EnumerateRunes().Count());
        Throws<ArgumentException>(() => new ClassicUnitRuleEditor(rules, new(), new([0U])));
        Throws<ArgumentException>(() => new ClassicUnitRuleEditor(rules, new(), new(Enumerable.Repeat(1U, 62))));
        rules.Cosmic = rules.Cosmic with { RoadMovementMultiplier = 0 }; var saved = rules.Snapshot();
        Throws<ArgumentException>(() => new ClassicUnitRuleEditor(rules, new(), flags)); Equal(saved, rules.Snapshot());
        rules.Cosmic = rules.Cosmic with { RoadMovementMultiplier = 3 };
        rules.Units[0] = rules.Units[0] with { Prerequisite = AdvanceReference.Invalid };
        Throws<ArgumentException>(() => new ClassicUnitRuleEditor(rules, new(), flags));
    }

    private static void UnitRuleDraftAbilities()
    {
        // F03 retains the unassigned bit separately from gameplay abilities.
        var source = new ClassicTextInput(); source.Files["scenario/RULES.TXT"] = "@UNITS\nTest,nil,0,1,0,1,1,1,1,1,0,0,nil,1000000000000001\n\n";
        using var reader = source.Reader(); Equal(true, reader.Open("rules", ByteText("UNITS")));
        var loader = new RuleLoader(reader, TextCase.Ascii); loader.Units(); var input = loader.Snapshot();
        var captured = RuleCompatibility.CaptureUnitFlags(input); Equal(62, captured.Count); Equal(0x8000U, captured[0]);
        var rules = EditableUnits(); var flags = UnitEditorRetainedFlags(); var editor = new ClassicUnitRuleEditor(rules, new(), flags);
        foreach (int reply in new[] { -1, 1, int.MinValue, int.MaxValue })
        { editor.Abilities(0, reply, default); Equal(0xffff8001U, editor.Rows[0].Flags); }
        editor.Abilities(1, 0, StateConversion.DecodeUnitAbilities(0xffffc001U)); Equal(0x4001U, editor.Rows[1].Flags);
        editor.Abilities(1, 1, default); Equal(0x4001U, editor.Rows[1].Flags);
        editor.Abilities(2, 0, default); Equal(0U, editor.Rows[2].Flags);
        var result = editor.Apply(() => { }); Equal(0xffff8000U, result.RetainedFlags[0]); Equal(0U, result.RetainedFlags[1]); Equal(0U, result.RetainedFlags[2]);
        Equal(0x4001U, StateConversion.EncodeUnitAbilities(rules.Units[1].Abilities)); Equal(0U, StateConversion.EncodeUnitAbilities(rules.Units[2].Abilities));
        Equal(0x8000U, captured[0]); Equal(0x8000U, RuleCompatibility.RetainedUnitFlags(input, 0)); Equal(0x8000U, flags[1]);
        var reopened = new ClassicUnitRuleEditor(rules, new(), result.RetainedFlags);
        Equal(0xffff8001U, reopened.Rows[0].Flags); Equal(0x4001U, reopened.Rows[1].Flags); Equal(0U, reopened.Rows[2].Flags);
        reopened.Abilities(0, 0, default); reopened.Cancel();
        Equal(0xffff8001U, new ClassicUnitRuleEditor(rules, new(), result.RetainedFlags).Rows[0].Flags);
    }

    private static void UnitRuleDraftPublication()
    {
        foreach (bool loaded in new[] { false, true })
        {
            var rules = EditableUnits(); var events = new EventState { Loaded = loaded }; var entry = events.Collection.Append();
            entry.SetString(0, new("Unit 0")); entry.SetString(25, new("Unit 1")); entry.SetString(29, entry.Strings[0]);
            entry.Values.UnitType = 7; var before = rules.Snapshot(); var editor = new ClassicUnitRuleEditor(rules, events, UnitEditorRetainedFlags());
            editor.Rename(0, "Unit 1"); editor.Rename(1, "Final");
            for (int i = 0; i < 62; ++i)
            {
                editor.SetFields(i, new(AdvanceReference.Never, (AdvanceReference)99, RuleRole.Trade, RuleDomain.Air,
                    i + 1, i, 2, 3, 4, 5, 6, 7));
                if (i >= 2) { editor.Rename(i, "Edited " + i); }
            }
            int exports = 0;
            var result = editor.Apply(() =>
            {
                ++exports; Equal(before, rules.Snapshot()); Equal("Final", entry.Strings[0].Value); Equal("Final", entry.Strings[25].Value);
                Throws<InvalidOperationException>(() => editor.Rename(0, "Reentry")); Throws<InvalidOperationException>(editor.Cancel);
            });
            Equal(1, exports); Equal(3, result.RenamedReferences); Equal(true, result.EventsExported); Equal(false, editor.IsOpen);
            Equal(loaded, events.Loaded); Equal(7, entry.Values.UnitType); Equal(true, entry.Strings[0] == entry.Strings[29]);
            for (int i = 0; i < 62; ++i)
            {
                var row = rules.Units[i]; Equal(before.Units[i].Identity.Id, row.Identity.Id);
                Equal(i == 0 ? "Unit 1" : i == 1 ? "Final" : "Edited " + i, row.Identity.Name);
                Equal(AdvanceReference.Never, row.Prerequisite); Equal((AdvanceReference)99, row.ObsoleteBy);
                Equal(RuleRole.Trade, row.Role); Equal(RuleDomain.Air, row.Domain); Equal((byte)(i + 1), row.CostRows);
                Equal((byte)i, row.Capacity); Equal((byte)6, row.Movement); Equal((byte)3, row.Range);
                Equal((byte)4, row.Attack); Equal((byte)5, row.Defense); Equal((byte)60, row.HitPoints); Equal((byte)7, row.Firepower);
            }
            Equal(before.Advances, rules.Snapshot().Advances); Equal(before.Terrain, rules.Snapshot().Terrain);
            Equal(before.Improvements, rules.Snapshot().Improvements);
        }
    }

    private static void UnitRuleDraftOutputFailures()
    {
        foreach (Exception failure in new Exception[] { new IOException(), new InvalidDataException(), new UnauthorizedAccessException(), new ArgumentException(), new ContentException("test", "test", "test") })
        {
            var rules = EditableUnits(); var events = new EventState(); var entry = events.Collection.Append(); entry.SetString(32, new("Unit 0"));
            var editor = new ClassicUnitRuleEditor(rules, events, UnitEditorRetainedFlags()); editor.Rename(0, "Accepted");
            var result = editor.Apply(() => throw failure);
            Equal(false, result.EventsExported); Equal(1, result.RenamedReferences); Equal(false, editor.IsOpen);
            Equal("Accepted", rules.Units[0].Identity.Name); Equal("Accepted", entry.Strings[32].Value); Equal(false, events.Loaded);
            // A later RULES publication failure cannot undo either accepted graph.
            var storage = new RuleExportStorage(); storage.Files["H\\RULES.TXT"] = ByteText("@UNITS\nold\n\n");
            var prepared = ClassicRuleFile.PrepareUnits(storage, rules, "H", "H"); storage.FailWrite = true;
            Throws<IOException>(() => ClassicRuleFile.Publish(storage, prepared)); Equal("Accepted", rules.Units[0].Identity.Name);
            Equal("Accepted", entry.Strings[32].Value);
        }
        var f = new BuildingEffectsFixture(); f.Rules.Restore(EditableUnits().Snapshot());
        f.Data.AddUnit(0, 1, 0, new(10, 10)); f.Data.Unit(0).MovesUsed = 17; f.Data.Unit(0).Damage = 9;
        var unit = f.Data.Unit(0); var worldBefore = f.World.Events.Collection.Capture();
        Equal(10, UnitMovement.MaximumHitPoints(f.Rules, unit));
        var live = new ClassicUnitRuleEditor(f.Rules, f.World.Events, UnitEditorRetainedFlags());
        live.SetFields(0, live.Rows[0].Fields with { HitPoints = 12, Movement = 42 });
        var applied = live.Apply(() => throw new Exception("No renamed event")); Equal(null, applied.EventsExported);
        Equal(120, UnitMovement.MaximumHitPoints(f.Rules, unit)); Equal(unit, f.Data.Unit(0)); Equal(worldBefore, f.World.Events.Collection.Capture());
    }
}
