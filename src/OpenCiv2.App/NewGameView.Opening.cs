using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using OpenCiv2.Base;

namespace OpenCiv2.App;

public delegate Task<VideoPlaybackResult> OpeningMovie(
    Func<VideoPixels, CancellationToken, Task> frame, CancellationToken cancellation);

internal sealed partial class NewGameView
{
    private bool opening;
    private int openingFrames;
    private string? openingResult;

    internal void PlayOpening(OpeningMovie play)
    {
        opening = true;
        stage.IsVisible = false;
        var picture = new Image { Stretch = Stretch.Uniform, IsHitTestVisible = false };
        var layer = new Border { Background = Brushes.Black, Child = picture, Focusable = true };
        AutomationProperties.SetName(layer, "Opening movie. Press a key or click to skip.");
        var root = (Grid)Content!;
        root.Children.Add(layer);
        FocusLater(layer);
        var lifetime = new CancellationTokenSource();
        WriteableBitmap? bitmap = null;
        Key? skipping = null;
        void Finish(string result, string? warning = null)
        {
            if (!opening)
            { return; }
            opening = false;
            openingResult = result;
            if (result is "skipped" or "closed" && !lifetime.IsCancellationRequested)
            { lifetime.Cancel(); }
            picture.Source = null;
            bitmap?.Dispose();
            root.Children.Remove(layer);
            stage.IsVisible = true;
            if (closed || result == "closed")
            { return; }
            if (warning is null)
            { FocusLater(controls["start"]); return; }
            Reset("Opening movie unavailable", "VIDEO/OPENING.AVI — " + warning);
            Button("home", "Continue to title", Home);
            FocusLater(controls["home"]);
        }
        layer.PointerPressed += (_, e) => { e.Handled = true; Finish("skipped"); };
        // Hold focus until release so repeated Enter/Space cannot start a game.
        layer.KeyDown += (_, e) =>
        {
            e.Handled = true;
            if (skipping.HasValue)
            { return; }
            skipping = e.Key;
            lifetime.Cancel();
        };
        layer.KeyUp += (_, e) =>
        {
            e.Handled = true;
            if (e.Key == skipping)
            { Finish("skipped"); }
        };
        layer.LostFocus += (_, _) => { if (skipping.HasValue) { Finish("skipped"); } };
        layer.DetachedFromVisualTree += (_, _) => Finish("closed");
        // Opening may fail synchronously. Install the window before displaying
        // failure actions so keyboard focus reaches Continue.
        Dispatcher.UIThread.Post(() => _ = Run(), DispatcherPriority.Loaded);

        async Task Run()
        {
            using var playback = lifetime;
            if (!opening)
            { return; }
            VideoPlaybackResult result;
            try
            {
                result = await play(async (frame, token) =>
                {
                    await Dispatcher.UIThread.InvokeAsync(() =>
                    {
                        if (!opening || token.IsCancellationRequested)
                        { return; }
                        if (bitmap is null || bitmap.PixelSize != new PixelSize(frame.Width, frame.Height))
                        {
                            bitmap?.Dispose();
                            bitmap = new(new(frame.Width, frame.Height), new(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque);
                            picture.Source = bitmap;
                        }
                        using var buffer = bitmap.Lock();
                        for (int y = 0; y < frame.Height; y++)
                        { Marshal.Copy(frame.Bgra, y * frame.Width * 4, buffer.Address + y * buffer.RowBytes, frame.Width * 4); }
                        ++openingFrames;
                        picture.InvalidateVisual();
                    });
                }, lifetime.Token);
            }
            catch (OperationCanceledException) when (lifetime.IsCancellationRequested) { return; }
            catch (Exception error)
            { result = new(MediaResult.Unavailable, error.Message); }
            if (skipping is null)
            {
                if (result.Result == MediaResult.Completed)
                { Finish("completed"); }
                else
                { Finish("unavailable", result.Diagnostic ?? "Check the file or continue without it."); }
            }
        }
    }
}
