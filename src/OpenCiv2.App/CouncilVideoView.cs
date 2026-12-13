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

/// <summary>Private P09/P10 presentation. Playback/skip/replay never answer the
/// council. Every asynchronous frame is checked against its current generation.</summary>
internal sealed class CouncilVideoView(IPresentationVideo? player) : StackPanel
{
    private readonly Image picture = new() { Height = 112, MaxHeight = 150, Stretch = Stretch.Uniform };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap };
    internal Button Skip { get; } = new() { Content = "Skip video" };
    internal Button Replay { get; } = new() { Content = "Replay video" };
    internal string Status => status.Text ?? "";
    internal bool Playing { get; private set; }
    internal int Frames { get; private set; }
    internal bool HasImage => picture.Source is not null;
    private DialogIdentity? identity;
    private CouncilPresentation? council;
    private CancellationTokenSource? cancellation;
    private WriteableBitmap? bitmap;
    internal event Action<int>? ChapterStarted;
    private int generation;
    private bool initialized;

    internal void Show(DialogIdentity? current, CouncilPresentation? content)
    {
        if (!initialized)
        {
            initialized = true;
            Spacing = 6;
            AutomationProperties.SetAutomationId(this, "council.video");
            AutomationProperties.SetAutomationId(Skip, "council.video.skip");
            AutomationProperties.SetAutomationId(Replay, "council.video.replay");
            Children.Add(picture);

            Children.Add(status);
            Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { Skip, Replay } });
            Skip.Click += (_, _) => { Stop(); status.Text = "Video skipped."; Replay.IsEnabled = council is not null && player is not null; };
            Replay.Click += (_, _) => Start();
            DetachedFromVisualTree += (_, _) => Show(null, null);
        }
        if (identity == current && ReferenceEquals(council?.Chapters, content?.Chapters))
        {
            return;
        }

        Stop();
        identity = current;
        council = content;
        IsVisible = current is not null && content is not null && content.Chapters.Any(c => c.Clip is not null || c.ClassicFrames is not null);
        Skip.IsVisible = Replay.IsVisible = IsVisible && player is not null && content!.Chapters.Any(c => c.Clip is not null);
        if (IsVisible && !Skip.IsVisible)
        {
            status.Text = "Video unavailable. Council advice is available in the captions.";
        }
        else if (IsVisible)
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
        Playing = false;
        Skip.IsEnabled = false;
        picture.IsVisible = false;
        picture.Source = null;
        bitmap?.Dispose();
        bitmap = null;
    }
    private void Start()
    {
        Stop();
        Frames = 0;
        if (council is null || identity is null)
        {
            return;
        }

        if (player is null)
        { status.Text = "Video playback is unavailable."; Replay.IsEnabled = false; return; }
        var lifetime = cancellation = new CancellationTokenSource();
        Playing = true;
        Skip.IsEnabled = true;
        Replay.IsEnabled = false;
        status.Text = "Playing advice…";
        _ = Play(council, generation, lifetime);
    }
    private async Task Play(CouncilPresentation content, int expected, CancellationTokenSource lifetime)
    {
        string result = "Video complete.";
        try
        {
            for (int i = 0; i < content.Chapters.Count; i++)
            {
                var chapter = content.Chapters[i];
                lifetime.Token.ThrowIfCancellationRequested();
                if (chapter.Clip is not { } clip)
                { if (chapter.ClassicFrames is not null) { result = "Some council video is unavailable."; } continue; }
                await Dispatcher.UIThread.InvokeAsync(() => { if (generation == expected) { ChapterStarted?.Invoke(i); } });
                var outcome = await player!.PlayAsync(new(clip.Resource.Id, chapter.Caption ?? "", clip.Resource.File.Bytes.ToArray(), clip.StartFrame, clip.EndFrame),
                    async (frame, token) =>
                    {
                        await Dispatcher.UIThread.InvokeAsync(() =>
                        {
                            if (generation != expected || token.IsCancellationRequested)
                            {
                                return;
                            }

                            if (bitmap is null || bitmap.PixelSize != new PixelSize(frame.Width, frame.Height))
                            { bitmap?.Dispose(); bitmap = new(new(frame.Width, frame.Height), new(96, 96), PixelFormat.Bgra8888, AlphaFormat.Opaque); picture.Source = bitmap; }
                            using (var buffer = bitmap.Lock())
                            {
                                for (int row = 0; row < frame.Height; ++row)
                                {
                                    Marshal.Copy(frame.Bgra, row * frame.Width * 4, buffer.Address + row * buffer.RowBytes, frame.Width * 4);
                                }
                            }

                            picture.IsVisible = true;
                            ++Frames;
                            picture.InvalidateVisual();
                        });
                    }, lifetime.Token).ConfigureAwait(false);
                if (outcome.Result == MediaResult.Cancelled)
                {
                    lifetime.Token.ThrowIfCancellationRequested();
                }

                if (outcome.Result != MediaResult.Completed)
                {
                    result = "Video unavailable. " + outcome.Diagnostic;
                }
                else if (outcome.Diagnostic is { } diagnostic)
                {
                    result = diagnostic;
                }
            }
        }
        catch (OperationCanceledException) { return; }
        catch (Exception error) { result = "Video unavailable. " + error.Message; }
        finally
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (generation == expected)
                { Playing = false; Skip.IsEnabled = false; Replay.IsEnabled = true; status.Text = result.Length <= 512 ? result : result[..512]; cancellation = null; }
            });
            lifetime.Dispose();
        }
    }
}
