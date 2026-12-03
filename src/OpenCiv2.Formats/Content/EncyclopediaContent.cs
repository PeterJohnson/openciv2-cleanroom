using System.Collections.Frozen;
using System.Text.Json;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Formats.Content;

public enum EncyclopediaKind { Advance, Improvement, Wonder, Unit, Terrain, Government, Concept }
public sealed record EncyclopediaTopic(string Id, EncyclopediaKind Kind, string? Subject,
    string Title, string? Body, OwnedList<string> Links);
public sealed record EncyclopediaEntry(EncyclopediaTopic Topic, int? RuleSlot, string Name);
public sealed record EncyclopediaScenarioPolicy(bool DescriptionsAvailable, bool ShowStandardAdvanceFacts)
{
    public static EncyclopediaScenarioPolicy Default { get; } = new(true, true);
}

/// <summary>Owned authored text and list-eligible P08 identities for one rule snapshot.
/// Contains no civilization knowledge or simulation authority. Reload against new rules;
/// an old catalog is never silently rebound to different subjects.</summary>
public sealed class NativeEncyclopediaCatalog
{
    private readonly FrozenDictionary<string, EncyclopediaEntry> byId;
    private readonly FrozenDictionary<string, EncyclopediaEntry> authored;
    private readonly FrozenDictionary<(EncyclopediaKind, int), EncyclopediaEntry> byRule;
    public string Locale { get; }
    public ResolvedFile Source { get; }
    public OwnedList<EncyclopediaTopic> Topics { get; }
    public OwnedList<EncyclopediaEntry> Entries { get; }
    public FrozenDictionary<string, EncyclopediaScenarioPolicy> ScenarioPolicies { get; }

    internal NativeEncyclopediaCatalog(string locale, ResolvedFile source, IEnumerable<EncyclopediaTopic> topics,
        IEnumerable<EncyclopediaEntry> entries, IEnumerable<EncyclopediaEntry> allEntries, Dictionary<string, EncyclopediaScenarioPolicy> policies)
    {
        Locale = locale;
        Source = source;
        Topics = new(topics);
        Entries = new(entries);
        ScenarioPolicies = policies.ToFrozenDictionary(StringComparer.Ordinal);
        byId = Entries.ToFrozenDictionary(e => e.Topic.Id, StringComparer.Ordinal);
        authored = allEntries.ToFrozenDictionary(e => e.Topic.Id, StringComparer.Ordinal);
        byRule = Entries.Where(e => e.RuleSlot is not null).ToFrozenDictionary(e => (e.Topic.Kind, e.RuleSlot!.Value));
    }

    public EncyclopediaEntry? Find(string id) => byId.GetValueOrDefault(id);
    /// <summary>Authored identity/current name, including an ineligible rule. This does
    /// not make it a navigation target; Find retains the separate eligibility predicate.</summary>
    public EncyclopediaEntry? FindAuthored(string id) => authored.GetValueOrDefault(id);
    public EncyclopediaEntry? Find(EncyclopediaKind kind, int ruleSlot) => byRule.GetValueOrDefault((kind, ruleSlot));
    public EncyclopediaScenarioPolicy Policy(string? scenario) => scenario is null
        ? EncyclopediaScenarioPolicy.Default
        : ScenarioPolicies.GetValueOrDefault(scenario, EncyclopediaScenarioPolicy.Default);
}

/// <summary>Native content §7 and P08 §§1–2: semantic associations, complete eligible
/// coverage and inert prose. Fact calculation and observer disclosure belong to their readers.</summary>
public static class NativeEncyclopediaContent
{
    private sealed record Subject(EncyclopediaKind Kind, RuleName Identity, int Slot, bool Eligible);

    /// <summary>Hybrid classic rules retain their current names/operands. Resolve missing
    /// semantic IDs through the selected native profile's validated slot mappings only;
    /// never infer identity from names or JSON order, and never replace an installed ID.</summary>
    public static RuleDefinitions BindMissingSubjects(ResolvedPack pack, RuleDefinitions current)
    {
        if (Subjects(current).All(subject => subject.Identity.Id.Length != 0))
        { return current; }
        var selected = NativeRules.Load(pack).Input.Definitions;
        static RuleName Name(RuleName installed, RuleName declared) => installed.Id.Length == 0 ? installed with { Id = declared.Id } : installed;
        return current with
        {
            Advances = new(current.Advances.Select((r, i) => r with { Identity = Name(r.Identity, selected.Advances[i].Identity) })),
            Improvements = new(current.Improvements.Select((r, i) => r with { Identity = Name(r.Identity, selected.Improvements[i].Identity) })),
            Units = new(current.Units.Select((r, i) => r with { Identity = Name(r.Identity, selected.Units[i].Identity) })),
            Terrain = new(current.Terrain.Select((r, i) => r with { Identity = Name(r.Identity, selected.Terrain[i].Identity) })),
            Governments = new(current.Governments.Select((r, i) => r with { Identity = Name(r.Identity, selected.Governments[i].Identity) }))
        };
    }

    // Slots are the installed F03 identity order, never the order of translated topic rows.
    private static IEnumerable<Subject> Subjects(RuleDefinitions rules)
    {
        for (int i = 0; i < RuleLimits.Advances; ++i)
        { yield return new(EncyclopediaKind.Advance, rules.Advances[i].Identity, i, rules.Advances[i].Enabled); }
        for (int i = 1; i < RuleLimits.Improvements; ++i)
        {
            yield return new(i < 39 ? EncyclopediaKind.Improvement : EncyclopediaKind.Wonder,
                rules.Improvements[i].Identity, i, rules.Improvements[i].Prerequisite >= AdvanceReference.None);
        }
        for (int i = 0; i < RuleLimits.UnitTypes; ++i)
        { yield return new(EncyclopediaKind.Unit, rules.Units[i].Identity, i, rules.Units[i].Prerequisite >= AdvanceReference.None); }
        for (int i = 0; i < RuleLimits.Terrains; ++i)
        { if (i != 24) { yield return new(EncyclopediaKind.Terrain, rules.Terrain[i].Identity, i, true); } }
        for (int i = 0; i < RuleLimits.Governments; ++i)
        { yield return new(EncyclopediaKind.Government, rules.Governments[i].Identity, i, true); }
    }

    public static NativeEncyclopediaCatalog Load(ResolvedPack pack, RuleDefinitions rules)
    {
        var document = pack.Localized["encyclopedia"][pack.SelectedLocale];
        var root = new ContentReader(document.Read(), document.File.Receipt.Path);
        root.Fields(["format", "locale", "scenarioPolicies", "topics"], extensions: true);
        root.At("format").Constant("openciv2-encyclopedia/1");
        root.At("locale").Constant(pack.SelectedLocale);
        var subjects = new Dictionary<(EncyclopediaKind, string), Subject>();
        foreach (var subject in Subjects(rules))
        {
            if (subject.Identity.Id.Length == 0 || !subjects.TryAdd((subject.Kind, subject.Identity.Id), subject))
            { root.Error("selected rules require unique nonempty semantic subject identities"); }
        }
        var policies = new Dictionary<string, EncyclopediaScenarioPolicy>(StringComparer.Ordinal);
        var declaredScenarios = pack.Scenarios.Select(s => s.Id).ToHashSet(StringComparer.Ordinal);
        var rows = root.At("scenarioPolicies");
        for (int i = 0; i < rows.ArraySize(); ++i)
        {
            var row = rows.Element(i);
            row.Fields(["scenario", "descriptionsAvailable", "showStandardAdvanceFacts"]);
            string id = row.At("scenario").Id();
            if (!declaredScenarios.Contains(id))
            { row.At("scenario").Error("undeclared scenario identity"); }
            var policy = new EncyclopediaScenarioPolicy(Boolean(row.At("descriptionsAvailable")), Boolean(row.At("showStandardAdvanceFacts")));
            if (!policies.TryAdd(id, policy))
            { row.At("scenario").Error("duplicate scenario policy"); }
        }
        List<EncyclopediaTopic> topics = [];
        List<EncyclopediaEntry> entries = [];
        List<EncyclopediaEntry> allEntries = [];
        HashSet<string> ids = new(StringComparer.Ordinal);
        HashSet<(EncyclopediaKind, string)> associations = [];
        rows = root.At("topics");
        for (int i = 0; i < rows.ArraySize(); ++i)
        {
            var row = rows.Element(i);
            row.Fields(["id", "kind", "subject", "title", "body", "links"]);
            string id = row.At("id").Id();
            if (!ids.Add(id))
            { row.At("id").Error("duplicate topic identity"); }
            var kind = Kind(row.At("kind"));
            Subject? bound = null;
            string? subject = null;
            if (kind == EncyclopediaKind.Concept)
            {
                if (row.At("subject").Value is not null)
                { row.At("subject").Error("concept subject must be null"); }
            }
            else
            {
                subject = row.At("subject").Id();
                if (!subjects.TryGetValue((kind, subject), out bound))
                { row.At("subject").Error("unknown subject for this topic kind"); }
                if (!associations.Add((kind, subject)))
                { row.At("subject").Error("duplicate kind/subject association"); }
            }
            string? body = kind != EncyclopediaKind.Concept && row.At("body").Value is null
                ? null : row.At("body").Text(false);
            var links = row.At("links");
            var topic = new EncyclopediaTopic(id, kind, subject, row.At("title").Text(false), body,
                new(Enumerable.Range(0, links.ArraySize()).Select(n => links.Element(n).Id())));
            topics.Add(topic);
            var entry = new EncyclopediaEntry(topic, bound?.Slot, bound is null ? topic.Title : RuleText.Display(bound.Identity.Name));
            allEntries.Add(entry);
            if (bound is null || bound.Eligible)
            { entries.Add(entry); }
        }
        foreach (var subject in subjects.Values)
        {
            if (subject.Eligible && !associations.Contains((subject.Kind, subject.Identity.Id)))
            { rows.Error("missing eligible " + subject.Kind + " subject " + subject.Identity.Id); }
        }
        for (int i = 0; i < topics.Count; ++i)
        {
            for (int j = 0; j < topics[i].Links.Count; ++j)
            {
                if (!ids.Contains(topics[i].Links[j]))
                { rows.Element(i).At("links").Element(j).Error("unresolved topic link"); }
            }
        }
        return new(pack.SelectedLocale, document.File, topics, entries, allEntries, policies);
    }

    private static EncyclopediaKind Kind(ContentReader field) => field.Text() switch
    {
        "advance" => EncyclopediaKind.Advance,
        "improvement" => EncyclopediaKind.Improvement,
        "wonder" => EncyclopediaKind.Wonder,
        "unit" => EncyclopediaKind.Unit,
        "terrain" => EncyclopediaKind.Terrain,
        "government" => EncyclopediaKind.Government,
        "concept" => EncyclopediaKind.Concept,
        _ => throw new ContentException("invalid-content", field.Path, "unknown encyclopedia topic kind")
    };

    private static bool Boolean(ContentReader field)
    {
        if (field.Value?.GetValueKind() is not (JsonValueKind.True or JsonValueKind.False))
        { field.Error("expected Boolean"); }
        return field.Value!.GetValue<bool>();
    }
}
