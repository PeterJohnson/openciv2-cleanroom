using OpenCiv2.Base;

namespace OpenCiv2.Formats.Graphics;

/// <summary>S04 §9. Translate meaningful editor choices into source-file targets.
/// Reject invalid replies; never clamp a cancelled/invalid chooser to another asset.</summary>
public static class ClassicAssetRouting
{
    public static ClassicAssetTarget Technology(int category, int epoch)
    {
        Range(category, 5);
        Range(epoch, 4);
        return new(ClassicAssetKind.Technology, category * 4 + epoch);
    }
    public static ClassicAssetTarget Unit(int row)
    { Range(row, 63); return new(ClassicAssetKind.Unit, row); }
    public static ClassicAssetTarget Improvement(int row)
    { if (row is < 1 or > 66) { throw new ArgumentOutOfRangeException(nameof(row)); } return new(ClassicAssetKind.Building, row - 1); }
    public static ClassicAssetTarget ImprovementMiscellaneous(int choice)
    {
        Range(choice, 9);
        return choice == 0 ? new(ClassicAssetKind.Cursor, 0) : new(ClassicAssetKind.Explosion, choice - 1);
    }
    public static ClassicAssetTarget City(int style, int size, int variant)
    {
        Range(style, 6);
        Range(size, 4);
        Range(variant, 2);
        return new(ClassicAssetKind.City, variant * 24 + style * 4 + size);
    }
    public static ClassicAssetTarget CityMiscellaneous(int choice)
    {
        Range(choice, 20);
        return choice switch
        {
            0 => new(ClassicAssetKind.CityMiscellaneous, 0),
            1 => new(ClassicAssetKind.CityMiscellaneous, 2),
            <= 9 => new(ClassicAssetKind.Flag, 2 * (choice - 2)),
            10 => new(ClassicAssetKind.CityMiscellaneous, 1),
            11 => new(ClassicAssetKind.CityMiscellaneous, 3),
            _ => new(ClassicAssetKind.Flag, 2 * (choice - 12) + 1)
        };
    }
    public static ClassicAssetTarget Terrain(int row, int choice = 0)
    {
        Range(row, 33);
        // Only base Forest/Hills/Mountains rows have connected-overlay choices.
        Range(choice, row is 3 or 4 or 5 ? 17 : 1);
        if (choice != 0)
        {
            // P03 §5 and S04 §11 disagree on the Hills/Mountains banks. Do not turn
            // that unresolved contract into a target for live edits.
            if (row != 3)
            { throw new NotSupportedException("Hills/Mountains editor banks require contract resolution"); }
            return new(ClassicAssetKind.TerrainOverlay, 16 + choice - 1);
        }
        // The sheet's unused second column does not represent a terrain-rule variant.
        return new(ClassicAssetKind.Terrain, row < 11 ? row : row + 11);
    }
    public static ClassicAssetTarget River(int choice)
    { Range(choice, 20); return new(ClassicAssetKind.TerrainOverlay, choice < 16 ? choice : choice + 48); }
    public static ClassicAssetTarget Coast(int choice)
    { Range(choice, 32); return new(ClassicAssetKind.Coast, choice); }
    public static ClassicAssetTarget TerrainMiscellaneous(int choice)
    {
        Range(choice, 24);
        return new(ClassicAssetKind.TerrainMiscellaneous, choice switch
        { < 3 => choice, < 12 => choice + 3, < 15 => choice - 9, _ => choice });
    }
    private static void Range(int value, int count)
    { if (value < 0 || value >= count) { throw new ArgumentOutOfRangeException(nameof(value)); } }
}
