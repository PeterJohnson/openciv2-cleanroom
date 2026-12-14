using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Formats.Content;
using OpenCiv2.FoundationCases;
using OpenCiv2.Platform.Native;

internal static class DesktopMediaUiChecks
{
    internal static void Run(string root, string output)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Directory.CreateDirectory(output);
        var stock = StockMedia.Load(name => File.OpenRead(Path.Combine(root, name)));
        var decoder = new NativeVideoDecoder(Path.Combine(AppContext.BaseDirectory, "video/ffmpeg"), Path.Combine(AppContext.BaseDirectory, "video/ffprobe"));
        var view = new MediaLibraryView(stock, decoder.DecodeAudioAsync, new SilentMedia(), new WebpVideoPlayer(new SilentMedia()));
        var window = SeamApp.CreateMediaWindow(view);
        window.Show(); Dispatcher.UIThread.RunJobs();
        try
        {
            Capture("audio.png");
            view.Selection.SelectedIndex = 89;
            Task playing = view.PlaySelected();
            Pump(() => view.HasImage || playing.IsCompleted);
            Require(view.HasImage && !playing.IsCompleted, "wonder renders while playing");
            Capture("pyramids.png");
            view.Stop(); Pump(() => playing.IsCompleted);
            Require(!view.HasImage && view.Play.IsEnabled && !view.StopButton.IsEnabled, "stop clears video and controls");
            view.Selection.SelectedIndex = 90;
            playing = view.PlaySelected(); Pump(() => view.HasImage || playing.IsCompleted);
            Require(view.HasImage, "herald renders"); Capture("herald.png");
            view.Selection.SelectedIndex = 0; Pump(() => playing.IsCompleted);
            Require(!view.HasImage, "selection cancels without late frames");
            playing = view.PlaySelected(); Pump(() => playing.IsCompleted);
            Require(view.Status.Text == "Playback skipped.", "silent audio outcome visible");
            view.Selection.SelectedIndex = 89;
            playing = view.PlaySelected(); Pump(() => view.HasImage || playing.IsCompleted);
            window.Close(); Pump(() => playing.IsCompleted);
            Require(!view.HasImage, "closing releases video");
            DesktopStockMedia.Configure(root, decoder);
            var resources = ClassicGameplayResources.WithoutClassicFiles(output, new(output, output, output), "GAME", output, output);
            var selected = DesktopStockMedia.AddStockResources(resources);
            var pyramids = stock.Entries.Single(e => e.Id == "wonder.pyramids");
            Require(selected.WonderVideos.Read(0)!.Bytes!.SequenceEqual(pyramids.Bytes)
                && selected.WonderVideos.Read(0)!.Soundtrack!.SequenceEqual(pyramids.Audio!), "stock wonder binds video and soundtrack");
            Require(selected.WonderVideos.Movies.Skip(1).All(m => m.Bytes is null), "missing stock wonders remain explicit absences");
            var empty = resources.WonderVideos.Movies.ToArray(); empty[0] = empty[0] with { Bytes = new([]) };
            var authored = new ClassicGameplayResources(resources.Working, resources.Context, resources.ScenarioDirectory,
                resources.MediaHome, resources.Text, resources.Waves, resources.Graphics, resources.CouncilVideos, new(empty));
            Require(DesktopStockMedia.AddStockResources(authored).WonderVideos.Read(0)!.Bytes!.Count == 0,
                "present empty authored movie prevents stock fallback");
            var restored = ClassicGameplayResourcesCodec.Decode(ClassicGameplayResourcesCodec.Encode(selected));
            int continuations = 0;
            var automatic = new WonderMovieView(new WebpVideoPlayer(new SilentMedia()), decoder.DecodeAudioAsync, _ => ++continuations);
            var movieWindow = new Window { Width = 900, Height = 640, Content = automatic }; movieWindow.Show();
            var movie = restored.WonderVideos.Read(0)!;
            automatic.Open(new(1, 0, "Installed Pyramids", true), new(movie.Path, movie.Bytes!, movie.Soundtrack));
            Pump(() => automatic.HasImage || !automatic.Playing);
            Require(automatic.HasImage && automatic.Playing, "automatic restored wonder renders pinned animated WebP with decoded soundtrack");
            using (var bitmap = new RenderTargetBitmap(new(900, 640), new(96, 96)))
            { bitmap.Render(automatic); bitmap.Save(Path.Combine(output, "automatic-pyramids.png"), PngBitmapEncoderOptions.Default); }
            automatic.Skip.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Require(!automatic.Playing && !automatic.HasImage && continuations == 0, "automatic Skip preserves caller continuation");
            automatic.Continue.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Require(!automatic.IsVisible && continuations == 1, "automatic Continue releases caller once");
            movieWindow.Close();
            var russian = stock.Entries.Single(e => e.Id == "herald.russians");
            var selectedHerald = restored.HeraldVideos.Read(7)!;
            Require(selectedHerald.Bytes!.SequenceEqual(russian.Bytes) && selectedHerald.Segments.SequenceEqual(russian.Segments)
                && selectedHerald.Segments[0] == new VideoFrameRange(0, 35), "stock herald retains its own authored segments");
            Require(restored.HeraldVideos.Movies.Where((_, i) => i != 7).All(m => m.Bytes is null), "other missing heralds do not borrow Russian content");
            var authoredHeralds = resources.HeraldVideos.Movies.ToArray(); authoredHeralds[7] = authoredHeralds[7] with { Bytes = new([]) };
            var overrideResources = new ClassicGameplayResources(resources.Working, resources.Context, resources.ScenarioDirectory,
                resources.MediaHome, resources.Text, resources.Waves, resources.Graphics, resources.CouncilVideos, resources.WonderVideos, new(authoredHeralds));
            var retainedOverride = DesktopStockMedia.AddStockResources(overrideResources).HeraldVideos.Read(7)!;
            Require(retainedOverride.Bytes!.Count == 0 && retainedOverride.Segments[0] == new VideoFrameRange(0, 29),
                "present empty herald prevents stock bytes and frame ranges from replacing authored input");
            FoundationSuite.WithDesktopHeraldOwner(true, (game, runtime, command) =>
            {
                var question = game.Player.Result(command)!.Interaction!;
                var audience = game.ReadHerald(command, question.Id)!;
                var herald = new HeraldVideoView(new WebpVideoPlayer(new SilentMedia()), decoder.DecodeAudioAsync);
                var heraldWindow = new Window { Width = 480, Height = 500, Content = herald }; heraldWindow.Show();
                herald.Show(new(audience.Observer, audience.Command, audience.Interaction),
                    new(audience, selectedHerald.Path, selectedHerald.Bytes, selectedHerald.Soundtrack, selectedHerald.Segments));
                Pump(() => herald.HasImage || !herald.Playing);
                Require(herald.HasImage, "automatic herald decodes pinned Russian greeting frames");
                herald.Measure(new(480, 500)); herald.Arrange(new(0, 0, 480, 500)); herald.UpdateLayout();
                using (var bitmap = new RenderTargetBitmap(new(480, 500), new(96, 96)))
                { bitmap.Render(herald); bitmap.Save(Path.Combine(output, "automatic-herald.png"), PngBitmapEncoderOptions.Default); }
                Pump(() => !herald.Playing);
                Require(herald.Frames == 72 && herald.Status == "Video complete." && game.Player.Result(command)!.Interaction!.Id == question.Id,
                    "greeting and idle use exactly 72 authored frames without playing other responses or answering diplomacy");
                heraldWindow.Close(); Require(!herald.HasImage && !herald.IsVisible, "herald detach revokes its last portrait");
            });
            File.WriteAllText(Path.Combine(output, "media-ui.json"), "{\"passed\":true,\"audio\":\"silent\",\"checks\":22}\n");
            Console.WriteLine("Media UI checks passed: " + output);
        }
        finally { view.Stop(); window.Close(); }
        void Capture(string name)
        {
            view.Measure(new(584, double.PositiveInfinity));
            int height = (int)Math.Ceiling(view.DesiredSize.Height);
            Require(height > 0 && height <= (view.HasImage ? 540 : 280), $"media content height {height}");
            view.Arrange(new(0, 0, 584, height)); view.UpdateLayout();
            using var bitmap = new RenderTargetBitmap(new(584, height), new(96, 96));
            bitmap.Render(view); bitmap.Save(Path.Combine(output, name), PngBitmapEncoderOptions.Default);
        }
        static void Pump(Func<bool> done)
        {
            var watch = Stopwatch.StartNew();
            while (!done())
            {
                Dispatcher.UIThread.RunJobs(); Thread.Sleep(5);
                if (watch.Elapsed.TotalSeconds > 20) { throw new TimeoutException("Media UI did not settle"); }
            }
            Dispatcher.UIThread.RunJobs();
        }
        static void Require(bool value, string description) { if (!value) { throw new InvalidOperationException(description); } }
    }
}
