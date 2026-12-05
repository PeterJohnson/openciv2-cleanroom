using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>A package row without a stored world supplies content to actual F05/W02
/// generation. Runtime events are installed after setup, before admitting players.
/// Generation is not an S01 load and never dispatches ScenarioLoaded.</summary>
internal sealed class NativeGeneratedContent
{
    private readonly NativeScenarioProfile profile;
    private readonly LoadedContent content;
    public GameplayBundle Bundle => profile.Pack.Gameplay.Bundle;
    public NameCatalog Names { get; }
    public NativeGeneratedContent(NativeScenarioSelection selection)
    {
        ArgumentNullException.ThrowIfNull(selection.PlayWave);
        ArgumentNullException.ThrowIfNull(selection.PlayMusic);
        var pack = selection.Content.Load();
        var row = pack.Scenarios.SingleOrDefault(s => s.Id == selection.ScenarioId)
            ?? throw new InvalidDataException("Selected generated-world profile is not declared");
        if (row.World is not null || row.RuleSource != ScenarioRuleSource.Package)
        { throw new InvalidDataException("Native generation requires a package-rule profile without a stored world"); }
        profile = new(selection.Content, pack, row.Id, selection.PlayWave, selection.PlayMusic, selection.EnableScripts);
        content = new(NativeRules.Load(pack).Input);
        Names = NativeCityContent.LoadNames(pack, content.Rules.Definitions, TextComparison.AsciiNameEqual).Catalog;
    }
    public LoadedContent Load(SessionRuntime runtime, IRuleHookCompiler? hooks)
    {
        var loaded = SinglePlayerRules.Bind(Bundle, content, hooks);
        if (loaded.Rules.Definitions.Behaviors.Scenario is { } schema)
        { runtime.World.ScenarioVariables.Initialize(schema); }
        return loaded;
    }
    public NativeScenarioBinding Bind(SessionRuntime runtime)
    {
        var events = new NativeScenarioEvents(profile.Pack, profile.PlayWave, profile.PlayMusic);
        events.Install(runtime.World, runtime.Process.Rules.Definitions.Snapshot(),
            new(Enumerable.Range(0, EntityLimits.Civilizations)
                .Select(c => CivilizationText.Plural(runtime.World, runtime.Process.Rules, c))));
        return new(profile, events, InitialCityContent: true);
    }
}
