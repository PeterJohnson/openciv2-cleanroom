using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.App;

/// <summary>Read-only presentation art. No rule, file or command authority.</summary>
internal sealed class RuleIconSource(AssetAtlas? stock = null)
{
    private readonly Dictionary<string, RgbaImage> cached = new(StringComparer.Ordinal);
    private MapArtSelection? selection;
    internal long Version { get; private set; }
    internal void Select(MapArtSelection? value)
    {
        if (ReferenceEquals(selection, value))
        { return; }
        selection = value;
        ++Version;
    }
    internal RgbaImage? Technology(int category, int epoch) => Image(RuleIconBindings.Technology(category, epoch));
    internal RgbaImage? Building(int item) => Image(RuleIconBindings.Building(item));
    private RgbaImage? Image(string? key)
    {
        if (key is null)
        { return null; }
        if (selection?.Image(key) is { } selected)
        { return selected.Pixels; }
        if (stock is null)
        { return null; }
        if (!cached.TryGetValue(key, out var image))
        { cached.Add(key, image = stock.Decode(key)); }
        return image;
    }
}
