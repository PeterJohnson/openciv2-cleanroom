using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>Scoped to one synchronous user-directed save on one owner.
/// Owner lifetime paths and rotating autosave destinations stay fixed.</summary>
public sealed class ManualSaveTarget
{
    private string? selected;
    public string Resolve(string path) => selected ?? path;

    internal static string Destination(string? text, string formatPath)
    {
        string input = text?.Trim() ?? "";
        if (Path.GetFileName(input).Length == 0 || (Path.DirectorySeparatorChar != '\\' && input.Contains('\\')))
        {
            throw new ArgumentException("Enter a file name.");
        }
        string path = Path.GetFullPath(input, Path.GetDirectoryName(formatPath)!);
        string extension = Path.GetExtension(formatPath);
        if (Path.GetExtension(path) == "")
        {
            path += extension.ToLowerInvariant();
        }
        if (!Path.GetExtension(path).Equals(extension, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Use the " + extension + " extension for this format.");
        }
        return path;
    }

    internal CoreSaveStatus Write(string path, Func<CoreSaveStatus> write)
    {
        if (selected is not null)
        {
            throw new InvalidOperationException("Another save is in progress.");
        }

        selected = path;
        try
        { return write(); }
        finally { selected = null; }
    }
}
