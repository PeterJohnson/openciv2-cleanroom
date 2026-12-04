using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Formats.Content;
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
        var window = new Window { Width = 760, Height = 680, Content = view };
        window.Show(); Dispatcher.UIThread.RunJobs();
        try
        {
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
            File.WriteAllText(Path.Combine(output, "media-ui.json"), "{\"passed\":true,\"audio\":\"silent\",\"checks\":7}\n");
            Console.WriteLine("Media UI checks passed: " + output);
        }
        finally { view.Stop(); window.Close(); }
        void Capture(string name)
        {
            view.Measure(new(760, 680)); view.Arrange(new(0, 0, 760, 680)); view.UpdateLayout();
            using var bitmap = new RenderTargetBitmap(new(760, 680), new(96, 96));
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
