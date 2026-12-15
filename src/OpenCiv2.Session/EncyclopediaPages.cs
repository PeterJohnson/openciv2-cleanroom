using System.Collections.Frozen;
using System.Globalization;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;
using OpenCiv2.Query;

namespace OpenCiv2.Session;

public sealed record EncyclopediaPageTopic(string Id, EncyclopediaKind Kind, int? RuleSlot, string Name);
/// <summary>Already decoded authored content. Null description means unavailable; empty
/// means intentionally empty. A null expiration prefix suppresses the P08 expiration facts.
/// Links carry authored topic IDs, never display positions; unavailable targets retain
/// their name with a null ID. Text is literal and inert.</summary>
public sealed record EncyclopediaPageText(string? Description, OwnedList<string> Facts,
    string? ExpirationPrefix, OwnedList<EncyclopediaPageLink> Links);
public sealed record EncyclopediaPageLink(string Name, string? TopicId);
public sealed record EncyclopediaPageRow(string Label, string Value, OwnedList<EncyclopediaPageLink> Links);
public sealed record EncyclopediaPage(EncyclopediaPageTopic Topic, string? Description,
    OwnedList<string> AuthoredFacts, OwnedList<EncyclopediaPageRow> Rows,
    OwnedList<EncyclopediaPageLink> Related, bool? Known);
public sealed record EncyclopediaUnlock(EncyclopediaKind Kind, EncyclopediaPageLink Target, bool? Known, EncyclopediaPageLink? AlsoRequires);
public sealed record EncyclopediaTreeNode(int Advance, EncyclopediaPageLink Link, bool Known,
    OwnedList<int> Prerequisites);

/// <summary>P08 explicit page preparation, separate from rendering and navigation. The
/// host supplies a captured text reader, with source-specific presence/policy gates already
/// applied. Recreate this book after content or observer changes; discard it on revocation.</summary>
public sealed class EncyclopediaPages
{
    private readonly EncyclopediaContext context;
    private readonly Func<EncyclopediaPageTopic, EncyclopediaPageText> read;
    private readonly Func<EncyclopediaResourceComparison, string>? comparison;
    private readonly FrozenDictionary<string, EncyclopediaPageTopic> byId;
    private readonly FrozenDictionary<(EncyclopediaKind, int), EncyclopediaPageTopic> byRule;
    private readonly FrozenSet<int> known;
    public OwnedList<EncyclopediaPageTopic> Topics { get; }
    public ClientIdentity Observer => context.Observer;

    public EncyclopediaPages(EncyclopediaContext context, IEnumerable<EncyclopediaPageTopic> topics,
        Func<EncyclopediaPageTopic, EncyclopediaPageText> read, Func<EncyclopediaResourceComparison, string>? comparison = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(topics);
        ArgumentNullException.ThrowIfNull(read);
        this.context = context;
        this.read = read;
        this.comparison = comparison;
        List<EncyclopediaPageTopic> entries = [];
        foreach (var topic in topics)
        {
            ArgumentException.ThrowIfNullOrEmpty(topic.Id);
            if (!Enum.IsDefined(topic.Kind) || (topic.Kind == EncyclopediaKind.Concept) != (topic.RuleSlot is null))
            { throw new ArgumentException("Encyclopedia topics require a valid kind and rule association", nameof(topics)); }
            string name = topic.RuleSlot is { } slot ? RuleName(topic.Kind, slot) : topic.Name;
            entries.Add(topic with { Name = name });
        }
        Topics = new(entries);
        byId = entries.ToFrozenDictionary(e => e.Id, StringComparer.Ordinal);
        byRule = entries.Where(e => e.RuleSlot is not null).ToFrozenDictionary(e => (e.Kind, e.RuleSlot!.Value));
        if (context.KnownAdvances.Any(i => i < 0 || i >= RuleLimits.Advances))
        { throw new ArgumentException("Encyclopedia knowledge is outside the advance domain", nameof(context)); }
        known = context.KnownAdvances.ToFrozenSet();
    }

    public EncyclopediaPageTopic? Find(string id) => byId.GetValueOrDefault(id);
    /// <summary>Public rule classification from this book's immutable snapshot. No image
    /// loading or observation refresh occurs; unavailable/non-advance topics return null.</summary>
    public (int Category, int Epoch)? AdvanceClassification(string id) => Find(id) is { Kind: EncyclopediaKind.Advance, RuleSlot: { } slot }
        ? ((int)context.Rules.Advances[slot].Category, (int)context.Rules.Advances[slot].Epoch) : null;
    public EncyclopediaPageLink Link(EncyclopediaKind kind, int slot) =>
        new(RuleName(kind, slot), byRule.GetValueOrDefault((kind, slot))?.Id);
    private string RuleName(EncyclopediaKind kind, int slot)
    {
        var rules = context.Rules;
        string name = kind switch
        {
            EncyclopediaKind.Advance when slot is >= 0 and < RuleLimits.Advances => rules.Advances[slot].Identity.Name,
            EncyclopediaKind.Improvement when slot is >= 1 and < 39 => rules.Improvements[slot].Identity.Name,
            EncyclopediaKind.Wonder when slot is >= 39 and < RuleLimits.Improvements => rules.Improvements[slot].Identity.Name,
            EncyclopediaKind.Unit when slot is >= 0 and < RuleLimits.UnitTypes => rules.Units[slot].Identity.Name,
            EncyclopediaKind.Terrain when slot is >= 0 and < RuleLimits.Terrains && slot != 24 => rules.Terrain[slot].Identity.Name,
            EncyclopediaKind.Government when slot is >= 0 and < RuleLimits.Governments => rules.Governments[slot].Identity.Name,
            _ => throw new ArgumentOutOfRangeException(nameof(slot), "Encyclopedia topic is outside its rule domain")
        };
        return RuleText.Display(name);
    }
    private string Label(int slot, string fallback) => slot < context.Labels.Count && context.Labels[slot] is { } text ? text : fallback;
    private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);

    public EncyclopediaPageText Authored(string id) => read(byId[id]);

    public EncyclopediaPage Prepare(string id)
    {
        var topic = Find(id) ?? throw new KeyNotFoundException("Encyclopedia topic is unavailable: " + id);
        var text = read(topic);
        List<EncyclopediaPageRow> rows = [];
        void Value(int label, string fallback, string value) => rows.Add(new(Label(label, fallback), value, new([])));
        void Links(int label, string fallback, IEnumerable<EncyclopediaPageLink> links)
        {
            var values = links.ToArray();
            rows.Add(new(Label(label, fallback), values.Length == 0 ? Label(14, "None") : "", new(values)));
        }
        void Requires(IEnumerable<int> advances) => Links(121, "Prerequisites", advances.Select(i => Link(EncyclopediaKind.Advance, i)));
        int item = topic.RuleSlot ?? 0;
        var rules = context.Rules;
        switch (topic.Kind)
        {
            case EncyclopediaKind.Advance:
                var advance = EncyclopediaRuleFacts.Advance(rules, item);
                Requires(advance.Prerequisites);
                foreach (var dependent in advance.Allows)
                {
                    var target = dependent.Target;
                    Links(122, "Allows", [Link(target.Kind, target.Slot)]);
                    if (dependent.OtherPrerequisite is { } other)
                    { Links(123, "Also requires", [Link(EncyclopediaKind.Advance, other)]); }
                }
                if (text.ExpirationPrefix is { } prefix)
                {
                    foreach (int wonder in advance.ExpiringWonders)
                    { rows.Add(new(prefix, "", new([Link(EncyclopediaKind.Wonder, wonder)]))); }
                }
                break;
            case EncyclopediaKind.Improvement:
            case EncyclopediaKind.Wonder:
                var improvement = EncyclopediaRuleFacts.Improvement(rules, item);
                Requires(improvement.Prerequisite is { } prerequisite ? [prerequisite] : []);
                Value(132, "Cost", Number(improvement.Cost));
                if (topic.Kind == EncyclopediaKind.Improvement)
                { Value(158, "Maintenance", Number(improvement.Upkeep)); }
                else
                { Links(159, "Expires", improvement.Expiration is { } expiration ? [Link(EncyclopediaKind.Advance, expiration)] : []); }
                break;
            case EncyclopediaKind.Unit:
                var unit = EncyclopediaRuleFacts.Unit(rules, item);
                Requires(unit.Prerequisite is { } required ? [required] : []);
                Value(132, "Cost", unit.Cost is { } cost ? Number(cost) : Label(14, "None"));
                Value(127, "Attack strength", Number(unit.Attack));
                Value(128, "Defense strength", Number(unit.Defense));
                Value(130, "Hit points", Number(unit.HitPoints));
                Value(131, "Firepower", Number(unit.Firepower));
                Value(129, "Movement rate", Number(unit.Movement));
                break;
            case EncyclopediaKind.Government:
                int advanceId = GovernmentChanges.RequiredAdvance(item);
                Requires(advanceId < 0 ? [] : [advanceId]);
                if (advanceId >= 0)
                {
                    if (item == (int)Government.Fundamentalism && !rules.Advances[advanceId].Enabled)
                    { rows.Add(new("Availability", "Disabled by the current rules.", new([]))); }
                    else
                    { rows.Add(new("Alternative", "", new([Link(EncyclopediaKind.Wonder, 39 + WonderIds.StatueOfLiberty)]))); }
                }
                var titles = rules.Governments[item].Titles;
                string names = string.Join(" / ", new[] { RuleText.Display(titles.Male), RuleText.Display(titles.Female) }.Where(n => !string.IsNullOrWhiteSpace(n)).Distinct());
                if (names.Length > 0)
                { rows.Add(new("Default titles", names, new([]))); }
                rows.Add(new("Maximum rate", Number(10 * CivilizationRates.Maximum((Government)item)) + "% per category", new([])));
                break;
            case EncyclopediaKind.Terrain:
                var terrain = EncyclopediaRuleFacts.Terrain(rules, item);
                if (item < 11)
                {
                    Value(659, "Move cost", Number(terrain.Movement!.Value));
                    Value(660, "Unit defense bonus", terrain.DefenseBonusPercent == 0 ? Label(706, "Normal") : Number(terrain.DefenseBonusPercent!.Value) + "%");
                }
                else
                { Links(661, "Terrain type", [Link(EncyclopediaKind.Terrain, terrain.BaseTerrain)]); }
                Value(64, "Food", Number(terrain.Yields.Food));
                Value(662, "Shields", Number(terrain.Yields.Shields));
                Value(69, "Trade", Number(terrain.Yields.Trade));
                if (item < 11)
                {
                    Work(terrain.Irrigation!, 663, "Effects of irrigation", 664, "Time to irrigate");
                    Work(terrain.Mining!, 665, "Effects of mining", 666, "Time to mine");
                    rows.Add(new(Label(668, "Engineer transformation"), terrain.Transformation is null ? Label(667, "N/A") : "",
                        new(terrain.Transformation is { } destination ? [Link(EncyclopediaKind.Terrain, destination)] : [])));
                    if (terrain.Roads is { } roads)
                    {
                        Value(669, "Effects of roads", Label(659, "Move cost") + ": " + Label(707, "1/3 of a point"));
                        if (roads.TradeBonus > 0)
                        { Value(69, "Trade", "+" + Number(roads.TradeBonus)); }
                    }
                    Links(670, "Possible resources", terrain.Resources.Select(i => Link(EncyclopediaKind.Terrain, i)));
                }
                else
                {
                    foreach (var comparison in terrain.Comparisons)
                    {
                        string fallback = comparison.Label switch
                        {
                            708 => "%s: food changes from %d to %d.",
                            709 => "Food is not increased.",
                            710 => "Shields change from %d to %d.",
                            711 => "Trade changes from %d to %d.",
                            712 or 714 => "Trade is not increased.",
                            _ => "Shields are not increased."
                        };
                        rows.Add(new("", this.comparison?.Invoke(comparison)
                            ?? FormatComparison(Label(comparison.Label, fallback), comparison.Arguments), new([])));
                    }
                }
                break;
        }
        var related = new List<EncyclopediaPageLink>();
        foreach (var link in text.Links)
        {
            if (link.TopicId is null)
            { related.Add(link); continue; }
            var target = Find(link.TopicId) ?? throw new InvalidDataException("Authored encyclopedia link has no available topic: " + link.TopicId);
            related.Add(new(target.Name, target.Id));
        }
        return new(topic, text.Description, text.Facts, new(rows), new(related), topic.Kind == EncyclopediaKind.Advance ? known.Contains(item) : null);

        void Work(EncyclopediaTerrainWork work, int effectLabel, string effect, int timeLabel, string time)
        {
            rows.Add(new(Label(effectLabel, effect), work.Destination is not null ? "" : work.Bonus is { } bonus ? "+" + Number(bonus) : Label(667, "N/A"),
                new(work.Destination is { } destination ? [Link(EncyclopediaKind.Terrain, destination)] : [])));
            Value(timeLabel, time, work.Turns is { } turns ? Number(turns) : Label(667, "N/A"));
        }
    }

    public OwnedList<EncyclopediaUnlock> Unlocks(string id)
    {
        if (Find(id) is not { Kind: EncyclopediaKind.Advance, RuleSlot: int advance })
        {
            throw new ArgumentException("Relationships require an advance topic", nameof(id));
        }

        return new(EncyclopediaRuleFacts.Advance(context.Rules, advance).Allows.Select(item =>
            new EncyclopediaUnlock(item.Target.Kind, Link(item.Target.Kind, item.Target.Slot),
                item.Target.Kind == EncyclopediaKind.Advance ? known.Contains(item.Target.Slot) : null,
                item.OtherPrerequisite is int other ? Link(EncyclopediaKind.Advance, other) : null)));
    }

    public OwnedList<EncyclopediaTreeNode> PrepareTree(string id)
    {
        var topic = Find(id) ?? throw new KeyNotFoundException("Encyclopedia topic is unavailable: " + id);
        if (topic.Kind != EncyclopediaKind.Advance)
        { throw new ArgumentException("A technology tree requires an advance topic", nameof(id)); }
        return new(EncyclopediaRuleFacts.TechnologyTree(context.Rules, topic.RuleSlot!.Value).Nodes.Select(
            node => new EncyclopediaTreeNode(node.Advance, Link(EncyclopediaKind.Advance, node.Advance), known.Contains(node.Advance), node.Prerequisites)));
    }

    // P08 resource labels are typed printf fragments, unlike P04 dialog substitutions.
    // Safe supported profile: literal text, %% and sequential %s/%d. No recursive expansion.
    private static string FormatComparison(string template, OwnedList<EncyclopediaFactArgument> arguments)
    {
        var output = new StringBuilder();
        int argument = 0;
        for (int i = 0; i < template.Length; ++i)
        {
            if (template[i] != '%')
            { output.Append(template[i]); continue; }
            if (++i == template.Length)
            { throw new InvalidDataException("Truncated encyclopedia label format"); }
            if (template[i] == '%')
            { output.Append('%'); continue; }
            if (argument >= arguments.Count)
            { throw new InvalidDataException("Encyclopedia label requires unavailable arguments"); }
            output.Append((template[i], arguments[argument++]) switch
            {
                ('s', EncyclopediaFactArgument.Text value) => value.Value,
                ('d', EncyclopediaFactArgument.Number value) => Number(value.Value),
                _ => throw new InvalidDataException("Unsupported or incorrectly typed encyclopedia label format")
            });
        }
        return output.ToString();
    }
}
