using OpenCiv2.Base;

namespace OpenCiv2.Formats.Graphics;

public sealed partial class MapArtSelection
{
    /// <summary>S04 accepted map-facing families. Always rebase on the original P03
    /// selection: removing a family restores its initial images and annotations.</summary>
    public static MapArtSelection? ApplyAccepted(MapArtSelection? baseline, ClassicAssetArchive archive)
    {
        var selected = ApplyAcceptedUnits(baseline, archive);
        selected = ApplyAcceptedTerrain(selected, archive);
        selected = ApplyAcceptedMapIcons(selected, archive);
        if (archive.Family("CITIES") is not { } snapshot)
        { return selected; }
        var images = selected is null ? new Dictionary<string, MapImageOverride>(StringComparer.Ordinal) : new(selected.images);
        var colors = selected is null ? new Dictionary<int, FactionColors>() : new(selected.colors);
        var sources = selected is null ? new List<MapArtReceipt>() : selected.Sources.ToList();
        var diagnostics = selected is null ? new List<string>() : selected.Diagnostics.ToList();
        var family = snapshot.Saved;
        var catalog = MapArtCatalog.Stock;
        for (int style = 0; style < 6; ++style)
        {
            for (int size = 0; size < 4; ++size)
            {
                for (int wall = 0; wall < 2; ++wall)
                {
                    string key = catalog.Cities[style * 8 + size * 2 + wall].Body;
                    var previous = selected?.Image(key);
                    // Import-all retains live marker offsets. The accepted sprite archive
                    // conveys no city-anchor or civilization-color mutation.
                    images[key] = new(AcceptedPixels(snapshot, family.Sprite(ClassicAssetKind.City, style * 4 + size + wall * 24)),
                        previous?.Marker, previous?.Flag);
                }
            }
        }
        string[] miscellaneous = ["fortified", "fortress", "airbase"];
        for (int i = 0; i < miscellaneous.Length; ++i)
        { images[catalog.Improvements[miscellaneous[i]]] = new(AcceptedPixels(snapshot, family.Sprite(ClassicAssetKind.CityMiscellaneous, i))); }
        for (int role = 0; role < catalog.Factions.Count; ++role)
        {
            var faction = catalog.Factions[role];
            images[faction.BrightFlag] = new(AcceptedPixels(snapshot, family.Sprite(ClassicAssetKind.Flag, role * 2)));
            images[faction.DarkFlag] = new(AcceptedPixels(snapshot, family.Sprite(ClassicAssetKind.Flag, role * 2 + 1)));
            var tint = selected?.ShieldColors(role, faction.Rgb) ?? (faction.Rgb, faction.Rgb);
            images[faction.OccupiedAirbase] = new(AcceptedPixels(snapshot, family.Sprite(ClassicAssetKind.CityMiscellaneous, 3), tint.Item1, tint.Item2));
        }
        sources.Add(new("accepted/CITIES", archive.Identity));
        return new(images, colors, sources, diagnostics);
    }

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
            images[catalog.Units[i].Body] = new(AcceptedPixels(snapshot, sprite), family.UnitMarker(i));
        }
        sources.Add(new("accepted/UNITS", archive.Identity));
        return new(images, colors, sources, diagnostics);
    }

    private static RgbaImage AcceptedPixels(ClassicAssetSnapshot snapshot, ClassicIndexedSprite sprite, uint? primary = null, uint? secondary = null)
    {
        var rgba = new byte[checked(sprite.Width * sprite.Height * 4)];
        for (int y = 0; y < sprite.Height; y++)
        {
            for (int x = 0; x < sprite.Width; x++)
            {
                byte index = sprite.Pixel(x, y);
                if (index == sprite.Key)
                { continue; }
                uint rgb = index == 6 && primary.HasValue ? primary.Value : index == 5 && secondary.HasValue ? secondary.Value : snapshot.Palette[index];
                int offset = (y * sprite.Width + x) * 4;
                rgba[offset] = (byte)(rgb >> 16);
                rgba[offset + 1] = (byte)((rgb >> 8) & 255);
                rgba[offset + 2] = (byte)(rgb & 255);
                rgba[offset + 3] = 255;
            }
        }
        return new(sprite.Width, sprite.Height, rgba);
    }
}
