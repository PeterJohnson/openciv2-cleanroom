using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>P06 owned-city controls over an explicitly prepared report. Each callback
/// captures the report's stable target; rendering never prepares or mutates a city.</summary>
internal sealed class CityManagementView : Border
{
    private readonly TextBlock title = new() { FontSize = 24, FontWeight = FontWeight.Bold };
    private readonly TextBox name = new() { MinWidth = 240, IsUndoEnabled = false };
    private readonly WrapPanel rename = new();
    private readonly Grid body = new() { RowDefinitions = new("Auto,*"), RowSpacing = 10 };
    private readonly TabControl tabs = new();
    private readonly TextBlock message = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Action<string, CityTarget, NamedValue[]> submit;
    private CityManagementReport? shown;
    private RuleIconSource? shownIcons;
    private long iconVersion = -1;
    private CityProductionChoices? shownChoices;
    private ulong generation;
    public Dictionary<string, Control> Controls { get; } = [];

    public CityManagementView(Action<string, CityTarget, NamedValue[]> submit, Action close)
    {
        this.submit = submit;
        IsVisible = false;
        Background = Brushes.White;
        BorderBrush = Brushes.Gray;
        BorderThickness = new(1);
        Padding = new(16);
        Margin = new(24);
        MaxWidth = 1000;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        var header = new DockPanel();
        var exit = Make("close", "Close city", close);
        DockPanel.SetDock(exit, Dock.Right);
        header.Children.Add(exit);
        header.Children.Add(title);
        var layout = new Grid { RowDefinitions = new("Auto,Auto,*"), RowSpacing = 10 };
        layout.Children.Add(header);
        layout.Children.Add(message);
        Grid.SetRow(message, 1);
        layout.Children.Add(body);
        Grid.SetRow(body, 2);
        Child = layout;
    }

    public void Show(CityManagementReport? report, bool open, bool enabled, string feedback, CityProductionChoices? productionChoices, RuleIconSource? icons = null)
    {
        IsVisible = open && report is not null;
        body.IsEnabled = enabled;
        message.Text = feedback;
        if (!IsVisible || ReferenceEquals(report, shown) && Equals(productionChoices, shownChoices) && ReferenceEquals(icons, shownIcons) && iconVersion == (icons?.Version ?? -1))
        { return; }
        bool changedCity = shown?.City != report!.City;
        ++generation;
        if (changedCity || name.Text == shown?.Name)
        { name.Text = report.Name; }
        shown = report;
        shownIcons = icons;
        iconVersion = icons?.Version ?? -1;
        shownChoices = productionChoices;
        title.Text = $"{report.Name} · Size {report.Size}";
        foreach (var key in Controls.Keys.Where(key => key != "close").ToArray())
        { Controls.Remove(key); }
        Controls.Add("name", name);
        AutomationProperties.SetAutomationId(name, "city-management.name");
        body.Children.Clear();
        rename.Children.Clear();
        rename.Children.Add(name);
        rename.Children.Add(Make("rename", "Rename", () => Command(SinglePlayerSession.RenameCity, "name", new CommandValue.Text(name.Text ?? ""))));
        rename.Children.Add(Make("refresh", "Refresh city", () => Command(SinglePlayerSession.PrepareCity)));
        body.Children.Add(rename);
        var workers = new StackPanel { Spacing = 8 };
        workers.Children.Add(Text("Toggle a worked tile to create an entertainer. Assign a free tile to put a specialist back to work."));
        var tiles = new WrapPanel { ItemWidth = 174 };
        foreach (var tile in report.Tiles.Where(tile => tile.Index != 20))
        {
            var button = Make("tile." + tile.Index,
                $"{(tile.Worked ? "✓ " : "")}{tile.Position.X}, {tile.Position.Y} · {Yield(tile.Food)}/{Yield(tile.Shields)}/{Yield(tile.Trade)}",
                () => Command(SinglePlayerSession.Worker, "tile", new CommandValue.Integer(tile.Index)));
            button.IsEnabled = tile.Worked || tile.Available;
            tiles.Children.Add(button);
        }
        workers.Children.Add(Text("Tiles · Food / Shields / Trade"));
        workers.Children.Add(tiles);
        workers.Children.Add(Make("tile.20", "Assign workers automatically", () => Command(SinglePlayerSession.Worker, "tile", new CommandValue.Integer(20))));
        workers.Children.Add(Text("Specialists · Select one to change its role"));
        var specialists = new WrapPanel();
        for (int i = 0; i < report.Citizens.Specialists.Count; ++i)
        {
            int citizen = report.Size - report.Citizens.Specialists.Count + i;
            string role = report.Citizens.Specialists[i] switch { 1 => "Entertainer", 2 => "Tax collector", 3 => "Scientist", _ => "Specialist" };
            specialists.Children.Add(Make("citizen." + citizen, role, () => Command(SinglePlayerSession.Citizen, "citizen", new CommandValue.Integer(citizen))));
        }
        workers.Children.Add(specialists);
        var production = new StackPanel { Spacing = 10 };
        var p = report.Production;
        production.Children.Add(RuleIconControl.Row($"{p.Name} · {p.Stock}/{p.Cost} shields · {p.Turns} turns" +
            (p.Automated ? $" · Automatic ({(p.UnitsOnly ? "units" : p.ImprovementsOnly ? "improvements" : "all")})" : ""),
            p.Item is >= -66 and < 0 ? icons?.Building(-p.Item) : null, "city-management.production.icon"));
        var choices = new WrapPanel();
        choices.Children.Add(Make("production", "Change production…", () => Command(SinglePlayerSession.ChooseProduction)));
        choices.Children.Add(Make("buy", "Buy production…", () => Command(SinglePlayerSession.Buy)));
        choices.Children.Add(Make("advice", "Production advice", () => Command(SinglePlayerSession.ProductionAdvice)));
        production.Children.Add(choices);
        if (productionChoices is { Unavailable.Count: > 0 })
        {
            var unavailable = new Expander
            {
                Header = "Unavailable buildings and wonders",
                HorizontalAlignment = HorizontalAlignment.Stretch,
                Content = Text(string.Join('\n', productionChoices.Unavailable.Select(option => $"{option.Name}: {option.Message}")))
            };
            Controls.Add("unavailable", unavailable);
            AutomationProperties.SetAutomationId(unavailable, "city-management.unavailable");
            production.Children.Add(unavailable);
        }
        var automation = new WrapPanel();
        string[] modes = ["Automate all", "Automate units", "Automate improvements"];
        for (int i = 0; i < modes.Length; ++i)
        {
            int mode = i;
            automation.Children.Add(Make("automate." + mode, modes[i], () => Command(SinglePlayerSession.AutomateProduction, "mode", new CommandValue.Integer(mode))));
        }
        production.Children.Add(automation);
        production.Children.Add(Text(report.ImprovementSold ? "An improvement has been sold this turn." : "Improvements and wonders"));
        foreach (var facility in report.Facilities)
        {
            var row = new StackPanel { Spacing = 4 };
            row.Children.Add(RuleIconControl.Row($"{facility.Name} · upkeep {facility.Upkeep}" + (facility.Expired ? " · expired" : ""), icons?.Building(facility.Item), "city-management.facility." + facility.Item));
            if (facility.Item is > 1 and < 39)
            {
                var sell = Make("sell." + facility.Item, "Sell…", () => Command(SinglePlayerSession.Sell, "improvement", new CommandValue.Integer(facility.Item)));
                sell.IsEnabled = !report.ImprovementSold;
                row.Children.Add(sell);
            }
            production.Children.Add(row);
        }
        var information = new CityReportView();
        information.Show(report, icons);
        int selected = changedCity ? 0 : tabs.SelectedIndex;
        tabs.Items.Clear();
        Tab("workers", "Workers", workers);
        Tab("production-tab", "Production", production);
        Tab("information", "Information", information);
        tabs.SelectedIndex = Math.Max(0, selected);
        // Give the tab content the available height so large custom-content lists scroll.
        body.Children.Add(tabs);
        Grid.SetRow(tabs, 1);

        void Tab(string id, string label, Control content)
        {
            var tab = new TabItem { Header = label, Content = new ScrollViewer { Content = content } };
            Controls.Add(id, tab);
            tabs.Items.Add(tab);
            AutomationProperties.SetAutomationId(tab, "city-management." + id);
        }
        void Command(string command, string? key = null, CommandValue? value = null) =>
            submit(command, report.City, key is null ? [] : [new(key, value!)]);
    }

    public void Close() { IsVisible = false; shown = null; }
    public void Conceal()
    {
        ++generation;
        Close();
        shownChoices = null;
        shownIcons = null;
        iconVersion = -1;
        title.Text = message.Text = name.Text = "";
        tabs.Items.Clear();
        rename.Children.Clear();
        body.Children.Clear();
        foreach (var key in Controls.Keys.Where(key => key != "close").ToArray())
        { Controls.Remove(key); }
    }
    private Button Make(string id, string label, Action action)
    {
        var button = new Button { Content = label, Margin = new(2) };
        AutomationProperties.SetAutomationId(button, "city-management." + id);
        Controls.Add(id, button);
        ulong rendered = generation;
        button.Click += (_, _) => { if (IsVisible && IsEffectivelyEnabled && (id == "close" || rendered == generation && body.IsEnabled)) { action(); } };
        return button;
    }
    private static TextBlock Text(string value) => new() { Text = value, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
    private static string Yield(int? value) => value?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "?";
}
