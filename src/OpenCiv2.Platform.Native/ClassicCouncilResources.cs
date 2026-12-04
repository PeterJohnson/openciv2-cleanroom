using OpenCiv2.Core;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using Reader = OpenCiv2.Formats.Classic.TextReader;

namespace OpenCiv2.Platform.Native;

/// <summary>P09 text preparation from the selected F03 search/home inputs. Future
/// opinions and eras use retained bytes and absences, never live filesystem reads.
/// Captured era movies bind to their exact chapter ranges without filesystem reads.</summary>
public sealed class ClassicCouncilResources
{
    private readonly ClassicGameplayResources resources;
    public bool IsCaptured { get; }

    internal ClassicCouncilResources(ClassicGameplayResources resources)
    {
        this.resources = resources;
        var names = new[] { "COUNCIL0", "COUNCIL1", "COUNCIL2" }
            .Select(name => TextCase.Ascii.UppercasePath(name + "." + resources.Context.Extension)).ToArray();
        IsCaptured = new[] { resources.Context.Search, resources.Context.Home }.Distinct(StringComparer.Ordinal)
            .All(directory => names.All(name => resources.Text.Resources.Any(r => r.Working == resources.Working
                && r.Directory == directory && r.Name == name)));
    }

    private Reader Reader()
    {
        // A legacy archive's missing capture is not an observed missing source file.
        if (!IsCaptured)
        { throw new InvalidOperationException("Council text inputs were not captured in this resource archive"); }
        return new(new(), resources.Context.Directories(), new(resources.Open), TextCase.Ascii);
    }


    /// <summary>Legacy uncaptured inputs and captured absence use stock advice. Present
    /// authored text must compile completely; malformed/partial content is not absence.</summary>
    public NativeCouncilCatalog? Prepare()
    {
        if (!IsCaptured)
        { return null; }
        using var reader = Reader();
        bool present = false;
        foreach (var directory in new[] { resources.Context.Search, resources.Context.Home }.Distinct(StringComparer.Ordinal))
        {
            for (int era = 0; era < 3; ++era)
            {
                string name = TextCase.Ascii.UppercasePath($"COUNCIL{era}.{resources.Context.Extension}");
                present |= resources.Text.Resources.Any(r => r.Working == resources.Working && r.Directory == directory && r.Name == name && r.Bytes is not null);
            }
        }

        return present ? ClassicCouncilContent.Prepare(reader, resources.Context.Extension, resources.CouncilVideos.Read) : null;
    }

    public ClassicCouncilDefinition? Read(CouncilEra era, CouncilAdvisor advisor, int opinion, string videoResource)
    {
        using var reader = Reader();
        return ClassicCouncilContent.Read(reader, era, advisor, opinion, videoResource);
    }

    public ClassicCouncilCatalog Load(string locale, IReadOnlyList<string> videoResources)
    {
        using var reader = Reader();
        return ClassicCouncilContent.ReadCatalog(reader, locale, videoResources);
    }
}
