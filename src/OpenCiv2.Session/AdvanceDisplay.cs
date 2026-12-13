using System.Runtime.CompilerServices;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Session;

/// <summary>Public rule facts captured with a recipient's V03 notice, without a second grant or lookup on paint.</summary>
public sealed record AdvanceDisplay(int Advance, string Name, string Subject, string Reference, RuleIllustration? Art)
{
    private static readonly ConditionalWeakTable<PlayerNotice, AdvanceDisplay> links = new();
    public static AdvanceDisplay? Read(PlayerNotice notice) => links.TryGetValue(notice, out var value) ? value : null;
    internal void Attach(PlayerNotice notice) => links.Add(notice, this);

    internal static AdvanceDisplay? Prepare(OperationContext context, int advance, string subject, bool image = true)
    {
        if (advance is < 0 or >= RuleLimits.Advances)
        {
            return null;
        }

        var rules = context.Process.Rules.Definitions;
        string reference = ResearchReference.Text(context.Process.Rules, ResearchTopic.Advance, advance);
        var obsolete = rules.Units.Where(u => (int)u.ObsoleteBy == advance).Select(u => RuleText.Display(u.Identity.Name))
            .Concat(Enumerable.Range(0, RuleLimits.Wonders).Where(w => (int)rules.WonderObsolescence[w] == advance)
                .Select(w => RuleText.Display(rules.Improvements[39 + w].Identity.Name))).ToArray();
        if (obsolete.Length != 0)
        {
            reference += "\nMakes obsolete: " + string.Join(", ", obsolete);
        }

        return new(advance, RuleText.Display(rules.Advances[advance].Identity.Name), subject, reference,
            image ? ResearchIllustrations.For(rules, ResearchTopic.Advance, advance) : null);
    }
}
