namespace OpenCiv2.Formats.Content;

public enum ResearchInformationKind
{
    Completed, Transform, Fortress, Airlift, Railroad, Farmland, Paradrop,
    Advice, AdviceUnlocks, AdviceFollowing, Acquired, AcquiredFrom, Unlocks, Emissary,
    Barracks, GoldenAge, WonderExpired, Revolution, None, Requires, Allows, AlsoRequires,
    Cost, NoCost, Combat, Movement, Obsolete, NoEntry, Maintenance, Expires
}
public sealed record ResearchInformationValues(string? Name = null, string? Range = null,
    string? Items = null, string? Civilization = null, string? Source = null, string? Count = null,
    string? Value = null, string? City = null, string? Advance = null, string? Prerequisite = null,
    string? Cost = null, string? Attack = null, string? Defense = null, string? Hitpoints = null,
    string? Firepower = null, string? Movement = null, string? Upkeep = null);

/// <summary>V03 notices and P08 rule facts. Native fragments supply wording, never decisions or rule values.</summary>
public sealed class NativeResearchInformationText(ResolvedPack pack)
{
    public const int MaximumCharacters = 65_536;
    private readonly Dictionary<ResearchInformationKind, NativeTextFragments> prepared = [];
    public string Read(ResearchInformationKind kind, ResearchInformationValues values)
    {
        (string suffix, string[] parameters) = kind switch
        {
            ResearchInformationKind.Completed => ("completed", new string[] { "name" }),
            ResearchInformationKind.Transform => ("transform", new string[] { "name" }),
            ResearchInformationKind.Fortress => ("fortress", new string[] { "name" }),
            ResearchInformationKind.Airlift => ("airlift", new string[] { "name" }),
            ResearchInformationKind.Railroad => ("railroad", new string[] { "name" }),
            ResearchInformationKind.Farmland => ("farmland", new string[] { "name" }),
            ResearchInformationKind.Paradrop => ("paradrop", new string[] { "name", "range" }),
            ResearchInformationKind.Advice => ("advice", new string[] { "name" }),
            ResearchInformationKind.AdviceUnlocks => ("advice-unlocks", new string[] { "name", "items" }),
            ResearchInformationKind.AdviceFollowing => ("advice-following", new string[] { "name", "items" }),
            ResearchInformationKind.Acquired => ("acquired", new string[] { "civilization", "name" }),
            ResearchInformationKind.AcquiredFrom => ("acquired-from", new string[] { "civilization", "name", "source" }),
            ResearchInformationKind.Unlocks => ("unlocks", new string[] { "items" }),
            ResearchInformationKind.Emissary => ("emissary", new string[] { "civilization", "name" }),
            ResearchInformationKind.Barracks => ("barracks", new string[] { "name", "count", "value" }),
            ResearchInformationKind.GoldenAge => ("golden-age", new string[] { "city", "civilization" }),
            ResearchInformationKind.WonderExpired => ("wonder-expired", new string[] { "name", "city", "advance" }),
            ResearchInformationKind.Revolution => ("revolution", new string[] { }),
            ResearchInformationKind.None => ("none", new string[] { }),
            ResearchInformationKind.Requires => ("requires", new string[] { "prerequisite" }),
            ResearchInformationKind.Allows => ("allows", new string[] { "items" }),
            ResearchInformationKind.AlsoRequires => ("also-requires", new string[] { "name", "prerequisite" }),
            ResearchInformationKind.Cost => ("cost", new string[] { "cost" }),
            ResearchInformationKind.NoCost => ("no-cost", new string[] { }),
            ResearchInformationKind.Combat => ("combat", new string[] { "attack", "defense", "hitpoints", "firepower" }),
            ResearchInformationKind.Movement => ("movement", new string[] { "movement" }),
            ResearchInformationKind.Obsolete => ("obsolete", new string[] { "prerequisite" }),
            ResearchInformationKind.NoEntry => ("no-entry", new string[] { }),
            ResearchInformationKind.Maintenance => ("maintenance", new string[] { "upkeep" }),
            ResearchInformationKind.Expires => ("expires", new string[] { "prerequisite" }),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        string id = "research-information." + suffix;
        // Cache only parsed fragments on the serialized session lane, never live operands.
        if (!prepared.TryGetValue(kind, out var fragments))
        {
            fragments = new(NativeTextFragments.Catalog(pack), [id], parameters);
            prepared.Add(kind, fragments);
        }
        var message = fragments.Read(id, name => (name switch
        {
            "name" => values.Name,
            "range" => values.Range,
            "items" => values.Items,
            "civilization" => values.Civilization,
            "source" => values.Source,
            "count" => values.Count,
            "value" => values.Value,
            "city" => values.City,
            "advance" => values.Advance,
            "prerequisite" => values.Prerequisite,
            "cost" => values.Cost,
            "attack" => values.Attack,
            "defense" => values.Defense,
            "hitpoints" => values.Hitpoints,
            "firepower" => values.Firepower,
            "movement" => values.Movement,
            "upkeep" => values.Upkeep,
            _ => null
        }) ?? throw new InvalidDataException("Research information parameter is unavailable: " + name));
        string text = message.Title is { Length: > 0 } title
            ? title + (message.Body.Length == 0 ? "" : "\n" + message.Body) : message.Body;
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaximumCharacters)
        { NativeTextFragments.Catalog(pack).Error("research information must be nonblank and within the supported message bound"); }
        return text;
    }
}
