namespace OpenCiv2.Contracts;

public enum RuleIllustrationKind { Technology, Unit, Building, Government }

/// <summary>Public, retained artwork metadata. Technology indices encode category * 4 + epoch;
/// unit/building/government indices are rule slots. This conveys no command or observation authority.</summary>
public sealed record RuleIllustration(RuleIllustrationKind Kind, int Index)
{
    public bool IsValid => Kind switch
    {
        RuleIllustrationKind.Technology => Index is >= 0 and < 20,
        RuleIllustrationKind.Unit => Index is >= 0 and < RuleLimits.UnitTypes,
        RuleIllustrationKind.Building => Index is >= 1 and < RuleLimits.Improvements,
        RuleIllustrationKind.Government => Index is >= 0 and < RuleLimits.Governments,
        _ => false
    };
}
