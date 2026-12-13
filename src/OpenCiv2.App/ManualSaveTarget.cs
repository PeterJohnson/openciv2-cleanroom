using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>Scoped to one synchronous user-directed save on one owner.
/// Owner lifetime paths and rotating autosave destinations stay fixed.</summary>
public sealed class ManualSaveTarget
{
    private string? selected;
    public string Resolve(string path) => selected ?? path;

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
