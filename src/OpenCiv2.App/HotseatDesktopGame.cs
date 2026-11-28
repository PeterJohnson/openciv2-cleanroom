using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.App;

/// <summary>Trusted desktop composition of the N04 owner, concealed view and N03 timer.
/// No frontend receives the runtime or another seat's player capability.</summary>
public sealed class HotseatDesktopGame : IDesktopGame
{
    private readonly SessionRuntime runtime;
    private readonly SinglePlayerDesktopPresentation presentation;
    private readonly Func<HotseatGame, CoreSaveStatus> save;
    private readonly Action release;
    private readonly Func<InteractionSpec?> intelligence;
    private readonly TurnTimer timer;
    private SinglePlayerView? view;
    private MapPoint concealedCursor;
    private bool concealed = true, stopped, disposed, suspendedTimer, installed;
    internal HotseatGame Game { get; }
    internal string Failure { get; private set; } = "";
    public IPlayerClient? Player => stopped ? null : Game.Player;
    public bool Ready => installed || !stopped && Game.Ready;
    public bool Busy => !stopped && Game.Busy;
    public bool Stopped => stopped;
    public bool CanSave => !stopped && !concealed && Game.CanSave;
    public GameRuleIdentity RuleIdentity => Game.RuleIdentity;
    public string ModeName => "Hotseat";
    public string SavePath { get; }
    public int ScenarioScriptCount => 0;
    public bool ScenarioScriptsEnabled => false;
    internal HotseatRoundHandoff? Handoff => stopped ? null : Game.PendingHandoff;
    internal HotseatPrivateAccess? Access => stopped ? null : Game.PendingAccess;
    internal HotseatPasswordChange? PasswordChange => stopped ? null : Game.PendingPasswordChange;
    internal CommandUpdate? Decision => stopped ? null : Game.Decision;
    internal string TimerText => Player is not null && timer.Shown ? $"Time remaining: {timer.Seconds} seconds" : "";
    internal string PlayerName(int civilization) => CivilizationText.Leader(runtime.World, runtime.Process.Rules, civilization)
        + " of the " + CivilizationText.Plural(runtime.World, runtime.Process.Rules, civilization);

    private HotseatDesktopGame(HotseatGame game, SessionRuntime runtime, SinglePlayerDesktopPresentation presentation,
        string path, Func<HotseatGame, CoreSaveStatus> save, Action release, Func<InteractionSpec?> intelligence)
    {
        Game = game;
        this.runtime = runtime;
        this.presentation = presentation;
        SavePath = path;
        this.save = save;
        this.release = release;
        this.intelligence = intelligence;
        concealedCursor = presentation.Cursor;
        timer = new(runtime.World, new(DesktopTurnTimer.ReadClock,
            (delay, callback) => DesktopTurnTimer.Schedule(delay, () =>
            {
                try
                { callback(); if (!stopped) { runtime.Publish(); } }
                catch (Exception error) { Stop(error.Message); }
            }), CloseCity, CloseIntelligence,
            () => { }, () => { }, // This host has no standalone throne/Civilopedia modal yet.
            () => { }, () => { }, () => { }, _ => { },
            _ => throw new InvalidOperationException("A local hotseat owner cannot send network timer messages")));
    }

    public static HotseatDesktopGame? StartNew(RuntimeId identity, Seeds seeds, PreferenceSnapshot preferences,
        Func<short, NewWorldChoice?> choose, GeneratedHotseatServices services, SinglePlayerDesktopPresentation presentation,
        string path, Func<HotseatGame, CoreSaveStatus> save, Action release) =>
        Start((effects, present) => HotseatGame.StartNew(identity, seeds, preferences, choose,
            services with { Handoff = effects, Present = present }, "desktop-hotseat"), services.Present, presentation, path, save, release);

    public static HotseatDesktopGame Load(RuntimeId identity, Seeds seeds, PreferenceSnapshot preferences,
        string selectedPath, LoadedSinglePlayerServices services, SinglePlayerDesktopPresentation presentation,
        string path, Func<HotseatGame, CoreSaveStatus> save, Action release) =>
        Start((effects, present) =>
        {
            var result = HotseatGame.LoadClassic(identity, seeds, preferences, selectedPath,
                new(services with { Present = present }, effects));
            return result.Game ?? throw new InvalidDataException("Classic save could not be read: " + result.Status);
        }, services.Present, presentation, path, save, release)!;

    public static HotseatDesktopGame? StartScenario(RuntimeId identity, Seeds seeds, PreferenceSnapshot preferences,
        ScenarioHotseatServices services, SinglePlayerDesktopPresentation presentation,
        string path, Func<HotseatGame, CoreSaveStatus> save, Action release, CancellationToken cancellation) =>
        Start((effects, present) =>
        {
            var result = HotseatGame.StartScenario(identity, seeds, preferences, services with
            { Loading = new(services.Loading.Common with { Present = present }, effects) }, cancellation, "desktop-hotseat-scenario");
            if (result.Status is { } status && status != CoreLoadStatus.Success)
            { throw new InvalidDataException("Classic scenario could not be read: " + status); }
            return result.Game;
        }, services.Loading.Common.Present, presentation, path, save, release);

    private delegate HotseatGame? CreateGame(HotseatGameEffects effects,
        Func<SessionRuntime, Func<OperationContext>, Func<int, ParticipantId>, Func<SinglePlayerGameplay>, SinglePlayerSessionPresentation> present);

    private static HotseatDesktopGame? Start(CreateGame create,
        Func<SessionRuntime, Func<OperationContext>, Func<int, ParticipantId>, Func<SinglePlayerGameplay>, SinglePlayerSessionPresentation> present,
        SinglePlayerDesktopPresentation presentation, string path, Func<HotseatGame, CoreSaveStatus> save, Action release)
    {
        HotseatDesktopGame? owner = null;
        SessionRuntime? runtime = null;
        InteractionSpec? intelligence = null;
        InteractionSpec Track(InteractionSpec spec)
        { intelligence = spec; return spec; }
        SinglePlayerSessionPresentation Present(SessionRuntime session, Func<OperationContext> current, Func<int, ParticipantId> recipient, Func<SinglePlayerGameplay> gameplay)
        {
            runtime = session;
            intelligence = null; // Scenario retries/selection compose a fresh private graph.
            var original = present(session, current, recipient, gameplay);
            return original with
            {
                View = () => owner?.ReadView() ?? original.View(),
                Rounds = original.Rounds with { StopTimer = () => owner?.timer.Stop() },
                Intelligence = visit => Track(original.Intelligence(visit)),
                Visit = visit => visit.Kind == CityEspionageVisitKind.Intelligence
                    ? Track(original.Visit(visit)) : original.Visit(visit)
            };
        }
        HotseatGameEffects effects = new(() => owner!.Conceal(), result => owner!.Apply(result),
            () => owner!.timer.Start(), () => owner!.timer.Stop(), () => { }, () => owner!.timer.Resume());
        try
        {
            var game = create(effects, Present);
            if (game is null)
            { return null; }
            try
            { return owner = new(game, runtime!, presentation, path, save, release, () => intelligence); }
            catch { game.Dispose(); throw; }
        }
        finally { if (owner is null) { release(); } }
    }
    internal void Attach(SinglePlayerView value)
    {
        if (view is not null)
        { throw new InvalidOperationException("Hotseat view already attached"); }
        view = value;
        view.Conceal();
    }
    private HumanMovementView ReadView() => new(concealed ? concealedCursor : presentation.Cursor,
        concealed ? null : presentation.SelectedCity?.Slot);
    private void Conceal()
    {
        if (!concealed)
        { concealedCursor = presentation.Cursor; }
        concealed = true;
        var attached = view ?? throw new InvalidOperationException("Attach a private desktop view before pumping hotseat");
        if (attached.DetachAutomation() is not null)
        { throw new InvalidOperationException("Hotseat automation requires per-seat task ownership"); }
        attached.Conceal();
    }
    private void Apply(HotseatHandoffResult result)
    {
        concealedCursor = result.CenterAndCursor ?? concealedCursor;
        presentation.Restore(presentation.Capture() with { Cursor = concealedCursor });
        if (result.RemainingSeconds is { } seconds)
        { timer.Seconds = seconds; }
        timer.Shown = runtime.World.Multiplayer.Saved.TurnTimeLimit != 0;
    }
    private void Synchronize()
    {
        if (Player is not null && concealed)
        {
            presentation.Restore(presentation.Capture() with { Cursor = concealedCursor });
            concealed = false;
            view!.BindPlayer();
        }
    }
    public bool AdvanceOne()
    {
        if (stopped || !installed && Game.Ready)
        { return false; }
        try
        {
            bool changed = Game.AdvanceOne();
            if (Game.Stopped)
            { Stop(Game.Failure); return false; }
            Synchronize();
            return changed;
        }
        catch (Exception error) { Stop(error.Message); return false; }
    }
    internal void Answer(HotseatRoundHandoff expected, bool accepted, string? password)
    { Game.AnswerHandoff(expected, new(accepted, password)); Synchronize(); }
    internal void Answer(HotseatPrivateAccess expected, bool accepted, string? password)
    { Game.AnswerAccess(expected, accepted, password); Synchronize(); }
    internal void BeginPasswordChange() => Game.BeginPasswordChange();
    internal void Answer(HotseatPasswordChange expected, bool accepted, string? password) => Game.AnswerPasswordChange(expected, accepted, password);
    private void CloseCity()
    {
        view?.CloseCityForTimer();
        if (Decision?.Interaction is { Spec.CityReport: not null } report)
        { Player!.Reply(report.Id, 0); }
    }
    private void CloseIntelligence()
    {
        if (Decision?.Interaction is { } report && ReferenceEquals(report.Spec, intelligence()))
        { Player!.Reply(report.Id, 0); }
    }
    private void Stop(string failure)
    {
        if (stopped)
        { return; }
        Failure = failure;
        stopped = true;
        try
        { Game.Dispose(); }
        finally { timer.Dispose(); if (view is not null) { Conceal(); } }
    }
    public bool RetireCommand(CommandId command) => !stopped && Game.RetireCommand(command);
    public CoreSaveStatus Save() => CanSave ? save(Game) : throw new InvalidOperationException("Finish the current hotseat decision before saving");
    public void NotifyExecutionBoundary() { }
    public void MarkInstalled() => installed = true;
    public void Suspend()
    {
        suspendedTimer = !stopped && timer.Registered;
        if (suspendedTimer)
        { timer.Stop(); }
    }
    public void Resume()
    {
        if (!stopped && suspendedTimer)
        { suspendedTimer = false; timer.Resume(); }
    }
    public IDesktopAutomation? AttachAutomation(SessionPanel panel, Func<SinglePlayerGame, SessionPanel, IDesktopAutomation?>? fallback) =>
        fallback is null ? null : throw new NotSupportedException("Per-player hotseat automation is not installed in this host");
    public void Dispose()
    {
        if (disposed)
        { return; }
        disposed = true;
        try
        { Stop(""); }
        finally { release(); }
    }
}
