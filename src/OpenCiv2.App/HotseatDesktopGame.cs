using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.App;

/// <summary>Trusted desktop composition of the N04 owner, concealed view and N03 timer.
/// No frontend receives the runtime or another seat's player capability.</summary>
public sealed class HotseatDesktopGame : IDesktopGame
{
    private Func<ClassicAssetArchive>? graphics;
    public MapArtSelection? BaselineArt { get; private set; }
    public ClassicAssetArchive? Graphics => disposed ? null : graphics?.Invoke();
    public ThronePresentation? ReadThrone() => disposed || stopped || concealed || restoring || suspendedTimer ? null : Game.ReadThrone();
    public EncyclopediaContext? PrepareEncyclopedia() => disposed || stopped || concealed || restoring || suspendedTimer
        ? null : Game.PrepareEncyclopedia();
    public CouncilPresentation? ReadCouncil(CommandId command, InteractionId interaction) => disposed || stopped || concealed || restoring || suspendedTimer
        ? null : Game.ReadCouncil(command, interaction);
    private Func<HeraldPresentation, HeraldMovieMedia?>? heraldMovie;
    public HeraldMovieMedia? ReadHerald(CommandId command, InteractionId interaction) => disposed || stopped || concealed || restoring || suspendedTimer || heraldMovie is null
        ? null : Game.ReadHerald(command, interaction) is { } audience ? heraldMovie(audience) : null;
    public void ConfigureHeraldMovies(Func<HeraldPresentation, HeraldMovieMedia?> read)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(read);
        if (heraldMovie is not null)
        {
            throw new InvalidOperationException("Desktop herald movies already attached");
        }

        heraldMovie = read;
    }
    private Func<EndingPresentation, EndingMovieMedia?>? endingMovie;
    public EndingMovieMedia? ReadEnding(CommandId command, InteractionId interaction) => disposed || stopped || concealed || restoring || suspendedTimer || endingMovie is null
        ? null : Game.ReadEnding(command, interaction) is { } audience ? endingMovie(audience) : null;
    public void ConfigureEndingMovies(Func<EndingPresentation, EndingMovieMedia?> read)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(read);
        if (endingMovie is not null)
        {
            throw new InvalidOperationException("Desktop ending movies already attached");
        }

        endingMovie = read;
    }
    private Func<LaunchPresentation, LaunchMovieMedia?>? launchMovie;
    public LaunchMovieMedia? ReadLaunch(CommandId command, InteractionId interaction) => disposed || stopped || concealed || restoring || suspendedTimer || launchMovie is null
        ? null : Game.ReadLaunch(command, interaction) is { } audience ? launchMovie(audience) : null;
    public void ConfigureLaunchMovies(Func<LaunchPresentation, LaunchMovieMedia?> read)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(read);
        if (launchMovie is not null)
        {
            throw new InvalidOperationException("Desktop launch movies already attached");
        }

        launchMovie = read;
    }
    private Func<int, WonderMovieMedia?>? wonderMovie;
    public WonderMovieMedia? ReadWonderMovie(int wonder) => disposed || stopped || concealed || restoring || suspendedTimer ? null : wonderMovie?.Invoke(wonder);
    public void ConfigureWonderMovies(Func<int, WonderMovieMedia?> read)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(read);
        if (wonderMovie is not null)
        {
            throw new InvalidOperationException("Desktop wonder movies already attached");
        }

        wonderMovie = read;
    }
    private Func<CreditsContext, CreditsPages>? credits;
    // Static selected content is independent of timer/access state; the view owns concealment.
    private Func<OpenCiv2.Formats.Classic.ClassicMenuDocument>? classicMenus;
    public OpenCiv2.Formats.Classic.ClassicMenuDocument? ReadClassicMenuContent() => disposed ? null : classicMenus?.Invoke();
    public Action<bool>? SetEventSound { get; set; }
    public Func<string>? DescribeEvents { private get; set; }
    public Func<string>? DescribeContent { private get; set; }
    public string ContentSummary => disposed || stopped || concealed || restoring || suspendedTimer ? "" : (DescribeContent?.Invoke() ?? "") + DescribeEvents?.Invoke();
    public Func<bool>? HasExternalContent { private get; set; }
    public bool ExternalContent => !disposed && HasExternalContent?.Invoke() == true;
    public Func<OpenCiv2.Formats.Classic.ClassicDialogContent?>? HeraldWarning { private get; set; }
    public OpenCiv2.Formats.Classic.ClassicDialogContent? ReadHeraldWarning() => disposed ? null : HeraldWarning?.Invoke();
    public void ConfigureClassicMenus(Func<OpenCiv2.Formats.Classic.ClassicMenuDocument> read)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(read);
        if (classicMenus is not null)
        { throw new InvalidOperationException("Desktop menus already attached"); }
        classicMenus = read;
    }
    public OpenCiv2.Formats.Content.NativeMenuContent? ReadMenuContent() => disposed ? null : Game.ReadMenuContent();
    public CreditsPages? PrepareCreditsPages() => disposed || stopped || concealed || restoring || suspendedTimer || credits is null ? null
        : Game.PrepareCredits() is { } context ? credits(context) : null;
    public void ConfigureCredits(Func<CreditsContext, CreditsPages> prepare)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(prepare);
        if (credits is not null)
        { throw new InvalidOperationException("Desktop credits already attached"); }
        credits = prepare;
    }
    private Func<EncyclopediaContext, EncyclopediaPages?>? encyclopedia;
    public EncyclopediaPages? PrepareEncyclopediaPages() => encyclopedia is not null && PrepareEncyclopedia() is { } context
        ? encyclopedia(context) : null;
    public void ConfigureEncyclopedia(Func<EncyclopediaContext, EncyclopediaPages?> prepare)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(prepare);
        if (encyclopedia is not null)
        { throw new InvalidOperationException("Desktop encyclopedia already attached"); }
        encyclopedia = prepare;
    }
    public void ConfigureGraphics(Func<ClassicAssetArchive> read, MapArtSelection? baseline = null)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(read);
        if (graphics is not null)
        { throw new InvalidOperationException("Desktop graphics already attached"); }
        BaselineArt = baseline;
        graphics = read;
    }
    private readonly SessionRuntime runtime;
    public IDesktopMusic? Music { get; set; }
    private readonly SinglePlayerDesktopPresentation presentation;
    private readonly Func<HotseatGame, CoreSaveStatus> save;
    private readonly Action release;
    private readonly Func<InteractionSpec?> intelligence;
    private readonly TurnTimer timer;
    public DesktopTurnClock TurnClock { get; } = new();
    private Func<uint> readTimerClock;
    private Func<int, Action, IDisposable?> scheduleTimer;
    private bool timerReplayConfigured;
    public TurnTimerReplayState ReplayTimerState => timer.InspectReplay();
    public bool ReplayTimerSuspended => suspendedTimer;
    public void ConfigureReplayTimer(Func<uint> clock, Func<int, Action, IDisposable?> schedule)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentNullException.ThrowIfNull(schedule);
        if (installed || timerReplayConfigured || timer.Registered)
        { throw new InvalidOperationException("Configure timer replay before authentication and installation"); }
        readTimerClock = clock;
        scheduleTimer = schedule;
        timerReplayConfigured = true;
    }
    public void DispatchReplayTimer(ulong registration, Action callback)
    {
        // Native cancellation cannot retract a callback already queued for delivery.
        // Only owner teardown makes it inert; live cancelled ticks still run.
        if (disposed || stopped)
        { return; }
        NotifyExecutionBoundary();
        Game.DispatchTimerCallback(registration, callback);
    }
    private Func<HotseatDesktopState, CoreSaveStatus>? nativeSave;
    private bool primaryNativeSave;
    private Func<HotseatGame, SessionPanel, IHotseatDesktopAutomation>? automationFactory;
    private IHotseatDesktopAutomation? automation;
    private IHotseatDesktopContinuation? continuation;
    private SinglePlayerView? view;
    private MapPoint concealedCursor;
    private SinglePlayerDesktopState? restoredView;
    private TurnTimerState? restoredTimer;
    private bool restoring;
    private bool concealed = true, stopped, disposed, suspendedTimer, installed;
    internal HotseatGame Game { get; }
    internal string Failure { get; private set; } = "";
    public IPlayerClient? Player => stopped ? null : Game.Player;
    public bool Ready => installed || !stopped && !restoring && Game.Ready;
    public bool Busy => !stopped && Game.Busy;
    public bool Stopped => stopped;
    public bool CanSave => primaryNativeSave ? CanSaveNative : !stopped && !concealed && Game.CanSave;
    public bool CanCaptureNative => !stopped && !concealed && !suspendedTimer
        && automation?.HasLiveTasks != true && Game.CanCaptureNativeOwner;
    public bool CanSaveNative => nativeSave is not null && (continuation?.CanSave ?? CanCaptureNative);
    public bool CanCaptureNativeWithPlayers(OwnedList<ClientIdentity> players) => !stopped && !concealed && !suspendedTimer
        && Game.CanCaptureNativeOwnerWithPlayers(players);
    public bool CanCaptureNativeScenarioWithPlayers(OwnedList<ClientIdentity> players) => !stopped && !concealed && !suspendedTimer
        && Game.CanCaptureNativeScenarioOwnerWithPlayers(players);
    public string? NativeSavePath { get; private set; }
    public GameRuleIdentity RuleIdentity => Game.RuleIdentity;
    public string ModeName => "Hotseat";
    public ManualSaveTarget ManualSave { get; } = new();
    public string SavePath { get; private set; }
    public int ScenarioScriptCount => Game.DeclaredScenarioScriptCount;
    public bool ScenarioScriptsEnabled => Game.ScenarioScriptsEnabled;
    internal HotseatRoundHandoff? Handoff => stopped ? null : Game.PendingHandoff;
    internal HotseatPrivateAccess? Access => stopped ? null : Game.PendingAccess;
    internal HotseatPasswordChange? PasswordChange => stopped ? null : Game.PendingPasswordChange;
    internal CommandUpdate? Decision => stopped ? null : Game.Decision;
    // A composition host may supply P05’s explicit allowance. The standard
    // desktop has no source for this override. Never infer it from a save.
    public Func<bool>? MenuModeOverride { private get; set; }
    internal string? Profile()
    {
        if (concealed || stopped || !Game.CanSave || Player?.ObserveSinglePlayer() is not { } play)
        { return null; }
        var world = runtime.World;
        var map = world.Map.Geometry;
        var saved = world.Multiplayer.Saved;
        int alive = Enumerable.Range(1, EntityLimits.PlayerCivilizations).Count(c => world.Globals.CivsAlive.Contains(c));
        string limit = saved.TurnTimeLimit == 0 ? "Unlimited" : $"{saved.TurnTimeLimit / 1000} seconds";
        var date = ((ILocalOptions)Game).ReadSaveDetails(Player)?.Date;
        var rules = world.Globals.Rules;
        var scenario = world.Globals.Status.HasScenario ? world.Scenario.Name : "Standard game";
        string gameName = runtime.Process.MultiplayerPreferences.GameName;
        string prefix = string.IsNullOrWhiteSpace(gameName) ? "" : gameName + " · ";
        return $"{prefix}{play.Ruler} of the {play.Civilization}\n" +
            $"Turn {play.Turn} · {date} · {world.Globals.Difficulty} · {scenario}\n" +
            $"Map {map.Width / 2} × {map.Height} · {(rules.FlatWorld ? "Flat" : "Round")} · Barbarian activity {world.Globals.BarbarianActivity}\n" +
            $"{alive} civilizations · {world.Multiplayer.HotseatParticipants.Count} humans · {(saved.OpenGame ? "Joining allowed" : "Closed game")}\n" +
            $"Timer {limit} · Production ×{(saved.DoubleProduction ? 2 : 1)} · Movement ×{(saved.DoubleMovement ? 2 : 1)}\n" +
            $"{(rules.Bloodlust ? "Conquest only" : "Conquest or spaceflight")} · {(rules.NoRestart ? "No restarts" : "Restarts allowed")}";
    }
    internal IEnumerable<(string Name, string Control, bool Current)> ProfileRoster()
    {
        if (concealed || stopped || !Game.CanSave || Player is not { } player)
        {
            yield break;
        }

        var world = runtime.World;
        int current = player.Identity.Observer.Value;
        for (int i = 1; i <= EntityLimits.PlayerCivilizations; ++i)
        {
            if (!world.Globals.CivsAlive.Contains(i))
            {
                continue;
            }

            bool human = world.Multiplayer.HotseatParticipants.Contains(i);
            yield return (PlayerName(i), human ? "Human" : "Computer", current == i);
        }
    }
    // The authenticated seat can receive its first activation before CanSave
    // admits the options dialog. Movement mode is already live at that point.
    internal bool MovingUnits => Player is not null && runtime.World.MovementMode == MovementMode.MoveUnits;
    internal int TurnNumber => runtime.World.Globals.Turn;
    internal int TurnLimitSeconds => runtime.World.Multiplayer.Saved.TurnTimeLimit / 1000;
    internal string TimerText => Player is not null && timer.Shown ? $"Time remaining: {timer.Seconds} seconds" : "";
    internal string PlayerName(int civilization) => civilization == 0 ? "Barbarians" : CivilizationText.Leader(runtime.World, runtime.Process.Rules, civilization)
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
        readTimerClock = TurnClock.Read;
        scheduleTimer = TurnClock.Schedule;
        timer = new(runtime.World, new(() => readTimerClock(),
            (delay, callback) =>
            {
                return scheduleTimer(delay, () =>
                {
                    try
                    {
                        // N03: an already scheduled tick can arrive after the timer
                        // is disabled. Its no-op must not invalidate prepared reports
                        // or introduce an unrecorded revision into hotseat replay.
                        NotifyExecutionBoundary();
                        bool enabled = runtime.World.Multiplayer.Saved.TurnTimeLimit != 0;
                        bool active = runtime.World.PlayerPhaseActive;
                        callback();
                        if (!stopped && enabled)
                        {
                            CloseExpiredCouncil();
                            // N03 countdown/progress changes are host presentation.
                            // Publish the human-phase transition at expiry.
                            if (runtime.World.PlayerPhaseActive != active)
                            { runtime.Publish(); }
                        }
                    }
                    catch (Exception error) { Stop(error.Message); }
                });
            }, CloseCity, CloseIntelligence,
            () => { }, () => { }, // CloseCity already clears all standalone private information panels.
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
        string path, Func<HotseatGame, CoreSaveStatus> save, Action release, byte[]? ruleCapsule = null, bool nativeScenario = false,
        Action<ResolvedResource>? playWave = null, Action<int>? playMusic = null) =>
        Start((effects, present) =>
        {
            var loading = new LoadedHotseatServices(services with { Present = present }, effects);
            var result = ruleCapsule is null ? HotseatGame.LoadClassic(identity, seeds, preferences, selectedPath, loading)
                : nativeScenario ? HotseatGame.LoadScenarioContinuation(identity, seeds, preferences, selectedPath, ruleCapsule, loading,
                    playWave ?? throw new ArgumentNullException(nameof(playWave)), playMusic ?? throw new ArgumentNullException(nameof(playMusic)))
                : HotseatGame.LoadContinuation(identity, seeds, preferences, selectedPath, ruleCapsule, loading);
            return result.Game ?? throw new InvalidDataException("Classic save could not be read: " + result.Status);
        }, services.Present, presentation, path, save, release)!;

    public static HotseatDesktopGame? StartScenario(RuntimeId identity, Seeds seeds, PreferenceSnapshot preferences,
        ScenarioHotseatServices services, SinglePlayerDesktopPresentation presentation,
        string path, Func<HotseatGame, CoreSaveStatus> save, Action release, CancellationToken cancellation,
        NativeScenarioSelection? native = null, Func<bool>? retryNative = null) =>
        Start((effects, present) =>
        {
            var configured = services with { Loading = new(services.Loading.Common with { Present = present }, effects) };
            var result = native is null ? HotseatGame.StartScenario(identity, seeds, preferences, configured, cancellation, "desktop-hotseat-scenario")
                : HotseatGame.StartNativeScenario(identity, seeds, preferences, native, configured, retryNative, cancellation, "desktop-native-hotseat-scenario");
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
            () => { owner!.timer.Shown = runtime!.World.Multiplayer.Saved.TurnTimeLimit != 0; owner.timer.Start(); }, () => owner!.timer.Stop(), () => { }, () => owner!.ResumeHumanTimer())
        { MenuModeOverride = () => owner?.MenuModeOverride?.Invoke() == true };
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
    public HotseatDesktopState CaptureNative()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!CanCaptureNative)
        { throw new InvalidOperationException("Native hotseat capture requires authenticated input or a supported decision"); }
        return CaptureNative(OwnedList<ClientIdentity>.Empty);
    }
    public HotseatDesktopState CaptureNative(OwnedList<ClientIdentity> players)
        => CaptureNative(players, scenario: false);
    public HotseatDesktopState CaptureNativeScenario(OwnedList<ClientIdentity> players)
        => CaptureNative(players, scenario: true);
    private HotseatDesktopState CaptureNative(OwnedList<ClientIdentity> players, bool scenario)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!(scenario ? CanCaptureNativeScenarioWithPlayers(players) : CanCaptureNativeWithPlayers(players)))
        { throw new InvalidOperationException("Native hotseat task capture requires authenticated input"); }
        var engine = scenario ? Game.CaptureNativeScenarioOwner(players) : Game.CaptureNativeOwner(players);
        var captured = presentation.Capture();
        return new(engine, captured, timer.Capture(TurnClock.Remaining));
    }

    public void ConfigureNativeSave(string path, Func<HotseatDesktopState, CoreSaveStatus> write, bool primary = false)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentException.ThrowIfNullOrEmpty(path);
        ArgumentNullException.ThrowIfNull(write);
        if (nativeSave is not null || installed)
        { throw new InvalidOperationException("Configure native persistence before installing the owner"); }
        NativeSavePath = path;
        nativeSave = write;
        primaryNativeSave = primary;
        if (primary)
        { SavePath = path; }
    }
    public void SetContinuation(IHotseatDesktopContinuation value)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(value);
        if (installed || continuation is not null || nativeSave is null)
        { throw new InvalidOperationException("Configure native saving and its task continuation before installation"); }
        continuation = value;
        primaryNativeSave = true;
        SavePath = NativeSavePath!;
    }
    public CoreSaveStatus SaveNative() => CanSaveNative ? continuation?.Save() ?? nativeSave!(CaptureNative())
        : throw new InvalidOperationException("Native hotseat saving requires authenticated input or a supported decision");

    public static HotseatDesktopGame RestoreNative(HotseatDesktopState saved, LoadedSinglePlayerServices services,
        SinglePlayerDesktopPresentation presentation, string path, Func<HotseatGame, CoreSaveStatus> save, Action release,
        OwnedList<ClientIdentity>? authorizedPlayers = null, Action<ResolvedResource>? playWave = null, Action<int>? playMusic = null,
        OwnedList<ScenarioAuthorization>? authorizedScenarios = null)
    {
        ArgumentNullException.ThrowIfNull(saved);
        TurnTimer.Validate(saved.Timer);
        if (saved.View.Cursor != saved.Engine.View.Cursor || saved.View.SelectedCity?.Slot != saved.Engine.View.SelectedCity)
        { throw new ArgumentException("Desktop view does not match the captured engine input"); }
        var owner = Start((effects, present) => HotseatGame.RestoreNativeOwner(saved.Engine,
            new(services with { Present = present }, effects), SeamApp.Clock, authorizedPlayers: authorizedPlayers, playWave: playWave, playMusic: playMusic,
            authorizedScenarios: authorizedScenarios), services.Present, presentation, path, save, release)!;
        owner.restoredView = saved.View;
        owner.restoredTimer = saved.Timer;
        owner.concealedCursor = saved.View.Cursor;
        owner.restoring = true;
        return owner;
    }
    private void ResumeHumanTimer()
    {
        if (restoredTimer is { } saved)
        { timer.Restore(saved); restoredTimer = null; }
        else
        { timer.Resume(); }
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
    public Action? StartEffects { private get; set; }
    public Action? StopEffects { private get; set; }
    private void Conceal()
    {
        if (!concealed)
        { concealedCursor = presentation.Cursor; }
        concealed = true;
        StopEffects?.Invoke();
        var attached = view ?? throw new InvalidOperationException("Attach a private desktop view before pumping hotseat");
        var previous = attached.DetachAutomation();
        if (previous is not null && !ReferenceEquals(previous, automation))
        { throw new InvalidOperationException("The outgoing task does not belong to this hotseat owner"); }
        automation?.Conceal();
        attached.Conceal();
    }
    private bool firstMoveAfterIntroduction;
    private void Apply(HotseatHandoffResult result)
    {
        // N04 retains the logical cursor through a cityless introduction.
        // Once the new player can act, Move follows the first activation.
        firstMoveAfterIntroduction = result.CenterAndCursor is null;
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
            bool followActivation = firstMoveAfterIntroduction && restoredView is null;
            firstMoveAfterIntroduction = false;
            if (restoredView is { } saved)
            { presentation.Restore(saved); restoredView = null; }
            else
            { presentation.Restore(presentation.Capture() with { Cursor = concealedCursor }); }
            concealed = false;
            if (installed)
            { StartEffects?.Invoke(); }
            view!.BindPlayer(followActivation);
            automation?.BindPlayer();
            view.BindAutomation(automation);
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
            changed |= CloseExpiredCouncil();
            return changed;
        }
        catch (Exception error) { Stop(error.Message); return false; }
    }
    internal void Answer(HotseatRoundHandoff expected, bool accepted, string? password)
    { Game.AnswerHandoff(expected, new(accepted, password)); Synchronize(); }
    internal void Answer(HotseatPrivateAccess expected, bool accepted, string? password)
    {
        try
        { Game.AnswerAccess(expected, accepted, password); }
        catch
        {
            if (Game.Stopped)
            { Stop(Game.Failure); }
            throw;
        }
        try
        {
            if (restoring && Player is not null)
            {
                if (restoredTimer is not null)
                { ResumeHumanTimer(); }
                restoring = false;
            }
            Synchronize();
        }
        catch (Exception error) { Stop(error.Message); throw; }
    }
    internal void Answer(HotseatTimerChoice pending, bool accepted, int choice, string? value)
    {
        Game.AnswerTimer(pending, accepted, choice, value);
        if (Game.PendingTimer is null)
        { timer.Shown = runtime.World.Multiplayer.Saved.TurnTimeLimit != 0; }
    }
    internal void BeginPasswordChange() => Game.BeginPasswordChange();
    private bool CloseExpiredCouncil()
    {
        if (!Game.CloseExpiredCouncil())
        { return false; }
        view?.RefreshTimerDecision();
        return true;
    }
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
        { automation?.Dispose(); }
        finally
        {
            try
            { try { continuation?.Dispose(); } finally { Game.Dispose(); } }
            finally { timer.Dispose(); if (view is not null) { Conceal(); } }
        }
    }
    public bool RetireCommand(CommandId command) => !stopped && automation?.Retains(command) != true && Game.RetireCommand(command);
    public CoreSaveStatus Save() => CanSave ? primaryNativeSave ? SaveNative() : save(Game)
        : throw new InvalidOperationException("Finish the current hotseat decision before saving");
    public bool CanRecordReplay => !disposed && CanCaptureNativeScenarioWithPlayers(automation?.PlayerAuthorizations ?? OwnedList<ClientIdentity>.Empty);
    public HotseatReplayRecording BeginReplayRecording(string engine, string services, string producer, HotseatReplayHost? host = null)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!CanRecordReplay)
        { throw new InvalidOperationException("Hotseat replay requires authenticated native scenario input"); }
        return Game.BeginReplayRecording(engine, services, producer, presentation.CaptureReplayView, host: host,
            initialPlayers: automation?.PlayerAuthorizations);
    }
    public event Action? Installed;
    public event Action? ExecutionBoundary;
    public event Action? Disposing;
    public event Action? Disposed;
    public void NotifyExecutionBoundary() => ExecutionBoundary?.Invoke();
    public void MarkInstalled()
    {
        if (!Ready)
        { throw new InvalidOperationException("Complete hotseat loading and authentication before installation"); }
        installed = true;
        if (!concealed)
        { StartEffects?.Invoke(); }
        Installed?.Invoke();
    }
    public void Suspend()
    {
        void Apply()
        {
            suspendedTimer = !stopped && timer.Registered;
            if (suspendedTimer)
            { timer.Stop(); }
        }
        if (timerReplayConfigured && !stopped)
        { Game.DispatchTimerControl(false, Apply); }
        else
        { Apply(); }
    }
    public void Resume()
    {
        void Apply()
        {
            if (!stopped && suspendedTimer)
            { suspendedTimer = false; timer.Resume(); }
        }
        if (timerReplayConfigured && !stopped)
        { Game.DispatchTimerControl(true, Apply); }
        else
        { Apply(); }
    }
    internal void ConfigureAutomation(Func<HotseatGame, SessionPanel, IHotseatDesktopAutomation>? factory)
    {
        if (installed || automation is not null)
        { throw new InvalidOperationException("Configure hotseat automation before installing the owner"); }
        automationFactory = factory;
    }
    public IDesktopAutomation? AttachAutomation(SessionPanel panel, Func<SinglePlayerGame, SessionPanel, IDesktopAutomation?>? fallback)
    {
        if (fallback is not null || automation is not null || installed)
        { throw new InvalidOperationException("Attach hotseat automation once through its own host factory"); }
        automation = continuation?.Attach(Game, panel) ?? automationFactory?.Invoke(Game, panel);
        automation?.BindPlayer();
        return automation;
    }
    public void Dispose()
    {
        if (disposed)
        { return; }
        disposed = true;
        try
        {
            try
            { Disposing?.Invoke(); }
            finally { Stop(""); }
        }
        finally
        {
            try
            { release(); }
            finally { Disposed?.Invoke(); }
        }
    }
}
