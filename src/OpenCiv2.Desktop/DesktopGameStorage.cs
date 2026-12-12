using OpenCiv2.IO;
using OpenCiv2.IO.Native;

/// <summary>Native host file ports, also supplied by isolated replay storage.</summary>
internal sealed record DesktopGameStorage(string Working, IFileStorage Files,
    Func<string, string, bool> ClassicRename, Action<string> ChangeDirectory)
{
    // F04 rotates before saving. Copy a native image so the current slot
    // remains loadable until the next successful atomic publication.
    public bool Rename(string source, string backup)
    {
        if (!DesktopRuleSelection.IsContinuation(source))
        { return ClassicRename(source, backup); }
        using var input = Files.Read(source);
        if (input is null)
        {
            return false;
        }

        using var output = Files.Replace(backup);
        if (output is null)
        {
            return false;
        }

        ReadResult chunk;
        do
        {
            chunk = input.Item(65536);
            if (chunk.Prefix.Count != 0 && !output.Item(chunk.Prefix.ToArray()))
            {
                return false;
            }
        } while (chunk.Complete);
        return input.Close() && output.Close();
    }

    public static DesktopGameStorage Native(string directory)
    {
        Directory.CreateDirectory(directory);
        var storage = new ClassicStorage(directory);
        return new(storage.Working, storage, storage.Rename, storage.ChangeDirectory);
    }
}
