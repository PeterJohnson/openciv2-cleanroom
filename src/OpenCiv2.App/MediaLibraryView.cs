using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using OpenCiv2.Base;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.App;

/// <summary>A real presentation caller for the free baseline and explicitly imported media.
/// It has no game client and cannot answer a pending interaction.</summary>
internal sealed class MediaLibraryView : StackPanel
{
    internal ComboBox Selection { get; } = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    internal Button Play { get; } = new() { Content = "Play" };
    internal Button StopButton { get; } = new() { Content = "Stop", IsEnabled = false };
    internal TextBlock Status { get; } = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Image image = new() { Height = 360, Stretch = Stretch.Uniform };
    private readonly StockMedia stock;
    private readonly Func<ReadOnlyMemory<byte>, CancellationToken, Task<PcmAudio>> decode;
    private readonly IPresentationMedia audio;
    private readonly IPresentationVideo? video;
    private CancellationTokenSource? playback;
    private WriteableBitmap? bitmap;
    private int generation;
    private readonly SemaphoreSlim playbackGate = new(1);
    internal bool HasImage => image.Source is not null;
    internal MediaLibraryView(StockMedia stock, Func<ReadOnlyMemory<byte>, CancellationToken, Task<PcmAudio>> decode,
        IPresentationMedia audio, IPresentationVideo? video)
    {
        this.stock = stock;
        this.decode = decode;
        this.audio = audio;
        this.video = video;
        Margin = new(20);
        Spacing = 12;
        Background = Brush.Parse("#f9f6ed");
        Children.Add(new TextBlock { Text = "Sounds, music and movies", FontSize = 24 });
        Children.Add(new TextBlock { Text = "Free stock media from openciv2-assets. You can also open your own audio or movie.", TextWrapping = TextWrapping.Wrap });
        Selection.ItemsSource = stock.Entries.Select(e => e.Kind + " · " + e.Title).ToArray();
        Selection.SelectedIndex = 0;
        Children.Add(Selection);
        var open = new Button { Content = "Open media file…" };
        Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { Play, StopButton, open } });
        Children.Add(image);
        Children.Add(Status);
        AutomationProperties.SetAutomationId(this, "media.library");
        AutomationProperties.SetAutomationId(Selection, "media.selection");
        AutomationProperties.SetAutomationId(Play, "media.play");
        AutomationProperties.SetAutomationId(StopButton, "media.stop");
        Play.Click += async (_, _) => await PlaySelected();
        StopButton.Click += (_, _) => Stop();
        Selection.SelectionChanged += (_, _) => Stop();
        open.Click += async (_, _) =>
        {
            Stop();
            int expected = generation;
            try
            {
                var file = await new AvaloniaFileTransfer(() => TopLevel.GetTopLevel(this)).ImportAsync(CancellationToken.None);
                if (expected == generation && file is not null)
                { await PlayBytes(file.Name, file.Name, file.Bytes.ToArray(), null); }
            }
            catch (Exception error) { if (expected == generation) { Status.Text = "Cannot open this media: " + error.Message; } }
        };
        DetachedFromVisualTree += (_, _) => Stop();
    }
    internal Task PlaySelected()
    {
        if (Selection.SelectedIndex is < 0 || Selection.SelectedIndex >= stock.Entries.Count)
        { return Task.CompletedTask; }
        var item = stock.Entries[Selection.SelectedIndex];
        return PlayBytes(item.Id, item.Title, item.Bytes.ToArray(), item.Audio?.ToArray());
    }
    internal void Stop()
    {
        ++generation;
        playback?.Cancel();
        playback = null;
        Play.IsEnabled = true;
        StopButton.IsEnabled = false;
        image.Source = null;
        bitmap?.Dispose();
        bitmap = null;
        Status.Text = "Playback stopped.";
    }
    private async Task PlayBytes(string identity, string title, ReadOnlyMemory<byte> bytes, byte[]? soundtrack)
    {
        Stop();
        int expected = generation;
        using var lifetime = new CancellationTokenSource();
        playback = lifetime;
        Play.IsEnabled = false;
        StopButton.IsEnabled = true;
        Status.Text = "Playing “" + title + "”…";
        bool admitted = false;
        try
        {
            await playbackGate.WaitAsync(lifetime.Token);
            admitted = true;
            bool movie = bytes.Length >= 12 && bytes.Span[..4].SequenceEqual("RIFF"u8)
                && (bytes.Span.Slice(8, 4).SequenceEqual("WEBP"u8) || bytes.Span.Slice(8, 4).SequenceEqual("AVI "u8));
            VideoPlaybackResult result;
            if (movie)
            {
                if (video is null)
                { throw new InvalidDataException("Video playback is unavailable."); }
                var pcm = soundtrack is null ? null : await decode(soundtrack, lifetime.Token);
                result = await video.PlayAsync(new(identity, title, bytes, 0, null, pcm), async (pixels, token) =>
                {
                    await Dispatcher.UIThread.InvokeAsync(() =>
                    {
                        if (expected != generation || token.IsCancellationRequested)
                        { return; }
                        if (bitmap is null || bitmap.PixelSize != new PixelSize(pixels.Width, pixels.Height))
                        { bitmap?.Dispose(); bitmap = new(new(pixels.Width, pixels.Height), new(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul); image.Source = bitmap; }
                        using var buffer = bitmap.Lock();
                        for (int row = 0; row < pixels.Height; ++row)
                        { Marshal.Copy(pixels.Bgra, row * pixels.Width * 4, buffer.Address + row * buffer.RowBytes, pixels.Width * 4); }
                        image.InvalidateVisual();
                    });
                }, lifetime.Token);
            }
            else
            { result = new(await audio.PlayAsync(new(identity, title, await decode(bytes, lifetime.Token)), lifetime.Token)); }
            if (expected == generation)
            { Status.Text = result.Diagnostic ?? "Playback " + result.Result.ToString().ToLowerInvariant() + "."; }
        }
        catch (OperationCanceledException) { if (expected == generation) { Status.Text = "Playback stopped."; } }
        catch (Exception error) { if (expected == generation) { Status.Text = "Cannot play this media: " + error.Message; } }
        finally
        {
            if (admitted)
            { playbackGate.Release(); }
            if (expected == generation)
            { playback = null; Play.IsEnabled = true; StopButton.IsEnabled = false; }
        }
    }
}
