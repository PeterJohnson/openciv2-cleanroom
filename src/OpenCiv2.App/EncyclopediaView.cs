using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>Owned P08 presentation. Only explicit open/navigation prepares content;
/// layout paints controls from immutable pages. Conceal discards all private history.</summary>
internal sealed partial class EncyclopediaView : UserControl
{
    private sealed record Category(EncyclopediaKind? Kind, string Name)
    { public override string ToString() => Name; }
    private sealed record TopicChoice(EncyclopediaPageTopic Topic)
    { public override string ToString() => Topic.Name; }
    private sealed class Location(string id, bool tree)
    {
        internal string Id => id;
        internal bool Tree => tree;
        internal Vector Offset;
        internal int Category;
        internal string Search = "";
    }
    private readonly ComboBox category = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBox search = new() { PlaceholderText = "Search topics", IsUndoEnabled = false };
    private readonly ListBox topics = new();
    private readonly StackPanel detail = new() { Spacing = 8, Margin = new(14, 10) };
    private readonly TextBlock error = new() { TextWrapping = TextWrapping.Wrap };
    private readonly ScrollViewer scroll;
    private readonly List<Location> history = [];
    private readonly Dictionary<string, Control> controls = [];
    private EncyclopediaPages? book;
    private readonly RuleIconSource? icons;
    private int position = -1;
    private bool updating;
    internal EncyclopediaPage? Page { get; private set; }
    internal bool TreeVisible => position >= 0 && history[position].Tree;
    internal bool HasBook => book is not null;
    internal EncyclopediaKind? SelectedCategory => (category.SelectedItem as Category)?.Kind;
    internal IReadOnlyDictionary<string, Control> Controls => controls;
    internal IReadOnlyList<EncyclopediaPageTopic> VisibleTopics => topics.ItemsSource is IEnumerable<TopicChoice> items ? items.Select(i => i.Topic).ToArray() : [];

    internal EncyclopediaView(Action refresh, Action close, RuleIconSource? icons = null)
    {
        this.icons = icons;
        IsVisible = false;
        Background = DesktopTheme.Gradient("#223B4A", "#102033");
        Foreground = DesktopTheme.Ink;
        DesktopTheme.HighlightRows(this);
        Styles.Add(new Style(s => s.OfType<Button>().Class(":disabled").Template().OfType<ContentPresenter>().Name("PART_ContentPresenter"))
        {
            Setters =
            {
                new Setter(ContentPresenter.BackgroundProperty,Brush.Parse("#344D5D")),
                new Setter(ContentPresenter.ForegroundProperty,Brush.Parse("#C1CBCE"))
            }
        });
        topics.Background = DesktopTheme.Cream;
        topics.BorderThickness = new(0);
        search.Background = category.Background = DesktopTheme.Cream;
        AutomationProperties.SetAutomationId(this, "encyclopedia");
        category.ItemsSource = new Category[] { new(null, "All topics"), new(EncyclopediaKind.Advance, "Advances"),
            new(EncyclopediaKind.Improvement, "Improvements"), new(EncyclopediaKind.Wonder, "Wonders"),
            new(EncyclopediaKind.Unit, "Units"), new(EncyclopediaKind.Terrain, "Terrain and resources"),
            new(EncyclopediaKind.Government, "Governments"), new(EncyclopediaKind.Concept, "Concepts") };
        category.SelectedIndex = 0;
        Register("category", category);
        Register("search", search);
        Register("topics", topics);
        Register("error", error);
        var toolbar = new WrapPanel
        {
            Children = {
            Button("back", "Back", () => Move(-1)), Button("forward", "Forward", () => Move(1)),
            Button("tree", "Technology relationships", () => { if (Page is { } page) { Navigate(page.Topic.Id, !TreeVisible); } }),
            Button("refresh", "Refresh", refresh), Button("close", "Close", () => { Conceal(); close(); }) }
        };
        var heading = new TextBlock
        {
            Text = "Civilopedia",
            FontFamily = DesktopTheme.Display,
            Foreground = DesktopTheme.Gold,
            FontSize = 21,
            FontWeight = FontWeight.Bold,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new(4, 0, 12, 4)
        };
        DockPanel.SetDock(heading, Dock.Left);
        var header = new StackPanel { Children = { new DockPanel { Children = { heading, toolbar } }, error } };
        error.Foreground = DesktopTheme.Cream;
        var filter = new StackPanel { Spacing = 4, Margin = new(5), Children = { category, search } };
        var list = new Grid { RowDefinitions = new("Auto,*"), Children = { filter, topics } };
        Grid.SetRow(topics, 1);
        scroll = new() { Focusable = true, Content = detail, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        var index = new Border { BorderBrush = DesktopTheme.Gold, BorderThickness = new(2), Child = list };
        Register("article", scroll);
        var paper = new Border
        {
            BorderBrush = DesktopTheme.Gold,
            BorderThickness = new(2),
            Child = scroll,
            Background = DesktopTheme.Gradient("#FFFAE8", "#F5E7C7")
        };
        var body = new Grid { ColumnDefinitions = new("2*,5*"), ColumnSpacing = 8, Children = { index, paper } };
        Grid.SetColumn(paper, 1);
        Grid.SetRow(body, 1);
        Content = new Grid { RowDefinitions = new("Auto,*"), Margin = new(8), Children = { header, body } };
        category.SelectionChanged += (_, _) => Filter();
        search.TextChanged += (_, _) => Filter();
        topics.SelectionChanged += (_, _) =>
        { if (!updating && topics.SelectedItem is TopicChoice choice) { Navigate(choice.Topic.Id); } };
        AddHandler(KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Escape && !category.IsDropDownOpen)
            { Conceal(); close(); e.Handled = true; }
            else if (e.Key == Key.F && e.KeyModifiers.HasFlag(KeyModifiers.Control))
            { search.Focus(); e.Handled = true; }
        }, RoutingStrategies.Tunnel);
        UpdateButtons();
    }
    private void Register(string id, Control control)
    { controls.Add(id, control); AutomationProperties.SetAutomationId(control, "encyclopedia." + id); }
    private Button Button(string id, string name, Action action)
    {
        var button = new Button
        {
            Content = name,
            Margin = new(0, 0, 5, 4),
            Padding = new(9, 4),
            Background = id == "close" ? DesktopTheme.Gold : DesktopTheme.Cream,
            Foreground = DesktopTheme.Ink,
            BorderBrush = DesktopTheme.Gold,
            BorderThickness = new(1)
        };
        Register(id, button);
        button.Click += (_, _) => action();
        return button;
    }
    internal void Open(EncyclopediaPages pages, string? topicId = null, EncyclopediaKind? kind = null)
    {
        string? previous = topicId ?? Page?.Topic.Id;
        Conceal();
        book = pages;
        IsVisible = true;
        category.SelectedItem = ((IEnumerable<Category>)category.ItemsSource!).Single(c => c.Kind == kind);
        Filter();
        string? first = (topicId is not null ? pages.Find(topicId)?.Id : VisibleTopics.FirstOrDefault(t => t.Id == previous)?.Id)
            ?? VisibleTopics.FirstOrDefault()?.Id;
        if (first is not null)
        { Navigate(first); }
        else
        { detail.Children.Add(Text("No topics are available.")); }
        UpdateButtons();
        Dispatcher.UIThread.Post(() =>
        {
            if (IsEffectivelyVisible && ReferenceEquals(book, pages))
            {
                search.Focus();
            }
        }, DispatcherPriority.Input);
    }
    internal string? RuleReference { get; private set; }
    internal void Reset(string message, string? reference = null)
    {
        Conceal();
        IsVisible = true;
        error.Text = message;
        RuleReference = reference;
        if (reference is not null)
        {
            detail.Children.Add(Text("Current rules", 20, true));
            detail.Children.Add(Text(reference, 16));
        }
        Dispatcher.UIThread.Post(() =>
        {
            if (IsEffectivelyVisible && book is null)
            {
                controls["close"].Focus();
            }
        }, DispatcherPriority.Input);
    }
    internal void RefreshArt()
    {
        foreach (var illustration in detail.GetLogicalDescendants().OfType<EncyclopediaIllustrationView>())
        { illustration.Refresh(); }
    }
    internal void Conceal()
    {
        updating = true;
        try
        {
            IsVisible = false;
            book = null;
            Page = null;
            RuleReference = null;
            history.Clear();
            position = -1;
            detail.Children.Clear();
            topics.ItemsSource = null;
            topics.SelectedItem = null;
            search.Clear();
            category.SelectedIndex = 0;
            error.Text = "";
            scroll.Offset = default;
            UpdateButtons();
        }
        finally { updating = false; }
    }
    private void Filter()
    {
        if (updating)
        { return; }
        updating = true;
        try
        {
            var kind = (category.SelectedItem as Category)?.Kind;
            string query = search.Text ?? "";
            var choices = book?.Topics.Where(t => (kind is null || t.Kind == kind) && t.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                .OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(t => t.Id, StringComparer.Ordinal)
                .Select(t => new TopicChoice(t)).ToArray() ?? [];
            topics.ItemsSource = choices;
            topics.SelectedItem = choices.FirstOrDefault(c => c.Topic.Id == Page?.Topic.Id);
            if (topics.SelectedItem is { } selected)
            {
                topics.ScrollIntoView(selected);
                RememberFilter();
            }
        }
        finally { updating = false; }
    }
    private void Navigate(string id, bool tree = false)
    {
        if (position >= 0 && history[position].Id == id && history[position].Tree == tree)
        { return; }
        if (position >= 0)
        {
            history[position].Offset = scroll.Offset;
        }

        var location = new Location(id, tree);
        if (!Prepare(location))
        {
            return;
        }

        history.RemoveRange(position + 1, history.Count - position - 1);
        history.Add(location);
        position = history.Count - 1;
        RememberFilter();
        UpdateButtons();
        if (position > 0 && !IsKeyboardFocusWithin)
        { scroll.Focus(); }
    }
    private void Move(int delta)
    {
        int next = position + delta;
        if (position < 0 || next < 0 || next >= history.Count)
        {
            return;
        }

        history[position].Offset = scroll.Offset;
        var destination = history[next];
        if (!Prepare(destination))
        {
            return;
        }

        position = next;
        updating = true;
        try
        {
            category.SelectedIndex = destination.Category;
            search.Text = destination.Search;
        }
        finally { updating = false; }
        Filter();
        UpdateButtons();
        // The navigation button may have just disabled itself, leaving
        // Escape and page scrolling without a keyboard target.
        scroll.Focus();
        // The old extent may be shorter than the restored article. Wait for
        // layout, and ignore a callback from a closed or superseded page.
        if (destination.Offset != default)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (position == next && ReferenceEquals(history[position], destination))
                {
                    scroll.Offset = destination.Offset;
                }
            }, DispatcherPriority.Loaded);
        }
    }
    private void RememberFilter()
    {
        if (position < 0 || history[position].Id != Page?.Topic.Id)
        {
            return;
        }

        history[position].Category = category.SelectedIndex;
        history[position].Search = search.Text ?? "";
    }
    private bool Prepare(Location location)
    {
        if (book is null)
        { return false; }
        try
        {
            // Prepare fully before replacing the visible page or history entry.
            var page = book.Prepare(location.Id);
            var tree = location.Tree ? book.PrepareTree(location.Id) : null;
            var caption = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Text(page.Topic.Name, 22, true), Text(page.Topic.Kind.ToString()) } };
            var title = new DockPanel();
            var body = new List<Control> { new Border { BorderBrush = DesktopTheme.Gold, BorderThickness = new(0, 0, 0, 2), Padding = new(0, 0, 0, 6), Child = title } };
            if (icons is not null)
            {
                var illustration = new EncyclopediaIllustrationView(icons, page.Topic, book.AdvanceClassification(page.Topic.Id)) { Margin = new(0, 0, 12, 0) };
                DockPanel.SetDock(illustration, Dock.Left);
                title.Children.Add(illustration);
            }
            title.Children.Add(caption);
            if (page.Known is { } known)
            { body.Add(Text(known ? "Known to your civilization" : "Not known to your civilization")); }
            if (tree is not null)
            {
                body.Add(Relationships(book, page, tree));
            }
            else
            {
                foreach (var row in page.Rows)
                {
                    var block = new WrapPanel { Orientation = Orientation.Horizontal };
                    if (row.Label.Length != 0)
                    {
                        var label = Text(row.Label, 14, true);
                        label.Width = 160;
                        label.VerticalAlignment = VerticalAlignment.Center;
                        block.Children.Add(label);
                    }
                    if (row.Value.Length != 0)
                    { block.Children.Add(Text(row.Value)); }
                    foreach (var link in row.Links)
                    { block.Children.Add(Link(link)); }
                    body.Add(block);
                }
                foreach (string fact in page.AuthoredFacts)
                { body.Add(Text(fact)); }
                body.Add(Text("Description", 18, true));
                body.Add(Text(page.Description ?? "No description is available for this topic."));
                if (page.Related.Count != 0)
                {
                    body.Add(Text("Related topics", 18, true));
                    foreach (var link in page.Related)
                    { body.Add(Link(link)); }
                }
            }
            detail.Children.Clear();
            foreach (var control in body)
            { detail.Children.Add(control); }
            Page = page;
            // Links and history can lead outside the current category or search.
            if (SelectedCategory is { } filter && filter != page.Topic.Kind)
            {
                category.SelectedItem = ((IEnumerable<Category>)category.ItemsSource!).Single(c => c.Kind == page.Topic.Kind);
            }

            if (!page.Topic.Name.Contains(search.Text ?? "", StringComparison.OrdinalIgnoreCase))
            {
                search.Clear();
            }

            error.Text = "";
            scroll.Offset = default;
            Filter();
            return true;
        }
        catch (Exception problem) { error.Text = "Unable to open topic: " + problem.Message; Filter(); return false; }
    }
    private Control Link(EncyclopediaPageLink link)
    {
        if (link.TopicId is not { } id)
        { return Text(link.Name); }
        Control content = Text(link.Name);
        if (icons is not null && book?.Find(id) is { } topic)
        {
            Grid.SetColumn(content, 1);
            content = new Grid
            {
                ColumnDefinitions = new("Auto,*"),
                ColumnSpacing = 8,
                Children = { new EncyclopediaIllustrationView(icons, topic, book.AdvanceClassification(id), compact: true), content }
            };
        }
        var button = new Button { Content = content, HorizontalAlignment = HorizontalAlignment.Left, MaxWidth = 460, Background = DesktopTheme.Cream, BorderBrush = DesktopTheme.Gold, BorderThickness = new(1) };
        AutomationProperties.SetAutomationId(button, "encyclopedia.link." + id);
        button.Click += (_, _) => Navigate(id);
        return button;
    }
    private static TextBlock Text(string value, double size = 14, bool bold = false) => new()
    { Text = value, FontSize = size, FontFamily = size >= 18 ? DesktopTheme.Display : FontFamily.Default, FontWeight = bold ? FontWeight.Bold : FontWeight.Normal, TextWrapping = TextWrapping.Wrap };
    private void UpdateButtons()
    {
        controls["back"].IsEnabled = position > 0;
        controls["forward"].IsEnabled = position >= 0 && position + 1 < history.Count;
        controls["tree"].IsVisible = Page?.Topic.Kind == EncyclopediaKind.Advance;
        ((Button)controls["tree"]).Content = TreeVisible ? "Topic details" : "Technology relationships";
        controls["category"].IsEnabled = controls["search"].IsEnabled = book is not null;
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    { Conceal(); base.OnDetachedFromVisualTree(e); }
}
