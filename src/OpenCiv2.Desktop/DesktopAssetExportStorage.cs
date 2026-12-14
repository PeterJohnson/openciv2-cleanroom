using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;

/// <summary>Explicit S04 sheet output. Reads are bounded before allocation; native
/// prepared replacement resolves classic case aliases and leaves no partial target.</summary>
internal sealed class DesktopAssetExportStorage(OpenCiv2.Platform.Native.ClassicArtwork? artwork = null) : IExportFileStorage
{
    private readonly ClassicStorage storage = new(Directory.GetCurrentDirectory());
    public byte[]? ReadAll(string path)
    {
        // S04 composes on an existing destination BMP (including earlier writes
        // to a different ICONS region). All other source reads use the frozen owner.
        string leaf = path[(Math.Max(path.LastIndexOf('/'), path.LastIndexOf('\\')) + 1)..];
        if (artwork is not null && !leaf.EndsWith(".BMP", StringComparison.Ordinal))
        { return artwork.EditorInput(leaf); }
        using var stream = storage.OpenReadStream("", path, out _);
        if (stream is null)
        {
            return artwork?.EditorInput(leaf);
        }

        if (stream.Length > ClassicAssetImport.MaximumBytes)
        {
            throw new IOException("Asset source exceeds its byte limit");
        }

        byte[] bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        if (stream.ReadByte() != -1)
        {
            throw new IOException("Asset source changed during capture");
        }

        return bytes;
    }
    public void ReplaceAll(string path, ReadOnlySpan<byte> bytes) => storage.ReplaceAll(path, bytes);
    public void ReplaceWithBackup(string path, string backupPath, ReadOnlySpan<byte> bytes)
        => throw new InvalidOperationException("Sheet exports do not write backups");
}
