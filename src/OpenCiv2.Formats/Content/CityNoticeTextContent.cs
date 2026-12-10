namespace OpenCiv2.Formats.Content;

/// <summary>Informational C04–C06/C08/W05/V07 callers; the catalog owns no gameplay gates.</summary>
public enum CityNoticeTextKind
{
    FamineSupport, FaminePopulation, FamineRoute, GrowthHalted, FoodShortage,
    ProductionUpgraded, UnitBuilt, InvalidBuild, BadSpace, Manhattan, ImprovementBuilt,
    WonderBuilt, AlmostWonder, CapitalMoved, Astronauts, SupportShortage, Disorder,
    Restored, Revolt, Celebration, CelebrationEnded, Pollution, Meltdown, InHock,
    WorkerOverflow, NoFurtherParts, Launched
}

/// <summary>Values captured by the actual caller. Null means unavailable, not an empty replacement.</summary>
public sealed record CityNoticeTextValues(string? City = null, string? Item = null,
    string? Previous = null, string? Detail = null, string? Government = null,
    string? Gold = null, string? Adjective = null, string? Plural = null, int? ArrivalYear = null, bool Monthly = false);

public static class NativeCityNoticeText
{
    public const int MaximumCharacters = 65_536;

    public static string Read(ResolvedPack pack, CityNoticeTextKind kind, CityNoticeTextValues values)
    {
        (string suffix, string[] parameters) = kind switch
        {
            CityNoticeTextKind.FamineSupport => ("famine-support", new string[] { "city", "detail" }),
            CityNoticeTextKind.FaminePopulation => ("famine-population", new string[] { "city" }),
            CityNoticeTextKind.FamineRoute => ("famine-route", new string[] { "city", "detail" }),
            CityNoticeTextKind.GrowthHalted => ("growth-halted", new string[] { "city", "item" }),
            CityNoticeTextKind.FoodShortage => ("food-shortage", new string[] { "city" }),
            CityNoticeTextKind.ProductionUpgraded => ("production-upgraded", new string[] { "city", "previous", "item" }),
            CityNoticeTextKind.UnitBuilt => ("unit-built", new string[] { "city", "item" }),
            CityNoticeTextKind.InvalidBuild => ("invalid-build", new string[] { "city", "item" }),
            CityNoticeTextKind.BadSpace => ("bad-space", new string[] { "city", "item" }),
            CityNoticeTextKind.Manhattan => ("manhattan", new string[] { "item" }),
            CityNoticeTextKind.ImprovementBuilt => ("improvement-built", new string[] { "city", "item" }),
            CityNoticeTextKind.WonderBuilt => ("wonder-built", new string[] { "city", "item", "adjective" }),
            CityNoticeTextKind.AlmostWonder => ("almost-wonder", new string[] { "item", "adjective" }),
            CityNoticeTextKind.CapitalMoved => ("capital-moved", new string[] { "city", "adjective" }),
            CityNoticeTextKind.Astronauts => ("astronauts", new string[] { }),
            CityNoticeTextKind.SupportShortage => ("support-shortage", new string[] { "city", "item" }),
            CityNoticeTextKind.Disorder => ("disorder", new string[] { "city" }),
            CityNoticeTextKind.Restored => ("restored", new string[] { "city" }),
            CityNoticeTextKind.Revolt => ("revolt", new string[] { "city", "government" }),
            CityNoticeTextKind.Celebration => ("celebration", new string[] { "city" }),
            CityNoticeTextKind.CelebrationEnded => ("celebration-ended", new string[] { "city" }),
            CityNoticeTextKind.Pollution => ("pollution", new string[] { "city" }),
            CityNoticeTextKind.Meltdown => ("meltdown", new string[] { "city" }),
            CityNoticeTextKind.InHock => ("in-hock", new string[] { "city", "item", "gold" }),
            CityNoticeTextKind.WorkerOverflow => ("worker-overflow", new string[] { "city" }),
            CityNoticeTextKind.NoFurtherParts => ("no-further-parts", new string[] { "item" }),
            CityNoticeTextKind.Launched => ("launched", new string[] { "plural", "arrival" }),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        string id = "city-notice." + suffix;
        var root = NativeTextFragments.Catalog(pack);
        var messages = new NativeTextFragments(root, [id], parameters);
        var message = messages.Read(id, name => (name switch
        {
            "city" => values.City,
            "item" => values.Item,
            "previous" => values.Previous,
            "detail" => values.Detail,
            "government" => values.Government,
            "gold" => values.Gold,
            "adjective" => values.Adjective,
            "plural" => values.Plural,
            "arrival" => values.ArrivalYear is { } year ? NativeCalendarText.Format(pack, year, values.Monthly) : null,
            _ => null
        }) ?? throw new InvalidDataException("City notice parameter is unavailable: " + name));
        string text = message.Title is { Length: > 0 } title
            ? title + (message.Body.Length == 0 ? "" : "\n" + message.Body) : message.Body;
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaximumCharacters)
        { root.Error("city notice must contain text within the supported message bound"); }
        return text;
    }
}
