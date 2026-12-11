using OpenCiv2.Formats.Classic;
using Reader = OpenCiv2.Formats.Classic.TextReader;

namespace OpenCiv2.Platform.Native;

/// <summary>MENU lookup is confined to the archive, including captured absences.</summary>
public sealed class ClassicMenuResources
{
    private readonly ClassicGameplayResources resources;
    public bool IsCaptured { get; }
    internal ClassicMenuResources(ClassicGameplayResources resources)
    {
        this.resources = resources;
        IsCaptured = new[] { resources.Context.Search, resources.Context.Home }.Distinct(StringComparer.Ordinal)
            .All(directory => resources.Text.Resources.Any(r => r.Working == resources.Working
                && r.Directory == directory && r.Name == TextCase.Ascii.UppercasePath("MENU." + resources.Context.Extension)));
    }
    public ClassicMenuDocument Read()
    {
        if (!IsCaptured)
        { throw new InvalidOperationException("MENU inputs were not captured in this resource archive"); }
        using var reader = new Reader(new(), resources.Context.Directories(), new(resources.Open), TextCase.Ascii);
        return ClassicMenuText.Read(reader);
    }
}
