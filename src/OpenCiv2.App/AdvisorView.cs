using System.Globalization;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>P07 owned report presentation. Filtering, sorting and drawing have no
/// player capability; only explicit opening/refresh requests preparation.</summary>
internal sealed partial class AdvisorView : UserControl
{
    internal sealed record Row(string Key, string Name, string Detail, RuleIllustration? Art = null, CityTarget? City = null);
    private readonly RuleIconSource icons;
    private readonly Action<AdvisorKind> prepare;
    private readonly Action<CityTarget> city;
    private readonly ComboBox category = new(), sort = new();
    private readonly TextBox search = new() { PlaceholderText = "Find in this report" };
    private readonly TextBlock heading = Text(""), summary = Text(""), status = Text("");
    private readonly StackPanel rows = new() { Spacing = 8 };
    private readonly ScrollViewer scroll;
    private IReadOnlyList<Row> preparedRows = [];
    private bool updating;
    internal AdvisorReport? Report { get; private set; }
    internal AdvisorKind Kind { get; private set; }
    internal IReadOnlyList<Row> VisibleRows { get; private set; } = [];
    internal Dictionary<string, Control> Controls { get; } = [];
    internal AdvisorView(RuleIconSource icons, Action<AdvisorKind> prepare, Action<CityTarget> city, Action close)
    {
        this.icons = icons;
        this.prepare = prepare;
        this.city = city;
        IsVisible = false;
        Background = Brushes.White;
        AutomationProperties.SetAutomationId(this, "advisors");
        category.ItemsSource = Enum.GetValues<AdvisorKind>().Select(Title).ToArray();
        category.SelectedIndex = 0;
        sort.ItemsSource = new[] { "Report order", "Name A–Z", "Name Z–A" };
        sort.SelectedIndex = 0;
        Register("category", category);
        Register("search", search);
        Register("sort", sort);
        Register("status", status);
        var refresh = Button("refresh", "Refresh report", () => prepare(Kind));
        var toolbar = new WrapPanel { Children = { category, refresh, Button("close", "Close", close) } };
        var filters = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 8, Children = { search, sort } };
        Grid.SetColumn(sort, 1);
        var top = new StackPanel { Spacing = 10, Margin = new(12), Children = { Text("Advisors", 24), toolbar, heading, summary, status, filters } };
        scroll = new() { Content = rows, Margin = new(12), HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        Register("scroll", scroll);
        Grid.SetRow(scroll, 1);
        Content = new Grid { RowDefinitions = new("Auto,*"), Children = { top, scroll } };
        category.SelectionChanged += (_, _) => { if (!updating && category.SelectedIndex >= 0) { prepare((AdvisorKind)category.SelectedIndex); } };
        search.TextChanged += (_, _) => Filter();
        sort.SelectionChanged += (_, _) => Filter();
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { close(); e.Handled = true; } };
        DetachedFromVisualTree += (_, _) => Conceal();
    }
    internal static string Title(AdvisorKind kind) => kind switch
    {
        AdvisorKind.CityStatus => "City status",
        AdvisorKind.Attitudes => "City attitudes",
        AdvisorKind.TopCities => "Top cities",
        AdvisorKind.Military => "Military",
        AdvisorKind.MilitaryLosses => "Military losses",
        AdvisorKind.Trade => "Trade",
        AdvisorKind.Science => "Science",
        AdvisorKind.Wonders => "Wonders",
        AdvisorKind.Demographics => "Demographics",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
    internal void Pending(AdvisorKind kind)
    {
        Clear();
        Kind = kind;
        IsVisible = true;
        updating = true;
        category.SelectedIndex = (int)kind;
        updating = false;
        status.Text = "Preparing report…";
        Controls["refresh"].IsEnabled = category.IsEnabled = false;
    }
    internal void Show(AdvisorReport report, IReadOnlyList<string> wonderNames)
    {
        Clear();
        Report = report;
        Kind = report.Kind;
        IsVisible = true;
        updating = true;
        category.SelectedIndex = (int)Kind;
        updating = false;
        var h = report.Heading;
        heading.Text = $"{h.RulerTitle} {h.Ruler} · {h.Civilization} · {h.Government} · Year {Number(h.Year)}";
        (summary.Text, preparedRows) = Describe(report, wonderNames);
        Controls["refresh"].IsEnabled = category.IsEnabled = true;
        Filter();
    }
    internal void Unavailable(string message)
    { Clear(); status.Text = message; Controls["refresh"].IsEnabled = category.IsEnabled = true; }
    internal void PreparationAvailable(bool ready)
    {
        Controls["refresh"].IsEnabled = category.IsEnabled = ready;
        updating = true;
        category.SelectedIndex = (int)Kind;
        updating = false;
    }
    internal void Conceal()
    {
        Clear();
        IsVisible = false;
        updating = true;
        search.Clear();
        sort.SelectedIndex = 0;
        updating = false;
    }
    private void Clear()
    {
        Report = null;
        preparedRows = [];
        VisibleRows = [];
        rows.Children.Clear();
        heading.Text = summary.Text = status.Text = "";
    }
    internal void RefreshArt()
    {
        foreach (var image in rows.GetVisualDescendants().OfType<RuleIllustrationView>().ToArray())
        {
            image.Refresh();
        }
    }
    private void Filter()
    {
        if (updating || Report is null)
        { return; }
        string term = search.Text?.Trim() ?? "";
        IEnumerable<Row> selected = preparedRows.Where(r => r.Name.Contains(term, StringComparison.OrdinalIgnoreCase) || r.Detail.Contains(term, StringComparison.OrdinalIgnoreCase));
        if (sort.SelectedIndex == 1)
        {
            selected = selected.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase);
        }

        if (sort.SelectedIndex == 2)
        {
            selected = selected.OrderByDescending(r => r.Name, StringComparer.OrdinalIgnoreCase);
        }

        VisibleRows = selected.ToArray();
        rows.Children.Clear();
        scroll.Offset = default;
        foreach (var row in VisibleRows)
        {
            var text = new StackPanel { Spacing = 5, Children = { Text(row.Name, 18), Text(row.Detail) } };
            if (row.City is { } target)
            {
                var report = Report;
                var button = new Button { Content = "Open city…", HorizontalAlignment = HorizontalAlignment.Left };
                AutomationProperties.SetAutomationId(button, "advisors.city." + row.Key);
                button.Click += (_, _) => { if (ReferenceEquals(Report, report)) { city(target); } };
                text.Children.Add(button);
            }
            Grid.SetColumn(text, 1);
            var card = new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 12, Children = { text } };
            if (row.Art is { } art)
            {
                card.Children.Insert(0, new RuleIllustrationView(icons, art, row.Name));
            }

            AutomationProperties.SetAutomationId(card, "advisors.row." + row.Key);
            rows.Children.Add(new Border { BorderBrush = Brushes.LightGray, BorderThickness = new(1), Padding = new(10), Child = card });
        }
        status.Text = VisibleRows.Count == 0 ? (preparedRows.Count == 0 ? "No entries in this report." : "No matching entries.")
            : $"{VisibleRows.Count} of {preparedRows.Count} entries";
    }
    private Button Button(string id, string caption, Action action)
    {
        var button = new Button { Content = caption, Margin = new(0, 0, 8, 0) };
        Register(id, button);
        button.Click += (_, _) => action();
        return button;
    }
    private void Register(string id, Control control) { Controls.Add(id, control); AutomationProperties.SetAutomationId(control, "advisors." + id); }
    private static TextBlock Text(string value, double size = 14) => new() { Text = value, FontSize = size, TextWrapping = TextWrapping.Wrap };
    private static string Number(long value) => value.ToString("N0", CultureInfo.InvariantCulture);
}
