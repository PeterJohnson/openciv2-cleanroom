using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using OpenCiv2.MapRendering;

namespace OpenCiv2.App;

public sealed partial class SeamApp
{
    private static NewGameFactory? newGameFactory;
    private static bool showNewGame;
    private NewGameView? setupView;
    public static void ConfigureNewGames(NewGameFactory factory, bool initially)
    { newGameFactory = factory; showNewGame = initially; }

    private void StartSinglePlayerDesktop(IClassicDesktopStyleApplicationLifetime desktop, MapPainter renderer,
        bool pinnedFonts, Func<SinglePlayerDesktopPresentation, SinglePlayerDesktopGame>? start)
    {
        SinglePlayerView? gameView = null;
        var window = new Window { Title = "OpenCiv2", Width = 1200, Height = 850, MinWidth = 800, MinHeight = 600 };
        desktop.MainWindow = window;
        void Install(SinglePlayerDesktopGame candidate, SinglePlayerDesktopPresentation presentation)
        {
            var next = new SinglePlayerView(candidate, presentation, renderer, pinnedFonts, newGameFactory is null ? null : ShowSetup);
            singlePlayer?.Dispose();
            singlePlayer = candidate;
            gameView = next;
            setupView = null;
            window.Content = next;
            window.Title = "OpenCiv2 · Single player";
        }
        void ShowSetup()
        {
            if (newGameFactory is null)
            { return; }
            setupView = new(newGameFactory, Install, gameView is null ? null : () =>
            { setupView?.Close(); setupView = null; window.Content = gameView; window.Title = "OpenCiv2 · Single player"; });
            window.Content = setupView;
            window.Title = "OpenCiv2 · New game";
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
        { ShowSetup(); }
        window.Activated += (_, _) =>
        { if (setupView is null) { Dispatcher.UIThread.Post(() => gameView?.RestoreModalFocus(), DispatcherPriority.Input); } };
        desktop.Exit += (_, _) => Stop();
        timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(25) };
        timer.Tick += (_, _) =>
        {
            if (setupView is { } setup)
            { Observe?.Invoke(setup.Snapshot()); }
            else if (gameView is { } game)
            { game.Tick(); Observe?.Invoke(game.Snapshot()); }
        };
        timer.Start();
    }
}
