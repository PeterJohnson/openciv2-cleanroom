using System.Security.Cryptography;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>Private owner archive and producer-free input journal. Not a task continuation.</summary>
public sealed record HotseatReplayDocument(OwnedList<byte> Owner, SinglePlayerReplayDocument Replay);

/// <summary>Password text is supplied by the trusted replay host, never retained in input frames.
/// Initial-owner authentication occurs independently before replay begins.</summary>
public sealed record HotseatReplayAuthentication(int Civilization, SinglePlayerReplayInput Input);

/// <summary>Trusted isolated host transcript. Observers delimit each complete input,
/// including nested command effects. They may audit services but must not mutate gameplay.
/// A timer delivery must invoke the recorded registration, not synthesize an End Turn.</summary>
public sealed record HotseatReplayHost(Action BeforeInput, Action AfterInput, Action<ulong> TimerCallback,
    Action<bool>? TimerControl = null);

public sealed class HotseatReplayRecording : IDisposable
{
    private readonly HotseatGame game;
    private readonly OwnedList<byte> owner;
    private readonly SinglePlayerReplayInitialization initialization;
    internal SinglePlayerReplayRecorder Recorder { get; }
    private bool disposed;
    internal HotseatReplayRecording(HotseatGame game, OwnedList<byte> owner,
        SinglePlayerReplayInitialization initialization, SinglePlayerReplayRecorder recorder)
    { this.game = game; this.owner = owner; this.initialization = initialization; Recorder = recorder; }
    public HotseatReplayDocument Capture()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return new(owner, new(initialization, Recorder.Capture()));
    }
    public void Dispose()
    {
        if (!disposed)
        { disposed = true; game.EndReplayJournal(Recorder); }
    }
}

public sealed partial class HotseatGame
{
    /// <summary>Begin at an authenticated native scenario checkpoint. The host binds all
    /// external services and presentation state; no task interpreter is captured or replayed.</summary>
    public HotseatReplayRecording BeginReplayRecording(string engineSha256, string servicesSha256,
        string producerSha256, Func<SinglePlayerReplayView>? captureView = null,
        int maximumFrames = 65536, int maximumBytes = 67108864, HotseatReplayHost? host = null,
        OwnedList<ClientIdentity>? initialPlayers = null)
    {
        RequireRunning();
        if (runtime.SinglePlayerRecorder is not null)
        { throw new InvalidOperationException("A replay journal is already active"); }
        var owner = new OwnedList<byte>(NativeHotseatOwnerStateCodec.Encode(CaptureNativeScenarioOwner(initialPlayers ?? OwnedList<ClientIdentity>.Empty)));
        var initialization = HotseatReplay.Initialization(owner, engineSha256, servicesSha256);
        var recorder = BeginReplayJournal(SinglePlayerReplayCodec.InitializationSha256(initialization), producerSha256,
            captureView, maximumFrames, maximumBytes, host, initialPlayers);
        return new(this, owner, initialization, recorder);
    }
    internal SinglePlayerReplayRecorder BeginReplayJournal(string initialization, string producer,
        Func<SinglePlayerReplayView>? captureView, int maximumFrames = 65536, int maximumBytes = 67108864, HotseatReplayHost? host = null,
        OwnedList<ClientIdentity>? initialPlayers = null)
    {
        RequireRunning();
        if (!CanCaptureNativeScenarioOwnerWithPlayers(initialPlayers ?? OwnedList<ClientIdentity>.Empty) || runtime.SinglePlayerRecorder is not null)
        { throw new InvalidOperationException("Hotseat replay requires an authenticated supported owner without a journal"); }
        return runtime.BeginHotseatReplay(this, initialization, producer, captureView, maximumFrames, maximumBytes, host);
    }
    /// <summary>Deliver a real serialized host timer callback as one audited owner input.
    /// Nested window replies and publication remain part of this same delivery.</summary>
    public void DispatchTimerCallback(ulong registration, Action callback)
    {
        RequireRunning();
        ArgumentNullException.ThrowIfNull(callback);
        if (registration == 0)
        { throw new ArgumentOutOfRangeException(nameof(registration)); }
        _ = ReplayOwner(() => { callback(); return true; }, _ => new SinglePlayerReplayInput.HotseatTimerCallback(registration));
    }
    public void DispatchTimerControl(bool resume, Action action)
    {
        RequireRunning();
        ArgumentNullException.ThrowIfNull(action);
        _ = ReplayOwner(() => { action(); return true; }, _ => new SinglePlayerReplayInput.HotseatTimerControl(resume));
    }
    internal void ReplayTimeout(InteractionId interaction) => runtime.ReplayTimeout(interaction);
    internal void EndReplayJournal(SinglePlayerReplayRecorder recorder) => runtime.EndNativeReplayJournal(recorder);
    private T ReplayOwner<T>(Func<T> action, Func<T, SinglePlayerReplayInput> input)
        => runtime.SinglePlayerRecorder is { Hotseat: true } recorder ? recorder.OwnerInput(action, input) : action();

    internal string ReplayOwnerAudit(RuntimeState state)
    {
        // Include the complete mutable world/process, authority/queue, and owner transitions.
        // Wall-clock timer sampling is supplied by the isolated host, not replayed as a password or UI action.
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(NativeWorldCodec.Encode(runtime.World, runtime.Process));
        void Text(string value)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(value);
            Span<byte> length = stackalloc byte[4];
            System.Buffers.Binary.BinaryPrimitives.WriteInt32LittleEndian(length, bytes.Length);
            hash.AppendData(length);
            hash.AppendData(bytes);
        }
        Text(ReplayAudit.Scenario(state, ActivatedScenarioScripts));
        foreach (var lease in state.Leases.Values.OrderBy(l => l.Identity.Controller.Value))
        {
            Text(FormattableString.Invariant($"lease|{lease.Identity.Controller.Value}|{lease.SubmissionCursor}|{lease.Updates.Count}"));
            foreach (var update in lease.Updates)
            { Text(FormattableString.Invariant($"{update.Correlation.Command.Value}|{update.Status}|{update.Code}|{update.Interaction?.Id.Value}|{update.Committed.Count}")); }
            foreach (var delivered in lease.DeliveredEffects.OrderBy(p => p.Key.Value))
            { Text(FormattableString.Invariant($"{delivered.Key.Value}|{delivered.Value}")); }
        }
        Text(FormattableString.Invariant($"{normalSeat?.Value}|{temporaryAccess}|{returning}|{round?.Value}|{accessInteraction?.Value}|{Player?.Identity.Controller.Value}|{closed}|{Failure}"));
        foreach (var retired in retiredRounds)
        { Text(retired.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)); }
        if (PendingAccess is { } access)
        { Text(FormattableString.Invariant($"access|{access.Civilization.Value}|{access.PasswordRequired}|{access.IncorrectPassword}")); Text(access.Leader); }
        if (PendingHandoff is { } handoff)
        { Text(FormattableString.Invariant($"handoff|{handoff.Civilization}|{handoff.Human}|{handoff.ReadyForReply}|{handoff.Decision?.Phase}|{handoff.Decision?.Civilization}|{handoff.Decision?.IncorrectPassword}")); }
        return Convert.ToHexStringLower(hash.GetHashAndReset());
    }
}

public sealed partial class SessionRuntime
{
    internal SinglePlayerReplayRecorder BeginHotseatReplay(HotseatGame game, string initialization, string producer,
        Func<SinglePlayerReplayView>? captureView, int maximumFrames, int maximumBytes, HotseatReplayHost? host)
    {
        if (state.SinglePlayer is not null || state.LocalGameplay is not HotseatSession || state.SingleReplay is not null || state.Replay is not null)
        { throw new InvalidOperationException("Hotseat replay requires an isolated owner"); }
        var recorder = new SinglePlayerReplayRecorder(() => new(state.Session.Value,
            game.Player?.Identity.Observer.Value ?? 0, state.Revision, state.NextCommand, state.NextInteraction,
            state.NextController, ReplayAudit.Random(state.Gameplay!), ReplayAudit.Random(state.Presentation!),
            ReplayAudit.Commands(state), game.Ready, game.NeedsInput, game.Stopped, game.CompletedRounds)
        { ScenarioSha256 = game.ReplayOwnerAudit(state) }, () => game.Busy, () => game.RuleIdentity,
            initialization, producer, maximumFrames, maximumBytes, captureView, false, true, true, host);
        state.SingleReplay = recorder;
        return recorder;
    }
}

public static class HotseatReplay
{
    internal static bool Supports(SinglePlayerReplayInput input) => input is SinglePlayerReplayInput.HotseatAdvance
        or SinglePlayerReplayInput.HotseatAccess or SinglePlayerReplayInput.HotseatHandoff or SinglePlayerReplayInput.HotseatRetire or SinglePlayerReplayInput.HotseatUpdates or SinglePlayerReplayInput.HotseatTimerCallback or SinglePlayerReplayInput.HotseatTimerControl
        or SinglePlayerReplayInput.ScenarioBind { TaskId: not null } or SinglePlayerReplayInput.ScenarioSubmit
        or SinglePlayerReplayInput.ScenarioCancel or SinglePlayerReplayInput.ScenarioRevoke
        or SinglePlayerReplayInput.Bind or SinglePlayerReplayInput.Revoke
        or SinglePlayerReplayInput.Command { Step: LocalReplayStep.Submit or LocalReplayStep.Reply or LocalReplayStep.TextReply or LocalReplayStep.Cancel or LocalReplayStep.Timeout };

    internal static SinglePlayerReplayInitialization Initialization(OwnedList<byte> owner, string engine, string services)
        => NativeScenarioReplay.Initialization(owner, engine, services) with { Profile = "native-hotseat-owner/1" };

    /// <summary>Run against the independently restored and authenticated owner and isolated services.
    /// The caller approves initial scenario authority during restoration and any new bindings here.
    /// No recorded path is opened and no producer interpreter executes. On divergence the caller
    /// must discard the candidate owner; it must never replace a live game.</summary>
    public static void Run(HotseatReplayDocument document, HotseatGame game, string engineSha256, string servicesSha256,
        OwnedList<IScenarioClient> initialScenarios, OwnedList<SinglePlayerReplayInput.ScenarioBind> authorizedBindings,
        Func<HotseatReplayAuthentication, string?> password, SinglePlayerReplayViewHost? viewHost = null, HotseatReplayHost? host = null,
        OwnedList<IPlayerClient>? initialPlayers = null)
    {
        ArgumentNullException.ThrowIfNull(password);
        _ = HotseatReplayCodec.Encode(document);
        var replay = document.Replay;
        var tape = replay.Tape;
        if (host is null && tape.Frames.Any(f => f.Input is SinglePlayerReplayInput.HotseatTimerCallback))
        { throw new InvalidDataException("Hotseat timer replay requires its recorded host services"); }
        if (host?.TimerControl is null && tape.Frames.Any(f => f.Input is SinglePlayerReplayInput.HotseatTimerControl))
        { throw new InvalidDataException("Hotseat timer replay requires its outer view controls"); }
        if (replay.Initialization != Initialization(document.Owner, engineSha256, servicesSha256)
            || !authorizedBindings.Equals(new OwnedList<SinglePlayerReplayInput.ScenarioBind>(tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.ScenarioBind>())))
        { throw new InvalidDataException("Hotseat replay environment or new authority was not approved"); }
        bool views = tape.Frames.Any(f => f.View is not null);
        if (views && (viewHost is null || tape.Frames.Any(f => f.View is null)))
        { throw new InvalidDataException("Hotseat replay requires its complete host view"); }
        if (tape.RulesSha256 != GameRuleIdentityContent.Fingerprint(game.RuleIdentity))
        { throw new InvalidDataException("Hotseat replay rules changed"); }
        var owner = NativeHotseatOwnerStateCodec.Decode(document.Owner.ToArray());
        if (!owner.ScenarioAuthorizations.Equals(new OwnedList<ScenarioAuthorization>(initialScenarios
            .OrderBy(s => s.Identity.Controller.Value).Select(s => new ScenarioAuthorization(s.Identity, s.Grant)))))
        { throw new InvalidDataException("Hotseat replay initial scenario authority changed"); }
        var scenarios = initialScenarios.ToDictionary(s => s.Identity.Controller);
        initialPlayers ??= OwnedList<IPlayerClient>.Empty;
        var playerIdentities = new OwnedList<ClientIdentity>(initialPlayers.OrderBy(p => p.Identity.Controller.Value).Select(p => p.Identity));
        if (!owner.PlayerAuthorizations.Equals(playerIdentities))
        { throw new InvalidDataException("Hotseat replay initial player authority changed"); }
        var clients = initialPlayers.ToDictionary(p => p.Identity.Controller);
        IPlayerClient Client(ControllerId? id) => id is { } key && clients.TryGetValue(key, out var client)
            ? client : throw new InvalidDataException("Replay player controller is unavailable");
        IScenarioClient Scenario(ControllerId id) => scenarios.GetValueOrDefault(id)
            ?? throw new InvalidDataException("Replay scenario controller is unavailable");
        var observed = game.BeginReplayJournal(tape.InitializationSha256, tape.ScriptSha256, views ? viewHost!.Capture : null,
            host: host, initialPlayers: playerIdentities);
        try
        {
            if (observed.Initial != tape.Initial)
            { throw new InvalidDataException("Hotseat replay initial boundary changed"); }
            for (int i = 0; i < tape.Frames.Count; ++i)
            {
                var expected = tape.Frames[i];
                if (expected.View is { } view)
                {
                    viewHost!.Restore(view);
                    if (viewHost.Capture() != view)
                    { throw new InvalidDataException("Hotseat replay host view diverged"); }
                }
                if (game.Player is { } frontend)
                { clients[frontend.Identity.Controller] = frontend; }
                switch (expected.Input)
                {
                    case SinglePlayerReplayInput.HotseatTimerCallback timer:
                        game.DispatchTimerCallback(timer.Registration, () => host!.TimerCallback(timer.Registration));
                        break;
                    case SinglePlayerReplayInput.HotseatTimerControl control:
                        game.DispatchTimerControl(control.Resume, () => host!.TimerControl!(control.Resume));
                        break;
                    case SinglePlayerReplayInput.HotseatAdvance:
                        game.AdvanceOne();
                        break;
                    case SinglePlayerReplayInput.HotseatAccess access:
                        var pending = game.PendingAccess ?? throw new InvalidDataException("Missing private-access prompt");
                        game.AnswerAccess(pending, access.Accepted,
                            access.PasswordSupplied ? password(new(pending.Civilization.Value, access)) : null);
                        break;
                    case SinglePlayerReplayInput.HotseatHandoff handoff:
                        var pendingHandoff = game.PendingHandoff ?? throw new InvalidDataException("Missing handoff prompt");
                        game.AnswerHandoff(pendingHandoff, new(handoff.Accepted,
                            handoff.PasswordSupplied ? password(new(pendingHandoff.Civilization, handoff)) : null));
                        break;
                    case SinglePlayerReplayInput.HotseatUpdates updates:
                        Client(updates.Controller).Updates();
                        break;
                    case SinglePlayerReplayInput.HotseatRetire retire:
                        game.RetireCommand(retire.Id);
                        break;
                    case SinglePlayerReplayInput.ScenarioBind bind:
                        var scenario = bind.TaskId is { } task ? game.BindDeclaredScenarioScript(task)
                            : throw new InvalidDataException("Hotseat replay only activates declared tasks");
                        if (scenario.Identity.Controller != bind.Controller || !scenarios.TryAdd(bind.Controller, scenario))
                        { throw new InvalidDataException("Hotseat scenario binding diverged"); }
                        break;
                    case SinglePlayerReplayInput.ScenarioSubmit submit:
                        Scenario(submit.Controller).Submit(submit.Request);
                        break;
                    case SinglePlayerReplayInput.ScenarioCancel cancel:
                        Scenario(cancel.Controller).Cancel(cancel.Id);
                        break;
                    case SinglePlayerReplayInput.ScenarioRevoke revoke:
                        game.Revoke(Scenario(revoke.Controller).Identity);
                        scenarios.Remove(revoke.Controller);
                        break;
                    case SinglePlayerReplayInput.Bind bind:
                        var bound = game.Bind(bind.Kind);
                        if (bound.Identity.Controller != bind.Controller || !clients.TryAdd(bind.Controller, bound))
                        { throw new InvalidDataException("Hotseat player binding diverged"); }
                        break;
                    case SinglePlayerReplayInput.Revoke revoke:
                        game.Revoke(Client(revoke.Controller).Identity);
                        clients.Remove(revoke.Controller);
                        break;
                    case SinglePlayerReplayInput.Command { Step: LocalReplayStep.Submit submit } command:
                        Client(command.Controller).Submit(submit.Request);
                        break;
                    case SinglePlayerReplayInput.Command { Step: LocalReplayStep.Reply reply } command:
                        Client(command.Controller).Reply(reply.Interaction, reply.Choice);
                        break;
                    case SinglePlayerReplayInput.Command { Step: LocalReplayStep.TextReply reply } command:
                        Client(command.Controller).Reply(reply.Interaction, reply.Choice, reply.Text);
                        break;
                    case SinglePlayerReplayInput.Command { Step: LocalReplayStep.Cancel cancel } command:
                        Client(command.Controller).Cancel(cancel.Command);
                        break;
                    case SinglePlayerReplayInput.Command { Step: LocalReplayStep.Timeout timeout }:
                        game.ReplayTimeout(timeout.Interaction);
                        break;
                    default:
                        throw new InvalidDataException("Unsupported hotseat replay input");
                }
                if (observed.Count != i + 1 || observed.Last != expected)
                { throw new InvalidDataException($"Hotseat replay diverged at frame {i + 1} ({expected.Input.GetType().Name}); observed {observed.Count} frames"); }
            }
            _ = observed.Capture();
        }
        finally { game.EndReplayJournal(observed); }
    }
}
