using System.Globalization;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

/// <summary>P08 classic content-to-page join. Each preparation captures the current resource
/// object; subsequent page reads use only its retained bytes, explicit absences and context.</summary>
internal static class DesktopEncyclopedia
{
    private static bool External(ClassicGameplayResources game) => game.Encyclopedia.SeparateScenarioDirectory
        || game.Bases is { Sound: ClassicBase.Classic } or { Articles: ClassicBase.Classic }
        || game.Context.ModernBase is not null && (game.Bases?.Overrides.Count > 0 || game.Text.Resources.Any(t => t.Bytes is not null));

    internal static void Attach(SinglePlayerDesktopGame owner, Func<ClassicGameplayResources> resources)
    {
        ClassicGameplayResources Presentation() => (owner.SessionContent as DesktopSessionContent)?.Present(resources()) ?? resources();
        owner.ConfigureEncyclopedia(context => Select(context, Presentation));
        owner.DescribeContent = () => DesktopBases.Summary(Presentation());
        owner.HasExternalContent = () => External(resources());
        owner.ConfigureCredits(context => Credits(context, resources));
        owner.ConfigureClassicMenus(() => resources().Menus.Read());
        owner.ConfigureHeraldMovies(audience => resources().HeraldVideos.Read(audience.Tribe) is { } movie
            ? new(audience, movie.Path, movie.Bytes, movie.Soundtrack, movie.Segments) : new(audience, "", null, null, new([])));
        owner.ConfigureEndingMovies(ending => Ending(ending, resources()));
        owner.ConfigureLaunchMovies(launch => Launch(launch, resources()));
        owner.ConfigureWonderMovies(wonder => resources().WonderVideos.Read(wonder) is { Bytes: { } bytes } movie
            ? new(movie.Path, bytes, movie.Soundtrack) : null);
    }
    internal static void Attach(HotseatDesktopGame owner, Func<ClassicGameplayResources> resources)
    {
        ClassicGameplayResources Presentation() => (owner.SessionContent as DesktopSessionContent)?.Present(resources()) ?? resources();
        owner.ConfigureEncyclopedia(context => Select(context, Presentation));
        owner.DescribeContent = () => DesktopBases.Summary(Presentation());
        owner.HasExternalContent = () => External(resources());
        owner.ConfigureCredits(context => Credits(context, resources));
        owner.ConfigureClassicMenus(() => resources().Menus.Read());
        owner.ConfigureHeraldMovies(audience => resources().HeraldVideos.Read(audience.Tribe) is { } movie
            ? new(audience, movie.Path, movie.Bytes, movie.Soundtrack, movie.Segments) : new(audience, "", null, null, new([])));
        owner.ConfigureEndingMovies(ending => Ending(ending, resources()));
        owner.ConfigureLaunchMovies(launch => Launch(launch, resources()));
        owner.ConfigureWonderMovies(wonder => resources().WonderVideos.Read(wonder) is { Bytes: { } bytes } movie
            ? new(movie.Path, bytes, movie.Soundtrack) : null);
    }

    private static LaunchMovieMedia Launch(LaunchPresentation launch, ClassicGameplayResources resources)
    {
        if (launch.NativeContent)
        {
            var video = launch.NativeVideo;
            return new(launch, video?.Id ?? "", video?.File.Bytes, Diagnostic: launch.Diagnostic);
        }
        var movie = resources.LaunchVideos.Movie;
        return new(launch, movie?.Path ?? "", movie?.Bytes, movie?.Soundtrack);
    }

    private static EndingMovieMedia Ending(EndingPresentation ending, ClassicGameplayResources resources)
    {
        if (ending.NativeContent)
        {
            var video = ending.NativeVideo;
            return new(ending, video?.Id ?? "", video?.File.Bytes, Diagnostic: ending.Diagnostic);
        }
        var movie = resources.EndingVideos.Read(ending.Kind);
        return new(ending, movie?.Path ?? "", movie?.Bytes, movie?.Soundtrack);
    }

    private static CreditsPages Credits(CreditsContext context, Func<ClassicGameplayResources> resources)
    {
        if (context.Native is { } native)
        { return new(context.Observer, new(NativeCreditsContent.StandardIds.Concat(native.Entries.Select(e => e.Id)).Distinct(StringComparer.Ordinal)), native.Find); }
        var source = resources().Credits;
        return new(context.Observer, NativeCreditsContent.StandardIds, source.Read);
    }

    private static RuleName Subject(RuleDefinitions rules, EncyclopediaKind kind, int slot) => kind switch
    {
        EncyclopediaKind.Advance => rules.Advances[slot].Identity,
        EncyclopediaKind.Unit => rules.Units[slot].Identity,
        EncyclopediaKind.Improvement or EncyclopediaKind.Wonder => rules.Improvements[slot].Identity,
        EncyclopediaKind.Government => rules.Governments[slot].Identity,
        EncyclopediaKind.Terrain => rules.Terrain[slot].Identity,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static bool Compatible(RuleDefinitions rules, EncyclopediaKind kind, int slot)
    {
        var active = Subject(rules, kind, slot);
        var canonical = Subject(ClassicRulesContent.Builtin.Rules.Definitions, kind, slot);
        return (active.Id.Length == 0 || active.Id == canonical.Id) && RuleText.Display(active.Name) == RuleText.Display(canonical.Name);
    }

    private static readonly Lazy<ResolvedPack> Stock = new(() => ClassicContent.Builtin.Load());

    internal static bool Bundled(PackIdentity? identity) => identity == Stock.Value.Manifests.Last().Pack;

    private static EncyclopediaPages Select(EncyclopediaContext context, Func<ClassicGameplayResources> resources)
    {
        if (context.NativeCatalog is not null && (context.NativeScenarioId != ClassicContent.ScenarioId ||
            !Bundled(context.NativePack)))
        { return NativeEncyclopediaPages.Create(context); }
        return Select(context, resources());
    }

    internal static EncyclopediaPages Select(EncyclopediaContext context, ClassicGameplayResources resources)
    {
        var mode = resources.Bases?.Articles ?? ClassicBase.GameDefault;
        if (context.NativeCatalog is { } catalog)
        {
            // An authored package owns its catalog, including suppression policy.
            if (mode != ClassicBase.Classic || context.NativeScenarioId != ClassicContent.ScenarioId ||
                catalog.Source.Receipt.Sha256 != Stock.Value.Localized["encyclopedia"][Stock.Value.SelectedLocale].File.Receipt.Sha256)
            { return NativeEncyclopediaPages.Create(context); }
        }
        return Classic(context, resources.Encyclopedia, mode);
    }

    internal static EncyclopediaPages Classic(EncyclopediaContext context, ClassicEncyclopediaResources source, ClassicBase mode = ClassicBase.GameDefault)
    {
        var catalog = source.Load(context.Rules, _ => "", "");
        static string Id(ClassicEncyclopediaEntry entry) => "classic:" + ((int)entry.Kind).ToString(CultureInfo.InvariantCulture)
            + ":" + entry.Item.ToString(CultureInfo.InvariantCulture);
        var entries = catalog.Entries.ToDictionary(Id, StringComparer.Ordinal);
        var topics = catalog.Entries.Select(entry => new EncyclopediaPageTopic(Id(entry), entry.Kind, entry.Kind == EncyclopediaKind.Concept ? null : entry.Item, entry.Name)).ToList();
        var sections = catalog.Sections.Where(s => s.Source is not null).ToDictionary(s => s.Kind, s => s.Source!);
        EncyclopediaPages? stock = null;
        if (mode != ClassicBase.GameDefault)
        {
            var canonical = ClassicRulesContent.Builtin.Rules.Definitions;
            var pack = Stock.Value;
            var identities = NativeEncyclopediaContent.Load(pack, canonical);
            stock = NativeEncyclopediaPages.Create(context with { Rules = canonical, NativeCatalog = identities, NativeText = new(pack), NativeScenarioId = null, ScenarioMode = false });
            // Missing classic sections still permit navigation to live game facts.
            // An authored index, including an empty one, controls its own list.
            foreach (var t in stock.Topics)
            {
                if (sections.ContainsKey(t.Kind))
                { continue; }
                if (t.RuleSlot is not { } slot)
                {
                    if (mode == ClassicBase.OpenCiv2)
                    { topics.Add(t); }
                    continue;
                }
                var rules = context.Rules;
                bool eligible = t.Kind switch
                {
                    EncyclopediaKind.Advance => rules.Advances[slot].Enabled,
                    EncyclopediaKind.Unit => rules.Units[slot].Prerequisite >= AdvanceReference.None,
                    EncyclopediaKind.Wonder or EncyclopediaKind.Improvement => rules.Improvements[slot].Prerequisite >= AdvanceReference.None,
                    _ => true
                };
                if (eligible)
                { topics.Add(t); }
            }
        }
        var links = topics.Where(t => t.RuleSlot != null).ToDictionary(t => (t.Kind, t.RuleSlot));
        // A scenario index can replace rule topic IDs even for links from a bundled concept.
        OwnedList<EncyclopediaPageLink> ActiveLinks(EncyclopediaPageText article)
        {
            return new(article.Links.Select(link =>
            {
                var target = link.TopicId is null ? null : stock!.Find(link.TopicId);
                if (target?.RuleSlot is not null && links.TryGetValue((target.Kind, target.RuleSlot), out var active))
                {
                    var identity = Subject(context.Rules, target.Kind, target.RuleSlot.Value);
                    return new EncyclopediaPageLink(RuleText.Display(identity.Name), Compatible(context.Rules, target.Kind, target.RuleSlot.Value) ? active.Id : null);
                }
                return link with { TopicId = topics.Any(t => t.Id == link.TopicId) ? link.TopicId : null };
            }));
        }
        var templates = new Lazy<NativeEncyclopediaText>(() => new NativeEncyclopediaTextSource(Stock.Value).Load(ClassicRulesContent.Builtin.Rules.Definitions));
        return new(context, topics, topic =>
        {
            if (!entries.TryGetValue(topic.Id, out var entry))
            {
                if (topic.RuleSlot is not { } slot)
                {
                    var concept = stock!.Authored(topic.Id);
                    return concept with { Links = ActiveLinks(concept) };
                }
                entry = new(topic.Kind, slot, -1, topic.Name);
            }
            var policy = source.Policy(topic.Kind, context.ScenarioMode);
            var standard = topic.RuleSlot is { } subject ? stock?.Link(topic.Kind, subject) : null;
            bool compatible = topic.RuleSlot is not { } slotId || Compatible(context.Rules, topic.Kind, slotId);
            bool ownIndex = sections.TryGetValue(topic.Kind, out string? origin) && !origin.StartsWith("installation/", StringComparison.Ordinal);
            string? description = source.Description(entry.Kind, entry.Description, context.ScenarioMode).Text;
            OwnedList<string> facts = new([]);
            string? prefix = null, factSource = null;
            switch (entry.Kind)
            {
                case EncyclopediaKind.Advance:
                    var advance = source.AdvanceFacts(entry.Item);
                    facts = new(advance.Facts.Select(f => f.Text));
                    prefix = advance.ExpirationPrefix;
                    factSource = advance.Source;
                    break;
                case EncyclopediaKind.Improvement:
                case EncyclopediaKind.Wonder:
                case EncyclopediaKind.Unit:
                    var detail = entry.Kind == EncyclopediaKind.Unit ? source.UnitFacts(context.Rules.Units[entry.Item].Abilities) : source.ImprovementFacts(entry.Item);
                    if (!string.IsNullOrEmpty(detail.Text))
                    { facts = new([detail.Text]); }
                    factSource = detail.Source;
                    break;
            }
            OwnedList<EncyclopediaPageLink> related = new([]);
            if (mode != ClassicBase.GameDefault && !compatible)
            {
                if (!ownIndex && policy.DescriptionsAvailable)
                { description = "The selected article does not match this game’s subject."; }
                if (factSource?.StartsWith("installation/", StringComparison.Ordinal) == true)
                { facts = new([]); prefix = null; }
            }
            else if (mode == ClassicBase.OpenCiv2 && standard?.TopicId is { } id)
            {
                var article = stock!.Authored(id);
                if (!ownIndex && policy.DescriptionsAvailable)
                {
                    description = article.Description;
                    related = ActiveLinks(article);
                }
                if (factSource is null && (entry.Kind != EncyclopediaKind.Advance || policy.AdvanceFactsAvailable && policy.ShowStandardAdvanceFacts))
                {
                    facts = entry.Kind == EncyclopediaKind.Unit ? templates.Value.UnitFacts(context.Rules.Units[entry.Item].Abilities) : article.Facts;
                }
                // P08 suppresses standard fact lines independently of wonder obsolescence.
                if (entry.Kind == EncyclopediaKind.Advance && policy.AdvanceFactsAvailable)
                { prefix ??= article.ExpirationPrefix; }
            }
            return new(description, facts, prefix, related);
        });
    }
}
