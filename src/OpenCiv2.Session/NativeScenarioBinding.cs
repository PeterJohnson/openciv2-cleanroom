using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

internal sealed record NativeScenarioProfile(ContentArchive Content, ResolvedPack Pack, string Id,
    Action<ResolvedResource> PlayWave, Action<int> PlayMusic, bool EnableScripts = false);
internal sealed record NativeScenarioBinding(NativeScenarioProfile Profile, NativeScenarioEvents Events)
{
    public IFileStorage Storage(IFileStorage target, GameRuleIdentity identity, GameState world, bool autosave = false)
        => new ScenarioContinuationStorage(target, identity, Profile.Content, Profile.Id, () => Events.Capture(world), autosave);
    public LocalAutosaveTarget Autosave(LocalAutosaveTarget target, GameRuleIdentity identity, SessionRuntime runtime)
    {
        var world = runtime.World;
        var services = target.Services;
        return target with
        {
            Services = services with
            {
                Storage = Storage(services.Storage, identity, world, autosave: true),
                IncludeEvents = false,
                CanSave = () => !Profile.EnableScripts && !runtime.ScenarioAuthorityUsed && services.CanSave?.Invoke() != false,
                Rename = (from, to) => services.Rename(RuleContinuationStorage.AutosavePath(from), RuleContinuationStorage.AutosavePath(to))
            }
        };
    }
}

