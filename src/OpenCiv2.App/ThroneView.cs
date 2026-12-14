using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>P09 inspection and the separate S03 upgrade choice for the local owner.</summary>
internal sealed class ThroneView : UserControl
{
    private readonly Border draft = new() { IsVisible = false, Padding = new(18), Background = DesktopTheme.Ink };
    internal Dictionary<int, DialogChoiceButton> Offers { get; } = [];
    private readonly Button done = new() { Content = "Close", Margin = new(12) };
    private readonly StackPanel rows = new() { Spacing = 8, Margin = new(16) };
    private readonly Border picture = new() { Margin = new(12) };
    internal ThronePresentation? Presentation { get; private set; }
    private readonly RuleIconSource? icons;
    internal ThroneView(Action close, RuleIconSource? icons = null)
    {
        this.icons = icons;
        IsVisible = false;
        Background = DesktopTheme.Ink;
        Foreground = DesktopTheme.Cream;
        done.Foreground = DesktopTheme.Ink;
        done.Background = DesktopTheme.Gold;
        AutomationProperties.SetAutomationId(this, "throne");
        AutomationProperties.SetAutomationId(done, "throne.close");
        done.Click += (_, _) => close();
        var heading = new TextBlock { Text = "Throne room", FontFamily = DesktopTheme.Display, Foreground = DesktopTheme.Gold, FontSize = 25, Margin = new(16) };
        DockPanel.SetDock(done, Dock.Right);
        var header = new DockPanel { Children = { done, heading } };
        var scroll = new ScrollViewer { Content = rows, Background = DesktopTheme.Cream, Foreground = DesktopTheme.Ink };
        Grid.SetRow(scroll, 1);
        Grid.SetColumn(scroll, 1);
        Grid.SetColumnSpan(header, 2);
        Grid.SetRow(picture, 1);
        Grid.SetRow(draft, 1);
        Grid.SetColumnSpan(draft, 2);
        Content = new Grid { RowDefinitions = new("Auto,*"), ColumnDefinitions = new("*,276"), Children = { header, picture, scroll, draft } };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { close(); e.Handled = true; } };
        DetachedFromVisualTree += (_, _) => Conceal();
    }
    internal void Open(ThronePresentation presentation)
    {
        Conceal();
        Presentation = presentation;
        picture.VerticalAlignment = VerticalAlignment.Center;
        picture.Child = Illustration(presentation, icons, out _);
        var room = presentation.Room;
        Add($"Civilization {room.Civilization} · Progress {room.Progress}");
        for (int i = 0; i < room.Pieces.Count; i++)
        { Add($"Feature {i + 1} · {NameOf(icons, i)} · level {room.Pieces[i]}"); }
        for (int i = 0; i < room.Overlays.Count; i++)
        { Add($"Decoration {i + 1} · {NameOf(icons, i + 100)} · {(room.Overlays[i] ? "present" : "not added")}"); }
        IsVisible = true;
        done.Focus();
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (IsEffectivelyVisible && !IsKeyboardFocusWithin)
            {
                done.Focus();
            }
        }, Avalonia.Threading.DispatcherPriority.Input);
    }
    internal void Choose(ThronePresentation presentation, IReadOnlyList<int> choices, Action<int> select)
    {
        Conceal();
        Presentation = presentation;
        foreach (int id in choices)
        {
            var button = new DialogChoiceButton(NameOf(icons, id), "");
            AutomationProperties.SetAutomationId(button, "throne.upgrade." + id);
            button.Click += (_, _) =>
            {
                if (IsEffectivelyVisible && Offers.GetValueOrDefault(id) == button)
                { select(id); }
            };
            Offers.Add(id, button);
        }
        var heading = new TextBlock
        {
            Text = "Choose an upgrade",
            FontFamily = DesktopTheme.Display,
            FontSize = 21,
            Foreground = DesktopTheme.Gold,
            Margin = new(6, 0, 0, 12)
        };
        var award = Award(presentation, Offers, icons);
        award.Height = double.NaN;
        draft.Child = new Grid
        {
            RowDefinitions = new("Auto,*"),
            MaxWidth = 1020,
            MaxHeight = 644,
            Children = { heading, award }
        };
        Grid.SetRow(award, 1);
        draft.IsVisible = IsVisible = true;
        var first = Offers[choices[0]];
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (first.IsEffectivelyVisible && Offers.GetValueOrDefault(choices[0]) == first)
            { first.Focus(); }
        }, Avalonia.Threading.DispatcherPriority.Input);
    }
    private static string NameOf(RuleIconSource? icons, int id) =>
        ThroneArtwork.Available(icons) ? ThroneArtwork.NameOf(id) : ThroneScene.NameOf(id);

    private static Control Illustration(ThronePresentation presentation, RuleIconSource? icons, out Action<int> highlight)
    {
        Control scene;
        if (ThroneArtwork.Available(icons))
        {
            var artwork = new ThroneArtwork(presentation, icons!);
            scene = artwork.Scene;
            highlight = artwork.Highlight;
        }
        else
        {
            var drawing = new ThroneScene(presentation) { Width = 640, Height = 440 };
            scene = drawing;
            highlight = drawing.Highlight;
        }
        return DesktopTheme.Frame(new Viewbox { Child = scene, Stretch = Stretch.Uniform }, dark: true);
    }

    internal static Control Award(ThronePresentation presentation, IReadOnlyDictionary<int, DialogChoiceButton> choices, RuleIconSource? icons)
    {
        var picture = Illustration(presentation, icons, out var highlight);
        var list = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        foreach (var (id, button) in choices)
        {
            if (id == -1)
            {
                continue;
            }

            var name = NameOf(icons, id);
            var text = id >= 100 ? "Add " + name : $"{name}   {presentation.Room.Pieces[id]} → {presentation.Room.Pieces[id] + 1}";
            AutomationProperties.SetName(button, name + " · " + AutomationProperties.GetName(button));
            button.Template = new Avalonia.Controls.Templates.FuncControlTemplate<DialogChoiceButton>((owner, _) => new Border
            {
                Background = DesktopTheme.Highlight,
                Padding = new(9, 6),
                Child = new TextBlock { Text = text, Foreground = DesktopTheme.Cream, FontWeight = FontWeight.SemiBold }
            });
            void Mark()
            {
                highlight(id);
                foreach (var row in list.Children)
                {
                    row.Opacity = row == button ? 1 : .82;
                }
            }
            button.PointerEntered += (_, _) => Mark();
            button.GotFocus += (_, _) => Mark();
            list.Children.Add(button);
        }
        Grid.SetColumn(list, 1);
        highlight(choices.Keys.First(k => k >= 0));
        return new Grid { ColumnDefinitions = new("*,182"), ColumnSpacing = 12, Height = 308, Margin = new(0, 0, 10, 0), Children = { picture, list } };
    }
    private void Add(string text) => rows.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
    internal void Conceal()
    {
        IsVisible = draft.IsVisible = false;
        draft.Child = null;
        Offers.Clear();
        Presentation = null;
        picture.Child = null;
        rows.Children.Clear();
    }
}
