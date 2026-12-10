namespace OpenCiv2.Formats.Content;

/// <summary>Registered informational tutorial callers. Activation and one-time
/// flags belong to gameplay; a text catalog cannot request a tutorial.</summary>
public enum TutorialTextKind
{
    FirstMove, FirstHelp, SecondHelp, OneCity, Expansion, FirstResearch,
    Republic, Railroad, Refrigeration, Trade, Seafaring, Writing, ZoneOfControl, Schism
}

public sealed record TutorialTextValues(string Advance, string Details);

/// <summary>Native tutorial prose, without classic template interpretation or fallback.</summary>
public static class NativeTutorialText
{
    public const int MaximumCharacters = 65_536;

    public static string Read(ResolvedPack pack, TutorialTextKind kind, TutorialTextValues? values = null)
    {
        string id = kind switch
        {
            TutorialTextKind.FirstMove => "tutorial.first-move",
            TutorialTextKind.FirstHelp => "tutorial.first-help",
            TutorialTextKind.SecondHelp => "tutorial.second-help",
            TutorialTextKind.OneCity => "tutorial.one-city",
            TutorialTextKind.Expansion => "tutorial.expansion",
            TutorialTextKind.FirstResearch => "tutorial.first-research",
            TutorialTextKind.Republic => "tutorial.republic",
            TutorialTextKind.Railroad => "tutorial.railroad",
            TutorialTextKind.Refrigeration => "tutorial.refrigeration",
            TutorialTextKind.Trade => "tutorial.trade",
            TutorialTextKind.Seafaring => "tutorial.seafaring",
            TutorialTextKind.Writing => "tutorial.writing",
            TutorialTextKind.ZoneOfControl => "tutorial.zone-of-control",
            TutorialTextKind.Schism => "tutorial.schism",
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        bool research = kind is TutorialTextKind.Republic or TutorialTextKind.Railroad or TutorialTextKind.Refrigeration
            or TutorialTextKind.Trade or TutorialTextKind.Seafaring or TutorialTextKind.Writing;
        var root = NativeTextFragments.Catalog(pack);
        var messages = new NativeTextFragments(root, [id], research ? ["advance", "details"] : []);
        var message = messages.Read(id, name => (name switch
        {
            "advance" => values?.Advance,
            "details" => values?.Details,
            _ => null
        }) ?? throw new InvalidDataException("Tutorial parameter is unavailable: " + name));
        string text = message.Title is { Length: > 0 } title
            ? title + (message.Body.Length == 0 ? "" : "\n" + message.Body) : message.Body;
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaximumCharacters)
        { root.Error("tutorial fragment must contain text within the supported message bound"); }
        return text;
    }
}
