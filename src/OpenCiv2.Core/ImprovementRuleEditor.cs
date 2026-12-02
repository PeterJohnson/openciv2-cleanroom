using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Core;

public sealed record ImprovementRuleFields(int Cost, int Upkeep, AdvanceReference Prerequisite, AdvanceReference Expiry);
public sealed record ImprovementRuleDraft(string Name, ImprovementRuleFields Fields);

/// <summary>S04 §§2,4. Exclusive draft over all 67 improvements, including wonders.
/// Apply changes definitions only; it does not acquire buildings, charge upkeep or expire wonders.</summary>
public sealed class ImprovementRuleEditor
{
    private readonly RuleTables rules;
    private readonly ImprovementRuleDraft[] rows;
    public bool IsOpen { get; private set; } = true;
    public OwnedList<ImprovementRuleDraft> Rows => new(rows);

    public ImprovementRuleEditor(RuleTables rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        this.rules = rules;
        rows = rules.Improvements.Select((row, i) => new ImprovementRuleDraft(Prefix(row.Identity.Name, 39),
            new(row.CostRows, row.Upkeep, row.Prerequisite,
                i >= 39 ? rules.WonderObsolescence[i - 39] : AdvanceReference.None))).ToArray();
        // Display the actual first-wonder expiry instead of original private scratch.
        // Like the hidden non-wonder controls, that draft field never publishes.
        foreach (var row in rows)
        { Validate(row.Fields); }
    }

    public bool SetFields(int row, ImprovementRuleFields fields)
    {
        Check(row);
        ArgumentNullException.ThrowIfNull(fields);
        Validate(fields);
        var corrected = fields with { Cost = Math.Clamp(fields.Cost, 0, 255), Upkeep = Math.Clamp(fields.Upkeep, 0, 255) };
        rows[row] = rows[row] with { Fields = corrected };
        return corrected != fields;
    }

    public void Rename(int row, string name)
    {
        Check(row);
        ArgumentException.ThrowIfNullOrEmpty(name);
        if (name.Contains('\0') || name.EnumerateRunes().Count() > 24)
        { throw new ArgumentException("Improvement names admit at most 24 characters without NUL", nameof(name)); }
        rows[row] = rows[row] with { Name = name };
    }

    public void Apply()
    {
        CheckOpen();
        var staged = rules.Improvements.Select((live, i) => live with
        {
            Identity = live.Identity with { Name = Prefix(rows[i].Name, 24) },
            CostRows = (byte)rows[i].Fields.Cost,
            Upkeep = (byte)rows[i].Fields.Upkeep,
            Prerequisite = rows[i].Fields.Prerequisite
        }).ToArray();
        staged.CopyTo(rules.Improvements, 0);
        for (int i = 40; i < RuleLimits.Improvements; ++i)
        { rules.WonderObsolescence[i - 39] = rows[i].Fields.Expiry; }
        IsOpen = false;
    }

    public void Cancel() { CheckOpen(); IsOpen = false; }
    private void CheckOpen()
    { if (!IsOpen) { throw new InvalidOperationException("Improvement rule editing is closed"); } }
    private void Check(int row)
    { CheckOpen(); ArgumentOutOfRangeException.ThrowIfNegative(row); ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, RuleLimits.Improvements); }
    private static void Validate(ImprovementRuleFields fields)
    {
        if ((int)fields.Prerequisite is < -2 or >= RuleLimits.Advances || (int)fields.Expiry is < -2 or >= RuleLimits.Advances)
        { throw new ArgumentException("Improvement rule editing requires nominal advance references"); }
    }
    private static string Prefix(string value, int length)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Contains('\0'))
        { throw new ArgumentException("Improvement names cannot contain NUL"); }
        return string.Concat(value.EnumerateRunes().Take(length));
    }
}
