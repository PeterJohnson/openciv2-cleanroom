using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.App;

/// <summary>Read-only presentation art. No rule, file or command authority.</summary>
internal sealed partial class RuleIconSource(AssetAtlas? stock = null)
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
    internal bool HasAtlas => stock is not null;
    private HashSet<string>? artwork;
    internal RgbaImage? Artwork(string key) => selection?.Image(key) is not null || stock is not null &&
        (artwork ??= new(stock.Sprites.Select(s => s.Key), StringComparer.Ordinal)).Contains(key) ? Image(key) : null;
    internal RgbaImage? Leader(int? portrait) => !CustomRules && portrait is >= 0 and < 42 ? Artwork($"resource/mk.dll/gifs/{220 + portrait}") : null;
    internal RgbaImage? Agreement(string treaty)
    {
        int x = treaty switch { "Ceasefire" => 2, "Peace" => 68, "War" or "At war" => 134, "Alliance" => 200, _ => -1 };
        return x < 0 ? null : Artwork($"crop/resource/tiles.dll/gifs/86/{x},200,64,64");
    }
    internal RgbaImage? Citizen(int kind, int style, bool small = false) =>
        kind is >= 0 and < 11 && style is >= 0 and < 4
            ? Artwork(small ? $"crop/file/people/{2 + 16 * kind},137,15,26" : $"crop/file/people/{2 + 28 * kind},{6 + 31 * style},27,30")
            : null;
    internal RgbaImage? Technology(int category, int epoch) => Image(RuleIconBindings.Technology(category, epoch));
    internal RgbaImage? Building(int item) => Image(RuleIconBindings.Building(item));
    internal RgbaImage? Government(int item) => RuleIconBindings.GovernmentPicture(item) is { } key && selection?.Image(key) is not null
        ? Image(key) : Image(RuleIconBindings.Government(item));
    internal RgbaImage? City(MapCityAppearance appearance) => Image(MapArtCatalog.Stock.Cities[appearance.StockIndex].Body);
    internal RgbaImage? City(int style) => Image(MapArtCatalog.Stock.Cities[8 * style + 4].Body);
    internal RgbaImage? TargetImage(ClassicAssetTarget target)
    {
        var catalog = MapArtCatalog.Stock;
        int cell = target.Cell;
        return target.Kind switch
        {
            ClassicAssetKind.Terrain when cell is >= 0 and < 11 => Image(catalog.Terrain[cell].Body),
            ClassicAssetKind.Terrain when cell is >= 22 and < 44 => Image(cell < 33
                ? catalog.Terrain[cell % 11].FirstResource : catalog.Terrain[cell % 11].SecondResource),
            ClassicAssetKind.TerrainMiscellaneous when cell is >= 0 and < 24 => Image(cell switch
            {
                0 => catalog.Improvements["irrigation"],
                1 => catalog.Improvements["farmland"],
                2 => catalog.Improvements["mine"],
                3 => catalog.Improvements["pollution"],
                4 => catalog.GrasslandShield,
                5 => catalog.Improvements["village"],
                < 15 => catalog.Roads[cell - 6],
                _ => catalog.Rails[cell - 15]
            }),
            ClassicAssetKind.TerrainOverlay when cell is >= 0 and < 68 => Image(cell switch
            {
                < 16 => catalog.Rivers[cell],
                < 32 => catalog.Relief[3][cell - 16],
                < 48 => catalog.Relief[5][cell - 32],
                < 64 => catalog.Relief[4][cell - 48],
                _ => catalog.Mouths[cell - 64]
            }),
            ClassicAssetKind.Coast when cell is >= 0 and < 32 => Image(catalog.Coasts[cell % 4].Variants[cell / 4]),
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
