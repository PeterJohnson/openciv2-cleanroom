using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.App;

/// <summary>P10 literal authored text and semantic completion. No simulation or media clock.</summary>
internal sealed class CreditsView : UserControl
{
    private readonly StackPanel choices = new() { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8 };
    private readonly StackPanel rows = new() { Spacing = 6, Margin = new(16) };
    private readonly Button done = new() { Content = "Close" };
    private readonly ScrollViewer scroll;
    internal CreditsPages? Pages { get; private set; }
    internal CreditsDocument? Document { get; private set; }
    internal string? Diagnostic { get; private set; }
    internal CreditsView(Action close)
    {
        IsVisible = false;
        Background = Brushes.White;
        AutomationProperties.SetAutomationId(this, "credits");
        AutomationProperties.SetAutomationId(done, "credits.close");
        done.Click += (_, _) => close();
        var header = new StackPanel
        {
            Spacing = 8,
            Margin = new(16),
            Children =
        { new TextBlock { Text = "About · Credits", FontSize = 24 }, done, new ScrollViewer { Content = choices, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto } }
        };
        scroll = new() { Content = rows };
        Grid.SetRow(scroll, 1);
        Content = new Grid { RowDefinitions = new("Auto,*"), Children = { header, scroll } };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { close(); e.Handled = true; } };
        DetachedFromVisualTree += (_, _) => Conceal();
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
                button.Click += (_, _) => Select(id);
                choices.Children.Add(button);
            }
            Select("base");
        }
        done.Focus();
    }
    internal void Unavailable(string message)
    {
        Document = null;
        Diagnostic = message;
        rows.Children.Clear();
        rows.Children.Add(new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap });
    }
    private void Select(string id)
    {
        if (Pages is null || !Pages.Ids.Contains(id))
        { return; }
        Document = null;
        Diagnostic = null;
        rows.Children.Clear();
        scroll.Offset = default;
        try
        {
            Document = Pages.Read(id);
            if (Document is null)
            { Unavailable("No authored credits are available for this selection."); return; }
            foreach (var block in Document.Blocks)
            {
                rows.Children.Add(new TextBlock
                {
                    Text = block.Text,
                    TextWrapping = TextWrapping.Wrap,
                    MinHeight = 20,
                    FontSize = block.Kind == CreditBlockKind.Heading ? 20 : 14,
                    FontWeight = block.Kind == CreditBlockKind.Heading ? FontWeight.Bold : FontWeight.Normal
                });
            }
            if (Document.Blocks.Count == 0)
            { rows.Children.Add(new TextBlock { Text = "This credits document is empty." }); }
        }
        catch (Exception error) { Unavailable("Unable to load credits: " + error.Message); }
    }
    internal void Conceal()
    { IsVisible = false; Pages = null; Document = null; Diagnostic = null; rows.Children.Clear(); choices.Children.Clear(); }
}
