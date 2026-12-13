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
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.App;

internal sealed record DialogMovieMedia(string Identity, string Caption, OwnedList<byte>? Video,
    OwnedList<byte>? Soundtrack, OwnedList<VideoFrameRange>? Segments = null, string? Diagnostic = null,
    string? UnavailableText = null);

/// <summary>P10 media within an authenticated decision. Skip/replay cannot answer
/// the game operation. Every asynchronous frame is revoked when the dialog changes.</summary>
internal class DialogMovieView : StackPanel
{
    private readonly string mediaName;
    private readonly IPresentationVideo? player;
    private readonly Func<ReadOnlyMemory<byte>, CancellationToken, Task<PcmAudio>>? decode;
    private readonly Image picture = new() { Height = 220, Stretch = Stretch.Uniform };
    private readonly TextBlock caption = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock unavailableText = new() { TextWrapping = TextWrapping.Wrap, IsVisible = false };
    internal Button Skip { get; } = new();
    internal Button Replay { get; } = new();
    internal bool Playing { get; private set; }
    internal bool HasImage => picture.Source is not null;
    internal int Frames { get; private set; }
    internal string Status => status.Text ?? "";
    internal string? UnavailableText => unavailableText.IsVisible ? unavailableText.Text : null;
    private DialogIdentity? identity;
    private DialogMovieMedia? media;
    private CancellationTokenSource? cancellation;
    private WriteableBitmap? bitmap;
    private int generation;
    internal DialogMovieView(string mediaName, IPresentationVideo? player, Func<ReadOnlyMemory<byte>, CancellationToken, Task<PcmAudio>>? decode)
    {
        this.mediaName = mediaName;
        Skip.Content = "Skip " + mediaName + " video";
        Replay.Content = "Replay " + mediaName + " video";
        this.player = player;
        this.decode = decode;
        IsVisible = false;
        Spacing = 6;
        AutomationProperties.SetAutomationId(this, mediaName + ".video");
        AutomationProperties.SetAutomationId(Skip, mediaName + ".video.skip");
        AutomationProperties.SetAutomationId(Replay, mediaName + ".video.replay");
        Children.Add(caption);
        Children.Add(picture);
        Children.Add(status);
        Children.Add(unavailableText);
        Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { Skip, Replay } });
        Skip.Click += (_, _) => { Stop(); status.Text = "Video skipped."; Replay.IsEnabled = media?.Video is not null && player is not null; };
        Replay.Click += (_, _) => Start();
        DetachedFromVisualTree += (_, _) => SetMedia(null, null);
    }
    internal void SetMedia(DialogIdentity? current, DialogMovieMedia? content)
    {
        if (identity == current && media == content)
        {
            return;
        }

        Stop();
        identity = current;
        media = content;
        IsVisible = current is not null && content is not null;
        caption.Text = IsVisible ? content!.Caption : "";
        if (IsVisible)
        {
            Start();
        }
        else
        { status.Text = ""; Replay.IsEnabled = false; }
    }
    private void Stop()
    {
        ++generation;
        cancellation?.Cancel();
        cancellation = null;
        Playing = Skip.IsEnabled = false;
        picture.IsVisible = false;
        picture.Source = null;
        bitmap?.Dispose();
        bitmap = null;
        unavailableText.Text = null;
        unavailableText.IsVisible = false;
    }
    private void Start()
    {
        Stop();
        Frames = 0;
        Replay.IsEnabled = false;
        Skip.IsVisible = Replay.IsVisible = media?.Video is not null && player is not null;
        if (media?.Video is null || player is null || identity is null)
        { status.Text = media?.Diagnostic ?? (mediaName + " video unavailable."); ShowUnavailableText(); return; }
        var lifetime = cancellation = new CancellationTokenSource();
        Playing = Skip.IsEnabled = true;
        status.Text = "Playing " + mediaName + "…";
        _ = Play(media, generation, lifetime);
    }
    private void ShowUnavailableText()
    {
        unavailableText.Text = media?.UnavailableText;
        unavailableText.IsVisible = media?.UnavailableText is not null;
    }
    private async Task Play(DialogMovieMedia content, int expected, CancellationTokenSource lifetime)
    {
        string result = "Video complete.";
        bool unavailable = false;
        try
        {
            PcmAudio? audio = null;
            string? audioError = null;
            if (content.Soundtrack is not null)
            {
                try
                {
                    if (decode is null)
                    {
                        audioError = "Soundtrack unavailable.";
                    }
                    else
                    {
                        audio = await decode(content.Soundtrack.ToArray(), lifetime.Token).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception) { audioError = "Soundtrack unavailable."; }
            }
            var ranges = content.Segments is null ? new[] { (First: 0, Last: (int?)null) }
                : content.Segments.Select(r => (r.First, Last: (int?)r.Last));
            foreach (var range in ranges)
            {
                lifetime.Token.ThrowIfCancellationRequested();
                var outcome = await player!.PlayAsync(new(content.Identity, content.Caption, content.Video!.ToArray(), range.First, range.Last, audio),
                    async (frame, token) =>
                    {
                        await Dispatcher.UIThread.InvokeAsync(() =>
                        {
                            if (generation != expected || token.IsCancellationRequested)
                            {
                                return;
                            }

                            if (bitmap is null || bitmap.PixelSize != new PixelSize(frame.Width, frame.Height))
                            { bitmap?.Dispose(); bitmap = new(new(frame.Width, frame.Height), new(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul); picture.Source = bitmap; }
                            using (var buffer = bitmap.Lock())
                            {
                                for (int row = 0; row < frame.Height; ++row)
                                {
                                    Marshal.Copy(frame.Bgra, row * frame.Width * 4, buffer.Address + row * buffer.RowBytes, frame.Width * 4);
                                }
                            }

                            ++Frames;
                            picture.IsVisible = true;
                            picture.InvalidateVisual();
                        });
                    }, lifetime.Token).ConfigureAwait(false);
                if (outcome.Result != MediaResult.Completed)
                { unavailable = true; result = mediaName + " video unavailable. " + outcome.Diagnostic; break; }
                if (outcome.Diagnostic is not null)
                {
                    result = outcome.Diagnostic;
                }
            }
            if (audioError is not null)
            {
                result += " " + audioError;
            }
        }
        catch (OperationCanceledException) { return; }
        catch (Exception error) { unavailable = true; result = mediaName + " video unavailable. " + error.Message; }
        finally
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (generation == expected)
                {
                    Playing = Skip.IsEnabled = false;
                    Replay.IsEnabled = true;
                    cancellation = null;
                    status.Text = result.Length <= 512 ? result : result[..512];
                    if (unavailable)
                    {
                        ShowUnavailableText();
                    }
                }
            });
            lifetime.Dispose();
        }
    }
}
