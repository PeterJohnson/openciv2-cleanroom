namespace OpenCiv2.Formats.Content;

public enum EndingKind { Defeat, Arrival, CompetingArrival, Conquest }

/// <summary>P10 ending information supplied by the outcome owner. Null means the
/// selected ending has no value for that parameter; resources cannot invent it.</summary>
public sealed record EndingTextValues(string Ruler, string? Advance = null, string? LaunchDate = null,
    string? ArrivalDate = null, string? Population = null, string? Civilization = null);

/// <summary>Native informational narratives. Literal Unicode and parameter values
/// are never interpreted as classic P04 templates.</summary>
public static class NativeEndingText
{
    public const int MaximumCharacters = 65_536;

    public static string Read(ResolvedPack pack, EndingKind kind, EndingTextValues values)
    {
        string id = kind switch
        {
            EndingKind.Defeat => "ending.defeat",
            EndingKind.Arrival => "ending.arrival",
            EndingKind.CompetingArrival => "ending.competing-arrival",
            EndingKind.Conquest => "ending.conquest",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        string[] parameters = kind switch
        {
            EndingKind.Defeat => ["ruler", "advance"],
            EndingKind.Conquest => ["ruler"],
            _ => ["ruler", "launchDate", "arrivalDate", "population", "civilization"]
        };
        var root = NativeTextFragments.Catalog(pack);
        var messages = new NativeTextFragments(root, [id], parameters);
        var message = messages.Read(id, name => (name switch
        {
            "ruler" => values.Ruler,
            "advance" => values.Advance,
            "launchDate" => values.LaunchDate,
            "arrivalDate" => values.ArrivalDate,
            "population" => values.Population,
            "civilization" => values.Civilization,
            _ => null
        }) ?? throw new InvalidDataException("Ending parameter is unavailable: " + name));
        string text = message.Title is { Length: > 0 } title
            ? title + (message.Body.Length == 0 ? "" : "\n" + message.Body) : message.Body;
        if (text.Length > MaximumCharacters)
        { root.Error("ending fragment exceeds the supported message bound"); }
        return text;
    }
}
