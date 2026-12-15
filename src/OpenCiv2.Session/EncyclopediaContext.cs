using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>P08 desktop preparation input. Static rules/content and the authenticated
/// observer's own knowledge are separate owned values. A host must discard this private
/// snapshot when its player binding is revoked; it is not a continuing read capability.</summary>
public sealed record EncyclopediaContext(ClientIdentity Observer, RuleDefinitions Rules,
    OwnedList<string?> Labels, bool ScenarioMode, string? NativeScenarioId,
    NativeEncyclopediaCatalog? NativeCatalog, OwnedList<int> KnownAdvances)
{
    public PackIdentity? NativePack { get; init; }
    public NativeEncyclopediaTextSource? NativeText { get; init; }
}

internal static class EncyclopediaPreparation
{
    internal static EncyclopediaContext Capture(SessionRuntime runtime, IPlayerClient player, NativeScenarioBinding? native)
    {
        // Reading Identity validates the binding before any private data is copied.
        var observer = player.Identity;
        var rules = runtime.Process.Rules.Definitions.Snapshot();
        if (native is not null)
        { rules = NativeEncyclopediaContent.BindMissingSubjects(native.Profile.Pack, rules); }
        var catalog = native is null ? null : NativeEncyclopediaContent.Load(native.Profile.Pack, rules);
        var advances = runtime.World.Civilizations[observer.Observer.Value].Advances;
        return new(observer, rules, new(runtime.Process.Rules.Labels.Entries), runtime.World.Globals.Status.Scenario,
            native?.Profile.Id, catalog, new(Enumerable.Range(0, RuleLimits.Advances).Where(advances.Contains)))
        { NativePack = native?.Profile.Pack.Manifests.Last().Pack, NativeText = native is null ? null : new(native.Profile.Pack) };
    }
}
