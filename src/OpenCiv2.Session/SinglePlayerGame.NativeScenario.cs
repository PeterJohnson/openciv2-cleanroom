using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

public sealed record NativeScenarioSelection(ContentArchive Content, string ScenarioId,
    Action<ResolvedResource> PlayWave, Action<int> PlayMusic);
public sealed record NativeScenarioSetupServices(LoadedSinglePlayerServices Loading,
    Func<Interaction, ScenarioLoadReply> LoadDecision, ScenarioPlayerSetupServices Setup,
    Func<bool>? Retry = null);

public sealed partial class SinglePlayerGame
{
    private sealed record NativeScenarioProfile(ContentArchive Content, ResolvedPack Pack, string Id,
        Action<ResolvedResource> PlayWave, Action<int> PlayMusic);
    private sealed record NativeScenarioBinding(NativeScenarioProfile Profile, NativeScenarioEvents Events)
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
                    CanSave = () => !runtime.ScenarioAuthorityUsed && services.CanSave?.Invoke() != false,
                    Rename = (from, to) => services.Rename(RuleContinuationStorage.AutosavePath(from), RuleContinuationStorage.AutosavePath(to))
                }
            };
        }
    }

    /// <summary>Explicit host-issued scenario authority for this selected package. Durable scenario
    /// task state is not yet encoded: activating this profile disables continuation saves/autosaves.</summary>
    public IScenarioClient BindScenario(string scriptSha256, uint apiVersion, ScenarioGrant grant)
    {
        CheckAlive();
        if (nativeScenario is null || !Ready)
        { throw new InvalidOperationException("Scenario authority requires a ready native scenario owner"); }
        var client = runtime.BindScenario(nativeScenario.Profile.Id, scriptSha256, apiVersion, grant);
        ownerWorkStarted = true;
        return client;
    }
    public void Revoke(ScenarioIdentity identity)
    {
        CheckAlive();
        if (identity.Runtime == Player.Identity.Runtime && identity.Session == Player.Identity.Session)
        { runtime.Revoke(identity.Controller); }
    }

    /// <summary>Explicit native event/gameplay package over its declared classic scenario world.
    /// The host supplies rules/text and S01 presentation ports; no adjacent script discovery occurs.
    /// Back retries the selected package only when Retry accepts, otherwise cancels the candidate.</summary>
    public static (CoreLoadStatus? Status, SinglePlayerGame? Game) StartNativeScenario(RuntimeId identity, Seeds seeds,
        PreferenceSnapshot preferences, NativeScenarioSelection selection, NativeScenarioSetupServices services,
        CancellationToken cancellation = default, string call = "native-scenario")
    {
        ArgumentNullException.ThrowIfNull(selection);
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(selection.PlayWave);
        ArgumentNullException.ThrowIfNull(selection.PlayMusic);
        var pack = selection.Content.Load();
        var selected = pack.Scenarios.SingleOrDefault(s => s.Id == selection.ScenarioId)
            ?? throw new InvalidDataException("Selected native scenario is not declared in the pack");
        if (selected.World is null)
        { throw new InvalidDataException("Native scenario entry requires its declared starting world"); }
        var stored = ClassicFiles.DecodeStoredSave(selected.World.Bytes.ToArray());
        var globals = StateConversion.ToLive(stored.Globals);
        if (!globals.Status.HasScenario || globals.Multiplayer != GameMode.SinglePlayer || stored.Events is not null)
        { throw new InvalidDataException("Native scenario entry requires a single-player scenario world without saved events"); }
        var loading = services.Loading with { Bundle = pack.Gameplay.Bundle, Values = pack.Gameplay.Bundle.Values };
        string path = loading.HomeDirectory.TrimEnd('\\') + "\\native-" + selected.Id + ".SCN";
        bool first = true;
        string? Choose()
        {
            if (!first && services.Retry?.Invoke() != true)
            { return null; }
            first = false;
            return path;
        }
        var profile = new NativeScenarioProfile(selection.Content, pack, selected.Id, selection.PlayWave, selection.PlayMusic);
        return StartScenarioCore(identity, seeds, preferences,
            new(loading, Choose, services.LoadDecision, services.Setup), cancellation, call, profile);
    }

    /// <summary>Restore the packaged world and native event state before F06 completion effects.
    /// Matching installed rules are required. Like classic loading, this uses explicit fresh F01 seeds.</summary>
    public static (CoreLoadStatus Status, SinglePlayerGame? Game) LoadScenarioContinuation(RuntimeId identity, Seeds seeds,
        PreferenceSnapshot preferences, string path, ReadOnlySpan<byte> capsule, LoadedSinglePlayerServices services,
        Action<ResolvedResource> playWave, Action<int> playMusic, string call = "native-scenario-continuation")
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(playWave);
        ArgumentNullException.ThrowIfNull(playMusic);
        var selected = ScenarioContinuationCodec.Decode(capsule);
        var original = services.Input;
        var configured = services with
        {
            Bundle = selected.Pack.Gameplay.Bundle,
            Values = selected.Pack.Gameplay.Bundle.Values,
            Input = (runtime, files) =>
            {
                var input = original(runtime, files);
                return input with { Input = input.Input with { Storage = new RuleContinuationInput(path, selected.ClassicWorld.ToArray()) } };
            }
        };
        return Load(identity, seeds, preferences, path, configured, call, selected.Identity,
            new(selected.Content, selected.Pack, selected.ScenarioId, playWave, playMusic), selected.Events);
    }
}
