using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>P09 read-only display of all persistent piece and overlay identities.</summary>
internal sealed class ThroneView : UserControl
{
    private readonly Button done = new() { Content = "Close", Margin = new(12) };
    private readonly StackPanel rows = new() { Spacing = 8, Margin = new(16) };
    internal ThronePresentation? Presentation { get; private set; }
    internal ThroneView(Action close)
    {
        IsVisible = false;
        Background = Brushes.White;
        AutomationProperties.SetAutomationId(this, "throne");
        AutomationProperties.SetAutomationId(done, "throne.close");
        done.Click += (_, _) => close();
        var header = new StackPanel
        {
            Children = {
            new TextBlock { Text = "Throne room", FontSize = 24, Margin = new(16) }, done }
        };
        var scroll = new ScrollViewer { Content = rows };
        Grid.SetRow(scroll, 1);
        Content = new Grid { RowDefinitions = new("Auto,*"), Children = { header, scroll } };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { close(); e.Handled = true; } };
        DetachedFromVisualTree += (_, _) => Conceal();
    }
    internal void Open(ThronePresentation presentation)
    {
        Conceal();
        Presentation = presentation;
        var room = presentation.Room;
        Add($"Civilization {room.Civilization} · Progress {room.Progress}");
        for (int i = 0; i < room.Pieces.Count; i++)
        { Add($"Feature {i + 1}: level {room.Pieces[i]}"); }
        for (int i = 0; i < room.Overlays.Count; i++)
        { Add($"Decoration {i + 1}: {(room.Overlays[i] ? "present" : "not added")}"); }
        IsVisible = true;
        done.Focus();
    }
    private void Add(string text) => rows.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
    internal void Conceal()
    { IsVisible = false; Presentation = null; rows.Children.Clear(); }
}
