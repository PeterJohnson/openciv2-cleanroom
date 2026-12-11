using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;

namespace OpenCiv2.App;

internal sealed class MusicControls : StackPanel
{
    private readonly IDesktopMusic music;
    internal Button Toggle { get; } = new();
    internal Button NextTrack { get; } = new() { Content = "Next track" };
    internal TextBlock Status { get; } = new();
    internal MusicControls(IDesktopMusic music)
    {
        this.music = music;
        Orientation = Orientation.Horizontal;
        Spacing = 8;
        Children.Add(Toggle);
        Children.Add(NextTrack);
        Children.Add(Status);
        AutomationProperties.SetAutomationId(Toggle, "music.toggle");
        AutomationProperties.SetAutomationId(NextTrack, "music.next");
        Toggle.Click += (_, _) => { music.SetEnabled(!music.Enabled); Update(); };
        NextTrack.Click += (_, _) => { music.Next(); Update(); };
        DetachedFromVisualTree += (_, _) => Refresh(false);
        Update();
    }
    internal void Refresh(bool active) { music.Refresh(active); Update(); }
    private void Update()
    {
        Toggle.Content = music.Enabled ? "Mute music" : "Unmute music";
        NextTrack.IsEnabled = music.Enabled;
        Status.Text = music.Status;
    }
}
