using OpenCiv2.IO;
using OpenCiv2.IO.Native;

/// <summary>Native host file ports, also supplied by isolated replay storage.</summary>
internal sealed record DesktopGameStorage(string Working, IFileStorage Files,
    Func<string, string, bool> Rename, Action<string> ChangeDirectory)
{
    public static DesktopGameStorage Native(string directory)
    {
        Directory.CreateDirectory(directory);
        var storage = new ClassicStorage(directory);
        return new(storage.Working, storage, storage.Rename, storage.ChangeDirectory);
    }
}
