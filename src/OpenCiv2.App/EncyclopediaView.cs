using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>Owned P08 presentation. Only explicit open/navigation prepares content;
/// layout paints controls from immutable pages. Conceal discards all private history.</summary>
internal sealed class EncyclopediaView : UserControl
{
    private sealed record Category(EncyclopediaKind? Kind, string Name)
    { public override string ToString() => Name; }
    private sealed record TopicChoice(EncyclopediaPageTopic Topic)
    { public override string ToString() => Topic.Name; }
    private sealed record Location(string Id, bool Tree);
    private readonly ComboBox category = new() { HorizontalAlignment = HorizontalAlignment.Stretch };
    private readonly TextBox search = new() { PlaceholderText = "Search topics", IsUndoEnabled = false };
    private readonly ListBox topics = new();
    private readonly StackPanel detail = new() { Spacing = 12, Margin = new(16) };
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
        Background = Brushes.White;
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
        var header = new StackPanel
        {
            Margin = new(12),
            Spacing = 6,
            Children = {
            new TextBlock { Text = "Civilopedia", FontSize = 24, FontWeight = FontWeight.Bold }, toolbar, error }
        };
        var filter = new StackPanel { Spacing = 8, Margin = new(8), Children = { category, search } };
        var list = new Grid { RowDefinitions = new("Auto,*"), Children = { filter, topics } };
        Grid.SetRow(topics, 1);
        scroll = new() { Content = detail, HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        var body = new Grid { ColumnDefinitions = new("2*,5*"), Children = { list, scroll } };
        Grid.SetColumn(scroll, 1);
        Grid.SetRow(body, 1);
        Content = new Grid { RowDefinitions = new("Auto,*"), Children = { header, body } };
        category.SelectionChanged += (_, _) => Filter();
        search.TextChanged += (_, _) => Filter();
        topics.SelectionChanged += (_, _) =>
        { if (!updating && topics.SelectedItem is TopicChoice choice) { Navigate(choice.Topic.Id); } };
        KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            { Conceal(); close(); e.Handled = true; }
            else if (e.Key == Key.F && e.KeyModifiers.HasFlag(KeyModifiers.Control))
            { search.Focus(); e.Handled = true; }
        };
        UpdateButtons();
    }
    private void Register(string id, Control control)
    { controls.Add(id, control); AutomationProperties.SetAutomationId(control, "encyclopedia." + id); }
    private Button Button(string id, string name, Action action)
    {
        var button = new Button { Content = name, Margin = new(0, 0, 6, 4) };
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
        search.Focus();
    }
    internal void Reset(string message)
    { Conceal(); IsVisible = true; error.Text = message; }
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
        }
        finally { updating = false; }
    }
    private void Navigate(string id, bool tree = false)
    {
        if (!Prepare(new(id, tree)))
        { return; }
        var location = new Location(id, tree);
        if (position < 0 || history[position] != location)
        {
            history.RemoveRange(position + 1, history.Count - position - 1);
            history.Add(location);
            position = history.Count - 1;
        }
        UpdateButtons();
    }
    private void Move(int delta)
    {
        int next = position + delta;
        if (next >= 0 && next < history.Count && Prepare(history[next]))
        { position = next; UpdateButtons(); }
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
            var body = new List<Control> { Text(page.Topic.Name, 24, true), Text(page.Topic.Kind.ToString()) };
            if (icons is not null)
            { body.Insert(1, new EncyclopediaIllustrationView(icons, page.Topic, book.AdvanceClassification(page.Topic.Id))); }
            if (page.Known is { } known)
            { body.Add(Text(known ? "Known to your civilization" : "Not known to your civilization")); }
            if (tree is not null)
            {
                body.Add(Text("Technology prerequisites", 18, true));
                foreach (var node in tree)
                {
                    var block = new StackPanel { Spacing = 6 };
                    block.Children.Add(Link(node.Link));
                    block.Children.Add(Text(node.Known ? "Known" : "Not known"));
                    block.Children.Add(Text("Requires", 14, true));
                    if (node.Prerequisites.Count == 0)
                    { block.Children.Add(Text("None")); }
                    else
                    { foreach (int prerequisite in node.Prerequisites) { block.Children.Add(Link(book.Link(EncyclopediaKind.Advance, prerequisite))); } }
                    body.Add(new Border { BorderBrush = Brushes.LightGray, BorderThickness = new(1), Padding = new(10), Child = block });
                }
            }
            else
            {
                foreach (var row in page.Rows)
                {
                    var block = new StackPanel { Spacing = 4 };
                    if (row.Label.Length != 0)
                    { block.Children.Add(Text(row.Label, 14, true)); }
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
        var button = new Button { Content = content, HorizontalAlignment = HorizontalAlignment.Left, MaxWidth = 480 };
        AutomationProperties.SetAutomationId(button, "encyclopedia.link." + id);
        button.Click += (_, _) => Navigate(id);
        return button;
    }
    private static TextBlock Text(string value, double size = 14, bool bold = false) => new()
    { Text = value, FontSize = size, FontWeight = bold ? FontWeight.Bold : FontWeight.Normal, TextWrapping = TextWrapping.Wrap };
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
