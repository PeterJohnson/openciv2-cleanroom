using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

public sealed partial class HotseatGame
{
    private readonly Dictionary<string, ScenarioIdentity> activatedScenarioScripts = new(StringComparer.Ordinal);
    private readonly Dictionary<ScenarioIdentity, IScenarioClient> restoredScenarios = [];
    private ScenarioCommandState? restoredScenarioCommands;
    private bool restoredTemporaryAccess;
    public bool ScenarioScriptsEnabled => nativeScenario?.Profile.EnableScripts == true;
    public OwnedList<ScenarioScript> DeclaredScenarioScripts => nativeScenario?.Profile.Pack.Scenarios
        .Single(s => s.Id == nativeScenario.Profile.Id).Scripts ?? OwnedList<ScenarioScript>.Empty;
    public OwnedList<string> ActivatedScenarioScripts => new(activatedScenarioScripts.Keys.Order(StringComparer.Ordinal));

    /// <summary>Activate one explicitly enabled task between commands at authenticated
    /// human input. Recipients are the declared civilizations in the retained roster,
    /// independent of the temporary active-human mask or displayed player.</summary>
    public IScenarioClient BindDeclaredScenarioScript(string taskId)
    {
        RequireRunning();
        if (!ScenarioScriptsEnabled || !Ready || Busy || !NeedsInput)
        { throw new InvalidOperationException("Scenario activation requires enabled scripts and authenticated human input"); }
        if (activatedScenarioScripts.ContainsKey(taskId))
        { throw new InvalidOperationException("Scenario task has already been activated"); }
        var script = DeclaredScenarioScripts.SingleOrDefault(s => s.Id == taskId)
            ?? throw new ArgumentException("Scenario task is not declared", nameof(taskId));
        var recipients = new OwnedList<ScenarioRecipient>(seats.OrderBy(s => s.Key)
            .Where(s => script.RecipientCivilizations.Contains(new((byte)s.Key)))
            .Select(s => new ScenarioRecipient(s.Value, new((byte)s.Key))));
        var replayView = runtime.SinglePlayerRecorder?.CaptureView();
        var client = runtime.BindScenario(nativeScenario!.Profile.Id, script.File.Receipt.Sha256,
            script.ApiVersion, new(script.Read, script.Operations, recipients));
        activatedScenarioScripts.Add(taskId, client.Identity);
        runtime.SinglePlayerRecorder?.Record(new SinglePlayerReplayInput.ScenarioBind(client.Identity.Controller,
            script.File.Receipt.Sha256, script.ApiVersion, new(script.Read, script.Operations, recipients))
        { TaskId = taskId }, replayView);
        return client;
    }

    /// <summary>Revoke an issued scenario lease even while every player view is concealed.
    /// Handoffs do not revoke this session authority or permit a task to activate twice.</summary>
    public void Revoke(ScenarioIdentity identity)
    {
        RequireRunning();
        if (activatedScenarioScripts.Values.Contains(identity))
        { runtime.Revoke(identity.Controller); restoredScenarios.Remove(identity); }
    }

    /// <summary>Claim an approved active task lease once after the saved player's authentication.
    /// The host restores its checkpoint before pumping gameplay or task execution.</summary>
    public IScenarioClient RestoreDeclaredScenarioScript(string taskId)
    {
        RequireRunning();
        if (Player is null || PendingAccess is not null || !activatedScenarioScripts.TryGetValue(taskId, out var identity)
            || !restoredScenarios.Remove(identity, out var client))
        { throw new InvalidOperationException("The declared task is not awaiting authenticated restoration"); }
        return client;
    }

    /// <summary>Explicit native package over a declared Classic world. S01/N04 still owns
    /// load-time authentication, local options and the final roster. Enabling scripts permits
    /// later explicit task binding; this method never executes a script.</summary>
    public static (CoreLoadStatus? Status, HotseatGame? Game) StartNativeScenario(RuntimeId identity, Seeds seeds,
        PreferenceSnapshot preferences, NativeScenarioSelection selection, ScenarioHotseatServices services,
        Func<bool>? retry = null, CancellationToken cancellation = default, string call = "native-hotseat-scenario")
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
        if (!globals.Status.HasScenario || globals.Multiplayer is not (GameMode.SinglePlayer or GameMode.Hotseat) || stored.Events is not null)
        { throw new InvalidDataException("Native hotseat scenario entry requires a local scenario world without saved events"); }
        var common = services.Loading.Common with { Bundle = pack.Gameplay.Bundle, Values = pack.Gameplay.Bundle.Values };
        string path = common.HomeDirectory.TrimEnd('\\') + "\\native-" + selected.Id + ".SCN";
        bool first = true;
        string? Choose()
        {
            if (!first && retry?.Invoke() != true)
            { return null; }
            first = false;
            return path;
        }
        var profile = new NativeScenarioProfile(selection.Content, pack, selected.Id, selection.PlayWave, selection.PlayMusic, selection.EnableScripts);
        return StartScenarioCore(identity, seeds, preferences,
            services with { Loading = services.Loading with { Common = common }, ChooseFile = Choose }, cancellation, call, profile);
    }

    /// <summary>Restore the native event catalog and its saved runtime state before F06
    /// completion. Like Classic HOT loading, this profile uses explicitly supplied RNG seeds.</summary>
    public static (CoreLoadStatus Status, HotseatGame? Game) LoadScenarioContinuation(RuntimeId identity, Seeds seeds,
        PreferenceSnapshot preferences, string path, ReadOnlySpan<byte> capsule, LoadedHotseatServices services,
        Action<ResolvedResource> playWave, Action<int> playMusic, string call = "native-hotseat-continuation")
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(playWave);
        ArgumentNullException.ThrowIfNull(playMusic);
        var saved = ScenarioContinuationCodec.Decode(capsule);
        if (ClassicFiles.DecodeStoredSave(saved.ClassicWorld.ToArray()).Globals.Multiplayer != (short)GameMode.Hotseat)
        { throw new InvalidDataException("Native hotseat continuation requires a hotseat world"); }
        var common = services.Common;
        var configured = common with
        {
            Bundle = saved.Pack.Gameplay.Bundle,
            Values = saved.Pack.Gameplay.Bundle.Values,
            Input = (runtime, files) =>
            {
                var input = common.Input(runtime, files);
                return input with { Input = input.Input with { Storage = new RuleContinuationInput(path, saved.ClassicWorld.ToArray()) } };
            }
        };
        return Load(identity, seeds, preferences, path, services with { Common = configured }, call, saved.LiveIdentity ?? saved.Identity,
            new(saved.Content, saved.Pack, saved.ScenarioId, playWave, playMusic), saved.Events, saved.Definitions, saved.Identity, saved.UnitFlags, saved.Tribes);
    }
}
