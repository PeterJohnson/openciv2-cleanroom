using OpenCiv2.Formats.Graphics;

namespace OpenCiv2.App;

public enum ArtworkMode { GameDefault, HD, Classic }
public enum ContentMode { GameDefault, OpenCiv2, Classic }
// Keep the original numeric values in profiles and captured game resources.
public sealed record ArtworkPreferences(
    ArtworkMode Mode = ArtworkMode.HD, string Installation = "",
    ContentMode Sound = ContentMode.OpenCiv2, ContentMode Articles = ContentMode.OpenCiv2,
    ContentMode Music = ContentMode.OpenCiv2, ContentMode Game = ContentMode.OpenCiv2)
{
    public bool RequiresInstallation() => Mode == ArtworkMode.Classic || Sound == ContentMode.Classic ||
        Articles == ContentMode.Classic || Music == ContentMode.Classic || Game == ContentMode.Classic;

    internal string NewWorldDirectory => Game == ContentMode.Classic ? Installation : "";
}

internal static class DesktopArtwork
{
    private static readonly string[] Families = ["TERRAIN1", "TERRAIN2", "CITIES", "UNITS", "ICONS", "PEOPLE"];

    internal static string Summary(MapArtSelection? art, bool hd, bool details = false)
    {
        var sources = art?.Sources.Select(x => x.Source).ToArray() ?? [];
        string fallback = hd ? "HD" : "Preview";
        var rows = Families.Select(name =>
        {
            string? winner = sources.LastOrDefault(x => x.StartsWith("scenario/" + name + ".", StringComparison.Ordinal)
                || x.StartsWith("installation/" + name + ".", StringComparison.Ordinal));
            return (Family: name, Layer: winner?.Split('/')[0] ?? fallback, File: winner?.Split('/')[1]);
        }).ToArray();
        int classic = rows.Count(row => row.Layer != fallback);
        string mode = classic == Families.Length ? "Classic" : classic == 0 ? fallback : "Mixed";
        var groups = rows.GroupBy(row => row.Layer).Select(g => string.Join(", ", g.Select(row => details ? row.File ?? row.Family : row.Family)) + " · " + g.Key);
        var extra = sources.Where(s => s.StartsWith("accepted/", StringComparison.Ordinal) || s == "map-art.json").ToArray();
        if (extra.Length > 0)
        { mode = "Mixed"; }
        string text = mode + " artwork — " + string.Join("  /  ", groups.Concat(extra));
        var pictures = sources.Where(s => s.StartsWith("picture/", StringComparison.Ordinal)).Select(s => s[8..]).ToArray();
        if (details && art is not null && classic < Families.Length)
        {
            text += "\nNo classic sheet selected · " + string.Join(", ", rows.Where(r => r.Layer == fallback).Select(r => r.Family))
                + $" ({fallback} fallback)";
        }
        if (details && art is not null)
        {
            text += "\nIllustrations · " + (pictures.Length == 0 ? hd ? "HD and built-in" : "Built-in" :
                string.Join(", ", pictures.GroupBy(s => s.Split('-')[0]).Select(g => $"{g.Key} × {g.Count()}")));
            foreach (var layer in sources.Where(s => s is "installation/EDITORPT.GIF" or "installation/TILES86.GIF"))
            { text += " · " + layer; }
        }
        if (art is null || art.Diagnostics.Count == 0)
        { return text; }
        return text + "\n" + (details ? string.Join("\n", art.Diagnostics) : art.Diagnostics[0] +
            (art.Diagnostics.Count > 1 ? $" (+{art.Diagnostics.Count - 1} more)" : ""));
    }
}
