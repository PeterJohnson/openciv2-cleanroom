using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.IO;

namespace OpenCiv2.Session;

/// <summary>Trusted content, presentation and storage inputs for generated desktop play.
/// Setup supplies player choices, never generation/initialization/acceleration children.
/// The owner uses Values and the generated Starts for both setup and gameplay, and
/// supplies the real autosave operation. Factories run on the serialized host lane;
/// they must not expose their runtime or operation context to player controllers.</summary>
public sealed record GeneratedSinglePlayerServices(WorldEntryServices Setup, GameplayValues Values,
    Func<SessionRuntime, StartingPositions, SinglePlayerGameplayContent> LoadGameplay,
    MovementDispatchInputs Movement, IBarbarianRansomText Ransom,
    Func<SessionRuntime, Func<OperationContext>, Func<int, ParticipantId>, Func<SinglePlayerGameplay>, SinglePlayerSessionPresentation> Present,
    HallOfFame Hall, LocalAutosaveTarget Autosave)
{
    /// <summary>Selected classic content home; defaults to the autosave directory for existing hosts.</summary>
    public string? HomeDirectory { get; init; }
    public GameplayBundle Bundle { get; init; } = GameplayContent.Builtin;
    public IRuleHookCompiler? RuleHooks { get; init; }
    public NativeScenarioSelection? NativeContent { get; init; }
}

/// <summary>Owns one local game, its full service graph and its human seat.
/// UI, console and automation receive player bindings rather than mutable world access.
/// Create a candidate game separately and install it in the desktop only after setup
/// succeeds; cancellation/failure does not dispose another game. Calls are serialized.</summary>
public sealed partial class SinglePlayerGame : IDisposable
{
    private readonly SessionRuntime runtime;
    private readonly SinglePlayerSession session;
    private readonly ClassicFileState files;
    private readonly ParticipantId participant;
    private readonly GameplayBundle bundle;
    private readonly NativeScenarioBinding? nativeScenario;
    private readonly string? continuationCall;
    private bool disposed, ownerWorkStarted;
    public IPlayerClient Player { get; private set; }
    public GameRuleIdentity RuleIdentity { get; }
    /// <summary>Host media context; follows accepted S03 directory publication, including failed output.</summary>
    public string ClassicScenarioDirectory { get { CheckAlive(); return files.ScenarioDirectory; } }
    public string? NativeScenarioId => nativeScenario?.Profile.Id;
    public bool Busy { get { CheckAlive(); return runtime.HasPendingCommands; } }
    public bool Ready { get { CheckAlive(); return session.Initialized; } }
    public bool Stopped { get { CheckAlive(); return session.Stopped; } }
    public bool GameClosed { get { CheckAlive(); return session.GameClosed; } }
    public bool NeedsInput { get { CheckAlive(); return session.NeedsInput; } }
    public long CompletedRounds { get { CheckAlive(); return session.CompletedRounds; } }
    public PreferenceSnapshot Preferences { get { CheckAlive(); return PreferenceFiles.Capture(runtime.Process); } }

    private SinglePlayerGame(SessionRuntime runtime, SinglePlayerSession session, ClassicFileState files,
        ParticipantId participant, IPlayerClient player, GameplayBundle bundle, GameRuleIdentity ruleIdentity,
        NativeScenarioBinding? nativeScenario = null, string? continuationCall = null)
    {
        this.bundle = bundle;
        this.nativeScenario = nativeScenario;
        this.continuationCall = continuationCall;
        RuleIdentity = ruleIdentity;
        this.runtime = runtime;
        this.session = session;
        this.files = files;
        this.participant = participant;
        Player = player;
    }

    /// <summary>Runs actual F05/W02/V01 setup and optional acceleration before admitting
    /// the client session. Returns null for a cancelled wizard. The host owns the synchronous
    /// setup interaction lane; the resulting gameplay is cooperatively pumped with AdvanceOne.
    /// Each candidate requires a fresh, host-assigned runtime identity.</summary>
    public static SinglePlayerGame? StartGenerated(RuntimeId identity, Seeds seeds,
        PreferenceSnapshot preferences, NewWorldChoice choice, GeneratedSinglePlayerServices services,
        string call = "single-player")
    {
        if (choice is not (NewWorldChoice.Random or NewWorldChoice.Customize))
        { throw new ArgumentOutOfRangeException(nameof(choice), "Generated play requires random or customized world setup"); }
        return StartNew(identity, seeds, preferences, choice, services, call);
    }

    /// <summary>F05 new-world entry for random, customized or premade terrain. Premade
    /// maps retain their distinct preparation and W02 finalization; all paths use actual
    /// starting placement, compensation and acceleration before client admission.</summary>
    public static SinglePlayerGame? StartNew(RuntimeId identity, Seeds seeds,
        PreferenceSnapshot preferences, NewWorldChoice choice, GeneratedSinglePlayerServices services,
        string call = "single-player")
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrEmpty(call);
        if (choice is not (NewWorldChoice.Random or NewWorldChoice.Customize or NewWorldChoice.Premade))
        { throw new ArgumentOutOfRangeException(nameof(choice)); }
        ArgumentNullException.ThrowIfNull(services.Setup);
        services.Setup.Validate(choice);
        if (services.Setup.GenerateWorld is not null || services.Setup.Initialize is not null || services.Setup.Accelerate is not null)
        { throw new ArgumentException("Generated play constructs its actual gameplay children", nameof(services)); }
        ArgumentNullException.ThrowIfNull(services.Values);
        var native = services.NativeContent is null ? null : new NativeGeneratedContent(services.NativeContent);
        if (native is not null)
        { services = services with { Bundle = native.Bundle, Values = native.Bundle.Values }; }
        SinglePlayerRules.Validate(services.Bundle, services.Values, native is not null);
        ArgumentNullException.ThrowIfNull(services.LoadGameplay);
        ArgumentNullException.ThrowIfNull(services.Movement);
        ArgumentNullException.ThrowIfNull(services.Ransom);
        ArgumentNullException.ThrowIfNull(services.Present);
        ArgumentNullException.ThrowIfNull(services.Hall);
        ArgumentNullException.ThrowIfNull(services.Autosave);
        ArgumentNullException.ThrowIfNull(services.Autosave.Services);
        ArgumentNullException.ThrowIfNull(services.Autosave.Services.Storage);
        ArgumentNullException.ThrowIfNull(services.Autosave.Services.Rename);
        ArgumentNullException.ThrowIfNull(services.Autosave.Services.ChangeDirectory);
        ArgumentNullException.ThrowIfNull(services.Autosave.Services.Label);
        ArgumentException.ThrowIfNullOrEmpty(services.Autosave.Directory);
        string home = services.HomeDirectory ?? services.Autosave.Directory;
        ArgumentException.ThrowIfNullOrEmpty(home);
        if (home.Contains('\0'))
        { throw new ArgumentException("Content home cannot contain NUL", nameof(services)); }
        var process = new ProcessContext
        { OrdinaryPreferences = preferences.Ordinary, MultiplayerPreferences = preferences.Multiplayer };
        PreferenceFiles.ReplaceImported(process, preferences.ImportedOrdinary);
        var runtime = new SessionRuntime(process, identity);
        SinglePlayerSession? session = null;
        try
        {
            var files = new ClassicFileState();
            files.Text.Home = files.Text.Working = files.Text.Search = home;
            var random = new GameplayRandom(seeds.Gameplay, call);
            var selectedSetup = services.Setup with
            {
                LoadContent = () => native?.Load(runtime, services.RuleHooks)
                    ?? SinglePlayerRules.Bind(services.Bundle, services.Setup.LoadContent(), services.RuleHooks),
                Acceleration = native is null ? services.Setup.Acceleration : new(native.Names)
            };
            if (!ClassicWorldEntry.Enter(runtime, files, random, call + "/setup", choice, services.Values.Calendar, selectedSetup))
            { runtime.Dispose(); return null; }
            int human = runtime.World.Multiplayer.LocalHuman;
            if (human is < 1 or >= EntityLimits.Civilizations || runtime.World.Globals.HumanPlayers != CivilizationSet.Only(human))
            { throw new InvalidOperationException("Generated single-player play requires exactly one human civilization"); }
            var content = services.LoadGameplay(runtime, files.Starts) with { Values = services.Values, Starts = files.Starts };
            var binding = native?.Bind(runtime);
            if (binding is not null)
            {
                content = binding.Gameplay(content, runtime.Process.Rules.Definitions.Snapshot());
                binding = binding with { InitialCityContent = false };
            }
            var ruleIdentity = GameRuleIdentityContent.Create(services.Bundle, runtime.Process.Rules.Definitions);
            var autosave = binding is null ? SinglePlayerRules.Autosave(services.Bundle, ruleIdentity, services.Autosave, runtime)
                : binding.Autosave(services.Autosave, ruleIdentity, runtime);
            files.ScenarioDirectory = home;
            ParticipantId? participant = null;
            ParticipantId Recipient(int civilization) => participant is { } seat && civilization == runtime.Participant(seat).Civilization.Value
                ? seat : throw new InvalidOperationException("No human participant owns this recipient");
            runtime.World.TurnLoopActive = true;
            session = new(runtime, random, new(seeds.PresentationContent, call), content, services.Movement, services.Ransom,
                current =>
                {
                    var presentation = services.Present(runtime, current, Recipient,
                        () => session?.Gameplay ?? throw new InvalidOperationException("Gameplay is available only after session construction"));
                    return presentation with
                    {
                        Civilization = presentation.Civilization with
                        { Autosave = (context, civilization) => ClassicAutosave.Run(context, files, autosave, civilization) }
                    };
                }, Recipient, services.Setup.Parameters.Preferences, new(), services.Hall,
                process.OrdinaryPreferences.AcceleratedStart, call + "/play");
            participant = runtime.AddParticipant(new((byte)human));
            var player = runtime.Bind(participant.Value, ControllerKind.Frontend);
            return new(runtime, session, files, participant.Value, player, services.Bundle, ruleIdentity, binding, continuationCall: call);
        }
        catch
        {
            try
            { runtime.Dispose(); }
            finally { session?.Dispose(); }
            throw;
        }
    }

    private void CheckAlive() => ObjectDisposedException.ThrowIf(disposed, this);
    public IPlayerClient Bind(ControllerKind kind) { CheckAlive(); return runtime.Bind(participant, kind); }
    public void Revoke(ClientIdentity identity)
    {
        CheckAlive();
        var primary = Player.Identity;
        if (identity.Runtime == primary.Runtime && identity.Session == primary.Session
            && identity.Participant == participant && identity.Controller != primary.Controller)
        { runtime.Revoke(identity.Controller); }
    }
    public bool AdvanceOne() { CheckAlive(); return runtime.AdvanceOne(); }
    public bool RetireCommand(CommandId command) { CheckAlive(); return runtime.RetireCommand(command); }
    public void RequestStop()
    {
        CheckAlive();
        if (runtime.ContentEditing)
        { throw new InvalidOperationException("Close content editing before stopping play"); }
        ownerWorkStarted = true;
        var replayView = runtime.SinglePlayerRecorder?.CaptureView();
        session.RequestStop();
        runtime.SinglePlayerRecorder?.Record(new SinglePlayerReplayInput.Stop(), replayView);
    }
    public CoreSaveStatus SaveClassic(string path, IFileStorage storage) => Save(path, storage, continuation: false);

    /// <summary>S03 §7 / F06 §5 trusted classic scenario export. Writer preparation is retained
    /// even on output failure; adjacent event/rule/asset files are separate resources.</summary>
    public CoreSaveStatus ExportScenario(string path, IFileStorage storage)
    {
        CheckAlive();
        var status = Editor.Status;
        if (!status.Available || !status.Enabled)
        { throw new InvalidOperationException("Enable editing and finish the current game operation before exporting a scenario"); }
        return Save(path, storage, continuation: false, scenarioExport: true);
    }

    /// <summary>F06 §4 trusted raw map export, preserving starts and tile metadata without
    /// game-save preparation. The selected destination is used exactly as supplied.</summary>
    public CoreSaveStatus ExportMap(string path, IFileStorage storage)
    {
        CheckAlive();
        var status = Editor.Status;
        if (!status.Available || !status.Enabled)
        { throw new InvalidOperationException("Enable editing and finish the current game operation before exporting a map"); }
        return Save(path, storage, continuation: false, mapExport: true);
    }

    private CoreSaveStatus WriteMap(string path, IFileStorage storage)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(storage);
        if (path.Contains('\0'))
        { throw new ArgumentException("Map path must not contain NUL", nameof(path)); }
        using var pin = runtime.PinWorld();
        var image = new OpenCiv2.IO.ByteWriter();
        bool Append(ReadOnlySpan<byte> item)
        { image.Append(item); return true; }
        var compatibility = files.RecordBytes?.For(runtime.World.Lifetime) ?? RecordCompatibility.Find(runtime.World.Lifetime);
        ClassicLive.WriteMapItems(Append, MapStream.Raw, runtime.World.Map, files.Starts, compatibility?.Map);
        using var output = storage.Replace(path);
        if (output is null)
        { return CoreSaveStatus.Output; }
        bool written = output.Item(image.ToArray());
        bool closed = output.Close();
        return written && closed ? CoreSaveStatus.Success : CoreSaveStatus.Output;
    }

    /// <summary>Persist selected rule sources outside classic reserved bytes. F06 world
    /// import and host-selected RNG seeds still define resume; this is not a VM checkpoint.</summary>
    public CoreSaveStatus SaveContinuation(string path, IFileStorage storage)
    {
        if (!path.EndsWith(".oc2save", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Rule continuations require the .oc2save extension", nameof(path));
        }

        return Save(path, storage, continuation: true);
    }

    private CoreSaveStatus Save(string path, IFileStorage storage, bool continuation, bool scenarioExport = false, bool mapExport = false)
    {
        CheckAlive();
        if (!Ready)
        { throw new InvalidOperationException("Complete loading before saving the game"); }
        if (continuation && (runtime.ScenarioAuthorityUsed || ScenarioScriptsEnabled))
        { throw new NotSupportedException("Scenario task/grant continuation is not yet encoded; use explicit classic recovery export or restart"); }
        CoreSaveStatus Write(IFileStorage target) => mapExport ? WriteMap(path, target) : continuation && nativeScenario is not null
            ? ClassicGameFiles.SaveWithoutEvents(runtime, files, path, nativeScenario.Storage(target, RuleIdentity, runtime))
            : ClassicGameFiles.Save(runtime, files, path, scenarioExport,
                continuation ? new RuleContinuationStorage(target, RuleIdentity, bundle, rules: () => runtime.Process.Rules) : target);
        ownerWorkStarted = true;
        if (runtime.SinglePlayerRecorder is not { } recorder)
        {
            return Write(storage);
        }

        var replayView = recorder.CaptureView();
        using var observed = new ReplaySaveStorage(storage);
        try
        {
            var result = Write(observed);
            recorder.Record(new SinglePlayerReplayInput.Save(path, result switch
            {
                CoreSaveStatus.Success => ReplaySaveStatus.Success,
                CoreSaveStatus.Output => ReplaySaveStatus.Output,
                _ => throw new InvalidOperationException("Unknown replay save status.")
            }, observed.AttemptedSha256())
            { RuleContinuation = continuation, ScenarioExport = scenarioExport, MapExport = mapExport }, replayView);
            return result;
        }
        catch { recorder.Invalidate(); throw; }
    }
    public void Dispose()
    {
        if (disposed)
        { return; }
        advanceRuleEditorPort?.CancelForDisposal();
        improvementRuleEditorPort?.CancelForDisposal();
        unitRuleEditorPort?.CancelForDisposal();
        cosmicRuleEditorPort?.CancelForDisposal();
        tribeRuleEditorPort?.CancelForDisposal();
        terrainRuleEditorPort?.CancelForDisposal();
        eventEditorPort?.CancelForDisposal();
        disposed = true;
        try
        { runtime.Dispose(); }
        finally { session.Dispose(); }
    }
}
