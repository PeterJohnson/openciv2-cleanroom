using Avalonia;
using Avalonia.Controls;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.App;

internal static class CityArtwork
{
    private static IReadOnlyDictionary<int, (string Key, double Width)> buildings => MapArtSelection.CityFacilities;
    internal static string? FacilityKey(int item) => buildings.GetValueOrDefault(item).Key;

    private readonly record struct Building(RgbaImage Image, string Name, double Units, int Priority, bool Waterfront);
    private readonly record struct Lot(Building Building, Rect Bounds);

    internal static bool Available(RuleIconSource icons, CityDisplayDetails? details) =>
        Enumerable.Range(0, 4).All(i => icons.Artwork($"city/house-{i}") is not null) && icons.Artwork($"resource/cv.dll/gifs/{340 + 5 * (int)(details?.Site ?? CitySite.Inland) + (details?.PanoramaVariant ?? 0)}") is not null;

    internal static IllustratedScene Compose(CityManagementReport report, RuleIconSource icons, CityDisplayDetails? details)
    {
        var scene = new IllustratedScene { Width = 1280, Height = 480, ClipToBounds = true };
        var site = details?.Site ?? CitySite.Inland;
        // Land bounds constrain ground contact. The wall openings are part of the painted backdrops.
        var (wall, land, gateX) = site switch
        {
            CitySite.Coast => ("coastal", new Rect(205, 216, 781, 168), 614),
            CitySite.River => ("river", new Rect(294, 230, 807, 154), 666),
            _ => ("inland", new Rect(205, 206, 883, 178), 640)
        };
        int background = 340 + 5 * (int)site + (details?.PanoramaVariant ?? 0);
        scene.Place(icons.Artwork($"resource/cv.dll/gifs/{background}")!, report.Name, new(0, 0, 1280, 480));
        var walls = report.Facilities.FirstOrDefault(f => f.Item == 8);
        void Wall(string side)
        {
            if (walls is not null && icons.Artwork($"city/wall-{wall}-{side}") is { } layer)
            { scene.Place(layer, walls.Name, new(0, 0, 1280, 480)); }
        }
        Wall("rear");

        List<Building> town = [];
        foreach (var facility in report.Facilities)
        {
            if (!buildings.TryGetValue(facility.Item, out var entry))
            { continue; }
            bool coast = site == CitySite.Coast && facility.Item is 28 or 30 or 31 or 34 or 42;
            if (icons.Artwork(entry.Key) is { } building)
            {
                town.Add(new(building, facility.Name, entry.Width, facility.Item >= 39 ? 3 : 2, coast));
            }
        }
        for (int i = 0; i < Math.Clamp(report.Size * 2, 3, 32); ++i)
        {
            int house = (i + report.City.Slot.Value) % 4;
            if (icons.Artwork($"city/house-{house}") is { } housing)
            {
                town.Add(new(housing, "Housing", i % 3 == 0 ? 1.25 : 1, 1, false));
            }
        }
        foreach (var lot in Plan(town, land).OrderBy(lot => lot.Bounds.Bottom))
        {
            var building = lot.Building;
            var layer = scene.Place(building.Image, building.Name, lot.Bounds);
            if (building.Priority > 1)
            { ToolTip.SetTip(layer, building.Name); }
        }
        Wall("front");
        if (walls is not null && icons.Artwork("city/city-panorama.gate") is { } gate)
        {
            double height = 120.0 * gate.Height / gate.Width;
            scene.Place(gate, walls.Name, new(gateX - 60, 442 - height, 120, height));
        }
        return scene;
    }

    // Reserve landmarks before infill. Scale a crowded town together rather than dropping
    // facilities. The atlas's 80-pixel house spans 40 units on this half-size canvas.
    private static IEnumerable<Lot> Plan(List<Building> town, Rect land)
    {
        var water = new Rect(1050, 230, 140, 173);
        var occupied = new bool[Stride * (480 / Cell)];
        double area = town.Where(b => !b.Waterfront).Sum(b => b.Units * b.Units * b.Image.Height / b.Image.Width);
        double unit = Math.Min(40, Math.Sqrt(1.45 * land.Width * land.Height / area));
        foreach (var building in town.OrderByDescending(b => b.Priority).ThenByDescending(b => b.Units))
        {
            var art = building.Image;
            double width = building.Units * unit;
            double scale = Math.Min(width / art.Width, 200.0 / art.Height);
            var bounds = Place(art, new Size(art.Width * scale, art.Height * scale),
                building.Waterfront ? water : land, occupied);
            yield return new(building, bounds);
        }
    }

    private const int Cell = 4, Stride = 1280 / Cell;

    // Score painted silhouettes on a coarse grid. A transparent corner can accommodate
    // another roof. Equal scores retain scan order, independent of gameplay randomness.
    private static Rect Place(RgbaImage art, Size size, Rect district, bool[] occupied)
    {
        List<int> mask = [];
        for (int y = 0; y + Cell / 2 < size.Height; y += Cell)
        {
            int sy = (int)((y + Cell / 2) * art.Height / size.Height);
            for (int x = 0; x + Cell / 2 < size.Width; x += Cell)
            {
                int sx = (int)((x + Cell / 2) * art.Width / size.Width);
                if (art.Pixels[4 * (sy * art.Width + sx) + 3] >= 96)
                { mask.Add(y / Cell * Stride + x / Cell); }
            }
        }

        double best = double.PositiveInfinity;
        int origin = 0;
        for (double bottom = district.Top; bottom <= district.Bottom; bottom += 2 * Cell)
        {
            int row = (int)Math.Round((bottom - size.Height) / Cell);
            for (double center = district.Left; center <= district.Right; center += 3 * Cell)
            {
                int column = (int)Math.Round((center - size.Width / 2) / Cell);
                int start = row * Stride + column;
                double dx = (center - district.Center.X) / district.Width;
                double dy = (bottom - district.Center.Y + size.Height * .3) / district.Height;
                double score = (dx * dx + dy * dy * .35) * mask.Count;
                if (score >= best)
                { continue; }
                foreach (int offset in mask)
                {
                    if (occupied[start + offset])
                    {
                        score += 3;
                        if (score >= best)
                        { break; }
                    }
                }
                if (score < best)
                {
                    best = score;
                    origin = start;
                }
            }
        }
        foreach (int offset in mask)
        { occupied[origin + offset] = true; }
        return new Rect(new Point(origin % Stride * Cell, origin / Stride * Cell), size);
    }
}
