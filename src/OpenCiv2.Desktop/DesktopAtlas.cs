using OpenCiv2.Formats.Graphics;

internal static class DesktopAtlas
{
    internal static AssetAtlas Load(Func<string, Stream> open)
    {
        if (!OperatingSystem.IsMacOS())
        {
            return PinnedGraphics.LoadAtlas(open);
        }

        // Never page from a potentially mutable installation after admission.
        // Unlink before writing. The private file lives only as long as its handle.
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var snapshot = new FileStream(path, new FileStreamOptions
        {
            Mode = FileMode.CreateNew,
            Access = FileAccess.ReadWrite,
            Share = FileShare.None,
            UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite
        });
        try
        {
            File.Delete(path);
            return PinnedGraphics.LoadAtlas(open, snapshot);
        }
        catch
        {
            snapshot.Dispose();
            throw;
        }
    }
}
