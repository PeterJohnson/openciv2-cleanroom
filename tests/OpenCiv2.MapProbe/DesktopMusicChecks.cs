using System.Diagnostics;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static class DesktopMusicChecks
{
    private sealed class DecodedAudio : IPresentationMedia
    {
        internal MediaRequest? Request;
        public Task<MediaResult> PlayAsync(MediaRequest request, CancellationToken cancellation = default)
        { Request = request; return Task.FromResult(MediaResult.Skipped); }
    }
    private sealed class ForegroundVideo : IPresentationVideo
    {
        public async Task<VideoPlaybackResult> PlayAsync(VideoRequest request, Func<VideoPixels, CancellationToken, Task> frame, CancellationToken cancellation = default)
        {
            await frame(new(1, 1, [0, 128, 255, 255]), cancellation);
            await Task.Delay(Timeout.Infinite, cancellation);
            return new(MediaResult.Completed);
        }
    }
    private sealed record Call(int Track, CancellationToken Token, TaskCompletionSource<MediaResult> Done);
    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        Directory.CreateDirectory(output);
        var checks = new List<string>();
        void Require(bool value, string name) { if (!value) throw new InvalidOperationException(name); checks.Add(name); }
        var calls = new List<Call>();
        Task<MediaResult> Play(int track, CancellationToken token)
        {
            var call = new Call(track, token, new(TaskCreationOptions.RunContinuationsAsynchronously));
            lock (calls) { calls.Add(call); }
            return call.Done.Task;
        }
        int Count() { lock (calls) { return calls.Count; } }
        Call Last() { lock (calls) { return calls[^1]; } }
        using (var music = new DesktopMusicPlayback([(2, "First"), (3, "Second")], Play))
        {
            music.Play(3);
            Require(Count() == 0, "candidate scenario requests remain silent until installation");
            music.Refresh(true);
            Require(Count() == 1 && Last().Track == 3, "explicit scenario selection overrides stock start");
            var old = Last(); music.Next();
            Require(old.Token.IsCancellationRequested && Count() == 1, "replacement cancels and waits for device release");
            old.Done.SetResult(MediaResult.Completed); Pump(() => Count() == 2);
            Require(Last().Track == 2 && music.Status.Contains("First"), "late old completion cannot replace the current selection");
            Last().Done.SetResult(MediaResult.Completed); Pump(() => music.Status == "Music completed."); music.Refresh(true);
            Require(Count() == 3 && Last().Track == 3, "completed music advances the stock playlist");
            old = Last(); music.Refresh(false);
            Require(old.Token.IsCancellationRequested, "concealment cancels playback immediately");
            old.Done.SetResult(MediaResult.Completed); Pump(() => old.Done.Task.IsCompleted);
            music.Refresh(false); Require(Count() == 3 && music.Status == "Music paused.", "concealed refresh cannot restart music");
            music.Refresh(true); Pump(() => Count() == 4);
            old = Last(); music.Play(99);
            Require(old.Token.IsCancellationRequested && music.Status == "Music track 99 is unavailable.", "missing explicit track reports without substitution");
            old.Done.SetResult(MediaResult.Cancelled); music.Refresh(true);
            Require(Count() == 4, "unavailable scenario request does not fall back on refresh");
            music.Next(); Pump(() => Count() == 5);
            Last().Done.SetResult(MediaResult.Unavailable); Pump(() => music.Status == "Music unavailable.");
            for (int i = 0; i < 20; i++) music.Refresh(true);
            Require(Count() == 5, "device failure does not retry every frame");
            music.SetEnabled(false); music.SetEnabled(true); Pump(() => Count() == 6);
            Require(music.Status.Contains("First"), "explicit unmute retries a failed device");
            old = Last(); music.Dispose();
            Require(old.Token.IsCancellationRequested, "disposing the owner cancels its device");
            old.Done.SetResult(MediaResult.Completed); music.Refresh(true);
            Require(Count() == 6, "disposed owner cannot restart after late completion");
        }
        using (var skipped = new DesktopMusicPlayback([(2, "Silent")], (_, _) => Task.FromResult(MediaResult.Skipped)))
        {
            skipped.Refresh(true);
            Require(skipped.Status == "Music skipped.", "synchronous silent output is reported truthfully");
            skipped.Refresh(true); Require(skipped.Status == "Music skipped.", "silent output cannot spin through a playlist");
        }
        using (var failed = new DesktopMusicPlayback([(2, "Broken")], (_, _) => throw new IOException("decoder failure")))
        {
            failed.Refresh(true);
            Require(failed.Status.Contains("decoder failure"), "decoder exception becomes a presentation diagnostic");
        }
        FoundationSuite.WithOrdinaryOwner((game, runtime) =>
        {
            runtime.World.Globals.GameOptions.Music = true;
            int starts = 0, stops = 0;
            async Task<MediaResult> Hold(int track, CancellationToken token)
            {
                Interlocked.Increment(ref starts);
                try { await Task.Delay(Timeout.Infinite, token); }
                finally { Interlocked.Increment(ref stops); }
                return MediaResult.Completed;
            }
            using var music = new DesktopMusicPlayback([(2, "First"), (3, "Second")], Hold);
            music.BindPreference(() => runtime.World.Globals.GameOptions.Music);
            var display = new SinglePlayerDesktopPresentation();
            using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", display) { Music = music };
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, display, painter, false) { Background = Avalonia.Media.Brushes.White };
            var window = new Window { Width = 1200, Height = 850, Content = view }; window.Show();
            Dispatcher.UIThread.RunJobs(); view.Activate(); Pump(() => starts == 1);
            byte[] world = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
            var cursor = game.Player.SubmissionCursor;
            var controls = view.GetLogicalDescendants().OfType<MusicControls>().Single();
            Click(controls.Toggle); Pump(() => stops == 1);
            Require(!music.Enabled && controls.Status.Text == "Music muted.", "actual game mute control stops playback");
            Click(controls.Toggle); Pump(() => starts == 2);
            Click(controls.NextTrack); Pump(() => starts == 3 && stops == 2);
            Require(controls.Status.Text!.Contains("Second"), "actual game next control replaces the selected song");
            DesktopMenuInput.Invoke(DesktopMenuInput.Require(view, "single-player.music.pick"));
            Dispatcher.UIThread.RunJobs();
            var tracks = view.GetLogicalDescendants().OfType<ListBox>().Single(list => AutomationProperties.GetAutomationId(list) == "music.tracks");
            Button MusicButton(string id) => view.GetLogicalDescendants().OfType<Button>().Single(button => AutomationProperties.GetAutomationId(button) == "music." + id);
            Require(tracks.ItemCount == 2 && tracks.SelectedIndex == 1, "Pick music follows the active track");
            tracks.SelectedIndex = 0;
            Require(music.SelectedTrack == 3, "browsing does not interrupt playback");
            Click(MusicButton("play")); Pump(() => starts == 4 && stops == 3);
            Require(music.SelectedTrack == 2 && music.ScenarioTrack is null, "Play switches tracks without inventing a scenario request");
            Click(MusicButton("stop")); Pump(() => stops == 4);
            Require(!music.Enabled && !MusicButton("skip").IsEnabled, "Stop persists until Play");
            music.Play(99);
            view.Activate();
            Require(tracks.ItemCount == 3 && tracks.SelectedIndex == 0 && tracks.Items[0]!.ToString()!.Contains("unavailable"), "missing requested track stays distinct from the stock list");
            Click(MusicButton("play")); view.Activate();
            Require(starts == 4 && music.Status.Contains("99"), "selecting a missing scenario track cannot substitute a stock track");
            tracks.SelectedIndex = 2;
            Click(MusicButton("play")); Pump(() => starts == 5);
            var done = MusicButton("close");
            Click(done);
            Click(done);
            Require(tracks.Parent is null && music.SelectedTrack == 3 && music.ScenarioTrack == 99, "Done removes private controls and leaves the chosen song playing");
            Require(world.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && random == runtime.GameplayRandom.Capture()
                && cosmetic == runtime.PresentationRandom.Capture() && cursor == game.Player.SubmissionCursor,
                "music controls leave complete world/process, both RNG streams and command cursor unchanged");
            using (var bitmap = new RenderTargetBitmap(new(1200, 850), new(96, 96)))
            { view.Measure(new(1200, 850)); view.Arrange(new(0, 0, 1200, 850)); view.UpdateLayout(); bitmap.Render(view); bitmap.Save(Path.Combine(output, "music-controls.png"), PngBitmapEncoderOptions.Default); }
            window.Content = new TextBlock { Text = "New / load game" }; Pump(() => stops == 5);
            Require(music.Status == "Music paused.", "leaving the actual game view stops playback");
            window.Content = view; view.Activate(); Pump(() => starts == 6);
            Require(music.Status.Contains("Second"), "returning to the game resumes its selected song");
            runtime.World.Globals.GameOptions.Music = false;
            view.Activate(); Pump(() => stops == 6);
            Require(music.Status == "Music disabled by game options.", "F03 game music preference gates automatic playback");
            runtime.World.Globals.GameOptions.Music = true; view.Activate(); Pump(() => starts == 7);
            window.Close(); Pump(() => stops == 7);
            Require(music.Status == "Music paused.", "closing the actual game window cancels music");
        });
        FoundationSuite.WithDesktopHeraldOwner(true, (game, runtime, command) =>
        {
            int starts = 0, stops = 0;
            async Task<MediaResult> Hold(int track, CancellationToken token)
            {
                Interlocked.Increment(ref starts);
                try { await Task.Delay(Timeout.Infinite, token); }
                finally { Interlocked.Increment(ref stops); }
                return MediaResult.Completed;
            }
            using var music = new DesktopMusicPlayback([(2, "Scenario track")], Hold);
            var display = new SinglePlayerDesktopPresentation();
            using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", display)
            { Music = music, FollowOnAttach = command };
            owner.ConfigureHeraldMovies(audience => new(audience, "owned-fixture", new([1]), null,
                new([new VideoFrameRange(0, 0), new(0, 0), new(0, 0), new(0, 0), new(0, 0)])));
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, display, painter, false, videoPlayer: new ForegroundVideo());
            var window = new Window { Width = 1200, Height = 850, Content = view }; window.Show();
            view.AttachAutomation(null); view.Activate(); Dispatcher.UIThread.RunJobs();
            var herald = view.GetLogicalDescendants().OfType<HeraldVideoView>().Single();
            Pump(() => herald.HasImage);
            Require(herald.Playing && starts == 0, "foreground diplomatic movie takes priority over background music");
            var question = game.Player.Result(command)!.Interaction!.Id;
            Click(herald.Skip); view.Activate(); Pump(() => starts == 1);
            Require(game.Player.Result(command)!.Interaction!.Id == question,
                "skipping a movie resumes music while retaining the real private text choice");
            Click(herald.Replay); view.Activate(); Pump(() => stops == 1);
            Require(music.Status == "Music paused.", "foreground replay cancels background music again");
            window.Close();
        });
        using (var fixture = new FoundationSuite.DesktopHotseatOwnerFixture(timerSeconds: 0))
        {
            int starts = 0, stops = 0;
            async Task<MediaResult> Hold(int track, CancellationToken token)
            {
                Interlocked.Increment(ref starts);
                try { await Task.Delay(Timeout.Infinite, token); }
                finally { Interlocked.Increment(ref stops); }
                return MediaResult.Completed;
            }
            using var music = new DesktopMusicPlayback([(2, "Private scenario track")], Hold);
            music.Play(2);
            var display = new SinglePlayerDesktopPresentation();
            var state = new HotseatDesktopState(fixture.Saved,
                new(fixture.Saved.View.Cursor, null, null, null, null, false, null, false, false),
                new(0, 0, 0, false, false, false, 0));
            using var owner = HotseatDesktopGame.RestoreNative(state, fixture.Services with { Present = display.Create }, display,
                "unused", _ => CoreSaveStatus.Success, music.Dispose);
            owner.Music = music;
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, display, painter, false);
            var window = new Window { Width = 1200, Height = 850, Content = view }; window.Show();
            Dispatcher.UIThread.RunJobs(); view.Activate();
            var gate = view.GetLogicalDescendants().OfType<HotseatGate>().Single();
            Require(starts == 0 && owner.Player is null && music.Status == "Music paused.", "restored hotseat cannot reveal a requested track before authentication");
            ((TextBox)gate.Controls["password"]).Text = "wrong"; Click((Button)gate.Controls["continue"]);
            Require(starts == 0 && owner.Player is null, "wrong password cannot activate scenario music");
            ((TextBox)gate.Controls["password"]).Text = "Secret"; Click((Button)gate.Controls["continue"]);
            view.Activate(); owner.MarkInstalled(); Pump(() => starts == 1);
            Require(owner.Player is not null, "authenticated hotseat starts its selected music");
            owner.Dispose(); Pump(() => stops == 1);
            Require(music.Status == "Music paused.", "hotseat disposal clears music at its private-view barrier");
            window.Close();
        }
        var decoder = new NativeVideoDecoder(Path.Combine(AppContext.BaseDirectory, "video/ffmpeg"), Path.Combine(AppContext.BaseDirectory, "video/ffprobe"));
        DesktopStockMedia.Configure(Path.Combine(AppContext.BaseDirectory, "content/media"), decoder);
        MixedContent(output, Require);
        foreach (int track in new[] { 2, 12 })
        {
            var sink = new DecodedAudio();
            var playback = DesktopStockMedia.PlayTrack(track, sink, CancellationToken.None);
            Pump(() => playback.IsCompleted);
            Require(playback.GetAwaiter().GetResult() == MediaResult.Skipped && sink.Request?.Audio is { Frames: > 0 }
                && sink.Request.Identity == DesktopStockMedia.Catalog!.Music(track)!.Id,
                "pinned stock track " + track + " decodes through the production path with truthful silent output");
        }
        File.WriteAllText(Path.Combine(output, "music.json"), JsonSerializer.Serialize(new { passed = true, checks, audio = "controlled output; pinned Ogg decode" }, new JsonSerializerOptions { WriteIndented = true }));
        File.WriteAllText(Path.Combine(output, "music.identity.json"), ApplicationIdentity.Read(typeof(DesktopMusicChecks).Assembly, typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly));
        Console.WriteLine("Music checks passed: " + checks.Count);
    }
    private static void MixedContent(string output, Action<bool, string> require)
    {
        string home = Directory.CreateDirectory(Path.Combine(output, "classic")).FullName;
        string music = Directory.CreateDirectory(Path.Combine(home, "MuSiC")).FullName;
        File.WriteAllText(Path.Combine(home, "rules.txt"), "@UNITS\n");
        File.WriteAllBytes(Path.Combine(music, "TRACK02.Wav"), DesktopEditorChecks.EventWave());
        File.WriteAllBytes(Path.Combine(music, "track12.ogg"), DesktopStockMedia.Catalog!.Music(12)!.Bytes.ToArray());
        File.WriteAllBytes(Path.Combine(music, "Track01.wav"), DesktopEditorChecks.EventWave());
        var source = new DesktopMusicSource(DesktopBase.Parse(home));
        require(source.Tracks.Select(t => t.Track).SequenceEqual([2, 12]), "classic playlist includes only available logical tracks");
        foreach (int number in new[] { 2, 12, 3 })
        {
            var sink = new DecodedAudio();
            var play = source.Play(number, sink, CancellationToken.None);
            Pump(() => play.IsCompleted);
            var result = play.GetAwaiter().GetResult();
            require(number == 3 ? result == MediaResult.Unavailable && sink.Request is null :
                result == MediaResult.Skipped && sink.Request?.Identity == $"classic.track{number:D2}" && sink.Request.Audio is { Frames: > 0 },
                "classic file playback and missing track policy " + number);
        }
        var preferences = new GraphicsPreferences(Path.Combine(output, "profile"));
        SeamApp.GraphicsPreferences = preferences;
        NewGameRequest? request = null;
        var setup = new NewGameView((candidate, _, _, _) =>
        {
            request = candidate;
            return Task.FromResult<IDesktopGame?>(null);
        }, (_, _) => throw new InvalidOperationException());
        var window = new Window { Width = 800, Height = 600, Content = setup };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        Control Find(string id) => setup.GetLogicalDescendants().OfType<Control>().Single(c => AutomationProperties.GetAutomationId(c) == "setup." + id);
        void Press(string id) => Click((Button)Find(id));
        Press("settings");
        Press("game-content");
        var options = new[] { "art-mode", "sound-mode", "music-mode", "article-mode", "game-mode" }.Select(id => (ComboBox)Find(id)).ToArray();
        var style = (ComboBox)Find("style-mode");
        require(options.All(c => !c.IsEnabled && c.SelectedIndex == 0) && !style.IsEnabled, "Modern settings before choosing the original game");
        var folder = (TextBox)Find("installation");
        folder.Text = home;
        Pump(() => options.All(c => c.IsEnabled));
        require(!style.IsEnabled && style.SelectedIndex == 0, "Style remains locked to Modern");
        options[2].SelectedIndex = 1;
        Press("apply-art");
        Pump(() => preferences.Artwork.Music == ContentMode.Classic);
        using var classic = new DesktopMusicPlayback();
        require(classic.Tracks.Count == 2 && preferences.Artwork.NewWorldDirectory == "", "music alone keeps bundled rules");
        options[2].SelectedIndex = 0;
        options[4].SelectedIndex = 1;
        Press("save-art");
        Pump(() => preferences.Artwork.Game == ContentMode.Classic);
        using var modern = new DesktopMusicPlayback();
        require(modern.Tracks.Count == 11 && classic.Tracks.Count == 2, "new playlist selection leaves the previous owner intact");
        modern.ChangeSource(new DesktopMusicSource(new(ContentMode.Classic, home)));
        require(modern.Tracks.Count == 2 && classic.Tracks.Count == 2, "switch the current playlist to Classic");
        modern.ChangeSource(null);
        require(modern.Tracks.Count == 11 && classic.Tracks.Count == 2, "as loaded restores the original playlist");
        Press("home");
        Press("home");
        Press("start");
        require(request?.Directory == home, "new world receives the selected classic data directory");
        setup.Close();
        window.Close();
        SeamApp.GraphicsPreferences = null;
    }

    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static void Pump(Func<bool> done)
    {
        var clock = Stopwatch.StartNew();
        while (!done())
        {
            Dispatcher.UIThread.RunJobs(); Thread.Sleep(5);
            if (clock.Elapsed.TotalSeconds > 10) throw new TimeoutException("Music check did not settle");
        }
        Dispatcher.UIThread.RunJobs();
    }
}
