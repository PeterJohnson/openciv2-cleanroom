using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>Desktop view state and trusted presentation binding for the general game.
/// UI controls read the player capability; these callbacks run on the operation lane.</summary>
public sealed class SinglePlayerDesktopPresentation
{
    private readonly Queue<WonderMovieNotice> wonderMovies = new();
    // Cosmetic only. Coalesce within a pump and discard at the observer boundary.
    internal (int Viewer, OpenCiv2.Core.Units.MovementSlide Move, int Duration)? Slide { get; private set; }
    internal (int Observer, string Reason)? Interruption { get; set; }
    private readonly Queue<NetworkDrawing> remote = new();
    public void DrawRemote(NetworkDrawing draw)
    {
        if (draw.Kind == 163)
        { remote.Clear(); }
        if (remote.Count < 100)
        { remote.Enqueue(draw); }
    }
    internal bool NextRemote(out NetworkDrawing? draw) => remote.TryDequeue(out draw);
    public void PlayLargeExplosion(int observer) => NetworkSound = (observer, "LARGEXPL.WAV");
    public void PlayMediumExplosion(int observer) => NetworkSound = (observer, "MEDEXPL.WAV");
    public void PlaySpy(int observer) => NetworkSound = (observer, "SPYSOUND.WAV");
    public void PlayExpulsion(int observer) => NetworkSound = (observer, "FEEDBK03.WAV");
    public void PlayLoss(int observer, OpenCiv2.Core.Units.MovementLossSound sound) =>
        NetworkSound = (observer, sound switch
        {
            OpenCiv2.Core.Units.MovementLossSound.Sinking => "BOATSINK.WAV",
            OpenCiv2.Core.Units.MovementLossSound.EngineSputter => "ENGNSPUT.WAV",
            OpenCiv2.Core.Units.MovementLossSound.JetSputter => "JETSPUTR.WAV",
            _ => throw new ArgumentOutOfRangeException(nameof(sound))
        });
    public void PlayTrade(int observer, bool freight) => NetworkSound = (observer, freight ? "DIESEL.WAV" : "MRKTPLCE.WAV");
    public void PlayBarracks(int observer) => NetworkSound = (observer, "BARRACKS.WAV");
    public void AnnounceTurn(int observer) => NetworkSound = (observer, "NEWONDER.WAV");
    internal (int Observer, string File)? NetworkSound { get; set; }
    internal (int Observer, UnitSoundEffect Effect)? Sound { get; set; }
    internal Func<string, OwnedList<byte>?>? Wave { get; private set; }
    internal sealed record Incident(int Observer, MapPoint Target, BattleDisplay? Battle);
    private readonly Queue<Incident> battles = new();
    internal Incident? NextBattle() => battles.TryDequeue(out var result) ? result : null;
    private void RememberBattle(Incident result)
    {
        if (battles.Count == 8)
        {
            battles.Dequeue();
        }

        battles.Enqueue(result);
    }
    internal (int Viewer, int Owner, OpenCiv2.Core.Units.MovementSlide Move)? Following { get; private set; }
    internal void ClearSlide()
    {
        Following = null;
        Slide = null;
    }
    // U02 can request a pause without ever producing a slide. Start timing at
    // the desktop pump boundary so work inside AdvanceOne cannot eat the delay.
    internal Func<ulong> MovementClock { get; init; } = () => SeamApp.Clock.Milliseconds;
    private (int Viewer, ulong Milliseconds)? pendingPause;
    private (int Viewer, ulong Until)? activePause;

    private void PauseEnemyMovement(int viewer, int ticks)
    {
        ulong prior = pendingPause is { } pending && pending.Viewer == viewer ? pending.Milliseconds : 0;
        pendingPause = (viewer, prior + (ulong)ticks * 10);
    }

    internal bool ShowingEnemyPause(int viewer) => activePause?.Viewer == viewer;

    internal bool HoldEnemyMovement(int? viewer)
    {
        if (pendingPause is null && activePause is null)
        { return false; }
        ulong now = MovementClock();
        if (pendingPause is { } pending)
        {
            pendingPause = null;
            ulong start = activePause is { } current && current.Viewer == pending.Viewer ? Math.Max(now, current.Until) : now;
            activePause = (pending.Viewer, start + pending.Milliseconds);
        }
        if (activePause is { } pause && pause.Viewer == viewer && now < pause.Until)
        { return true; }
        activePause = null;
        return false;
    }

    internal void ClearMovement()
    {
        ClearSlide();
        Interruption = null;
        Sound = null;
        NetworkSound = null;
        battles.Clear();
        pendingPause = activePause = null;
    }

    public bool HasWonderMovie => wonderMovies.Count != 0;
    public WonderMovieNotice? TakeWonderMovie() => wonderMovies.TryDequeue(out var notice) ? notice : null;
    public void ClearWonderMovies() => wonderMovies.Clear();
    public MapPoint Cursor { get; set; }
    public CityTarget? SelectedCity { get; set; }
    internal CityTarget? DisorderVisit { get; private set; }
    public CityTarget? ZoomCity { get; set; }
    public CityTarget? PendingCity { get; set; }
    public UnitSlot? ParadropUnit { get; set; }
    internal ShipArtwork ShipArt { get; init; } = new();
    public int? PendingShip { get; set; }
    public bool SuppressWonders { get; private set; }
    public UnitTarget? SelectedUnit { get; set; }
    public bool CityOpen { get; set; }
    internal Func<AdvisorKind?>? DisplayedAdvisor { get; set; }
    internal Action? RefreshAdvisor { get; set; }
    public bool CityDirty { get; set; }
    public bool Restored { get; private set; }

    /// <summary>Discard private view inputs at a seat boundary. The host must retain
    /// any cursor required by N04 before calling this; session-wide movie policy remains.</summary>
    public void ClearPrivateView()
    {
        ClearWonderMovies();
        ClearMovement();
        Cursor = default;
        DisorderVisit = ZoomCity = SelectedCity = PendingCity = null;
        ParadropUnit = null;
        PendingShip = null;
        SelectedUnit = null;
        CityOpen = CityDirty = Restored = false;
    }

    public SinglePlayerDesktopState Capture() => new(Cursor, SelectedCity, PendingCity, ParadropUnit,
        PendingShip, SuppressWonders, SelectedUnit, CityOpen, CityDirty);
    public void Restore(SinglePlayerDesktopState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        ClearWonderMovies();
        ClearMovement();
        Cursor = state.Cursor;
        SelectedCity = state.SelectedCity;
        ZoomCity = null;
        PendingCity = state.PendingCity;
        ParadropUnit = state.ParadropUnit;
        PendingShip = state.PendingShip;
        SuppressWonders = state.SuppressWonders;
        SelectedUnit = state.SelectedUnit;
        CityOpen = state.CityOpen;
        CityDirty = state.CityDirty;
        Restored = true;
    }

    public SinglePlayerReplayView CaptureReplayView() => new(Cursor, SelectedCity) { CityOpen = CityOpen };
    public void RestoreReplayView(SinglePlayerReplayView view)
    {
        ArgumentNullException.ThrowIfNull(view);
        Cursor = view.Cursor;
        SelectedCity = view.SelectedCity;
        CityOpen = view.CityOpen;
    }
    public SinglePlayerReplayViewHost ReplayViewHost => new(CaptureReplayView, RestoreReplayView);

    public SinglePlayerSessionPresentation Create(SessionRuntime runtime, Func<OperationContext> current,
        Func<int, ParticipantId> recipient, Func<SinglePlayerGameplay> gameplay)
    {
        var world = runtime.World;
        int Viewer() => world.Multiplayer.LocalHuman;
        Wave = leaf => gameplay().EffectWave?.Invoke(leaf);
        var effects = new SinglePlayerGameplayPresentation(current, Viewer, _ => 197,
            unit => ParadropUnit = unit, () => { SuppressWonders = true; ClearWonderMovies(); }, () => SelectedCity?.Slot,
            follow: (move, owner) => Following = (Viewer(), owner, move),
            slide: move => Slide = (Viewer(), move, world.Globals.GameOptions.FastSlide ? 80 : 200),
            enemyPause: ticks => PauseEnemyMovement(Viewer(), ticks), battle: battle => RememberBattle(new(battle.Observer, battle.Target, battle)),
            specialImpact: (observer, tile) => RememberBattle(new(observer, tile, null)), sound: (observer, effect) => Sound = (observer, effect), interruption: (observer, text) => Interruption = (observer, text));
        var windows = new SinglePlayerWindows(current, gameplay, recipient);
        return new(effects, effects.Cities(() => SelectedCity is not null,
            (city, zoom) =>
            {
                if (zoom)
                {
                    PendingCity = ZoomCity = city;
                    ref var data = ref world.Entities.Cities.At(city.Slot);
                    DisorderVisit = data.Token == city.Token && data.Owner.Value == Viewer() && !world.Multiplayer.Saved.AutoplayActive &&
                        (world.Globals.GameOptions.Tutorial && data.Flags.Disorder ||
                        data.Flags.LongDisorder && world.Globals.Difficulty < Difficulty.King) ? city : null;
                }
                else if (SelectedCity == city && ZoomCity is null)
                { PendingCity = city; }
            },
            owner => PendingShip = owner, wonder =>
            {
                if (!SuppressWonders)
                {
                    var definitions = runtime.Process.Rules.Definitions;
                    var building = definitions.Improvements[39 + wonder];
                    string name = RuleText.Display(building.Identity.Name);
                    string facts = $"{name} · World wonder\nCost {building.CostRows * definitions.Cosmic.ShieldBoxRows} shields";
                    int expires = (int)definitions.WonderObsolescence[wonder];
                    if (expires >= 0 && expires < definitions.Advances.Length)
                    {
                        string advance = RuleText.Display(definitions.Advances[expires].Identity.Name);
                        facts += "\n" + (BuildingQueries.Expired(world, definitions, wonder) ? "Already obsolete" : "Becomes obsolete") + " with " + advance;
                    }
                    wonderMovies.Enqueue(new(Viewer(), wonder, name, runtime.Process.Rules.Labels.StatusLanguage != -1, facts));
                }
            }),
            new(current, Viewer, () => SelectedCity?.Slot, () => { }, city =>
            {
                if (SelectedCity?.Slot == city)
                {
                    SelectedCity = null;
                    CityOpen = CityDirty = false;
                }
                if (PendingCity?.Slot == city)
                { PendingCity = ZoomCity = null; }
            }),
            effects.Turns.Civilization((_, _) => null) with
            {
                TakeLaunch = owner =>
                {
                    if (PendingShip != -owner)
                    {
                        return false;
                    }

                    PendingShip = null;
                    return true;
                }
            },
            effects.Turns.Rounds(() => { }, _ => { },
                _ => { }, () => { }, _ => { }, () => { }),
            () => new(Cursor, SelectedCity?.Slot), windows.Espionage, windows.Emissary, windows.Capture, windows.Hut)
        {
            CityWindowOpen = () => CityOpen,
            InvalidateCity = _ => CityDirty = true,
            InitializeShip = ShipArt.Initialize,
            DisplayedAdvisor = () => DisplayedAdvisor?.Invoke(),
            RefreshAdvisor = () => RefreshAdvisor?.Invoke()
        };
    }
}
