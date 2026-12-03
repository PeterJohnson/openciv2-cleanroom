using OpenCiv2.Base;
using OpenCiv2.Formats.Content;
using OpenCiv2.Query;

namespace OpenCiv2.Session;

/// <summary>P08 native authored source/policy join. Explicit preparation validates the
/// selected text registry, with no classic-text fallback or simulation access.</summary>
public static class NativeEncyclopediaPages
{
    public static EncyclopediaPages Create(EncyclopediaContext context)
    {
        var catalog = context.NativeCatalog ?? throw new ArgumentException("Native encyclopedia catalog is absent", nameof(context));
        var text = context.NativeText?.Load(context.Rules) ?? throw new ArgumentException("Native encyclopedia text source is absent", nameof(context));
        var labels = context.Labels.ToArray();
        Array.Resize(ref labels, Math.Max(labels.Length, text.Labels.Max(p => p.Key) + 1));
        foreach (var pair in text.Labels)
        { labels[pair.Key] = pair.Value; }
        var current = context with { Labels = new(labels) };
        var policy = catalog.Policy(context.NativeScenarioId);
        return new(current, catalog.Entries.Select(e => new EncyclopediaPageTopic(e.Topic.Id, e.Topic.Kind, e.RuleSlot, e.Name)), topic =>
        {
            var entry = catalog.Find(topic.Id)!;
            string? description = !context.ScenarioMode || topic.Kind == EncyclopediaKind.Concept || policy.DescriptionsAvailable
                ? entry.Topic.Body : null;
            OwnedList<string> facts = new([]);
            string? prefix = null;
            switch (topic.Kind)
            {
                case EncyclopediaKind.Unit:
                    facts = text.UnitFacts(context.Rules.Units[topic.RuleSlot!.Value].Abilities);
                    break;
                case EncyclopediaKind.Improvement:
                case EncyclopediaKind.Wonder:
                    facts = new([text.ImprovementFacts(context.Rules, topic.RuleSlot!.Value)]);
                    break;
                case EncyclopediaKind.Advance when policy.DescriptionsAvailable:
                    facts = text.AdvanceFacts(context.Rules, topic.RuleSlot!.Value, policy.ShowStandardAdvanceFacts);
                    prefix = text.ExpirationPrefix;
                    break;
            }
            var links = entry.Topic.Links.Select(id =>
            {
                var target = catalog.FindAuthored(id)!;
                return new EncyclopediaPageLink(target.Name, catalog.Find(id) is null ? null : id);
            });
            return new(description, facts, prefix, new(links));
        }, comparison => text.ResourceComparison(comparison.Label, new(comparison.Arguments.Select<EncyclopediaFactArgument, EncyclopediaTextValue>(argument => argument switch
        {
            EncyclopediaFactArgument.Text value => new EncyclopediaTextValue.Text(value.Value),
            EncyclopediaFactArgument.Number value => new EncyclopediaTextValue.Integer(value.Value),
            _ => throw new InvalidDataException("Unknown encyclopedia comparison value")
        }))));
    }
}
