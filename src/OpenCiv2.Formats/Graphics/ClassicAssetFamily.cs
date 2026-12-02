using OpenCiv2.Base;
namespace OpenCiv2.Formats.Graphics;

/// <summary>S04 §§9–11. Accepted live sprites in one original sheet family.
/// Immutable sprites can be shared by drafts; copying a family isolates later publication.
/// Import-all publishes sprites independently of a surrounding draft and does not write files.</summary>
public sealed class ClassicAssetFamily
{
    private readonly Dictionary<(ClassicAssetKind Kind, int Cell), ClassicIndexedSprite> sprites;
    private readonly ArtPoint[] markers;
    public string SheetName { get; }

    private ClassicAssetFamily(string sheetName,
        Dictionary<(ClassicAssetKind Kind, int Cell), ClassicIndexedSprite> sprites, ArtPoint[] markers)
    { SheetName = sheetName; this.sprites = sprites; this.markers = markers; }

    public static ClassicAssetFamily Load(ClassicAssetKind member, ClassicAssetSheet source)
    {
        ArgumentNullException.ThrowIfNull(source);
        string name = ClassicAssetLayout.SheetName(member);
        var sprites = new Dictionary<(ClassicAssetKind, int), ClassicIndexedSprite>();
        foreach (var kind in Enum.GetValues<ClassicAssetKind>())
        {
            if (ClassicAssetLayout.SheetName(kind) != name)
            { continue; }
            foreach (int cell in LiveCells(kind))
            { sprites.Add((kind, cell), source.Extract(kind, cell)); }
        }
        // S04's valid marker-row domain includes 63; it has no corresponding UNITS cell.
        var markers = name == "UNITS" ? new ArtPoint[64] : [];
        for (int i = 0; i < 63 && markers.Length != 0; i++)
        { markers[i] = source.UnitMarker(i); }
        return new(name, sprites, markers);
    }

    public ClassicAssetFamily Copy() => new(SheetName, new(sprites), markers.ToArray());

    internal IEnumerable<(ClassicAssetKind Kind, int Cell, ClassicIndexedSprite Sprite)> Entries =>
        sprites.OrderBy(p => p.Key.Kind).ThenBy(p => p.Key.Cell).Select(p => (p.Key.Kind, p.Key.Cell, p.Value));
    internal ReadOnlySpan<ArtPoint> Markers => markers;

    internal static ClassicAssetFamily Restore(string name,
        IReadOnlyList<(ClassicAssetKind Kind, int Cell, ClassicIndexedSprite Sprite)> entries, ReadOnlySpan<ArtPoint> markers)
    {
        var expected = Enum.GetValues<ClassicAssetKind>().Where(k => ClassicAssetLayout.SheetName(k) == name)
            .SelectMany(k => LiveCells(k).Select(cell => (k, cell))).ToHashSet();
        if (expected.Count == 0 || expected.Count != entries.Count || markers.Length != (name == "UNITS" ? 64 : 0))
        { throw new InvalidDataException("Invalid saved asset family shape"); }
        var sprites = new Dictionary<(ClassicAssetKind, int), ClassicIndexedSprite>();
        foreach (var entry in entries)
        {
            if (entry.Sprite is null || !expected.Remove((entry.Kind, entry.Cell)))
            { throw new InvalidDataException("Duplicate or invalid saved asset selection"); }
            sprites.Add((entry.Kind, entry.Cell), entry.Sprite);
        }
        foreach (var point in markers)
        {
            if (point.X is < 0 or >= 64 || point.Y is < 0 or >= 48)
            { throw new InvalidDataException("Invalid saved asset marker"); }
        }
        return new(name, sprites, markers.ToArray());
    }

    public ClassicIndexedSprite Sprite(ClassicAssetKind kind, int cell)
        => sprites.TryGetValue((kind, cell), out var sprite) ? sprite
            : throw new ArgumentOutOfRangeException(nameof(cell), "Selection has no live sprite in this family");

    /// <summary>Publishes an already accepted sprite. Closing an outer rule draft does not undo it.</summary>
    public void Replace(ClassicAssetKind kind, int cell, ClassicIndexedSprite sprite)
    {
        ArgumentNullException.ThrowIfNull(sprite);
        _ = Sprite(kind, cell);
        sprites[(kind, cell)] = sprite;
    }

    public int ImportAll(ClassicAssetKind kind, ClassicAssetSheet source)
    {
        ArgumentNullException.ThrowIfNull(source);
        RequireMember(kind);
        // X01 permits prepared imports: no released sprites or partial allocation failures escape.
        var prepared = ClassicAssetLayout.BulkCells(kind).Select(cell => (Cell: cell, Sprite: source.Extract(kind, cell))).ToArray();
        foreach (var item in prepared)
        { sprites[(kind, item.Cell)] = item.Sprite; }
        return prepared.Length;
    }

    public ArtPoint UnitMarker(int row)
    {
        if (row < 0 || row >= markers.Length)
        { throw new ArgumentOutOfRangeException(nameof(row)); }
        return markers[row];
    }

    public void ReplaceUnitMarker(int row, ArtPoint marker)
    {
        _ = UnitMarker(row);
        if (marker.X is < 0 or >= 64 || marker.Y is < 0 or >= 48)
        { throw new ArgumentOutOfRangeException(nameof(marker)); }
        markers[row] = marker;
    }

    /// <summary>S04 §11. Composes the writer selected by the accepted child operation.
    /// Technology and building writers preserve each other's ICONS regions. The source sheet,
    /// its palette and this family are never mutated; live sprites retain their own dimensions.</summary>
    public ClassicAssetSheet Compose(ClassicAssetKind selected, ClassicAssetSheet source,
        ClassicIndexedSprite? unitBackdrop = null, ClassicIndexedSprite? tileBackdrop = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        RequireMember(selected);
        if (SheetName is "CITIES" or "UNITS")
        { ArgumentNullException.ThrowIfNull(unitBackdrop); }
        if (SheetName is "TERRAIN1" or "TERRAIN2")
        { ArgumentNullException.ThrowIfNull(tileBackdrop); }
        var sheet = source.Copy();
        if (SheetName == "UNITS")
        {
            for (int i = 0; i < 63; i++)
            {
                Paint(ClassicAssetKind.Unit, i, unitBackdrop);
                sheet.PaintUnitMarker(i, markers[i].X, markers[i].Y);
            }
        }
        else if (selected == ClassicAssetKind.Technology)
        {
            for (int epoch = 0; epoch < 4; epoch++)
            { for (int category = 0; category < 5; category++) { Paint(selected, category * 4 + epoch); } }
        }
        else if (SheetName == "ICONS")
        {
            PaintAll(ClassicAssetKind.Building);
            Paint(ClassicAssetKind.Cursor, 0);
            PaintAll(ClassicAssetKind.Explosion);
        }
        else if (SheetName == "CITIES")
        {
            for (int cell = 0; cell < 24; cell++)
            { Paint(ClassicAssetKind.City, cell, unitBackdrop); Paint(ClassicAssetKind.City, cell + 24, unitBackdrop); }
            PaintAll(ClassicAssetKind.Flag);
            PaintAll(ClassicAssetKind.CityMiscellaneous, unitBackdrop);
        }
        else if (SheetName == "TERRAIN1")
        {
            PaintAll(ClassicAssetKind.Terrain, tileBackdrop);
            PaintAll(ClassicAssetKind.TerrainMiscellaneous, tileBackdrop);
        }
        else
        {
            PaintAll(ClassicAssetKind.TerrainOverlay, tileBackdrop);
            PaintAll(ClassicAssetKind.Coast);
        }
        return sheet;

        void Paint(ClassicAssetKind kind, int cell, ClassicIndexedSprite? backdrop = null)
            => sheet.Paint(kind, cell, Sprite(kind, cell), backdrop);
        void PaintAll(ClassicAssetKind kind, ClassicIndexedSprite? backdrop = null)
        { foreach (int cell in LiveCells(kind)) { Paint(kind, cell, backdrop); } }
    }

    private void RequireMember(ClassicAssetKind kind)
    {
        if (ClassicAssetLayout.SheetName(kind) != SheetName)
        { throw new ArgumentException("Asset selection belongs to a different source sheet", nameof(kind)); }
    }
    private static IEnumerable<int> LiveCells(ClassicAssetKind kind)
        => kind == ClassicAssetKind.Cursor ? [0] : ClassicAssetLayout.BulkCells(kind);
}
