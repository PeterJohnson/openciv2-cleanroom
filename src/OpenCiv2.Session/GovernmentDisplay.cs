using System.Runtime.CompilerServices;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Session;

/// <summary>Owner-scoped V02/V03 prompt. Discovery and voluntary prompts use opposite replies.</summary>
public sealed record GovernmentDisplay(string Current, string Anarchy, string? Proposed, int? Keep, int MonarchySupport, int ScienceLoss)
{
    private static readonly ConditionalWeakTable<InteractionSpec, GovernmentDisplay> decisions = new();
    public static GovernmentDisplay? Read(InteractionSpec? spec) => spec is not null && decisions.TryGetValue(spec, out var value) ? value : null;
    internal static InteractionSpec Bind(InteractionSpec spec, RuleTables rules, Government current, int? keep = null, Government? proposed = null)
    {
        string Name(Government government) => RuleText.Display(rules.Governments[(byte)government].Identity.Name);
        decisions.GetValue(spec, _ => new(Name(current), Name(Government.Anarchy), proposed is { } next ? Name(next) : null, keep,
            rules.Cosmic.MonarchyFreeSupport, rules.Cosmic.FundamentalismScienceLossPercent));
        return spec;
    }
}
