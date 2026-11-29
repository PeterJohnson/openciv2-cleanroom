namespace OpenCiv2.IO.Native;

public sealed partial class ClassicStorage
{
    /// <summary>Any existing entry blocks folder creation, including directories and non-regular files.</summary>
    public bool EntryExists(string path) => Resolve("", path) is not null;
    /// <summary>Create one directory beneath an existing parent, preserving classic ASCII case aliases.</summary>
    public bool CreateDirectory(string path)
    {
        if (EntryExists(path))
        {
            return false;
        }

        string? selected = Resolve("", path, true);
        if (selected is null)
        {
            return false;
        }

        try
        { Directory.CreateDirectory(selected); return true; }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException) { return false; }
    }
    /// <summary>Create a new file only; existing files, directories and case aliases are never replaced.</summary>
    public CoreOutput? CreateNew(string path)
    {
        string? selected = Resolve("", path, true);
        if (selected is null)
        {
            return null;
        }

        try
        { return new Output(new FileStream(selected, FileMode.CreateNew, FileAccess.Write, FileShare.Read)); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException) { return null; }
    }
}
