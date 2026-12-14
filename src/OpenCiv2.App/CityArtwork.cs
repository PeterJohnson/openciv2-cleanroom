using Avalonia;
using Avalonia.Controls;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.App;

internal static class CityArtwork
{
    // P06 item numbers, keys and relative widths in houses. See docs/content/asset-format.md.
    private static readonly Dictionary<int, (string Key, double Width)> buildings = new()
    {
        [1] = ("city/buildings.palace", 2.6),
        [2] = ("city/buildings.barracks", 2.6),
        [3] = ("city/buildings.granary", 1.8),
        [4] = ("city/buildings.temple", 2.4),
        [5] = ("city/buildings.marketplace", 2.5),
        [6] = ("city/buildings.library", 2.5),
        [7] = ("city/buildings.courthouse", 2.4),
        [9] = ("city/buildings.aqueduct", 5.0),
        [10] = ("city/buildings.bank", 2.5),
        [11] = ("city/buildings.cathedral", 3.8),
        [12] = ("city/buildings.university", 3.4),
        [13] = ("city/buildings.mass-transit", 3.8),
        [14] = ("city/buildings.colosseum", 4.7),
        [15] = ("city/buildings.factory", 3.8),
        [16] = ("city/buildings.manufacturing-plant", 4.1),
        [17] = ("city/buildings.sdi-defense", 2.2),
        [18] = ("city/buildings.recycling-center", 3.2),
        [19] = ("city/buildings.power-plant", 3.8),
        [20] = ("city/buildings.hydro-plant", 4.3),
        [21] = ("city/buildings.nuclear-plant", 4.0),
        [22] = ("city/buildings.stock-exchange", 3.0),
        [23] = ("city/buildings.sewer-system", 3.2),
        [24] = ("city/buildings.supermarket", 2.8),
        [25] = ("city/buildings.superhighways", 5.5),
        [26] = ("city/buildings.research-lab", 3.0),
        [27] = ("city/buildings.sam-battery", 2.5),
        [28] = ("city/buildings.coastal-fortress", 3.0),
        [29] = ("city/buildings.solar-plant", 4.4),
        [30] = ("city/buildings.harbor", 4.0),
        [31] = ("city/buildings.offshore-platform", 3.0),
        [32] = ("city/buildings.airport", 6.0),
        [33] = ("city/buildings.police-station", 2.3),
        [34] = ("city/buildings.port-facility", 4.2),
        [39] = ("city/wonders.pyramids", 6.2),
        [40] = ("city/wonders.hanging-gardens", 4.8),
        [41] = ("city/wonders.colossus", 2.5),
        [42] = ("city/wonders.lighthouse", 2.0),
        [43] = ("city/wonders.great-library", 4.0),
        [44] = ("city/wonders.oracle", 4.3),
        [45] = ("city/wonders.great-wall", 6.5),
        [46] = ("city/wonders.war-academy", 4.0),
        [47] = ("city/wonders.crusade", 3.6),
        [48] = ("city/wonders.embassy", 3.5),
        [49] = ("city/wonders.chapel", 4.4),
        [50] = ("city/wonders.copernicus-observatory", 3.0),
        [51] = ("city/wonders.expedition", 4.0),
        [52] = ("city/wonders.theatre", 4.4),
        [53] = ("city/wonders.leonardo-workshop", 3.5),
        [54] = ("city/wonders.bach-cathedral", 4.3),
        [55] = ("city/wonders.newton-college", 3.8),
        [56] = ("city/wonders.trading-company", 4.2),
        [57] = ("city/wonders.darwin-voyage", 3.6),
        [58] = ("city/wonders.liberty", 2.3),
        [59] = ("city/wonders.eiffel-tower", 2.6),
        [60] = ("city/wonders.womens-suffrage", 3.6),
        [61] = ("city/wonders.hoover-dam", 6.0),
        [62] = ("city/wonders.manhattan-project", 4.7),
        [63] = ("city/wonders.united-nations", 4.0),
        [64] = ("city/wonders.apollo-program", 4.0),
        [65] = ("city/wonders.seti-program", 4.2),
        [66] = ("city/wonders.cure-for-cancer", 3.7),
    };

    internal static string? FacilityKey(int item) => buildings.GetValueOrDefault(item).Key;

    private readonly record struct Building(RgbaImage Image, string Name, double Units, int Priority, bool Waterfront);
    private readonly record struct Lot(Building Building, Rect Bounds);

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
            if (walls is not null)
            { scene.Place(icons.Artwork($"city/wall-{wall}-{side}")!, walls.Name, new(0, 0, 1280, 480)); }
        }
        Wall("rear");

        List<Building> town = [];
        foreach (var facility in report.Facilities)
        {
            if (!buildings.TryGetValue(facility.Item, out var entry))
            { continue; }
            bool coast = site == CitySite.Coast && facility.Item is 28 or 30 or 31 or 34 or 42;
            town.Add(new(icons.Artwork(entry.Key)!, facility.Name, entry.Width, facility.Item >= 39 ? 3 : 2, coast));
        }
        for (int i = 0; i < Math.Clamp(report.Size * 2, 3, 32); ++i)
        {
            int house = (i + report.City.Slot.Value) % 4;
            town.Add(new(icons.Artwork($"city/house-{house}")!, "Housing", i % 3 == 0 ? 1.25 : 1, 1, false));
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
