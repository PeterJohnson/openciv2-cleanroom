using OpenCiv2.Base;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO.Native;

namespace OpenCiv2.Platform.Native;

/// <summary>The winning P03 files and observed failures, independent of later editor changes.</summary>
public sealed class ClassicArtwork
{
    internal sealed record Sheet(string Source, OwnedList<byte> Bytes);
    internal OwnedList<Sheet> Sheets { get; }
    internal OwnedList<string> Rejected { get; }
    internal OwnedList<DesktopPicture> Pictures { get; }
    public MapArtSelection Selection { get; }

    private ClassicArtwork(Func<string, Stream?>? scenario, Func<string, Stream?>? installation, OwnedList<DesktopPicture>? pictures = null)
    {
        List<Sheet> sheets = [];
        List<string> rejected = [];
        Selection = MapArtSelection.Load(null, scenario, installation,
            (source, bytes) =>
            {
                if (bytes is null)
                { rejected.Add(source); }
                else
                { sheets.Add(new(source, new(bytes))); }
            });
        Pictures = pictures ?? (installation is null ? new([]) : MapArtSelection.ReadPictures(installation));
        Selection = Selection.WithPictures(Pictures);
        Sheets = new(sheets);
        Rejected = new(rejected);
    }

    public static ClassicArtwork Capture(string? scenario, string? installation)
    {
        return new(Mount(scenario), Mount(installation));

        static Func<string, Stream?>? Mount(string? root)
        {
            if (string.IsNullOrEmpty(root))
            { return null; }
            ContentDirectory? directory = null;
            return leaf => (directory ??= new ContentDirectory(root)).OpenClassicLeaf(leaf);
        }
    }

    // Only winning logical P03 files are exposed, never a local path or a live lookup.
    public byte[]? EditorInput(string leaf) =>
        Sheets.FirstOrDefault(s => s.Source.AsSpan(s.Source.IndexOf('/') + 1).SequenceEqual(leaf))?.Bytes.ToArray();

    public ClassicAssetSheet EditorSheet(string family)
    {
        var bytes = EditorInput(family + ".BMP") ?? EditorInput(family + ".GIF")
            ?? throw new InvalidDataException("No captured " + family + " artwork");
        return ClassicAssetSheet.FromArtwork(bytes);
    }

    internal static ClassicArtwork Restore(Sheet[] sheets, string[] rejected, OwnedList<DesktopPicture> pictures)
    {
        int index = 0, failure = 0;
        var result = new ClassicArtwork(name => Open("scenario/" + name), name => Open("installation/" + name), pictures);
        if (index != sheets.Length || failure != rejected.Length || result.Sheets.Count != sheets.Length ||
            result.Rejected.Count != rejected.Length)
        { throw new InvalidDataException("Invalid classic artwork selection"); }
        return result;

        Stream? Open(string source)
        {
            if (failure < rejected.Length && rejected[failure] == source)
            {
                failure++;
                throw new InvalidDataException("Rejected during original artwork lookup");
            }
            if (index < sheets.Length && sheets[index].Source == source)
            { return new MemoryStream(sheets[index++].Bytes.ToArray(), writable: false); }
            return null;
        }
    }
}
