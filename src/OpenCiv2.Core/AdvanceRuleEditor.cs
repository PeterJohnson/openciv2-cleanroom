using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Core;

public sealed record AdvanceRuleFields(AdvanceReference First, AdvanceReference Second,
    AdvanceEpoch Epoch, AdvanceCategory Category, int AiValue, int CivilizedAiModifier);
public sealed record AdvanceRuleDraft(string Name, AdvanceRuleFields Fields);
public sealed record AdvanceRuleUsage(bool Unit, int Index, string Name, string? OtherPrerequisite);

/// <summary>S04 §§2–3. An exclusively owned draft; Apply publishes rules, not research or
/// acquisition effects. File output is a subsequent operation and cannot undo Apply.</summary>
public sealed class AdvanceRuleEditor
{
    private readonly RuleTables rules;
    private readonly AdvanceRuleDraft[] rows;
    public bool IsOpen { get; private set; } = true;
    public OwnedList<AdvanceRuleDraft> Rows => new(rows);

    public AdvanceRuleEditor(RuleTables rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        this.rules = rules;
        rows = rules.Advances.Select(a => new AdvanceRuleDraft(Prefix(a.Identity.Name, 39),
            new(a.Prerequisites[0], a.Prerequisites[1], a.Epoch, a.Category, a.AiValue, a.CivilizedAiModifier))).ToArray();
        foreach (var row in rows)
        { Validate(row.Fields); }
    }

    /// <summary>Stores corrected numeric values and reports whether acknowledgement is needed.</summary>
    public bool SetFields(int row, AdvanceRuleFields fields)
    {
        Check(row);
        ArgumentNullException.ThrowIfNull(fields);
        Validate(fields);
        var corrected = fields with
        {
            AiValue = Math.Clamp(fields.AiValue, -128, 127),
            CivilizedAiModifier = Math.Clamp(fields.CivilizedAiModifier, -128, 127)
        };
        rows[row] = rows[row] with { Fields = corrected };
        return corrected != fields;
    }

    public void Rename(int row, string name)
    {
        Check(row);
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (name.Contains('\0') || name.EnumerateRunes().Count() > 19)
        { throw new ArgumentException("Technology names admit at most 19 characters without NUL", nameof(name)); }
        rows[row] = rows[row] with { Name = name };
    }

    /// <summary>Dependencies use live tables and names, including first-prerequisite preference.</summary>
    public OwnedList<AdvanceRuleUsage> Usage(int row)
    {
        Check(row);
        List<AdvanceRuleUsage> result = [];
        for (int i = 0; i < rules.Units.Length; ++i)
        {
            if ((int)rules.Units[i].Prerequisite == row)
            { result.Add(new(true, i, rules.Units[i].Identity.Name, null)); }
        }
        for (int i = 0; i < rules.Advances.Length; ++i)
        {
            var advance = rules.Advances[i];
            var prerequisites = advance.Prerequisites;
            int other = (int)prerequisites[0] == row ? 1 : (int)prerequisites[1] == row ? 0 : -1;
            if (other < 0)
            { continue; }
            int reference = (int)prerequisites[other];
            if (reference >= rules.Advances.Length)
            { throw new ArgumentException("Advance reference outside table"); }
            result.Add(new(false, i, advance.Identity.Name, reference < 0 ? null : rules.Advances[reference].Identity.Name));
        }
        return new(result);
    }

    public void Apply()
    {
        CheckOpen();
        var staged = rules.Advances.Select((live, i) => live with
        {
            Identity = live.Identity with { Name = Prefix(rows[i].Name, 19) },
            Prerequisites = new([rows[i].Fields.First, rows[i].Fields.Second]),
            Epoch = rows[i].Fields.Epoch,
            Category = rows[i].Fields.Category,
            AiValue = (sbyte)rows[i].Fields.AiValue,
            CivilizedAiModifier = (sbyte)rows[i].Fields.CivilizedAiModifier
        }).ToArray();
        // X01 permits validating unpublished work. FollowDisabled rejects nonterminating
        // disabled chains without corrupting live rules; enabled cycles remain admitted.
        ushort count = RuleNormalization.FixAdvanceReferences(staged);
        staged.CopyTo(rules.Advances, 0);
        rules.EnabledAdvanceCount = count;
        IsOpen = false;
    }

    public void Cancel() { CheckOpen(); IsOpen = false; }
    private void CheckOpen()
    { if (!IsOpen) { throw new InvalidOperationException("Technology rule editing is closed"); } }
    private void Check(int row)
    { CheckOpen(); ArgumentOutOfRangeException.ThrowIfNegative(row); ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, RuleLimits.Advances); }
    private static void Validate(AdvanceRuleFields fields)
    {
        if ((int)fields.First is < -2 or >= RuleLimits.Advances || (int)fields.Second is < -2 or >= RuleLimits.Advances
            || !Enum.IsDefined(fields.Epoch) || !Enum.IsDefined(fields.Category))
        { throw new ArgumentException("Technology rule editing requires nominal prerequisites, epochs and categories"); }
    }
    private static string Prefix(string value, int length)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Contains('\0'))
        { throw new ArgumentException("Technology names cannot contain NUL"); }
        return string.Concat(value.EnumerateRunes().Take(length));
    }
}
