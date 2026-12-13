using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.App;

/// <summary>P10 literal authored text and semantic completion. No simulation or media clock.</summary>
internal sealed class CreditsView : UserControl
{
    private readonly StackPanel choices = new() { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8 };
    private readonly StackPanel rows = new() { Spacing = 6, Margin = new(16) };
    private readonly Button done = new() { Content = "Close" };
    internal readonly Dictionary<string, Button> Editions = [];
    internal string? Selection { get; private set; }
    internal bool HasOpeningText => rows.Children.FirstOrDefault() is TextBlock line && !string.IsNullOrWhiteSpace(line.Text);
    internal Button Done => done;
    internal ScrollViewer Scroll => scroll;
    private readonly ScrollViewer scroll;
    internal CreditsPages? Pages { get; private set; }
    internal CreditsDocument? Document { get; private set; }
    internal string? Diagnostic { get; private set; }
    internal CreditsView(Action close)
    {
        IsVisible = false;
        Background = DesktopTheme.Gradient("#29485B", "#101C2D");
        KeyboardNavigation.SetTabNavigation(this, KeyboardNavigationMode.Cycle);
        done.Background = DesktopTheme.Gold;
        done.Foreground = DesktopTheme.Ink;
        AutomationProperties.SetAutomationId(this, "credits");
        AutomationProperties.SetAutomationId(done, "credits.close");
        done.Click += (_, _) => close();
        var masthead = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(done, Dock.Right);
        masthead.Children.Add(done);
        masthead.Children.Add(new TextBlock
        {
            Text = "About  ·  Credits",
            VerticalAlignment = VerticalAlignment.Center,
            FontSize = 23,
            FontFamily = DesktopTheme.Display,
            FontWeight = FontWeight.Bold,
            Foreground = DesktopTheme.Gold
        });
        var header = new StackPanel
        {
            Spacing = 12,
            Margin = new(0, 0, 0, 12),
            Children = { masthead, new ScrollViewer
            {
                Content = choices, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
            } }
        };
        rows.MaxWidth = 680;
        scroll = new() { Content = rows, Focusable = true, Background = DesktopTheme.Gradient("#FFFBED", "#F2DEB2") };
        AutomationProperties.SetName(scroll, "Credit roll");
        Grid.SetRow(scroll, 1);
        var card = DesktopTheme.Frame(new Grid { RowDefinitions = new("Auto,*"), Children = { header, scroll } }, dark: true);
        card.MaxWidth = 910;
        card.Margin = new(22);
        DesktopTheme.HighlightRows(card);
        Content = card;
        this.close = close;
        KeyDown += (_, e) => HandleKey(e);
        DetachedFromVisualTree += (_, _) => Conceal();
    }
    private readonly Action close;
    internal void HandleKey(KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.None)
        { return; }
        switch (e.Key)
        {
            case Key.Escape:
                close();
                break;
            case Key.PageDown:
                scroll.PageDown();
                break;
            case Key.PageUp:
                scroll.PageUp();
                break;
            case Key.Home:
                scroll.ScrollToHome();
                break;
            case Key.End:
                scroll.ScrollToEnd();
                break;
            default:
                return;
        }
        e.Handled = true;
    }
    internal void Open(CreditsPages? pages)
    {
        Conceal();
        Pages = pages;
        IsVisible = true;
        if (pages is null)
        { Unavailable("Credits content is unavailable for this game."); }
        else
        {
            foreach (string id in pages.Ids)
            {
                var button = new Button { Content = id switch { "base" => "Base game", "multiplayer" => "Multiplayer", "fantastic-worlds" => "Fantastic Worlds", "scenarios" => "Scenarios", _ => id } };
                AutomationProperties.SetAutomationId(button, "credits.select." + id);
                Editions.Add(id, button);
                button.Click += (_, _) =>
                {
                    if (ReferenceEquals(pages, Pages) && Editions.GetValueOrDefault(id) == button)
                    { Select(id); }
                };
                choices.Children.Add(button);
            }
            Select("base");
        }
        done.Focus();
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (IsEffectivelyVisible && IsEffectivelyEnabled && !IsKeyboardFocusWithin && ReferenceEquals(Pages, pages))
            { done.Focus(); }
        }, Avalonia.Threading.DispatcherPriority.Input);
    }
    internal void Unavailable(string message)
    {
        Document = null;
        Diagnostic = message;
        rows.Children.Clear();
        rows.Children.Add(new TextBlock { Foreground = DesktopTheme.Ink, Text = message, TextWrapping = TextWrapping.Wrap });
    }
    private void Select(string id)
    {
        if (Pages is null || !Pages.Ids.Contains(id))
        { return; }
        Selection = id;
        foreach (var (key, button) in Editions)
        {
            button.Background = key == id ? DesktopTheme.Gold : DesktopTheme.Highlight;
            button.Foreground = key == id ? DesktopTheme.Ink : DesktopTheme.Cream;
            button.FontWeight = key == id ? FontWeight.Bold : FontWeight.Normal;
            AutomationProperties.SetHelpText(button, key == id ? "Current edition" : "Show credits");
        }
        Document = null;
        Diagnostic = null;
        rows.Children.Clear();
        scroll.Offset = default;
        try
        {
            Document = Pages.Read(id);
            if (Document is null)
            { Unavailable("No authored credits are available for this selection."); return; }
            // Animated rolls can start with a screen of blank lines. For a
            // manually scrolled page, keep one gap between groups of text.
            bool gap = false;
            foreach (var block in Document.Blocks)
            {
                if (string.IsNullOrWhiteSpace(block.Text))
                { gap = rows.Children.Count != 0; continue; }
                if (gap)
                { rows.Children.Add(new Border { Height = 12 }); gap = false; }

                rows.Children.Add(new TextBlock
                {
                    Text = block.Text,
                    TextWrapping = TextWrapping.Wrap,
                    TextAlignment = TextAlignment.Center,
                    Foreground = block.Kind == CreditBlockKind.Heading ? DesktopTheme.Highlight : DesktopTheme.Ink,
                    FontFamily = block.Kind == CreditBlockKind.Heading ? DesktopTheme.Display : FontFamily.Default,
                    Margin = block.Kind == CreditBlockKind.Heading ? new(0, 9, 0, 5) : default,
                    MinHeight = 20,
                    FontSize = block.Kind == CreditBlockKind.Heading ? 21 : 16,
                    FontWeight = block.Kind == CreditBlockKind.Heading ? FontWeight.Bold : FontWeight.Normal
                });
            }
            if (rows.Children.Count == 0)
            { rows.Children.Add(new TextBlock { Text = "This credits document is empty." }); }
        }
        catch (Exception error) { Unavailable("Unable to load credits: " + error.Message); }
    }
    internal void Conceal()
    { IsVisible = false; Editions.Clear(); Selection = null; Pages = null; Document = null; Diagnostic = null; rows.Children.Clear(); choices.Children.Clear(); }
}
