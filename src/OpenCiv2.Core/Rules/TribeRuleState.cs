using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Rules;

public sealed record TribeRuleParameters(short CityStyle, sbyte Attack, sbyte Expansion, sbyte Civilization);

/// <summary>S04 installed tribe parameters, separate from byte-valued definition
/// defaults and from F06's saved leader names, gender and naming cursors.</summary>
public static class TribeRuleState
{
    public static OwnedList<TribeRuleParameters> Capture(RuleState rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return new(rules.Leaders.Select(l => new TribeRuleParameters(l.CityStyle, l.Attack, l.Expand, l.Civilize)));
    }
    public static OwnedList<TribeRuleParameters>? CaptureChanges(RuleState rules)
    {
        var values = Capture(rules);
        return values.Where((value, i) =>
        {
            var definition = rules.Definitions.Tribes[i];
            return value.CityStyle != definition.CityStyle || value.Attack != definition.Personality[0]
                || value.Expansion != definition.Personality[1] || value.Civilization != definition.Personality[2];
        }).Any() ? values : null;
    }
    public static void Restore(RuleState rules, OwnedList<TribeRuleParameters> values)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(values);
        if (values.Count != RuleLimits.Tribes || values.Any(v => v is null))
        { throw new ArgumentException("Installed tribe parameters require all 21 rows", nameof(values)); }
        for (int i = 0; i < RuleLimits.Tribes; ++i)
        {
            var leader = rules.Leaders[i];
            var value = values[i];
            leader.CityStyle = value.CityStyle;
            leader.Attack = value.Attack;
            leader.Expand = value.Expansion;
            leader.Civilize = value.Civilization;
        }
    }
}
