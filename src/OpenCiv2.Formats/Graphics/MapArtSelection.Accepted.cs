using OpenCiv2.Base;

namespace OpenCiv2.Formats.Graphics;

public sealed partial class MapArtSelection
{
    /// <summary>S04 accepted UNITS sprites over the selected P03 art. Always supply the
    /// original selection as the baseline so removing an archive restores that selection.
    /// This conversion consumes only owned pixels; other sheet families retain baseline art.</summary>
    public static MapArtSelection? ApplyAcceptedUnits(MapArtSelection? baseline, ClassicAssetArchive archive)
    {
        ArgumentNullException.ThrowIfNull(archive);
        if (archive.Family("UNITS") is not { } snapshot)
        { return baseline; }
        var images = baseline is null ? new Dictionary<string, MapImageOverride>(StringComparer.Ordinal) : new(baseline.images);
        var colors = baseline is null ? new Dictionary<int, FactionColors>() : new(baseline.colors);
        var sources = baseline is null ? new List<MapArtReceipt>() : baseline.Sources.ToList();
        var diagnostics = baseline is null ? new List<string>() : baseline.Diagnostics.ToList();
        var family = snapshot.Saved;
        var catalog = MapArtCatalog.Stock;
        for (int i = 0; i < catalog.Units.Count; i++)
        {
            var sprite = family.Sprite(ClassicAssetKind.Unit, i);
            var rgba = new byte[checked(sprite.Width * sprite.Height * 4)];
            for (int y = 0; y < sprite.Height; y++)
            {
                for (int x = 0; x < sprite.Width; x++)
                {
                    byte index = sprite.Pixel(x, y);
                    if (index == sprite.Key)
                    { continue; }
                    uint rgb = snapshot.Palette[index];
                    int offset = (y * sprite.Width + x) * 4;
                    rgba[offset] = (byte)(rgb >> 16);
                    rgba[offset + 1] = (byte)((rgb >> 8) & 255);
                    rgba[offset + 2] = (byte)(rgb & 255);
                    rgba[offset + 3] = 255;
                }
            }
            images[catalog.Units[i].Body] = new(new(sprite.Width, sprite.Height, rgba), family.UnitMarker(i));
        }
        sources.Add(new("accepted/UNITS", archive.Identity));
        return new(images, colors, sources, diagnostics);
    }
}
