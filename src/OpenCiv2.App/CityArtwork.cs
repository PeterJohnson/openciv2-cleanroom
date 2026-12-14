using Avalonia.Controls;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

internal static class CityArtwork
{
    // P06 improvements 1–34 (walls are separate layers) and wonders 39–66.
    private static readonly string[] buildings = [
        "palace","barracks","granary","temple","marketplace","library","courthouse","","aqueduct","bank",
        "cathedral","university","mass-transit","colosseum","factory","manufacturing-plant","sdi-defense",
        "recycling-center","power-plant","hydro-plant","nuclear-plant","stock-exchange","sewer-system",
        "supermarket","superhighways","research-lab","sam-battery","coastal-fortress","solar-plant","harbor",
        "offshore-platform","airport","police-station","port-facility"
    ];
    private static readonly string[] wonders = [
        "pyramids","hanging-gardens","colossus","lighthouse","great-library","oracle","great-wall",
        "war-academy","crusade","embassy","chapel","copernicus-observatory","expedition","theatre",
        "leonardo-workshop","bach-cathedral","newton-college","trading-company","darwin-voyage","liberty",
        "eiffel-tower","womens-suffrage","hoover-dam","manhattan-project","united-nations","apollo-program",
        "seti-program","cure-for-cancer"
    ];

    internal static string? FacilityKey(int item) => item switch
    {
        >= 1 and <= 34 when item != 8 => "city/buildings." + buildings[item - 1],
        >= 39 and <= 66 => "city/wonders." + wonders[item - 39],
        _ => null
    };

    internal static IllustratedScene Compose(CityManagementReport report, RuleIconSource icons, CityDisplayDetails? details)
    {
        var scene = new IllustratedScene { Width = 1280, Height = 480, ClipToBounds = true };
        var site = details?.Site ?? CitySite.Inland;
        string wall = site switch { CitySite.Coast => "coastal", CitySite.River => "river", _ => "inland" };
        int background = 340 + 5 * (int)site + (details?.PanoramaVariant ?? 0);
        scene.Place(icons.Artwork($"resource/cv.dll/gifs/{background}")!, report.Name, new(0, 0, 1280, 480));
        var walls = report.Facilities.FirstOrDefault(f => f.Item == 8);
        void Wall(string side)
        {
            if (walls is not null)
            { scene.Place(icons.Artwork($"city/wall-{wall}-{side}")!, walls.Name, new(0, 0, 1280, 480)); }
        }
        Wall("rear");

        // Populate the center first. Sort the occupied lots back to front without touching either RNG.
        bool Waterfront(int item) => site == CitySite.Coast && item is 28 or 30 or 31 or 34;
        var facilities = report.Facilities.Where(f => FacilityKey(f.Item) is not null && !Waterfront(f.Item)).ToArray();
        int center = site switch { CitySite.Coast => 600, CitySite.River => 695, _ => 640 };
        int count = Math.Min(65, facilities.Length + Math.Clamp(2 * report.Size, 3, 32));
        var lots = (from row in Enumerable.Range(-2, 5)
                    from column in Enumerable.Range(-6, 13)
                    orderby column * column + 3 * row * row, row, column
                    select (row, column)).Take(count).Select((lot, i) => (lot, i));
        foreach (var ((row, column), i) in lots.OrderBy(entry => entry.lot.row))
        {
            var facility = i < facilities.Length ? facilities[i] : null;
            var key = facility is null ? $"city/house-{(i + report.City.Slot.Value) % 4}" : FacilityKey(facility.Item)!;
            var art = icons.Artwork(key)!;
            double width = facility is null ? 67 : 84;
            double height = Math.Min(136, width * art.Height / art.Width);
            double x = center + column * 62 + (row % 2) * 16;
            double bottom = 298 + row * 43 + (column % 2) * 6;
            string name = facility?.Name ?? "Housing";
            var layer = scene.Place(art, name, new(x - width / 2, bottom - height, width, height));
            if (facility is not null)
            { ToolTip.SetTip(layer, name); }
        }
        foreach (var facility in report.Facilities.Where(f => Waterfront(f.Item)))
        {
            var (x, bottom) = facility.Item switch
            {
                28 => (1024, 230),
                30 => (1056, 307),
                31 => (1180, 340),
                _ => (1025, 398)
            };
            var art = icons.Artwork(FacilityKey(facility.Item)!)!;
            double height = 112.0 * art.Height / art.Width;
            ToolTip.SetTip(scene.Place(art, facility.Name, new(x - 56, bottom - height, 112, height)), facility.Name);
        }
        Wall("front");
        if (walls is not null && icons.Artwork("city/city-panorama.gate") is { } gate)
        {
            int entrance = site switch { CitySite.Coast => 614, CitySite.River => 666, _ => 640 };
            scene.Place(gate, walls.Name, new(entrance - 59, 380, 118, 64));
        }
        return scene;
    }
}
