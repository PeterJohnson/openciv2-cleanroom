using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Threading;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.App;

public sealed partial class SeamApp
{
    private static Func<SinglePlayerGame, SessionPanel, IDesktopAutomation?>? singlePlayerAutomation;
    public static void ConfigureSinglePlayerAutomation(Func<SinglePlayerGame, SessionPanel, IDesktopAutomation?>? factory) =>
        singlePlayerAutomation = factory;
    private static Func<HotseatGame, SessionPanel, IHotseatDesktopAutomation>? hotseatAutomation;
    public static void ConfigureHotseatAutomation(Func<HotseatGame, SessionPanel, IHotseatDesktopAutomation>? factory) =>
        hotseatAutomation = factory;
    private static Func<SinglePlayerGame, string, CoreSaveStatus>? scenarioExport;
    public static void ConfigureScenarioExport(Func<SinglePlayerGame, string, CoreSaveStatus>? write) => scenarioExport = write;
    private static Func<SinglePlayerGame, string, CoreSaveStatus>? mapExport;
    public static void ConfigureMapExport(Func<SinglePlayerGame, string, CoreSaveStatus>? write) => mapExport = write;
    public static IGraphicsPreferences? GraphicsPreferences { get; set; }
    private static NewGameFactory? newGameFactory;
    private static Func<string, bool>? saveExists;
    public static void ConfigureSavePicker(Func<string, bool> exists) => saveExists = exists;
    private static IScenarioPackageWorkspace? packageWorkspace;
    public static void ConfigurePackageWorkspace(IScenarioPackageWorkspace? workspace) => packageWorkspace = workspace;
    private static bool showNewGame, allowReplacement = true;
    private static NewGameRequest? initialRequest;
    public static OpeningMovie? Opening { private get; set; }
    private NewGameView? setupView;
    private IDesktopGame? pendingSinglePlayer;
    public static void ConfigureNewGames(NewGameFactory? factory, bool initially, bool replacements = true, NewGameRequest? initial = null)
    { newGameFactory = factory; showNewGame = initially; allowReplacement = replacements; initialRequest = initial; }

    private void StartSinglePlayerDesktop(IClassicDesktopStyleApplicationLifetime desktop, MapPainter renderer,
        bool pinnedFonts, Func<SinglePlayerDesktopPresentation, SinglePlayerDesktopGame>? start, MapArtSelection? baselineArt, AssetAtlas? iconAtlas)
    {
        baselineArt ??= MapArtSelection.Load();
        SinglePlayerView? gameView = null;
        SinglePlayerView? pendingView = null;
        Window? exitPrompt = null;
        bool confirmed = false;
        var window = new Window { Title = "OpenCiv2", Width = 1200, Height = 850, MinWidth = 800, MinHeight = 600 };
        desktop.MainWindow = window;
        EnableWindowsFullscreen(window);
        void Finish(IDesktopGame candidate, SinglePlayerView next)
        {
            if (candidate is HotseatDesktopGame hotseat)
            { hotseat.ConfigureAutomation(hotseatAutomation); }
            var nextAutomation = next.AttachAutomation(candidate is HotseatDesktopGame ? null : singlePlayerAutomation);
            automation?.Dispose();
            automation = nextAutomation;
            singlePlayer?.Dispose();
            singlePlayer = candidate;
            next.Activate();
            candidate.MarkInstalled();
            gameView = next;
            pendingSinglePlayer = null;
            pendingView = null;
            setupView?.Close();
            setupView = null;
            window.Content = next;
            window.Title = "OpenCiv2 · " + candidate.ModeName;
        }
        void Discard(string reason)
        {
            pendingSinglePlayer?.Dispose();
            pendingSinglePlayer = null;
            pendingView = null;
            if (setupView is null)
            { ShowSetup(); }
            setupView!.ReturnFromCandidate(reason);
            window.Content = setupView;
            window.Title = "OpenCiv2 · New / load game";
        }
        void Install(IDesktopGame candidate, SinglePlayerDesktopPresentation presentation)
        {
            var next = new SinglePlayerView(candidate, presentation, renderer, pinnedFonts,
                newGameFactory is null || !allowReplacement ? null : ShowSetup, () => Discard("Loading cancelled."),
                candidate is SinglePlayerDesktopGame && scenarioExport is not null ? () => AvaloniaScenarioExport.ChoosePath(window) : null,
                candidate is SinglePlayerDesktopGame single && scenarioExport is { } write ? path => write(single.Game, path) : null,
                candidate is SinglePlayerDesktopGame modeOwner ? modeOwner.ScenarioModeEditor : null,
                candidate is SinglePlayerDesktopGame eventOwner ? eventOwner.EventEditor : null,
                candidate is SinglePlayerDesktopGame ruleOwner ? ruleOwner.RuleEditor : null,
                candidate is SinglePlayerDesktopGame improvementOwner ? improvementOwner.ImprovementEditor : null,
                candidate is SinglePlayerDesktopGame unitRuleOwner ? unitRuleOwner.UnitRuleEditor : null,
                candidate is SinglePlayerDesktopGame terrainRuleOwner ? terrainRuleOwner.TerrainRuleEditor : null,
                candidate is SinglePlayerDesktopGame tribeRuleOwner ? tribeRuleOwner.TribeRuleEditor : null,
                candidate is SinglePlayerDesktopGame cosmicRuleOwner ? cosmicRuleOwner.CosmicRuleEditor : null, baselineArt, iconAtlas,
                chooseMapPath: candidate is SinglePlayerDesktopGame && mapExport is not null ? () => AvaloniaScenarioExport.ChoosePath(window, map: true) : null,
                exportMap: candidate is SinglePlayerDesktopGame mapOwner && mapExport is not null ? path => mapExport(mapOwner.Game, path) : null,
                choosePackagePath: candidate is SinglePlayerDesktopGame && packageWorkspace is not null ? () => AvaloniaScenarioExport.ChoosePath(window, package: true) : null,
                packageWorkspace: packageWorkspace,
                saveExists: saveExists,
                loadGame: newGameFactory is not null && allowReplacement && candidate is SinglePlayerDesktopGame
                    ? () => ShowLoad(gameView?.LastManualSave ?? candidate.SavePath) : null)
            { ConfirmApplicationExit = AskToExit };
            if (candidate.Ready)
            { Finish(candidate, next); }
            else
            {
                pendingSinglePlayer = candidate;
                pendingView = next;
                window.Content = next;
                window.Title = "OpenCiv2 · Loading game";
            }
        }
        void ShowLoad(string source)
        {
            ShowSetup();
            setupView!.LoadFromPlay(source);
            window.Title = "OpenCiv2 · Load game";
        }
        void ShowSetup()
        {
            if (newGameFactory is null)
            { return; }
            singlePlayer?.Suspend();
            setupView = new(newGameFactory, Install, gameView is null ? null : () =>
            { setupView?.Close(); setupView = null; window.Content = gameView; gameView!.Activate(); singlePlayer!.Resume(); window.Title = "OpenCiv2 · " + singlePlayer.ModeName; }, packageWorkspace, iconAtlas is not null, iconAtlas, baselineArt);
            window.Content = setupView;
            window.Title = "OpenCiv2 · New / load game";
            if (initialRequest is { } request)
            {
                initialRequest = null;
                var setup = setupView;
                Dispatcher.UIThread.Post(async () => await setup.StartRequest(request));
            }
        }
        if (start is not null)
        {
            var presentation = new SinglePlayerDesktopPresentation();
            var candidate = start(presentation);
            try
            { Install(candidate, presentation); }
            catch { candidate.Dispose(); throw; }
        }
        else
        {
            bool showOpening = initialRequest is null;
            ShowSetup();
            if (showOpening && Opening is { } movie)
            { setupView!.PlayOpening(movie); }
        }
        window.Activated += (_, _) =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (pendingView is { } pending)
                { pending.RestoreModalFocus(); }
                else if (setupView is null)
                { gameView?.RestoreModalFocus(); }
            }, DispatcherPriority.Input);
        };
        // A suspended game, unfinished choice or concealed handoff has no
        // available player command. Ask before discarding the whole session.
        window.Closing += (_, args) =>
        {
            if (confirmed || gameView is null or { ExitConfirmed: true } or { GameClosed: true })
            {
                if (setupView?.DeferGuestClose(window.Close) == true)
                { args.Cancel = true; }
                return;
            }
            args.Cancel = true;
            if (exitPrompt is not null)
            { exitPrompt.Activate(); return; }
            if (window.Content == gameView && gameView.RequestLocalQuit())
            { return; }
            AskToExit();
        };
        // Closing a recorded application at settled input must be possible
        // without submitting a new player command or abandoning a pending Quit.
        window.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Q && e.KeyModifiers == (KeyModifiers.Control | KeyModifiers.Shift)
                && gameView is not null && window.Content == gameView)
            {
                e.Handled = true;
                if (exitPrompt is null)
                { AskToExit(); }
            }
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);

        void AskToExit()
        {
            if (exitPrompt is not null)
            { exitPrompt.Activate(); return; }
            var keep = new Button { Content = "Keep playing", IsCancel = true };
            var exit = new Button { Content = "Exit OpenCiv2" };
            var prompt = new Window
            {
                Title = "Exit OpenCiv2?",
                CanResize = false,
                ShowInTaskbar = false,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Width = 412,
                SizeToContent = SizeToContent.Height,
                Content = DesktopTheme.Frame(new StackPanel
                {
                    Spacing = 14,
                    Margin = new(12),
                    Children =
                    {
                        new TextBlock { Text = "Exit OpenCiv2?", FontFamily = DesktopTheme.Display, FontSize = 20 },
                        new TextBlock
                        {
                            Text = singlePlayer is HotseatDesktopGame
                                ? "This will close the game for everyone. Unsaved changes will be lost."
                                : "Unsaved changes will be lost.",
                            TextWrapping = Avalonia.Media.TextWrapping.Wrap
                        },
                        new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 12, Children = { keep, exit } }
                    }
                })
            };
            exitPrompt = prompt;
            keep.Click += (_, _) => prompt.Close();
            exit.Click += (_, _) => { confirmed = true; prompt.Close(); };
            prompt.Opened += (_, _) => keep.Focus();
            prompt.Closed += (_, _) =>
            {
                exitPrompt = null;
                if (confirmed)
                { Dispatcher.UIThread.Post(window.Close); }
            };
            Dispatcher.UIThread.Post(() => _ = prompt.ShowDialog(window));
        }
        void ShowDisconnect(string reason, bool canRestart)
        {
            var back = new Button
            {
                Content = canRestart ? "Back to setup" : "Exit",
                IsDefault = true,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            back.Click += (_, _) =>
            {
                if (canRestart)
                { ShowSetup(); }
                else
                { window.Close(); }
            };
            window.Content = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Spacing = 16,
                Children = { new TextBlock { Text = reason }, back }
            };
            window.Title = "OpenCiv2 · Disconnected";
        }
        desktop.Exit += (_, _) => Stop();
        timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(25) };
        timer.Tick += (_, _) =>
        {
            if (pendingSinglePlayer is { } candidate && pendingView is { } loading)
            {
                try
                {
                    loading.Tick(resume: false);
                    if (candidate.Ready)
                    { Finish(candidate, loading); }
                    else if (candidate.Stopped)
                    { Discard("Could not complete loading: " + loading.Failure); }
                    if (RuntimeFeature.IsDynamicCodeSupported && (pendingView is not null || gameView == loading))
                    { Observe?.Invoke(loading.Snapshot()); }
                }
                catch (Exception error) { Discard("Could not complete loading: " + error.Message); }
            }
            else if (setupView is { } setup)
            {
                if (RuntimeFeature.IsDynamicCodeSupported)
                { Observe?.Invoke(setup.Snapshot()); }
            }
            else if (gameView is { } game)
            {
                game.Tick();
                if (RuntimeFeature.IsDynamicCodeSupported)
                { Observe?.Invoke(game.Snapshot()); }
                bool canRestart = newGameFactory is not null && allowReplacement;
                if (game.DisconnectReason != null || game.GameClosed && canRestart)
                {
                    automation?.Dispose();
                    automation = null;
                    singlePlayer?.Dispose();
                    singlePlayer = null;
                    gameView = null;
                    if (game.DisconnectReason is { } reason)
                    { ShowDisconnect(reason, canRestart); }
                    else
                    { ShowSetup(); }
                }
            }
        };
        timer.Start();
    }
}
