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

namespace OpenCiv2.App;

public sealed record WonderMovieMedia(string Identity, OwnedList<byte> Video, OwnedList<byte>? Soundtrack);
public sealed record WonderMovieNotice(int Observer, int Wonder, string Name, bool ShowHelp, string? Description = null);

/// <summary>P10 cosmetic playback after C06 publication. No command, response or random
/// capability is available here. Conceal revokes every outstanding frame callback.</summary>
internal sealed class WonderMovieView : Border
{
    private readonly IPresentationVideo? player;
    private readonly Func<ReadOnlyMemory<byte>, CancellationToken, Task<PcmAudio>>? decode;
    private readonly RuleIconControl monument = new() { Width = 180, Height = 150, HorizontalAlignment = HorizontalAlignment.Center };
    private readonly RuleIconSource? icons;
    private readonly Grid landscape = new() { ClipToBounds = true };
    private readonly Image picture = new() { Stretch = Stretch.Uniform };
    private readonly TextBlock title = new() { FontSize = 24, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White };
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.White };
    internal Button Continue { get; } = new() { Content = "Continue", Foreground = Brushes.Black, Background = Brushes.LightGray };
    internal Button Skip { get; } = new() { Content = "Skip video", Foreground = Brushes.Black, Background = Brushes.LightGray };
    internal bool Playing { get; private set; }
    internal int Frames { get; private set; }
    internal bool HasImage => picture.Source is not null;
    internal string Status => status.Text ?? "";
    internal WonderMovieNotice? Notice { get; private set; }
    private CancellationTokenSource? cancellation;
    private WriteableBitmap? bitmap;
    private int generation;

    internal WonderMovieView(IPresentationVideo? player,
        Func<ReadOnlyMemory<byte>, CancellationToken, Task<PcmAudio>>? decode, Action<WonderMovieNotice> completed, RuleIconSource? icons = null)
    {
        this.icons = icons;
        this.player = player;
        this.decode = decode;
        IsVisible = false;
        Padding = new(24);
        Background = DesktopTheme.Gradient("#101E30", "#152F41", "#0C1623");
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        AutomationProperties.SetAutomationId(this, "wonder.movie");
        AutomationProperties.SetAutomationId(Skip, "wonder.movie.skip");
        AutomationProperties.SetAutomationId(Continue, "wonder.movie.continue");
        var scene = new Grid { Width = 960, Height = 455, ClipToBounds = true };
        scene.Children.Add(new CityPanorama.Landscape(9));
        landscape.Children.Add(new Viewbox { Child = scene, Stretch = Stretch.UniformToFill });
        landscape.Children.Add(new Border
        {
            Background = DesktopTheme.Gradient("#FFF0BB", "#F4CC77", "#DA9E51"),
            BorderBrush = Brush.Parse("#673D18"),
            BorderThickness = new(5),
            CornerRadius = new(125),
            Width = 244,
            Height = 244,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new(0, 24, 0, 0),
            Child = monument
        });
        var stage = new Grid { Children = { landscape, picture } };
        var layout = new Grid { RowDefinitions = new("Auto,*,Auto,Auto"), RowSpacing = 9, MaxWidth = 850 };
        var actions = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, HorizontalAlignment = HorizontalAlignment.Center, Children = { Skip, Continue } };
        title.HorizontalAlignment = HorizontalAlignment.Center;
        title.Foreground = DesktopTheme.Gold;
        status.MaxHeight = 48;
        status.HorizontalAlignment = HorizontalAlignment.Center;
        Control[] rows = [title, stage, status, actions];
        for (int i = 0; i < rows.Length; i++)
        {
            Grid.SetRow(rows[i], i);
            layout.Children.Add(rows[i]);
        }
        Child = layout;
        Skip.Click += (_, _) => { Stop(); status.Text = "Video skipped."; Continue.Focus(); };
        Continue.Click += (_, _) => { var notice = Notice; Conceal(); if (notice is not null) { completed(notice); } };
        DetachedFromVisualTree += (_, _) => Conceal();
    }
    internal void Open(WonderMovieNotice notice, WonderMovieMedia? media, bool preview = false)
    {
        Conceal();
        Notice = notice;
        var still = icons?.WonderArt(notice.Wonder, notice.Name);
        monument.Width = still is null ? 180 : 150;
        monument.Show(still ?? icons?.Building(39 + notice.Wonder), notice.Name);
        landscape.IsVisible = true;
        IsVisible = true;
        title.Text = preview ? notice.Name : notice.Name + " completed";
        Continue.Focus();
        Frames = 0;
        if (media is null || player is null)
        { status.Text = "Video unavailable."; return; }
        var lifetime = cancellation = new CancellationTokenSource();
        Playing = Skip.IsVisible = Skip.IsEnabled = true;
        status.Text = "Playing…";
        _ = Play(media, notice.Name, generation, lifetime);
    }
    internal void Conceal()
    { Stop(); IsVisible = false; Notice = null; monument.Show(null, "Wonder"); title.Text = status.Text = ""; }
    private void Stop()
    {
        ++generation;
        cancellation?.Cancel();
        cancellation = null;
        Playing = Skip.IsVisible = Skip.IsEnabled = false;
        picture.Source = null;
        landscape.IsVisible = true;
        bitmap?.Dispose();
        bitmap = null;
    }
    private async Task Play(WonderMovieMedia media, string name, int expected, CancellationTokenSource lifetime)
    {
        string result = "Video complete.";
        try
        {
            PcmAudio? audio = null;
            string? audioError = null;
            if (media.Soundtrack is not null)
            {
                try
                {
                    if (decode is null)
                    {
                        audioError = "Soundtrack unavailable.";
                    }
                    else
                    {
                        audio = await decode(media.Soundtrack.ToArray(), lifetime.Token).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception) { audioError = "Soundtrack unavailable."; }
            }
            lifetime.Token.ThrowIfCancellationRequested();
            var outcome = await player!.PlayAsync(new(media.Identity, name, media.Video.ToArray(), 0, null, audio),
                async (frame, token) =>
                {
                    await Dispatcher.UIThread.InvokeAsync(() =>
                    {
                        if (expected != generation || token.IsCancellationRequested)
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

                        landscape.IsVisible = false;
                        ++Frames;
                        picture.InvalidateVisual();
                    });
                }, lifetime.Token).ConfigureAwait(false);
            result = outcome.Diagnostic ?? (outcome.Result == MediaResult.Completed ? "Video complete." : "Video " + outcome.Result.ToString().ToLowerInvariant() + ".");
            if (audioError is not null)
            {
                result += " " + audioError;
            }
        }
        catch (OperationCanceledException) { return; }
        catch (Exception error) { result = "Video unavailable. " + error.Message; }
        finally
        {
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (generation == expected)
                { Playing = Skip.IsVisible = Skip.IsEnabled = false; cancellation = null; status.Text = result.Length <= 512 ? result : result[..512]; }
            });
            lifetime.Dispose();
        }
    }
}
