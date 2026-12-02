namespace OpenCiv2.Formats.Graphics;

/// <summary>S04 §9: semantic selections in the original source sheets.</summary>
public enum ClassicAssetKind
{
    Technology, City, CityMiscellaneous, Flag, Building, Cursor, Explosion,
    Terrain, TerrainOverlay, Coast, TerrainMiscellaneous, Unit
}

public readonly record struct ClassicAssetRectangle(int X, int Y, int Width, int Height);

/// <summary>S04 §§9, 11. Source-file geometry; these are not screen coordinates.</summary>
public static class ClassicAssetLayout
{
    public static int Count(ClassicAssetKind kind) => kind switch
    {
        ClassicAssetKind.Technology => 20,
        ClassicAssetKind.City => 48,
        ClassicAssetKind.CityMiscellaneous => 4,
        ClassicAssetKind.Flag => 18,
        ClassicAssetKind.Building => 66,
        ClassicAssetKind.Cursor => 1,
        ClassicAssetKind.Explosion => 8,
        ClassicAssetKind.Terrain => 44,
        ClassicAssetKind.TerrainOverlay => 68,
        ClassicAssetKind.Coast => 32,
        ClassicAssetKind.TerrainMiscellaneous => 24,
        ClassicAssetKind.Unit => 63,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static string SheetName(ClassicAssetKind kind) => kind switch
    {
        ClassicAssetKind.Technology or ClassicAssetKind.Building or ClassicAssetKind.Cursor or ClassicAssetKind.Explosion => "ICONS",
        ClassicAssetKind.City or ClassicAssetKind.CityMiscellaneous or ClassicAssetKind.Flag => "CITIES",
        ClassicAssetKind.Terrain or ClassicAssetKind.TerrainMiscellaneous => "TERRAIN1",
        ClassicAssetKind.TerrainOverlay or ClassicAssetKind.Coast => "TERRAIN2",
        ClassicAssetKind.Unit => "UNITS",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    public static ClassicAssetRectangle Cell(ClassicAssetKind kind, int cell)
    {
        if (cell < 0 || cell >= Count(kind))
        { throw new ArgumentOutOfRangeException(nameof(cell)); }
        int n = cell;
        return kind switch
        {
            ClassicAssetKind.Technology => new(343 + 37 * (n / 4), 211 + 21 * (n % 4), 36, 20),
            ClassicAssetKind.City => new((n < 24 ? 1 : 334) + 65 * (n % 4), 39 + 49 * (n % 24 / 4), 64, 48),
            ClassicAssetKind.CityMiscellaneous => new(143 + 65 * n, 423, 64, 48),
            ClassicAssetKind.Flag => new(1 + 15 * (n / 2 % 9), 425 + 23 * (n % 2), 14, 22),
            ClassicAssetKind.Building when n < 38 => new(343 + 37 * (n % 8), 1 + 21 * (n / 8), 36, 20),
            ClassicAssetKind.Building => new(343 + 37 * ((n - 38) % 7), 106 + 21 * ((n - 38) / 7), 36, 20),
            ClassicAssetKind.Cursor => new(199, 256, 64, 32),
            ClassicAssetKind.Explosion => new(1 + 33 * n, 356, 32, 32),
            ClassicAssetKind.Terrain => new(1 + 65 * (n / 11), 1 + 33 * (n % 11), 64, 32),
            ClassicAssetKind.TerrainOverlay when n < 64 => new(1 + 65 * (n % 8), 67 + 66 * (n / 16) + (n % 16 >= 8 ? 33 : 0), 64, 32),
            ClassicAssetKind.TerrainOverlay => new(1 + 65 * (n - 64), 331, 64, 32),
            ClassicAssetKind.Coast => new(1 + 66 * (n / 4) + (n % 4 == 1 ? 33 : 0),
                429 + ((n % 4) switch { 0 => 0, 2 => 17, _ => 34 }), 32, 16),
            ClassicAssetKind.TerrainMiscellaneous when n < 6 => new(456, 100 + 33 * n, 64, 32),
            ClassicAssetKind.TerrainMiscellaneous => new(1 + 65 * ((n - 6) % 9), 364 + 33 * ((n - 6) / 9), 64, 32),
            ClassicAssetKind.Unit => new(1 + 65 * (n % 9), 1 + 49 * (n / 9), 64, 48),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }

    /// <summary>The picker offers more cells than the live family consumes.</summary>
    public static IEnumerable<int> BulkCells(ClassicAssetKind kind)
    {
        int count = Count(kind);
        if (kind == ClassicAssetKind.Cursor)
        { yield break; }
        if (kind == ClassicAssetKind.Flag)
        { count = 16; }
        if (kind == ClassicAssetKind.Terrain)
        {
            for (int i = 0; i < 11; i++)
            { yield return i; yield return i + 22; yield return i + 33; }
        }
        else if (kind == ClassicAssetKind.TerrainOverlay)
        {
            for (int i = 0; i < 16; i++)
            { yield return i; yield return i + 16; yield return i + 32; yield return i + 48; }
            for (int i = 64; i < 68; i++)
            { yield return i; }
        }
        else if (kind == ClassicAssetKind.TerrainMiscellaneous)
        {
            for (int i = 0; i < 6; i++)
            { yield return i; }
            for (int i = 0; i < 9; i++)
            { yield return i + 6; yield return i + 15; }
        }
        else
        {
            for (int i = 0; i < count; i++)
            { yield return i; }
        }
    }
}
