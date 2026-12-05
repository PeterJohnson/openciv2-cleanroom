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

public sealed record HeraldMovieMedia(HeraldPresentation Audience, string Identity, OwnedList<byte>? Video,
    OwnedList<byte>? Soundtrack, OwnedList<VideoFrameRange> Segments);

/// <summary>P10 media within an authenticated V05 decision. Skip/replay cannot answer
/// the audience. Every asynchronous frame is revoked when the dialog changes.</summary>
internal sealed class HeraldVideoView : StackPanel
{
    private readonly IPresentationVideo? player;
    private readonly Func<ReadOnlyMemory<byte>, CancellationToken, Task<PcmAudio>>? decode;
    private readonly Image picture = new() { Height = 220, Stretch = Stretch.Uniform };
    private readonly TextBlock caption = new() { TextWrapping = TextWrapping.Wrap };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap };
    internal Button Skip { get; } = new() { Content = "Skip herald video" };
    internal Button Replay { get; } = new() { Content = "Replay herald video" };
    internal bool Playing { get; private set; }
    internal bool HasImage => picture.Source is not null;
    internal int Frames { get; private set; }
    internal string Status => status.Text ?? "";
    private DialogIdentity? identity;
    private HeraldMovieMedia? media;
    private CancellationTokenSource? cancellation;
    private WriteableBitmap? bitmap;
    private int generation;
    internal HeraldVideoView(IPresentationVideo? player, Func<ReadOnlyMemory<byte>, CancellationToken, Task<PcmAudio>>? decode)
    {
        this.player = player;
        this.decode = decode;
        IsVisible = false;
        Spacing = 6;
        AutomationProperties.SetAutomationId(this, "herald.video");
        AutomationProperties.SetAutomationId(Skip, "herald.video.skip");
        AutomationProperties.SetAutomationId(Replay, "herald.video.replay");
        Children.Add(caption);
        Children.Add(picture);
        Children.Add(status);
        Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { Skip, Replay } });
        Skip.Click += (_, _) => { Stop(); status.Text = "Video skipped."; Replay.IsEnabled = media?.Video is not null && player is not null; };
        Replay.Click += (_, _) => Start();
        DetachedFromVisualTree += (_, _) => Show(null, null);
    }
    internal void Show(DialogIdentity? current, HeraldMovieMedia? content)
    {
        if (identity == current && media == content)
        {
            return;
        }

        Stop();
        identity = current;
        media = content;
        IsVisible = current is not null && content is not null;
        caption.Text = IsVisible ? content!.Audience.Caption : "";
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
        picture.Source = null;
        bitmap?.Dispose();
        bitmap = null;
    }
    private void Start()
    {
        Stop();
        Frames = 0;
        Replay.IsEnabled = false;
        if (media?.Video is null || player is null || identity is null)
        { status.Text = "Herald video unavailable."; return; }
        var lifetime = cancellation = new CancellationTokenSource();
        Playing = Skip.IsEnabled = true;
        status.Text = "Playing herald…";
        _ = Play(media, generation, lifetime);
    }
    private async Task Play(HeraldMovieMedia content, int expected, CancellationTokenSource lifetime)
    {
        string result = "Video complete.";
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
            // Greeting followed by one idle range. Decorative infinite loops and response
            // staging are optional; never play another authored response as an idle frame.
            foreach (var range in content.Segments.Take(2))
            {
                lifetime.Token.ThrowIfCancellationRequested();
                var outcome = await player!.PlayAsync(new(content.Identity, content.Audience.Caption, content.Video!.ToArray(), range.First, range.Last, audio),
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
                            picture.InvalidateVisual();
                        });
                    }, lifetime.Token).ConfigureAwait(false);
                if (outcome.Result != MediaResult.Completed)
                { result = "Herald video unavailable. " + outcome.Diagnostic; break; }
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
        catch (Exception error) { result = "Herald video unavailable. " + error.Message; }
        finally
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (generation == expected)
                { Playing = Skip.IsEnabled = false; Replay.IsEnabled = true; cancellation = null; status.Text = result.Length <= 512 ? result : result[..512]; }
            });
            lifetime.Dispose();
        }
    }
}
