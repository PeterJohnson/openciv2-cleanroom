namespace OpenCiv2.Formats.Content;

/// <summary>F04/W05/W06/A08/V04 informational callers; eligibility belongs to Core.</summary>
public enum TurnNoticeTextKind
{
    WarEnded, FearWarming, GlobalWarming, Uprising, LargeUprising, Gunpowder, Industrial, Modern, Fanatic, BorderTerms, BorderNearCity, BorderAdmireCity, WithdrawnOne, WithdrawnMany, SenateScandal, BorderViolation, CasualtyOne, CasualtyMany
}

/// <summary>Only the reached caller supplies values; absent values cannot be invented by content.</summary>
public sealed record TurnNoticeTextValues(string? First = null, string? Second = null,
    string? City = null, string? Adjective = null, string? Plural = null,
    string? Count = null, string? X = null, string? Y = null);

public static class NativeTurnNoticeText
{
    public const int MaximumCharacters = 65_536;
    public static string Read(ResolvedPack pack, TurnNoticeTextKind kind, TurnNoticeTextValues values)
    {
        (string suffix, string[] parameters) = kind switch
        {
            TurnNoticeTextKind.WarEnded => ("war-ended", new string[] { "first", "second" }),
            TurnNoticeTextKind.FearWarming => ("fear-warming", new string[] { }),
            TurnNoticeTextKind.GlobalWarming => ("global-warming", new string[] { }),
            TurnNoticeTextKind.Uprising => ("uprising", new string[] { "city", "x", "y" }),
            TurnNoticeTextKind.LargeUprising => ("large-uprising", new string[] { "city", "x", "y" }),
            TurnNoticeTextKind.Gunpowder => ("gunpowder-uprising", new string[] { "city", "x", "y" }),
            TurnNoticeTextKind.Industrial => ("industrial-uprising", new string[] { "city", "x", "y" }),
            TurnNoticeTextKind.Modern => ("modern-uprising", new string[] { "city", "x", "y" }),
            TurnNoticeTextKind.Fanatic => ("fanatic-uprising", new string[] { "city", "x", "y" }),
            TurnNoticeTextKind.BorderTerms => ("border-terms", new string[] { "plural", "city" }),
            TurnNoticeTextKind.BorderNearCity => ("border-near-city", new string[] { "plural", "city" }),
            TurnNoticeTextKind.BorderAdmireCity => ("border-admire-city", new string[] { "plural", "city" }),
            TurnNoticeTextKind.WithdrawnOne => ("withdrawn-one", new string[] { "adjective", "count" }),
            TurnNoticeTextKind.WithdrawnMany => ("withdrawn-many", new string[] { "adjective", "count" }),
            TurnNoticeTextKind.SenateScandal => ("senate-scandal", new string[] { "adjective" }),
            TurnNoticeTextKind.BorderViolation => ("border-violation", new string[] { "adjective", "plural" }),
            TurnNoticeTextKind.CasualtyOne => ("casualty-one", new string[] { "count" }),
            TurnNoticeTextKind.CasualtyMany => ("casualty-many", new string[] { "count" }),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        string id = "turn-notice." + suffix;
        var root = NativeTextFragments.Catalog(pack);
        var messages = new NativeTextFragments(root, [id], parameters);
        var message = messages.Read(id, name => (name switch
        {
            "first" => values.First,
            "second" => values.Second,
            "city" => values.City,
            "adjective" => values.Adjective,
            "plural" => values.Plural,
            "count" => values.Count,
            "x" => values.X,
            "y" => values.Y,
            _ => null
        }) ?? throw new InvalidDataException("Turn notice parameter is unavailable: " + name));
        string text = message.Title is { Length: > 0 } title
            ? title + (message.Body.Length == 0 ? "" : "\n" + message.Body) : message.Body;
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaximumCharacters)
        { root.Error("turn notice must contain text within the supported message bound"); }
        return text;
    }
}
