using System.Globalization;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

/// <summary>P08 classic content-to-page join. Each preparation captures the current resource
/// object; subsequent page reads use only its retained bytes, explicit absences and context.</summary>
internal static class DesktopEncyclopedia
{
    internal static void Attach(SinglePlayerDesktopGame owner, Func<ClassicGameplayResources> resources)
    {
        owner.ConfigureEncyclopedia(context => context.NativeCatalog is null ? Classic(context, resources().Encyclopedia) : NativeEncyclopediaPages.Create(context));
        owner.ConfigureCredits(context => Credits(context, resources));
        owner.HeraldWarning = () => resources().Menus.HeraldWarning();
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
        owner.ConfigureEncyclopedia(context => context.NativeCatalog is null ? Classic(context, resources().Encyclopedia) : NativeEncyclopediaPages.Create(context));
        owner.ConfigureCredits(context => Credits(context, resources));
        owner.HeraldWarning = () => resources().Menus.HeraldWarning();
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

    internal static EncyclopediaPages Classic(EncyclopediaContext context, ClassicEncyclopediaResources source)
    {
        if (context.NativeCatalog is not null)
        { throw new ArgumentException("Native encyclopedia content requires its selected native adapter", nameof(context)); }
        // Desktop names come directly from active rules. The reference-only Gls suffix
        // does not alter terrain/resource identities or their computed page facts.
        var catalog = source.Load(context.Rules, _ => "", "");
        static string Id(ClassicEncyclopediaEntry entry) => "classic:" + ((int)entry.Kind).ToString(CultureInfo.InvariantCulture)
            + ":" + entry.Item.ToString(CultureInfo.InvariantCulture);
        var entries = catalog.Entries.ToDictionary(Id, StringComparer.Ordinal);
        return new(context, catalog.Entries.Select(entry => new EncyclopediaPageTopic(Id(entry), entry.Kind,
            entry.Kind == EncyclopediaKind.Concept ? null : entry.Item, entry.Name)), topic =>
            {
                var entry = entries[topic.Id];
                string? description = source.Description(entry.Kind, entry.Description, context.ScenarioMode).Text;
                OwnedList<string> facts = new([]);
                string? prefix = null;
                switch (entry.Kind)
                {
                    case EncyclopediaKind.Advance:
                        var advance = source.AdvanceFacts(entry.Item);
                        facts = new(advance.Facts.Select(fact => fact.Text));
                        prefix = advance.ExpirationPrefix;
                        break;
                    case EncyclopediaKind.Improvement:
                    case EncyclopediaKind.Wonder:
                        string? improvement = source.ImprovementFacts(entry.Item).Text;
                        if (!string.IsNullOrEmpty(improvement))
                        { facts = new([improvement]); }
                        break;
                    case EncyclopediaKind.Unit:
                        string? unit = source.UnitFacts(context.Rules.Units[entry.Item].Abilities).Text;
                        if (!string.IsNullOrEmpty(unit))
                        { facts = new([unit]); }
                        break;
                }
                return new(description, facts, prefix, new([]));
            });
    }
}
