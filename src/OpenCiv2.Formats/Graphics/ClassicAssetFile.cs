using OpenCiv2.Base;
using OpenCiv2.IO;

namespace OpenCiv2.Formats.Graphics;

public sealed record ClassicAssetSource(string Path, ClassicAssetSheet Sheet, OwnedList<string> Diagnostics);

/// <summary>Owned complete output, prepared before native replacement. No backup or GIF is written.</summary>
public sealed class ClassicAssetWrite
{
    public string Source { get; }
    public string Destination { get; }
    public OwnedList<string> Diagnostics { get; }
    public OwnedList<byte> Bytes { get; }
    internal ClassicAssetWrite(ClassicAssetSource source, string destination, byte[] bytes)
    { Source = source.Path; Destination = destination; Diagnostics = source.Diagnostics; Bytes = new(bytes); }
}

/// <summary>P03 §5/S04 §11 and X01 prepared output. Explicit source directories replace
/// process chdir; malformed/unavailable inputs fall through in classic order. A failed final
/// load is diagnosed, never treated as a retained previous sheet. Accepted sprites survive failures.</summary>
public static class ClassicAssetFile
{
    public static ClassicAssetSource Load(IBackupFileStorage storage, ClassicAssetKind member,
        string scenarioDirectory, string homeDirectory, ReadOnlySpan<uint> initializedPalette)
    {
        ArgumentNullException.ThrowIfNull(storage);
        Directory(scenarioDirectory);
        Directory(homeDirectory);
        // Validate caller-owned palette before any external read or fallback.
        _ = new ClassicAssetSheet(new byte[ClassicAssetSheet.Width * ClassicAssetSheet.Height], initializedPalette);
        string name = ClassicAssetLayout.SheetName(member);
        var diagnostics = new List<string>();
        foreach (var (directory, extension) in new[] { (scenarioDirectory, ".BMP"), (scenarioDirectory, ".GIF"), (homeDirectory, ".GIF") })
        {
            string path = Join(directory, name + extension);
            try
            {
                byte[]? bytes = storage.ReadAll(path);
                if (bytes is null)
                { diagnostics.Add(path + ": not found"); continue; }
                if (extension == ".BMP" ? !bytes.AsSpan().StartsWith("BM"u8)
                    : !bytes.AsSpan().StartsWith("GIF87a"u8) && !bytes.AsSpan().StartsWith("GIF89a"u8))
                { throw new InvalidDataException("Image bytes do not match the selected sheet format"); }
                return new(path, ClassicAssetSheet.Decode(bytes, initializedPalette), new(diagnostics));
            }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
            { diagnostics.Add(path + ": " + error.Message); }
        }
        throw new InvalidDataException("No usable " + name + " source sheet: " + string.Join("; ", diagnostics));
    }

    /// <summary>P03 §5: installation EDITORPT.GIF only; no color9 normalization or
    /// invented blank backdrop when the original source is unavailable.</summary>
    public static (ClassicIndexedSprite Unit, ClassicIndexedSprite Tile) LoadEditorBackdrops(
        IBackupFileStorage storage, string homeDirectory, ReadOnlySpan<uint> initializedPalette)
    {
        ArgumentNullException.ThrowIfNull(storage);
        Directory(homeDirectory);
        byte[] bytes = storage.ReadAll(Join(homeDirectory, "EDITORPT.GIF"))
            ?? throw new InvalidDataException("Missing EDITORPT.GIF backdrop source");
        if (!bytes.AsSpan().StartsWith("GIF87a"u8) && !bytes.AsSpan().StartsWith("GIF89a"u8))
        { throw new InvalidDataException("EDITORPT.GIF is not a GIF image"); }
        var sheet = ClassicAssetSheet.Decode(bytes, initializedPalette);
        return (sheet.EditorBackdrop(true), sheet.EditorBackdrop(false));
    }

    public static ClassicAssetWrite Prepare(IBackupFileStorage storage, ClassicAssetFamily family,
        ClassicAssetKind selected, string scenarioDirectory, string homeDirectory,
        ReadOnlySpan<uint> initializedPalette, ClassicIndexedSprite? unitBackdrop = null, ClassicIndexedSprite? tileBackdrop = null)
    {
        ArgumentNullException.ThrowIfNull(family);
        if (ClassicAssetLayout.SheetName(selected) != family.SheetName)
        { throw new ArgumentException("Asset selection belongs to a different family", nameof(selected)); }
        var source = Load(storage, selected, scenarioDirectory, homeDirectory, initializedPalette);
        var composed = family.Compose(selected, source.Sheet, unitBackdrop, tileBackdrop);
        return new(source, Join(scenarioDirectory, family.SheetName + ".BMP"), composed.EncodeBmp());
    }

    public static void Publish(IExportFileStorage storage, ClassicAssetWrite prepared)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(prepared);
        storage.ReplaceAll(prepared.Destination, prepared.Bytes.ToArray());
    }

    private static string Join(string directory, string name) => directory.EndsWith('/') || directory.EndsWith('\\')
        ? directory + name : directory + "\\" + name;
    private static void Directory(string directory)
    {
        ArgumentException.ThrowIfNullOrEmpty(directory);
        if (directory.Contains('\0'))
        { throw new ArgumentException("Asset directory cannot contain NUL", nameof(directory)); }
    }
}
