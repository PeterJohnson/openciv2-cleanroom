using OpenCiv2.Base;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO.Native;

namespace OpenCiv2.Platform.Native;

/// <summary>Explicit user-selected S04 image input. Capture a bounded, owned file before
/// opening the picker; later selection, cancellation and bulk import perform no file access.</summary>
public static class ClassicAssetImportFile
{
    public static ClassicAssetImport Load(ClassicStorage storage, ClassicAssetKind kind,
        string path, ReadOnlySpan<uint> initializedPalette)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentException.ThrowIfNullOrEmpty(path);
        // Native chooser paths use their platform separator. Keep the original case and
        // relative lookup context; only the admission parser makes an uppercase copy.
        string classic = path.Replace('/', '\\');
        _ = ClassicAssetImport.InspectPath(kind, classic);
        if (initializedPalette.Length != 256 || initializedPalette.ContainsAnyExceptInRange(0u, 0xffffffu))
        { throw new ArgumentException("Expected 256 RGB palette entries", nameof(initializedPalette)); }
        using var stream = storage.OpenReadStream("", classic, out _)
            ?? throw new IOException("Selected asset import is unavailable: " + path);
        if (stream.Length > ClassicAssetImport.MaximumBytes)
        { throw new InvalidDataException("Selected asset import exceeds its byte limit"); }
        byte[] bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        return ClassicAssetImport.Open(kind, classic, bytes, initializedPalette);
    }
}
