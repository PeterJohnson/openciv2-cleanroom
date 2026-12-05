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
    Func<HotseatReplayAuthentication, string?> Password);

internal sealed class DesktopHotseatReplay(string producer) : IDisposable
{
    internal const string Profile = "desktop-hotseat-owner/1";
    private ReplayGameStorage? storage;
    private SessionRuntime? runtime;
    private HotseatReplayRecording? journal;
    private byte[]? external, completed;
    private string? failure;
    internal DesktopGameStorage Initialize(string directory) => (storage = ReplayGameStorage.CaptureNative(directory)).Ports;
    internal void Bind(SessionRuntime value) => runtime = value;
    internal void Attach(HotseatDesktopGame owner, ClassicGameplayResources resources, bool prepare,
        SinglePlayerDesktopPresentation presentation)
    {
        void Begin()
        {
            if (failure is not null)
            { return; }
            try
            {
                if (runtime!.World.Multiplayer.Saved.TurnTimeLimit != 0)
                { throw new NotSupportedException("Enabled hotseat timers require recorded clock inputs; this replay profile is untimed"); }
                if (journal is not null || !owner.CanCaptureNativeScenarioWithPlayers(OwnedList<ClientIdentity>.Empty))
                { return; }
                external = DesktopHotseatReplayCodec.Environment(new DesktopHotseatReplayEnvironment(resources, prepare, storage!.Root,
                    storage.CaptureFiles(), presentation.CaptureReplayView()));
                journal = owner.BeginReplayRecording(DesktopReplaySegment.EngineIdentity(Profile),
                    ContentIdentity.Sha256(external), producer);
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
                completed = DesktopHotseatReplayCodec.Encode(journal.Capture(), external!,
                    SHA256.HashData(NativeWorldCodec.Encode(runtime!.World, runtime.Process)));
            }
            catch (Exception e) when (e is not OutOfMemoryException) { failure = e.Message; }
        };
    }
    internal byte[] Capture() => completed ?? throw new InvalidOperationException("Hotseat recording was not completed: " + failure);
    public void Dispose() { journal?.Dispose(); completed = null; }

    internal static byte[] Replay(ReadOnlySpan<byte> bytes, IRuleHookCompiler? hooks, DesktopHotseatReplayConsent? consent)
    {
        var (document, external, expectedWorld) = DesktopHotseatReplayCodec.Decode(bytes);
        var environment = DesktopHotseatReplayCodec.Environment(external);
        string engine = DesktopReplaySegment.EngineIdentity(Profile), servicesHash = ContentIdentity.Sha256(external);
        if (document.Replay.Initialization.EngineSha256 != engine
            || document.Replay.Initialization.Parameters[0].Value is not CommandValue.Text service || service.Value != servicesHash)
        { throw new InvalidDataException("Hotseat replay engine or captured services changed"); }
        var saved = NativeHotseatOwnerStateCodec.Decode(document.Owner.ToArray());
        var bindings = new OwnedList<SinglePlayerReplayInput.ScenarioBind>(document.Replay.Tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.ScenarioBind>());
        if (consent is null || !consent.Approve(saved.ScenarioAuthorizations, bindings))
        { throw new InvalidDataException("Private hotseat replay requires explicit scenario authority approval and credentials"); }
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
        InteractionSpec Track(InteractionSpec spec)
        { intelligence = spec; return spec; }
        void CloseCity()
        {
            if (runtime!.World.Multiplayer.Saved.TurnTimeLimit != 0)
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
        var services = new LoadedSinglePlayerServices(environment.Resources.Context.Home,
            (_, _) => throw new InvalidOperationException("Hotseat replay cannot run F06 loading"), bundle.Values,
            (candidate, files) =>
            {
                runtime = candidate;
                timer = new(candidate.World, new(() => 0, (_, _) => new Registration(), CloseCity,
                    CloseIntelligence, () => { }, () => { }, () => { }, () => { }, () => { }, _ => { },
                    _ => throw new InvalidOperationException("Hotseat replay cannot broadcast timers")));
                if (candidate.World.Multiplayer.Saved.TurnTimeLimit != 0)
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
            concealed = false;
        }, () => timer!.Start(), () => timer!.Stop(), () => { }, () => { if (!restoring) { timer!.Resume(); } });
        using var restored = HotseatGame.RestoreNativeOwner(saved, new(services, effects), new SystemPlatformClock(),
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
        HotseatReplay.Run(document, game, engine, servicesHash,
            initial, bindings, consent.Password, new(presentation.CaptureReplayView, value =>
            { presentation.RestoreReplayView(value); concealed = game.Player is null; }));
        byte[] world = NativeWorldCodec.Encode(runtime!.World, runtime.Process);
        if (!storage.Valid || !SHA256.HashData(world).AsSpan().SequenceEqual(expectedWorld))
        { throw new InvalidDataException("Hotseat desktop replay final world or storage diverged"); }
        return world;
    }
    private sealed class Registration : IDisposable { public void Dispose() { } }
}
