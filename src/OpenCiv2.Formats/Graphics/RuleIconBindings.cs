using System.Collections.Frozen;
using OpenCiv2.Base;

namespace OpenCiv2.Formats.Graphics;

public sealed record RuleIconBinding(ClassicAssetKind Kind, int Cell, string Key);

/// <summary>P03 §5 / S04 §9: the 20 category/epoch icons and 66 building/wonder icons.
/// Keys are opaque bindings in the pinned atlas, never file paths.</summary>
public static class RuleIconBindings
{
    public static OwnedList<RuleIconBinding> All { get; } = new(
        Enumerable.Range(0, 20).Select(i => Binding(ClassicAssetKind.Technology, i))
            .Concat(Enumerable.Range(0, 66).Select(i => Binding(ClassicAssetKind.Building, i))));
    private static readonly FrozenSet<string> keys = All.Select(b => b.Key).ToFrozenSet(StringComparer.Ordinal);
    public static bool Contains(string key) => keys.Contains(key);
    public static string? Technology(int category, int epoch) => category is >= 0 and < 5 && epoch is >= 0 and < 4
        ? All[category * 4 + epoch].Key : null;
    public static string? Building(int item) => item is >= 1 and <= 66 ? All[20 + item - 1].Key : null;
    private static RuleIconBinding Binding(ClassicAssetKind kind, int cell)
    {
        var r = ClassicAssetLayout.Cell(kind, cell);
        return new(kind, cell, FormattableString.Invariant($"crop/file/icons/{r.X},{r.Y},{r.Width},{r.Height}"));
    }
}
