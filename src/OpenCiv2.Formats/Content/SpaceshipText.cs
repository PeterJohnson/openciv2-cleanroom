namespace OpenCiv2.Formats.Content;

public enum SpaceshipTextKind
{
    None,
    Select,
    Close,
    Cancel,
    CloseReport,
    LaunchSpaceship,
    Heading,
    Ruler,
    Structural,
    StructuralOverCapacity,
    Propulsion,
    FuelParts,
    Habitation,
    LifeSupport,
    SolarEnergy,
    Population,
    Support,
    Energy,
    Mass,
    Fuel,
    FusionFuel,
    Flight,
    Success,
    Arrived,
    InFlight,
    Confirm,
    KeepBuilding,
    Launch,
    Launching,
    Continue
}
public sealed record SpaceshipTextValues(string? Adjective = null, string? Leader = null,
    string? Plural = null, string? Number = null, int? ArrivalYear = null, bool Monthly = false);

/// <summary>V07 selected ship reports and launch choices; supplied years are already converted.</summary>
public sealed class NativeSpaceshipText(ResolvedPack pack)
{
    public const int MaximumCharacters = 65_536;
    private readonly Dictionary<SpaceshipTextKind, NativeTextFragments> prepared = [];
    public string Read(SpaceshipTextKind kind, SpaceshipTextValues values)
    {
        (string suffix, string[] parameters) = kind switch
        {
            SpaceshipTextKind.None => ("none", new string[] { }),
            SpaceshipTextKind.Select => ("select", new string[] { }),
            SpaceshipTextKind.Close => ("close", new string[] { }),
            SpaceshipTextKind.Cancel => ("cancel", new string[] { }),
            SpaceshipTextKind.CloseReport => ("close-report", new string[] { }),
            SpaceshipTextKind.LaunchSpaceship => ("launch-spaceship", new string[] { }),
            SpaceshipTextKind.Heading => ("heading", new string[] { "adjective" }),
            SpaceshipTextKind.Ruler => ("ruler", new string[] { "leader", "plural" }),
            SpaceshipTextKind.Structural => ("structural", new string[] { "number" }),
            SpaceshipTextKind.StructuralOverCapacity => ("structural-over-capacity", new string[] { "number" }),
            SpaceshipTextKind.Propulsion => ("propulsion", new string[] { "number" }),
            SpaceshipTextKind.FuelParts => ("fuel-parts", new string[] { "number" }),
            SpaceshipTextKind.Habitation => ("habitation", new string[] { "number" }),
            SpaceshipTextKind.LifeSupport => ("life-support", new string[] { "number" }),
            SpaceshipTextKind.SolarEnergy => ("solar-energy", new string[] { "number" }),
            SpaceshipTextKind.Population => ("population", new string[] { "number" }),
            SpaceshipTextKind.Support => ("support", new string[] { "number" }),
            SpaceshipTextKind.Energy => ("energy", new string[] { "number" }),
            SpaceshipTextKind.Mass => ("mass", new string[] { "number" }),
            SpaceshipTextKind.Fuel => ("fuel", new string[] { "number" }),
            SpaceshipTextKind.FusionFuel => ("fusion-fuel", new string[] { "number" }),
            SpaceshipTextKind.Flight => ("flight", new string[] { "number" }),
            SpaceshipTextKind.Success => ("success", new string[] { "number" }),
            SpaceshipTextKind.Arrived => ("arrived", new string[] { }),
            SpaceshipTextKind.InFlight => ("in-flight", new string[] { "date" }),
            SpaceshipTextKind.Confirm => ("confirm", new string[] { "number" }),
            SpaceshipTextKind.KeepBuilding => ("keep-building", new string[] { }),
            SpaceshipTextKind.Launch => ("launch", new string[] { }),
            SpaceshipTextKind.Launching => ("launching", new string[] { "adjective" }),
            SpaceshipTextKind.Continue => ("continue", new string[] { }),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        string id = "spaceship." + suffix;
        if (!prepared.TryGetValue(kind, out var fragments))
        {
            fragments = new(NativeTextFragments.Catalog(pack), [id], parameters);
            prepared.Add(kind, fragments);
        }
        var message = fragments.Read(id, name => (name switch
        {
            "adjective" => values.Adjective,
            "leader" => values.Leader,
            "plural" => values.Plural,
            "number" => values.Number,
            "date" => values.ArrivalYear is { } year ? NativeCalendarText.Format(pack, year, values.Monthly) : null,
            _ => null
        }) ?? throw new InvalidDataException("Spaceship parameter is unavailable: " + name));
        string text = message.Title is { Length: > 0 } title
            ? title + (message.Body.Length == 0 ? "" : "\n" + message.Body) : message.Body;
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaximumCharacters)
        { NativeTextFragments.Catalog(pack).Error("spaceship text must be nonblank and within the supported message bound"); }
        return text;
    }
}
