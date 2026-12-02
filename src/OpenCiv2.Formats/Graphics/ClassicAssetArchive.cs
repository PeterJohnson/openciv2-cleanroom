using OpenCiv2.Base;

namespace OpenCiv2.Formats.Graphics;

/// <summary>Owned accepted family state, including its source palette and editor backdrops.
/// A BMP is not a lossless continuation: it can clip large sprites and omits marker row63.</summary>
public sealed class ClassicAssetSnapshot
{
    private readonly ClassicAssetFamily family;
    public string SheetName => family.SheetName;
    public OwnedList<uint> Palette { get; }
    public ClassicIndexedSprite? UnitBackdrop { get; }
    public ClassicIndexedSprite? TileBackdrop { get; }
    internal ClassicAssetFamily Saved => family;
    internal long PixelCount { get; }

    public ClassicAssetSnapshot(ClassicAssetFamily family, ReadOnlySpan<uint> palette,
        ClassicIndexedSprite? unitBackdrop = null, ClassicIndexedSprite? tileBackdrop = null)
    {
        ArgumentNullException.ThrowIfNull(family);
        if (palette.Length != 256 || palette.ContainsAnyExceptInRange(0u, 0xffffffu))
        { throw new ArgumentException("Expected 256 RGB palette entries", nameof(palette)); }
        long count = family.Entries.Sum(e => (long)e.Sprite.Width * e.Sprite.Height)
            + (unitBackdrop is null ? 0 : (long)unitBackdrop.Width * unitBackdrop.Height)
            + (tileBackdrop is null ? 0 : (long)tileBackdrop.Width * tileBackdrop.Height);
        if (count > ClassicAssetArchive.MaximumPixels)
        { throw new InvalidDataException("Saved asset pixel budget exceeded"); }
        this.family = family.Copy();
        Palette = new(palette.ToArray());
        UnitBackdrop = unitBackdrop;
        TileBackdrop = tileBackdrop;
        PixelCount = count;
    }
    public ClassicAssetFamily OpenFamily() => family.Copy();
}

/// <summary>Immutable continuation/replay input for accepted asset edits. It conveys no file
/// authority and does not include a pending pixel draft. Empty archives retain legacy envelopes.</summary>
public sealed class ClassicAssetArchive
{
    public const int MaximumPixels = 8 * 1024 * 1024;
    public static ClassicAssetArchive Empty { get; } = new([]);
    public OwnedList<ClassicAssetSnapshot> Families { get; }
    private readonly Lazy<string> identity;
    public string Identity => identity.Value;

    public ClassicAssetArchive(IEnumerable<ClassicAssetSnapshot> families)
    {
        ArgumentNullException.ThrowIfNull(families);
        var values = families.Take(6).ToArray();
        if (values.Length > 5 || values.Any(f => f is null)
            || values.Select(f => f.SheetName).Distinct(StringComparer.Ordinal).Count() != values.Length
            || values.Sum(f => f.PixelCount) > MaximumPixels)
        { throw new InvalidDataException("Invalid or oversized asset archive"); }
        Families = new(values.OrderBy(f => f.SheetName, StringComparer.Ordinal));
        identity = new(() => ContentIdentity.Sha256(ClassicAssetArchiveCodec.Encode(this)));
    }
    public ClassicAssetSnapshot? Family(string sheetName) => Families.FirstOrDefault(f => f.SheetName == sheetName);
    public ClassicAssetArchive With(ClassicAssetSnapshot family)
    {
        ArgumentNullException.ThrowIfNull(family);
        return new(Families.Where(f => f.SheetName != family.SheetName).Append(family));
    }
}
