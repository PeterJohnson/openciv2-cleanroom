using OpenCiv2.Base;
using OpenCiv2.Contracts;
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
    internal RgbaImage? Government(int item) => Image(RuleIconBindings.Government(item));
    internal RgbaImage? City(MapCityAppearance appearance) => Image(MapArtCatalog.Stock.Cities[appearance.StockIndex].Body);
    internal RgbaImage? City(int style) => Image(MapArtCatalog.Stock.Cities[8 * style + 4].Body);
    internal RgbaImage? CityAsset(ClassicAssetTarget target)
    {
        var catalog = MapArtCatalog.Stock;
        int cell = target.Cell;
        return target.Kind switch
        {
            ClassicAssetKind.City when cell is >= 0 and < 48 => City(new MapCityAppearance(cell % 24 / 4, cell % 4, cell >= 24)),
            ClassicAssetKind.CityMiscellaneous when cell is >= 0 and < 3 =>
                Image(catalog.Improvements[cell switch { 0 => "fortified", 1 => "fortress", _ => "airbase" }]),
            ClassicAssetKind.CityMiscellaneous when cell == 3 => Image(catalog.Factions[0].OccupiedAirbase),
            ClassicAssetKind.Flag when cell >= 0 && cell / 2 < catalog.Factions.Count =>
                Image(cell % 2 == 0 ? catalog.Factions[cell / 2].BrightFlag : catalog.Factions[cell / 2].DarkFlag),
            _ => null
        };
    }
    internal RgbaImage? Unit(int item) => item is >= 0 and < RuleLimits.UnitTypes ? Image(MapArtCatalog.Stock.Units[item].Body) : null;
    internal IReadOnlyList<RgbaImage> Terrain(int item)
    {
        if (item is < 0 or >= RuleLimits.Terrains or 24)
        { return []; }
        var catalog = MapArtCatalog.Stock;
        int kind = item % 11;
        var terrain = catalog.Terrain[kind];
        List<RgbaImage> layers = [];
        Add(terrain.Body);
        if (catalog.Relief.TryGetValue(kind, out var relief))
        { Add(relief[0]); }
        if (item >= 11)
        { Add(item == 13 ? catalog.GrasslandShield : item < 22 ? terrain.FirstResource : terrain.SecondResource); }
        return layers;
        void Add(string key)
        { if (Image(key) is { } image) { layers.Add(image); } }
    }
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
