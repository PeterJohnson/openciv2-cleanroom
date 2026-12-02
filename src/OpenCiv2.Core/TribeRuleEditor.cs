using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

public sealed record TribeRuleFields(int CityStyle, int Attack, int Expansion, int Civilization);
public sealed record TribeRuleDraft(string Plural, string Adjective, TribeRuleFields Fields);
public sealed record TribeCityName(string Before, string After);

/// <summary>S04 §7. Exclusive tribe/government/commodity drafts. The caller performs
/// CITY output before Apply and RULES output afterward, retaining accepted edits on failure.</summary>
public sealed class TribeRuleEditor
{
    private readonly GameState world;
    private readonly RuleState rules;
    private readonly TribeRuleDraft[] rows;
    private readonly GovernmentRule[] governments;
    private readonly string[] commodities;
    public bool IsOpen { get; private set; } = true;
    public OwnedList<TribeRuleDraft> Rows => new(rows);
    public OwnedList<GovernmentRule> Governments => new(governments);
    public OwnedList<string> Commodities => new(commodities);

    public TribeRuleEditor(GameState world, RuleState rules)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(rules);
        this.world = world;
        this.rules = rules;
        rows = rules.Leaders.Select((leader, tribe) =>
        {
            int owner = FirstOwner(tribe);
            return new TribeRuleDraft(Prefix(owner == 0 ? leader.Plural.Text : CivilizationText.Plural(world, rules, owner), 23),
                Prefix(owner == 0 ? leader.Adjective.Text : CivilizationText.Adjective(world, rules, owner), 23),
                new(owner == 0 ? leader.CityStyle : world.Names[owner].CityStyle,
                    leader.Attack + 1, leader.Expand + 1, leader.Civilize + 1));
        }).ToArray();
        // X01 owned text repairs the original unterminated generic-title scratch.
        governments = rules.Definitions.Governments.Select(row => row with
        { Identity = row.Identity with { Name = Prefix(row.Identity.Name, 14) }, Titles = new(Prefix(row.Titles.Male, 14), Prefix(row.Titles.Female, 14)) }).ToArray();
        commodities = rules.Definitions.Commodities.Select(row => Prefix(row.Name, 9)).ToArray();
    }

    public void SetFields(int tribe, TribeRuleFields fields)
    {
        Check(tribe, RuleLimits.Tribes);
        ArgumentNullException.ThrowIfNull(fields);
        if (fields.CityStyle is < 0 or > 3 || fields.Attack is < 0 or > 2
            || fields.Expansion is < 0 or > 2 || fields.Civilization is < 0 or > 2)
        { throw new ArgumentException("Tribe fields require offered city-style and personality choices", nameof(fields)); }
        rows[tribe] = rows[tribe] with { Fields = fields };
    }
    public void RenameGovernment(int row, string name)
    {
        Check(row, RuleLimits.Governments);
        Name(name, 14);
        governments[row] = governments[row] with { Identity = governments[row].Identity with { Name = name } };
    }
    public void RenameTitle(int row, string name)
    {
        Check(row, RuleLimits.Governments * RuleLimits.LeaderGenders);
        Name(name, 14);
        int government = row / 2;
        var titles = governments[government].Titles;
        governments[government] = governments[government] with
        { Titles = row % 2 == 0 ? titles with { Male = name } : titles with { Female = name } };
    }
    public void RenameCommodity(int row, string name)
    { Check(row, RuleLimits.Commodities); Name(name, 9); commodities[row] = name; }

    /// <summary>Capture immediately before CITY preparation. Matching uses the raw local
    /// plural even when the visible name query selects the installed default.</summary>
    public OwnedList<TribeCityName> CityNames()
    {
        CheckOpen();
        return new(rows.Select((row, tribe) =>
        {
            int owner = FirstOwner(tribe);
            return new TribeCityName(owner == 0 ? rules.Leaders[tribe].Plural.Text : world.Names[owner].Tribe, row.Plural);
        }));
    }
    public void Apply()
    {
        CheckOpen();
        for (int tribe = 0; tribe < RuleLimits.Tribes; ++tribe)
        {
            var fields = rows[tribe].Fields;
            int owner = FirstOwner(tribe);
            if (owner != 0)
            { world.Names[owner].CityStyle = (short)fields.CityStyle; }
            var leader = rules.Leaders[tribe];
            leader.CityStyle = (short)fields.CityStyle;
            leader.Attack = unchecked((sbyte)(fields.Attack - 1));
            leader.Expand = unchecked((sbyte)(fields.Expansion - 1));
            leader.Civilize = unchecked((sbyte)(fields.Civilization - 1));
        }
        // Installed leader values are authoritative; definition tribe defaults remain
        // separate. In particular a retained signed16 style must not narrow to a byte.
        for (int i = 0; i < RuleLimits.Governments; ++i)
        {
            var live = rules.Definitions.Governments[i];
            rules.Definitions.Governments[i] = live with
            { Identity = live.Identity with { Name = governments[i].Identity.Name }, Titles = governments[i].Titles };
        }
        for (int i = 0; i < RuleLimits.Commodities; ++i)
        { rules.Definitions.Commodities[i] = rules.Definitions.Commodities[i] with { Name = commodities[i] }; }
        IsOpen = false;
    }
    public void Cancel() { CheckOpen(); IsOpen = false; }
    private int FirstOwner(int tribe)
    {
        for (int owner = 1; owner < EntityLimits.Civilizations; ++owner)
        { if (world.Civilizations[owner].Tribe == tribe) { return owner; } }
        return 0;
    }
    private void CheckOpen() { if (!IsOpen) { throw new InvalidOperationException("Tribe rule editing is closed"); } }
    private void Check(int row, int count)
    { CheckOpen(); ArgumentOutOfRangeException.ThrowIfNegative(row); ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(row, count); }
    private static void Name(string value, int length)
    {
        ArgumentException.ThrowIfNullOrEmpty(value);
        if (value.Contains('\0') || value.EnumerateRunes().Count() > length)
        { throw new ArgumentException("Rule name exceeds the offered length or contains NUL", nameof(value)); }
    }
    private static string Prefix(string value, int length)
    {
        ArgumentNullException.ThrowIfNull(value);
        if (value.Contains('\0'))
        { throw new ArgumentException("Rule names cannot contain NUL"); }
        return string.Concat(value.EnumerateRunes().Take(length));
    }
}
