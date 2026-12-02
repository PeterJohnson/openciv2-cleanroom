using System.Globalization;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static RuleTables EditableAdvances()
    {
        var rules = new RuleTables();
        for (int i = 0; i < RuleLimits.Advances; ++i)
        {
            rules.Advances[i] = new()
            {
                Identity = new("advance.test." + i, "Advance " + i),
                Enabled = true,
                Prerequisites = new([AdvanceReference.None, AdvanceReference.None])
            };
        }
        rules.EnabledAdvanceCount = 100;
        return rules;
    }

    // S04 §§2–3: unpublished drafts, logical names and numeric correction, no research effects.
    private static void AdvanceRuleDraftPublication()
    {
        var rules = EditableAdvances();
        rules.Advances[0] = rules.Advances[0] with { Identity = new("stable.id", new string('x', 45)) };
        var before = rules.Snapshot(); var cancelled = new AdvanceRuleEditor(rules);
        Equal(new string('x', 39), cancelled.Rows[0].Name);
        var retained = cancelled.Rows;
        var fields = new AdvanceRuleFields(AdvanceReference.Never, AdvanceReference.None, AdvanceEpoch.Modern, AdvanceCategory.Applied, int.MinValue, int.MaxValue);
        Equal(true, cancelled.SetFields(0, fields)); Equal(-128, cancelled.Rows[0].Fields.AiValue); Equal(127, cancelled.Rows[0].Fields.CivilizedAiModifier);
        Equal(false, cancelled.SetFields(0, cancelled.Rows[0].Fields));
        cancelled.Rename(1, "Renamed"); Equal("Advance 1", retained[1].Name);
        Equal(before, rules.Snapshot()); cancelled.Cancel(); Equal(false, cancelled.IsOpen);
        Equal(before, rules.Snapshot()); Throws<InvalidOperationException>(cancelled.Apply);
        Throws<InvalidOperationException>(() => cancelled.SetFields(0, fields));
        var editor = new AdvanceRuleEditor(rules);
        editor.SetFields(0, fields);
        editor.Rename(1, string.Concat(Enumerable.Repeat("𐐀", 19)));
        editor.Apply(); Equal(false, editor.IsOpen);
        Equal("stable.id", rules.Advances[0].Identity.Id); Equal(new string('x', 19), rules.Advances[0].Identity.Name);
        Equal(19, rules.Advances[1].Identity.Name.EnumerateRunes().Count());
        Equal(true, rules.Advances[0].Enabled); Equal((ushort)100, rules.EnabledAdvanceCount);
        Equal(AdvanceReference.Never, rules.Advances[0].Prerequisites[0]);
        Equal((sbyte)-128, rules.Advances[0].AiValue); Equal((sbyte)127, rules.Advances[0].CivilizedAiModifier);
        Equal(AdvanceEpoch.Modern, rules.Advances[0].Epoch); Equal(AdvanceCategory.Applied, rules.Advances[0].Category);
        Equal(before.Units, rules.Snapshot().Units); Equal(before.Improvements, rules.Snapshot().Improvements);
        Throws<InvalidOperationException>(editor.Cancel);
    }

    private static void AdvanceRuleRelinkAndAdmission()
    {
        var rules = EditableAdvances();
        for (int i = 1; i < 4; ++i)
        { rules.Advances[i] = rules.Advances[i] with { Enabled = false, Prerequisites = new([(AdvanceReference)(i + 1), AdvanceReference.Never]) }; }
        rules.Advances[0] = rules.Advances[0] with { Prerequisites = new([(AdvanceReference)1, (AdvanceReference)3]) };
        rules.Advances[4] = rules.Advances[4] with { Prerequisites = new([(AdvanceReference)0, AdvanceReference.None]) };
        rules.Units[0] = rules.Units[0] with { Prerequisite = (AdvanceReference)1 };
        var editor = new AdvanceRuleEditor(rules); var fields = editor.Rows[1].Fields;
        foreach (var invalid in new[] { fields with { First = (AdvanceReference)100 }, fields with { Second = AdvanceReference.Invalid },
            fields with { Epoch = (AdvanceEpoch)4 }, fields with { Category = (AdvanceCategory)5 } })
        { Throws<ArgumentException>(() => editor.SetFields(1, invalid)); Equal(fields, editor.Rows[1].Fields); }
        foreach (string name in new[] { "", "bad\0name", new string('a', 20) })
        { Throws<ArgumentException>(() => editor.Rename(1, name)); }
        Throws<ArgumentOutOfRangeException>(() => editor.SetFields(-1, fields));
        Throws<ArgumentOutOfRangeException>(() => editor.Rename(100, "Name"));
        editor.SetFields(3, editor.Rows[3].Fields with { First = (AdvanceReference)1 });
        var before = rules.Snapshot(); Throws<ArgumentException>(editor.Apply);
        Equal(true, editor.IsOpen); Equal(before, rules.Snapshot());
        editor.SetFields(3, editor.Rows[3].Fields with { First = (AdvanceReference)4 });
        editor.Apply(); Equal((ushort)97, rules.EnabledAdvanceCount);
        Sequence(new[] { (AdvanceReference)4, (AdvanceReference)4 }, rules.Advances[0].Prerequisites);
        Equal((AdvanceReference)0, rules.Advances[4].Prerequisites[0]); // Enabled cycles are not disabled-chain faults.
        Equal(false, rules.Advances[1].Enabled); Equal((AdvanceReference)2, rules.Advances[1].Prerequisites[0]);
        Equal((AdvanceReference)1, rules.Units[0].Prerequisite); // No whole-loader normalization.
        var negative = new AdvanceRuleEditor(rules);
        negative.SetFields(3, negative.Rows[3].Fields with { First = AdvanceReference.None });
        negative.SetFields(0, negative.Rows[0].Fields with { First = (AdvanceReference)1 });
        negative.Apply(); Equal(AdvanceReference.None, rules.Advances[0].Prerequisites[0]);
        rules.Advances[99] = rules.Advances[99] with { Category = (AdvanceCategory)255 };
        Throws<ArgumentException>(() => new AdvanceRuleEditor(rules));
    }

    private static void AdvanceRuleLiveUsage()
    {
        var rules = EditableAdvances();
        rules.Units[0] = rules.Units[0] with { Identity = new("unit.a", "First unit"), Prerequisite = (AdvanceReference)1 };
        rules.Units[61] = rules.Units[61] with { Identity = new("unit.b", "Last unit"), Prerequisite = (AdvanceReference)1 };
        rules.Advances[2] = rules.Advances[2] with { Prerequisites = new([(AdvanceReference)1, (AdvanceReference)3]) };
        rules.Advances[4] = rules.Advances[4] with { Prerequisites = new([AdvanceReference.None, (AdvanceReference)1]) };
        rules.Advances[5] = rules.Advances[5] with { Prerequisites = new([(AdvanceReference)1, (AdvanceReference)1]) };
        var editor = new AdvanceRuleEditor(rules); var before = rules.Snapshot();
        editor.Rename(2, "Draft name"); editor.Rename(3, "Draft conjunction");
        editor.SetFields(4, editor.Rows[4].Fields with { Second = AdvanceReference.None });
        Sequence(new[] { new AdvanceRuleUsage(true, 0, "First unit", null), new(true, 61, "Last unit", null),
            new(false, 2, "Advance 2", "Advance 3"), new(false, 4, "Advance 4", null), new(false, 5, "Advance 5", "Advance 1") }, editor.Usage(1));
        Equal(before, rules.Snapshot());
        editor.Apply();
        var reopened = new AdvanceRuleEditor(rules);
        Equal("Draft name", reopened.Usage(1)[2].Name); Equal("Draft conjunction", reopened.Usage(1)[2].OtherPrerequisite);
        Equal(4, reopened.Usage(1).Count);
    }

    private static void AdvanceRuleClassicOutput()
    {
        var rules = EditableAdvances(); var editor = new AdvanceRuleEditor(rules);
        editor.Rename(0, "Café");
        editor.SetFields(0, new(AdvanceReference.Never, AdvanceReference.None, AdvanceEpoch.Ancient, AdvanceCategory.Applied, -128, 127));
        editor.SetFields(1, new((AdvanceReference)23, (AdvanceReference)99, AdvanceEpoch.Modern, AdvanceCategory.Military, 7, -1));
        editor.Apply(); var before = rules.Snapshot();
        var culture = CultureInfo.CurrentCulture; var unusual = (CultureInfo)CultureInfo.InvariantCulture.Clone(); unusual.NumberFormat.NegativeSign = "minus";
        byte[] encoded;
        try { CultureInfo.CurrentCulture = unusual; encoded = ClassicRuleWriter.EncodeAdvances(rules); }
        finally { CultureInfo.CurrentCulture = culture; }
        string text = ClassicText.DecodeWindows1252(encoded);
        var lines = text.Split("\r\n"); Equal(101, lines.Length); Equal("", lines[^1]);
        Equal("Café," + new string(' ', 15) + "-128,127,  no,  nil, 0, 4    ; AFl", lines[0]);
        Equal("Advance 1," + new string(' ', 10) + "7,-1,  E1,  X7,  3, 0    ; Alp", lines[1]);
        Equal(before, rules.Snapshot());
        var input = new ClassicTextInput(); input.Files["scenario/RULES.TXT"] = "@CIVILIZE\n" + text + "\n";
        using var reader = input.Reader(); Equal(true, reader.Open("rules", ByteText("CIVILIZE")));
        var loader = new RuleLoader(reader, TextCase.Ascii); loader.Advances();
        var installed = new RuleState(); new RuleInstaller(loader.Snapshot(), installed).Advances();
        for (int i = 0; i < RuleLimits.Advances; ++i)
        {
            var actual = installed.Definitions.Advances[i]; var expected = rules.Advances[i];
            Equal(expected.Identity.Name, actual.Identity.Name); Equal(expected.AiValue, actual.AiValue);
            Equal(expected.CivilizedAiModifier, actual.CivilizedAiModifier); Equal(expected.Prerequisites, actual.Prerequisites);
            Equal(expected.Epoch, actual.Epoch); Equal(expected.Category, actual.Category);
        }
        Equal(true, rules.Advances[0].Enabled); Equal(false, installed.Definitions.Advances[0].Enabled); // F03 recalculates; S04 Apply does not.
        foreach (string name in new[] { "A,B", "A;B", "A\nB", "@RULES", " A", "世界" })
        {
            rules.Advances[0] = rules.Advances[0] with { Identity = rules.Advances[0].Identity with { Name = name } };
            if (name == "世界") { Throws<ContentException>(() => ClassicRuleWriter.EncodeAdvances(rules)); }
            else { Throws<InvalidDataException>(() => ClassicRuleWriter.EncodeAdvances(rules)); }
            Equal(name, rules.Advances[0].Identity.Name); // Output rejection cannot undo an accepted edit.
        }
    }

    private static void AdvanceRuleSectionReplacement()
    {
        var rules = EditableAdvances(); byte[] rows = ClassicRuleWriter.EncodeAdvances(rules);
        byte[] prefix = [0x81, .. ByteText("\r\n" + new string('p', 254) + "\r\n  @cIvIlIzE  \r\n")];
        byte[] tail = ByteText("\r\n@IMPROVE\r\nUnchanged,1,2,nil\r\n\r\n");
        byte[] source = [.. prefix, .. ByteText("Old,3,4,nil,nil,0,0\r\n \r\nStill discarded\r\n"), .. tail];
        BytesEqual([.. prefix, .. rows, .. tail], ClassicRuleWriter.ReplaceAdvances(source, rules));
        byte[] again = ClassicRuleWriter.ReplaceAdvances(source, rules);
        BytesEqual(again, ClassicRuleWriter.ReplaceAdvances(again, rules));
        foreach (string bad in new[] { "", "@OTHER\n\n", "@CIVILIZE\nOld\n", new string('p', 255) + "@CIVILIZE\nOld\n" })
        { Throws<InvalidDataException>(() => ClassicRuleWriter.ReplaceAdvances(ByteText(bad), rules)); }
        byte[] lf = ByteText("@CIVILIZE\nold\n\nuntouched\n");
        BytesEqual([.. ByteText("@CIVILIZE\n"), .. rows, .. ByteText("\nuntouched\n")], ClassicRuleWriter.ReplaceAdvances(lf, rules));
    }
}
