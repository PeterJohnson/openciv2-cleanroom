using OpenCiv2.Formats.Graphics;
using OpenCiv2.IO.Native;

internal static class DesktopAtlas
{
    internal static AssetAtlas Load(string assets)
    {
        var directory = new ContentDirectory(assets);
        if (!OperatingSystem.IsMacOS())
        {
            return PinnedGraphics.LoadAtlas(directory.OpenRead);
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
            Stream Open(string name) =>
                name == MacAtlasParts.Atlas && Directory.Exists(Path.Combine(assets, name))
                    ? new MacAtlasParts(directory)
                    : directory.OpenRead(name);
            return PinnedGraphics.LoadAtlas(Open, snapshot);
        }
        catch
        {
            snapshot.Dispose();
            throw;
        }
    }
}
