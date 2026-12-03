using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Session;

internal static class ResearchIllustrations
{
    // V03/P03: capture classification when preparing the question, never during drawing.
    internal static RuleIllustration? For(RuleTables rules, ResearchTopic topic, int slot)
    {
        RuleIllustration? art = topic switch
        {
            ResearchTopic.Advance when slot is >= 0 and < RuleLimits.Advances
                && (int)rules.Advances[slot].Category is >= 0 and < 5 && (int)rules.Advances[slot].Epoch is >= 0 and < 4
                => new(RuleIllustrationKind.Technology, (int)rules.Advances[slot].Category * 4 + (int)rules.Advances[slot].Epoch),
            ResearchTopic.Unit => new(RuleIllustrationKind.Unit, slot),
            ResearchTopic.Improvement => new(RuleIllustrationKind.Building, slot),
            _ => null
        };
        return art is { IsValid: true } ? art : null;
    }
}
