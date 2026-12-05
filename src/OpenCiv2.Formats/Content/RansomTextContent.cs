using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Formats.Content;

/// <summary>W06 native ransom variants, read only at an affordable human encounter.
/// Null selection models an absent classic section; an empty list permits the
/// ordinary attack continuation. Text cannot change demand, replies or effects.</summary>
public sealed class NativeRansomText(ResolvedPack pack) : IBarbarianRansomText
{
    public const int MaximumCharacters = 65_536;

    public BarbarianRansomText Read(MapPoint city)
    {
        var root = NativeTextFragments.Catalog(pack);
        var selection = root.At("barbarianRansom");
        if (selection.Value is null)
        { return new(false, null); }
        int count = selection.ArraySize();
        if (count == 0)
        { return new(true, null); }
        // Actual city coordinates are nonnegative and bounded by the map domain.
        // Native catalogs have no retained classic count-line text for invalid coordinates.
        if (city.X < 0 || city.Y < 0 || 3L * city.Y + 5L * city.X > int.MaxValue)
        { throw new ArgumentOutOfRangeException(nameof(city)); }
        string[] ids = Enumerable.Range(0, count).Select(i => selection.Element(i).Id()).ToArray();
        var messages = new NativeTextFragments(root, ids);
        string id = ids[(3 * city.Y + 5 * city.X) % count];
        var message = messages.Read(id, _ => throw new InvalidOperationException("Ransom fragments have no parameters"));
        string text = message.Title is { Length: > 0 } title
            ? title + (message.Body.Length == 0 ? "" : "\n" + message.Body) : message.Body;
        if (text.Length > MaximumCharacters)
        { selection.Error("ransom message exceeds the supported message bound"); }
        return new(true, text);
    }
}
