using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.App;

/// <summary>Native lifetime and save ports. Controllers receive Game.Player only.</summary>
public sealed class SinglePlayerDesktopGame(SinglePlayerGame game, Func<CoreSaveStatus> save, string savePath,
    SinglePlayerDesktopPresentation presentation, Action? release = null) : IDesktopGame
{
    private bool disposed;
    private Func<OpenCiv2.Formats.Content.ContentArchive>? packageExport;
    public bool CanExportScenarioPackage => !disposed && packageExport is not null;
    public void ConfigureScenarioPackageExport(Func<OpenCiv2.Formats.Content.ContentArchive> capture)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (packageExport is not null)
        { throw new InvalidOperationException("Package export already attached"); }
        packageExport = capture ?? throw new ArgumentNullException(nameof(capture));
    }
    public OpenCiv2.Formats.Content.ContentArchive ExportScenarioPackage()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return (packageExport ?? throw new NotSupportedException("Start or restore a standalone native game to export its world as a package."))();
    }

    public IDesktopMusic? Music { get; set; }
    private Func<OpenCiv2.Formats.Classic.ClassicMenuDocument>? classicMenus;
    public OpenCiv2.Formats.Classic.ClassicMenuDocument? ReadClassicMenuContent() => disposed ? null : classicMenus?.Invoke();
    public Action<bool>? SetEventSound { get; set; }
    public Func<string>? DescribeEvents { private get; set; }
    public Func<string>? DescribeContent { private get; set; }
    public string ContentSummary => disposed ? "" : (DescribeContent?.Invoke() ?? "") + DescribeEvents?.Invoke();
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
    private Func<ClassicAssetArchive>? graphics;
    public MapArtSelection? BaselineArt { get; private set; }
    public ClassicAssetArchive? Graphics => disposed ? null : graphics?.Invoke();
    public ThronePresentation? ReadThrone() => disposed ? null : Game.ReadThrone();
    public EncyclopediaContext? PrepareEncyclopedia() => disposed ? null : Game.PrepareEncyclopedia();
    public CouncilPresentation? ReadCouncil(CommandId command, InteractionId interaction) => disposed ? null : Game.ReadCouncil(command, interaction);
    private Func<HeraldPresentation, HeraldMovieMedia?>? heraldMovie;
    public HeraldMovieMedia? ReadHerald(CommandId command, InteractionId interaction) => disposed || heraldMovie is null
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
    public EndingMovieMedia? ReadEnding(CommandId command, InteractionId interaction) => disposed || endingMovie is null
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
    public LaunchMovieMedia? ReadLaunch(CommandId command, InteractionId interaction) => disposed || launchMovie is null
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
    public WonderMovieMedia? ReadWonderMovie(int wonder) => disposed ? null : wonderMovie?.Invoke(wonder);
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
    public CreditsPages? PrepareCreditsPages() => disposed || credits is null ? null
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
    internal bool IsDisposed => disposed;
    private IDesktopGameContinuation? continuation;
    private Func<CoreSaveStatus>? nativeSave;
    private Func<bool>? canNativeSave;
    private bool primaryNativeSave;
    public CommandId? FollowOnAttach { get; set; }
    public string? NativeSavePath { get; private set; }
    public bool CanSaveNative => nativeSave is not null && (continuation?.CanSave ?? canNativeSave!());
    public bool CanSave => continuation?.CanSave ?? (primaryNativeSave ? CanSaveNative : Game.CanSaveContinuation);
    public IPlayerClient Player => Game.Player;
    public IWorldEditor Editor => Game.Editor;
    public IScenarioModeEditor? ScenarioModeEditor { get; init; }
    public IEventWorldEditor? EventEditor { get; init; }
    public IAdvanceRuleEditor? RuleEditor { get; init; }
    public IImprovementRuleEditor? ImprovementEditor { get; init; }
    public ITerrainRuleEditor? TerrainRuleEditor { get; init; }
    public ITribeRuleEditor? TribeRuleEditor { get; init; }
    public ICosmicRuleEditor? CosmicRuleEditor { get; init; }
    public IUnitRuleEditor? UnitRuleEditor { get; init; }
    public IUnitSoundEditor? UnitSoundEditor { get; init; }
    public IUnitAssetImporter? UnitAssetImporter { get; init; }
    public IRuleAssetImporter? RuleAssetImporter { get; init; }
    public bool Ready => Game.Ready;
    public bool Busy => Game.Busy;
    public bool Stopped => Game.Stopped;
    public GameRuleIdentity RuleIdentity => Game.RuleIdentity;
    public string ModeName => "Single player";
    public int ScenarioScriptCount => Game.DeclaredScenarioScripts.Count;
    public bool ScenarioScriptsEnabled => Game.ScenarioScriptsEnabled;
    public bool AdvanceOne() => Game.AdvanceOne();
    public bool RetireCommand(CommandId command) => Game.RetireCommand(command);
    public void SetContinuation(IDesktopGameContinuation value)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (continuation is not null)
        { throw new InvalidOperationException("Desktop continuation already attached"); }
        continuation = value ?? throw new ArgumentNullException(nameof(value));
    }
    internal IDesktopAutomation? AttachAutomation(SessionPanel panel,
        Func<SinglePlayerGame, SessionPanel, IDesktopAutomation?>? fallback)
    {
        NotifyExecutionBoundary();
        if (FollowOnAttach is { } command)
        { panel.Follow(command); }
        return continuation?.Attach(panel) ?? fallback?.Invoke(Game, panel);
    }
    IDesktopAutomation? IDesktopGame.AttachAutomation(SessionPanel panel,
        Func<SinglePlayerGame, SessionPanel, IDesktopAutomation?>? fallback) => AttachAutomation(panel, fallback);
    /// <summary>Owner-only final capture, after controllers stop but before game disposal.</summary>
    public event Action? Disposing;
    /// <summary>The candidate became the desktop's active game; canceled candidates never publish this.</summary>
    public event Action? Installed;
    /// <summary>Serialized checkpoint opportunity before/after engine pumping and before task execution or retirement.</summary>
    public event Action? ExecutionBoundary;
    internal void NotifyExecutionBoundary() => ExecutionBoundary?.Invoke();
    void IDesktopGame.NotifyExecutionBoundary() => NotifyExecutionBoundary();
    /// <summary>Game and media have released their resources.</summary>
    public event Action? Disposed;
    internal void MarkInstalled() => Installed?.Invoke();
    void IDesktopGame.MarkInstalled() => MarkInstalled();
    public SinglePlayerGame Game { get; } = game;
    public ManualSaveTarget ManualSave { get; } = new();
    public string SavePath => ManualSave.Resolve(primaryNativeSave || continuation is not null && nativeSave is not null ? NativeSavePath! : savePath);
    public void ConfigureNativeSave(string path, Func<NativeSinglePlayerOwnerState, CoreSaveStatus> write, bool primary = false)
    {
        ArgumentNullException.ThrowIfNull(write);
        ConfigureNativeSave(path, () => write(Game.CaptureNativeOwner()), () => Game.CanCaptureNativeOwner, primary);
    }
    public void ConfigureNativeContentSave(string path, Func<NativeScenarioOwnerState, CoreSaveStatus> write)
    {
        ArgumentNullException.ThrowIfNull(write);
        ConfigureNativeSave(path, () => write(Game.CaptureNativeScenarioOwner()), () => Game.CanCaptureUnscriptedNativeScenarioOwner, true);
    }
    private void ConfigureNativeSave(string path, Func<CoreSaveStatus> write, Func<bool> canSave, bool primary)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (nativeSave is not null)
        { throw new InvalidOperationException("Native save already configured"); }
        NativeSavePath = path;
        nativeSave = write ?? throw new ArgumentNullException(nameof(write));
        canNativeSave = canSave;
        primaryNativeSave = primary;
    }
    public CoreSaveStatus SaveNative()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!CanSaveNative)
        { throw new InvalidOperationException("Wait for a supported native checkpoint before saving"); }
        return continuation?.Save() ?? nativeSave!();
    }
    /// <summary>Attach before the first input, retaining view changes that callbacks can read.</summary>
    public SinglePlayerReplayRecorder BeginReplayRecording(string initializationSha256, string scriptSha256,
        IPlatformClock? clock = null)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return Game.BeginReplayRecording(initializationSha256, scriptSha256, clock,
            captureView: presentation.CaptureReplayView, compactAdvances: true);
    }
    public SinglePlayerReplayViewHost ReplayViewHost => presentation.ReplayViewHost;
    public CoreSaveStatus Save()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return continuation?.Save() ?? (primaryNativeSave ? SaveNative() : save());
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
            finally
            {
                try
                { continuation?.Dispose(); }
                finally { Game.Dispose(); }
            }
        }
        finally
        {
            try
            { release?.Invoke(); }
            finally { Disposed?.Invoke(); }
        }
    }
}
