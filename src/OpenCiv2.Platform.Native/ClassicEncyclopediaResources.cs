using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using Reader = OpenCiv2.Formats.Classic.TextReader;

namespace OpenCiv2.Platform.Native;

public sealed record ClassicEncyclopediaPolicy(bool DescriptionsAvailable, bool AdvanceFactsAvailable, bool ShowStandardAdvanceFacts);

/// <summary>P08 captured presentation input. Presence gates use the explicit scenario
/// directory; section fallback uses the captured F03 search/home context. This object never
/// consults the filesystem and never changes simulation, RNG or retained text scratch.</summary>
public sealed class ClassicEncyclopediaResources
{
    private readonly ClassicGameplayResources resources;
    private readonly string describe, pedia;
    public bool IsCaptured { get; }
    public bool? ScenarioDescribePresent { get; }
    public bool? ScenarioPediaPresent { get; }
    public bool SeparateScenarioDirectory { get; }

    internal ClassicEncyclopediaResources(ClassicGameplayResources resources)
    {
        this.resources = resources;
        describe = TextCase.Ascii.UppercasePath("DESCRIBE." + resources.Context.Extension);
        pedia = TextCase.Ascii.UppercasePath("PEDIA." + resources.Context.Extension);
        ClassicTextResource? Find(string directory, string name) => resources.Text.Resources.FirstOrDefault(
            r => r.Working == resources.Working && r.Directory == directory && r.Name == name);
        bool? Present(string directory, string name) => Find(directory, name) is { } source ? source.Bytes is not null : null;
        IsCaptured = new[] { resources.Context.Search, resources.Context.Home, resources.ScenarioDirectory }
            .Distinct(StringComparer.Ordinal).All(d => Find(d, describe) is not null && Find(d, pedia) is not null);
        bool local = resources.Context.UsesLocal(ClassicSaveExclusions.Articles);
        ScenarioDescribePresent = local ? Present(resources.ScenarioDirectory, describe) : false;
        ScenarioPediaPresent = local ? Present(resources.ScenarioDirectory, pedia) : false;
        SeparateScenarioDirectory = local && !string.Equals(resources.ScenarioDirectory, resources.Context.Home, StringComparison.Ordinal);
    }

    private void RequireCaptured()
    {
        if (!IsCaptured)
        { throw new InvalidOperationException("Civilopedia text/presence inputs were not captured in this resource archive"); }
    }
    private Reader Reader()
    {
        RequireCaptured();
        return new(new(), resources.Context.Directories(), new(Open), TextCase.Ascii);
    }

    private OpenedText Open(string directory, string name)
    {
        if (resources.Bases is not { Articles: not ClassicBase.GameDefault } selected ||
            directory == resources.ScenarioDirectory && (SeparateScenarioDirectory || resources.Context.ModernBase is not null &&
                (name == describe ? ScenarioDescribePresent : ScenarioPediaPresent) == true))
        { return resources.Open(directory, name); }
        if (directory != resources.Context.Home || selected.Articles == ClassicBase.OpenCiv2)
        { return new(); }
        string key = name == describe ? "DESCRIBE" : name == pedia ? "PEDIA" : throw new InvalidDataException("Unexpected article lookup");
        var file = selected.Files.Single(f => f.Key == key);
        if (file.Failed)
        { throw new InvalidDataException("Check the installed " + key + " file and its size."); }
        return ClassicTextSnapshot.Open(new(resources.Working, directory, name, "installation/" + name, file.Bytes));
    }

    public ClassicEncyclopediaPolicy Policy(EncyclopediaKind kind, bool scenarioMode)
    {
        if (!Enum.IsDefined(kind))
        { throw new ArgumentOutOfRangeException(nameof(kind)); }
        RequireCaptured();
        bool scenario = SeparateScenarioDirectory || resources.Context.UsesLocal(ClassicSaveExclusions.Articles) && resources.Context.ModernBase is not null && (scenarioMode || ScenarioPediaPresent == true);
        bool absent = scenario && ScenarioDescribePresent == false;
        return new(!scenarioMode || kind == EncyclopediaKind.Concept || !absent,
            !absent, !scenario || ScenarioPediaPresent == false);
    }
    public ClassicEncyclopediaCatalog Load(RuleDefinitions rules, Func<int, string> terrainAbbreviation, string shieldLabel)
    {
        using var reader = Reader();
        return ClassicEncyclopediaContent.Load(reader, rules, terrainAbbreviation, shieldLabel);
    }
    public ClassicEncyclopediaText Description(EncyclopediaKind kind, int description, bool scenarioMode)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(description, -1);
        if (!Policy(kind, scenarioMode).DescriptionsAvailable)
        { return new(null, null); }
        using var reader = Reader();
        return ClassicEncyclopediaContent.Description(reader, kind, description);
    }
    public ClassicEncyclopediaText ImprovementFacts(int item)
    {
        using var reader = Reader();
        return ClassicEncyclopediaContent.ImprovementFacts(reader, item);
    }
    public ClassicEncyclopediaText UnitFacts(UnitAbilities abilities)
    {
        using var reader = Reader();
        return ClassicEncyclopediaContent.UnitFacts(reader, abilities);
    }
    public ClassicAdvanceFacts AdvanceFacts(int advance)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(advance);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(advance, RuleLimits.Advances);
        var policy = Policy(EncyclopediaKind.Advance, false);
        if (!policy.AdvanceFactsAvailable)
        { return new(new([]), null, null); }
        using var reader = Reader();
        return ClassicEncyclopediaContent.AdvanceFacts(reader, advance, policy.ShowStandardAdvanceFacts);
    }
}
