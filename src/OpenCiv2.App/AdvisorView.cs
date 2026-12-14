using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.VisualTree;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>P07 owned report presentation. Filtering, sorting and drawing have no
/// player capability; only explicit opening/refresh requests preparation.</summary>
internal sealed partial class AdvisorView : UserControl
{
    internal enum ReportAction { ResearchGoals, CommoditySearch }
    internal sealed record Row(string Key, string Name, string Detail, RuleIllustration? Art = null, CityTarget? City = null,
        EncyclopediaSubject? Reference = null, CasualtyRow? Loss = null, MilitaryUnitRow? Unit = null, MilitaryLossRow? Comparison = null, DemographicRow? MetricRow = null,
        TopCityRow? Top = null, int Rank = 0, int? Era = null, CityStatusRow? Status = null, CityAttitudeRow? Mood = null, TradeCityRow? TradeCity = null, TradeBuildingRow? Building = null)
    { internal MapPoint? Location => Loss?.Position; }
    private readonly RuleIconSource icons;
    private readonly Action<AdvisorKind> prepare;
    private readonly Action<CityTarget> city;
    private readonly Action<EncyclopediaSubject> reference;
    private readonly Action<ReportAction> reportAction;
    private readonly Action<MapPoint>? locate;
    private readonly ComboBox category = new(), sort = new();
    private readonly TextBox search = new() { PlaceholderText = "Find in this report" };
    private readonly TextBlock heading = Text(""), summary = Text(""), status = Text("");
    private readonly StackPanel rows = new() { Spacing = 3 };
    private readonly WrapPanel actions = new() { IsVisible = false };
    private readonly ScrollViewer scroll;
    private IReadOnlyList<Row> preparedRows = [];
    private bool updating;
    internal AdvisorReport? Report { get; private set; }
    internal AdvisorKind Kind { get; private set; }
    internal IReadOnlyList<Row> VisibleRows { get; private set; } = [];
    internal Dictionary<string, Control> Controls { get; } = [];
    internal AdvisorView(RuleIconSource icons, Action<AdvisorKind> prepare, Action<CityTarget> city, Action close,
        Action<EncyclopediaSubject> reference, Action<ReportAction> reportAction, Action<MapPoint>? locate = null)
    {
        this.icons = icons;
        this.prepare = prepare;
        this.city = city;
        this.reference = reference;
        this.reportAction = reportAction;
        this.locate = locate;
        IsVisible = false;
        Background = DesktopTheme.Cream;
        DesktopTheme.HighlightRows(this);
        heading.FontWeight = FontWeight.Bold;
        heading.Foreground = DesktopTheme.Ink;
        status.Foreground = DesktopTheme.Highlight;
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
        var toolbar = new Border
        {
            Background = DesktopTheme.Gold,
            Padding = new(6, 3),
            Child = new WrapPanel { Children = { category, refresh, Button("close", "Close", close), actions } }
        };
        var filters = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 8, Children = { search, sort } };
        Grid.SetColumn(sort, 1);
        var headingBar = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 8, Children = { heading, status } };
        Grid.SetColumn(status, 1);
        var top = new StackPanel { Spacing = 3, Margin = new(10, 5, 10, 0), Children = { toolbar, headingBar, researchMeter, summary, filters, columns } };
        scroll = new() { Content = rows, Margin = new(10, 6), HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled };
        Register("scroll", scroll);
        Grid.SetRow(scroll, 1);
        Content = new Grid { RowDefinitions = new("Auto,*"), Children = { top, scroll } };
        category.SelectionChanged += (_, _) => { if (!updating && category.SelectedIndex >= 0) { prepare((AdvisorKind)category.SelectedIndex); } };
        // TextChanged can arrive after the saved scroll position is restored.
        search.PropertyChanged += (_, change) => { if (change.Property == TextBox.TextProperty) { Filter(); } };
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
        AdvisorKind.Casualties => "Casualty history",
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
    internal sealed record Bookmark(AdvisorKind Kind, string Query, int Sort, Vector Offset, CityTarget? City);
    internal Bookmark SavePosition(CityTarget? target = null) => new(Kind, search.Text ?? "", sort.SelectedIndex, scroll.Offset, target);
    internal void RestorePosition(Bookmark saved)
    {
        if (Report is not { } report || saved.Kind != Kind)
        {
            return;
        }

        updating = true;
        search.Text = saved.Query;
        sort.SelectedIndex = saved.Sort;
        updating = false;
        Filter();
        if (saved.City is null)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (!ReferenceEquals(report, Report) || !IsEffectivelyVisible)
                {
                    return;
                }

                scroll.Offset = saved.Offset;
                actions.Children.OfType<Button>().FirstOrDefault()?.Focus();
            }, Avalonia.Threading.DispatcherPriority.Loaded);
            return;
        }
        // A rename or a changed yield can remove the selected row from a search.
        if (!VisibleRows.Any(row => row.City == saved.City) && preparedRows.Any(row => row.City == saved.City))
        {
            updating = true;
            search.Clear();
            updating = false;
            Filter();
        }
        var row = VisibleRows.FirstOrDefault(r => r.City == saved.City);
        if (row is null)
        {
            return;
        }

        var open = rows.GetLogicalDescendants().OfType<Button>().FirstOrDefault(b => AutomationProperties.GetAutomationId(b) == "advisors.city." + row.Key);
        if (open is null)
        {
            return;
        }

        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (!ReferenceEquals(report, Report) || !open.IsEffectivelyVisible || !open.IsEffectivelyEnabled)
            {
                return;
            }

            scroll.Offset = saved.Offset;
            open.Focus();
            open.BringIntoView();
        }, Avalonia.Threading.DispatcherPriority.Loaded);
    }
    internal void Pending(AdvisorKind kind)
    {
        Clear();
        Kind = kind;
        IsVisible = true;
        updating = true;
        category.SelectedIndex = (int)kind;
        updating = false;
        if (!IsKeyboardFocusWithin)
        {
            Controls["close"].Focus();
        }

        status.Text = "Preparing report…";
        Controls["refresh"].IsEnabled = category.IsEnabled = false;
    }
    internal void Show(AdvisorReport report)
    {
        Clear();
        Report = report;
        Kind = report.Kind;
        IsVisible = true;
        updating = true;
        category.SelectedIndex = (int)Kind;
        updating = false;
        var h = report.Heading;
        heading.Text = $"{h.RulerTitle} {h.Ruler} · {h.Civilization} · {h.Government} · {h.DateText ?? Number(h.Year)}";
        (summary.Text, preparedRows) = Describe(report);
        if (Kind is AdvisorKind.CityStatus or AdvisorKind.Attitudes or AdvisorKind.Trade)
        {
            columns.Child = DomesticLine(null);
            columns.IsVisible = true;
            sameNames.UnionWith(preparedRows.Where(row => row.City is not null).GroupBy(row => row.Name, StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1).Select(group => group.Key));
        }
        if (report is ScienceAdvisorReport science)
        {
            ShowScience(science);
            AddAction("research-goals", "Research goals…", () => reportAction(ReportAction.ResearchGoals));
        }

        if (report is TradeAdvisorReport)
        {
            AddAction("supply-search", "Supply search…", () => reportAction(ReportAction.CommoditySearch));
        }

        if (report is MilitaryReport or MilitaryLossReport)
        {
            bool active = report is MilitaryReport;
            AddAction("compare", active ? "Compare losses" : "Active forces", () => prepare(active ? AdvisorKind.MilitaryLosses : AdvisorKind.Military));
            if (preparedRows.Count > 0)
            {
                columns.Child = ForceLine(null);
                columns.IsVisible = true;
            }
        }
        Controls["refresh"].IsEnabled = category.IsEnabled = true;
        Filter();
        void AddAction(string id, string caption, Action action)
        {
            var button = new Button { Content = caption };
            AutomationProperties.SetAutomationId(button, "advisors." + id);
            button.Click += (_, _) => { if (ReferenceEquals(Report, report) && actions.Children.Contains(button)) { action(); } };
            actions.Children.Add(button);
            actions.IsVisible = true;
        }
    }
    internal void Explain(string message) => status.Text = message;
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
        sameNames.Clear();
        columns.Child = null;
        columns.IsVisible = false;
        researchMeter.IsVisible = false;
        researchMeter.Child = null;
        Report = null;
        preparedRows = [];
        VisibleRows = [];
        rows.Children.Clear();
        actions.Children.Clear();
        actions.IsVisible = false;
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
        int? previousEra = null;
        if (Report is DemographicsReport && VisibleRows.Count > 0)
        {
            rows.Children.Add(new Border { Child = MetricLine(null), Background = DesktopTheme.Ink });
        }

        IReadOnlyList<Row> cards = VisibleRows;
        if (Report is ScienceAdvisorReport science)
        {
            KnownAdvances(science);
            cards = [];
        }
        int index = 0;
        foreach (var row in cards)
        {
            var paper = index++ % 2 == 0 ? Brush.Parse("#E8DABF") : Brush.Parse("#FFFAED");
            if (columns.IsVisible)
            {
                rows.Children.Add(new Border { Child = row.Unit is not null || row.Comparison is not null ? ForceLine(row) : DomesticLine(row), Background = paper, Padding = new(8, 4, 22, 4) });
                continue;
            }
            if (Report is CasualtyReport history && row.Loss is { } casualty)
            {
                rows.Children.Add(new Border { Child = HistoryLine(history, row, casualty), Background = paper, Padding = new(8, 0, 22, 0) });
                continue;
            }
            if (row.MetricRow is { } metric)
            {
                var line = MetricLine(metric);
                AutomationProperties.SetName(line, row.Name + " " + row.Detail);
                AutomationProperties.SetAutomationId(line, "advisors.row." + row.Key);
                rows.Children.Add(new Border { Child = line, Background = paper });
                continue;
            }
            if (Report is WondersReport wonders && row.Era is int era && previousEra != era)
            {
                previousEra = era;
                string title = era < wonders.EraTitles.Count ? wonders.EraTitles[era] : "";
                rows.Children.Add(Band(string.IsNullOrWhiteSpace(title) ? $"Era {era + 1}" : title));
            }
            var titleBlock = Text(row.Top is { } ranked ? $"{row.Name}   ·   {ranked.Names?.Civilization ?? $"Civilization {ranked.City.Owner.Value}"}   ·   Size {ranked.City.Size}" : row.Name, 16);
            titleBlock.FontWeight = FontWeight.Bold;
            titleBlock.Foreground = DesktopTheme.Highlight;
            var text = new StackPanel { Spacing = 2, Children = { titleBlock } };
            if (row.Top is null)
            {
                text.Children.Add(Text(row.Detail));
            }

            var card = new Grid { ColumnDefinitions = new("Auto,*,Auto"), ColumnSpacing = 12, Children = { text } };
            Grid.SetColumn(text, 1);
            if (row.City is { } target)
            {
                var report = Report;
                var button = new Button { Content = "Open city…", HorizontalAlignment = HorizontalAlignment.Left };
                AutomationProperties.SetAutomationId(button, "advisors.city." + row.Key);
                button.Click += (_, _) => { if (ReferenceEquals(Report, report)) { city(target); } };
                Grid.SetColumn(button, 2);
                button.VerticalAlignment = VerticalAlignment.Center;
                card.Children.Add(button);
            }
            if (row.Reference is { } subject)
            {
                var report = Report;
                var button = new Button { Content = "Civilopedia…", HorizontalAlignment = HorizontalAlignment.Left };
                AutomationProperties.SetAutomationId(button, "advisors.reference." + row.Key);
                button.Click += (_, _) => { if (ReferenceEquals(Report, report)) { reference(subject); } };
                Grid.SetColumn(button, 2);
                button.VerticalAlignment = VerticalAlignment.Center;
                card.Children.Add(button);
            }

            if (row.Top is { } top)
            {
                card.Children.Insert(0, CityPortrait(top, row.Rank, text));
            }

            if (row.Art is { } art)
            {
                card.Children.Insert(0, new RuleIllustrationView(icons, art, row.Name, row.Reference is { Kind: EncyclopediaSubjectKind.Advance } tech ? tech.Slot : null));
            }

            AutomationProperties.SetName(card, row.Name + " " + row.Detail);
            AutomationProperties.SetAutomationId(card, "advisors.row." + row.Key);
            rows.Children.Add(new Border { Background = paper, Padding = new(8, 4), Child = card });
        }
        if (VisibleRows.Count == 0)
        {
            rows.Children.Add(Band(preparedRows.Count != 0 ? "No matches" : Kind == AdvisorKind.Wonders ? "No wonders have been built yet." : Kind == AdvisorKind.Casualties ? "No combat losses recorded." : "No entries"));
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
