using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using Reader = OpenCiv2.Formats.Classic.TextReader;

namespace OpenCiv2.Platform.Native;

/// <summary>Selected P10 text uses only captured bytes and explicit absences.</summary>
public sealed class ClassicCreditsResources
{
    private readonly ClassicGameplayResources resources;
    public bool IsCaptured { get; }
    internal ClassicCreditsResources(ClassicGameplayResources resources)
    {
        this.resources = resources;
        IsCaptured = new[] { resources.Context.Search, resources.Context.Home }.Distinct(StringComparer.Ordinal)
            .All(directory => NativeCreditsContent.StandardIds.All(id => resources.Text.Resources.Any(r => r.Working == resources.Working
                && r.Directory == directory && r.Name == TextCase.Ascii.UppercasePath(ClassicCreditsText.Filename(id) + "." + resources.Context.Extension))));
    }
    public CreditsDocument? Read(string id)
    {
        if (!IsCaptured)
        { throw new InvalidOperationException("Credits text inputs were not captured in this resource archive"); }
        using var reader = new Reader(new(), resources.Context.Directories(), new(resources.Open), TextCase.Ascii);
        return ClassicCreditsText.Read(reader, id);
    }
}
