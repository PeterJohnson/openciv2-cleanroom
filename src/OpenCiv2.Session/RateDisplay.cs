using System.Runtime.CompilerServices;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Session;

/// <summary>Read-only V02 preview for the recipient of the pending choice. Never rerun preview on repaint.</summary>
public sealed record RateDisplay(RateDraftState Draft, RateReport Report, int Menu, string Government)
{
    private static readonly ConditionalWeakTable<InteractionSpec, RateDisplay> decisions = new();
    public static RateDisplay? Read(InteractionSpec? spec) => spec is not null && decisions.TryGetValue(spec, out var value) ? value : null;
    internal static void Bind(InteractionSpec spec, RateDisplay value) => decisions.GetValue(spec, _ => value);
    internal static void Restore(InteractionSpec? spec, CivilizationRateDecisionState? saved, RuleTables rules)
    {
        if (spec is not null && saved?.Draft is { } draft && saved.Prepared == spec)
        {
            Bind(spec, new(draft, saved.Report, saved.Menu, RuleText.Display(rules.Governments[saved.Government].Identity.Name)));
        }
    }
}
