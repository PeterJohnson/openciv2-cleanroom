using System.Security.Cryptography;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

/// <summary>Explicit replay permission, independent of the recorded task's old approval.
/// Passwords are supplied again and never inferred from saved authentication data.</summary>
public sealed record DesktopHotseatReplayConsent(
    Func<OwnedList<ScenarioAuthorization>, OwnedList<SinglePlayerReplayInput.ScenarioBind>, bool> Approve,
    Func<HotseatReplayAuthentication, string?> Password,
    Func<OwnedList<ClientIdentity>, bool>? ApprovePlayers = null);

internal sealed class DesktopHotseatReplay(string producer) : IDisposable
{
    internal const string Profile = "desktop-hotseat-owner/1";
    internal const string TimedProfile = "desktop-hotseat-owner/2";
    private ReplayGameStorage? storage;
    private SessionRuntime? runtime;
    private HotseatReplayRecording? journal;
    private DesktopReplayTimer? timers;
    private byte[]? external, completed;
    private string? failure;
    internal DesktopGameStorage Initialize(string directory) => (storage = ReplayGameStorage.CaptureNative(directory)).Ports;
    internal void Bind(SessionRuntime value) => runtime = value;
    internal void Attach(HotseatDesktopGame owner, ClassicGameplayResources resources, bool prepare,
        SinglePlayerDesktopPresentation presentation)
    {
        if (runtime!.World.Multiplayer.Saved.TurnTimeLimit != 0)
        {
            timers = new(() => new(owner.ReplayTimerState, owner.ReplayTimerSuspended), owner.DispatchReplayTimer, owner.TurnClock);
            owner.ConfigureReplayTimer(timers.Clock, timers.Schedule);
        }
        void Begin()
        {
            if (failure is not null)
            { return; }
            try
            {
                if (timers is null && runtime!.World.Multiplayer.Saved.TurnTimeLimit != 0)
                { throw new NotSupportedException("Enabled hotseat timers require recorded clock inputs; this replay profile is untimed"); }
                if (journal is not null || !owner.CanRecordReplay)
                { return; }
                timers?.Begin();
                external = DesktopHotseatReplayCodec.Environment(new DesktopHotseatReplayEnvironment(resources, prepare, storage!.Root,
                    storage.CaptureFiles(), presentation.CaptureReplayView())
                { Timer = timers?.Initial });
                journal = owner.BeginReplayRecording(DesktopReplaySegment.EngineIdentity(timers is null ? Profile : TimedProfile),
                    ContentIdentity.Sha256(external), producer, timers?.Host());
            }
            catch (Exception e) when (e is not OutOfMemoryException) { failure = e.Message; }
        }
        owner.Installed += Begin;
        owner.ExecutionBoundary += Begin;
        owner.Disposing += () =>
        {
            Begin();
            try
            {
                if (failure is not null || journal is null || !storage!.Valid)
                { throw new InvalidOperationException(failure ?? "Hotseat recording has no supported native checkpoint or its storage failed"); }
                var document = journal.Capture();
                byte[]? timerFrames = timers is null ? null : DesktopReplayTimerCodec.Frames(timers.Complete());
                completed = DesktopHotseatReplayCodec.Encode(document, external!,
                    SHA256.HashData(NativeWorldCodec.Encode(runtime!.World, runtime.Process)), timerFrames);
            }
            catch (Exception e) when (e is not OutOfMemoryException) { failure = e.Message; }
        };
    }
    internal byte[] Capture() => completed ?? throw new InvalidOperationException("Hotseat recording was not completed: " + failure);
    public void Dispose() { journal?.Dispose(); completed = null; }

    internal static byte[] Replay(ReadOnlySpan<byte> bytes, IRuleHookCompiler? hooks, DesktopHotseatReplayConsent? consent)
    {
        var (document, external, expectedWorld, timerBytes) = DesktopHotseatReplayCodec.Decode(bytes);
        var environment = DesktopHotseatReplayCodec.Environment(external);
        if ((environment.Timer is null) != (timerBytes is null))
        { throw new InvalidDataException("Hotseat timer state and transcript must be supplied together"); }
        var timerFrames = timerBytes is null ? null : DesktopReplayTimerCodec.Frames(timerBytes);
        if (timerFrames is not null && timerFrames.Count != document.Replay.Tape.Frames.Count)
        { throw new InvalidDataException("Hotseat timer transcript does not cover every input"); }
        string engine = DesktopReplaySegment.EngineIdentity(timerFrames is null ? Profile : TimedProfile), servicesHash = ContentIdentity.Sha256(external);
        if (document.Replay.Initialization.EngineSha256 != engine
            || document.Replay.Initialization.Parameters[0].Value is not CommandValue.Text service || service.Value != servicesHash)
        { throw new InvalidDataException("Hotseat replay engine or captured services changed"); }
        var saved = NativeHotseatOwnerStateCodec.Decode(document.Owner.ToArray());
        var bindings = new OwnedList<SinglePlayerReplayInput.ScenarioBind>(document.Replay.Tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.ScenarioBind>());
        if (consent is null || !consent.Approve(saved.ScenarioAuthorizations, bindings))
        { throw new InvalidDataException("Private hotseat replay requires explicit scenario authority approval and credentials"); }
        if (saved.PlayerAuthorizations.Count != 0 && consent.ApprovePlayers?.Invoke(saved.PlayerAuthorizations) != true)
        { throw new InvalidDataException("Private hotseat replay requires explicit initial player authority approval"); }
        var storage = new ReplayGameStorage(environment.StorageRoot, environment.Storage);
        var bundle = saved.ReadGameplay();
        var presentation = new SinglePlayerDesktopPresentation();
        presentation.RestoreReplayView(environment.View);
        var waves = new DesktopReplayWaves();
        waves.RetainInputs(environment.Resources);
        using var content = new DesktopClassicGameplayContent(environment.Resources,
            new DesktopCapturedMedia(environment.Resources.Working, environment.Resources.ScenarioDirectory,
                environment.Resources.MediaHome, waves.Capture()));
        SessionRuntime? runtime = null;
        HotseatGame? game = null;
        InteractionSpec? intelligence = null;
        var concealedCursor = environment.View.Cursor;
        bool concealed = true, restoring = true;
        TurnTimer? timer = null;
        DesktopReplayTimer? timerReplay = null;
        bool timerSuspended = false;
        InteractionSpec Track(InteractionSpec spec)
        { intelligence = spec; return spec; }
        void CloseCity()
        {
            if (timerFrames is null && runtime!.World.Multiplayer.Saved.TurnTimeLimit != 0)
            { throw new InvalidDataException("Enabled timer is outside the hotseat replay profile"); }
            presentation.PendingCity = null;
            if (game?.Decision?.Interaction is { Spec.CityReport: not null } decision)
            { game.Player!.Reply(decision.Id, 0); }
        }
        void CloseIntelligence()
        {
            if (game?.Decision?.Interaction is { } decision && ReferenceEquals(decision.Spec, intelligence))
            { game.Player!.Reply(decision.Id, 0); }
        }
        void TimerCallback(Action callback)
        {
            bool enabled = runtime!.World.Multiplayer.Saved.TurnTimeLimit != 0;
            bool active = runtime.World.PlayerPhaseActive;
            callback();
            if (enabled)
            {
                game!.CloseExpiredCouncil();
                if (runtime.World.PlayerPhaseActive != active)
                { runtime.Publish(); }
            }
        }
        var services = new LoadedSinglePlayerServices(environment.Resources.Context.Home,
            (_, _) => throw new InvalidOperationException("Hotseat replay cannot run F06 loading"), bundle.Values,
            (candidate, files) =>
            {
                runtime = candidate;
                timer = new(candidate.World, new(() => timerFrames is null ? 0 : timerReplay!.Clock(),
                    (delay, callback) => timerFrames is null ? new Registration() : timerReplay!.Schedule(delay, () => TimerCallback(callback)), CloseCity,
                    CloseIntelligence, () => { }, () => { }, () => { }, () => { }, () => { }, _ => { },
                    _ => throw new InvalidOperationException("Hotseat replay cannot broadcast timers")));
                if (timerFrames is null && candidate.World.Multiplayer.Saved.TurnTimeLimit != 0)
                { throw new InvalidDataException("Enabled timer is outside the hotseat replay profile"); }
                return content.Load(candidate, files.Starts, bundle, files.RecordBytes?.Map ?? new(candidate.World.Map),
                    environment.PrepareScenarioText, saved.NativeScenarioId is not null);
            }, new(new(false), 0, 0, "", "Diplomat", ""), content,
            (candidate, current, recipient, gameplay) =>
            {
                var original = presentation.Create(candidate, current, recipient, gameplay);
                return original with
                {
                    View = () => concealed && game?.Player is null ? new(concealedCursor, null) : original.View(),
                    Rounds = original.Rounds with { StopTimer = () => timer!.Stop() },
                    Intelligence = visit => Track(original.Intelligence(visit)),
                    Visit = visit => visit.Kind == CityEspionageVisitKind.Intelligence ? Track(original.Visit(visit)) : original.Visit(visit)
                };
            }, new ClassicPreferenceWriter(storage), new(storage),
            new(storage.Root, new(storage, storage.Ports.Rename, storage.Ports.ChangeDirectory, () => "Auto")))
        { Bundle = bundle, RuleHooks = hooks };
        HotseatGameEffects effects = new(() =>
        {
            if (!concealed || game?.Player is not null)
            { concealedCursor = presentation.Cursor; }
            concealed = true;
            presentation.ClearPrivateView();
        }, result =>
        {
            concealedCursor = result.CenterAndCursor ?? concealedCursor;
            presentation.Cursor = concealedCursor;
            if (result.RemainingSeconds is { } seconds)
            { timer!.Seconds = seconds; }
            timer!.Shown = runtime!.World.Multiplayer.Saved.TurnTimeLimit != 0;
            concealed = false;
        }, () => timer!.Start(), () => timer!.Stop(), () => { }, () => { if (!restoring) { timer!.Resume(); } });
        using var restored = HotseatGame.RestoreNativeOwner(saved, new(services, effects), new SystemPlatformClock(),
            authorizedPlayers: saved.PlayerAuthorizations,
            playWave: DesktopCapturedMedia.PlayNativeWave, playMusic: _ => { }, authorizedScenarios: saved.ScenarioAuthorizations);
        using var replayTimer = timer;
        game = restored;
        var access = game.PendingAccess ?? throw new InvalidDataException("Hotseat replay has no initial authentication prompt");
        if (!game.AnswerAccess(access, true, access.PasswordRequired
            ? consent.Password(new(access.Civilization.Value, new SinglePlayerReplayInput.HotseatAccess(true, true, true))) : null))
        { throw new InvalidDataException("Hotseat replay initial authentication failed"); }
        restoring = false;
        concealed = false;
        presentation.RestoreReplayView(environment.View);
        var initial = new OwnedList<IScenarioClient>(game.ActivatedScenarioScripts.Select(game.RestoreDeclaredScenarioScript));
        var players = new OwnedList<IPlayerClient>(saved.PlayerAuthorizations.Select(game.RestorePlayerBinding));
        if (environment.Timer is { } initialTimer)
        {
            timerSuspended = initialTimer.Boundary.Suspended;
            timerReplay = new(initialTimer, timerFrames!, () => new(timer!.InspectReplay(), timerSuspended),
                () => TimerCallback(timer!.DeliverScheduledCallback));
            timer!.RestoreReplay(initialTimer.Boundary.Timer, timerReplay.InitialRegistration());
            timerReplay.Begin();
        }
        using var replayTimerHost = timerReplay;
        void TimerControl(bool resume)
        {
            if (resume)
            {
                if (timerSuspended)
                { timerSuspended = false; timer!.Resume(); }
            }
            else
            {
                timerSuspended = timer!.Registered;
                if (timerSuspended)
                { timer.Stop(); }
            }
        }
        HotseatReplay.Run(document, game, engine, servicesHash,
            initial, bindings, consent.Password, new(presentation.CaptureReplayView, value =>
            { presentation.RestoreReplayView(value); concealed = game.Player is null; }), timerReplay?.Host(TimerControl), players);
        timerReplay?.Complete();
        byte[] world = NativeWorldCodec.Encode(runtime!.World, runtime.Process);
        if (!storage.Valid || !SHA256.HashData(world).AsSpan().SequenceEqual(expectedWorld))
        { throw new InvalidDataException("Hotseat desktop replay final world or storage diverged"); }
        return world;
    }
    private sealed class Registration : IDisposable { public void Dispose() { } }
}
