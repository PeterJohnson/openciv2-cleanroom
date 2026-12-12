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
        IsCaptured = Captured("MENU");
    }
    private bool Captured(string name) => new[] { resources.Context.Search, resources.Context.Home }.Distinct(StringComparer.Ordinal)
            .All(directory => resources.Text.Resources.Any(r => r.Working == resources.Working
                && r.Directory == directory && r.Name == TextCase.Ascii.UppercasePath(name + "." + resources.Context.Extension)));
    public ClassicDialogContent? HeraldWarning() => Dialog("HERALD", "HERALDWARNING");
    public ClassicDialogContent? EventHelp(string word) => Dialog("HELP", "HELP" + word);
    private ClassicDialogContent? Dialog(string file, string topic)
    {
        if (!Captured(file))
        { return null; }
        using var reader = new Reader(new(), resources.Context.Directories(), new(resources.Open), TextCase.Ascii);
        return new ClassicDialogResource(reader).Read(file, topic, new());
    }
    public ClassicMenuDocument Read()
    {
        if (!IsCaptured)
        { throw new InvalidOperationException("MENU inputs were not captured in this resource archive"); }
        using var reader = new Reader(new(), resources.Context.Directories(), new(resources.Open), TextCase.Ascii);
        return ClassicMenuText.Read(reader);
    }
}
