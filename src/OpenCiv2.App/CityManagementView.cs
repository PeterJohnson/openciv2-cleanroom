using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.App.Map;
using OpenCiv2.Contracts;
using OpenCiv2.Session;
using static OpenCiv2.App.CityOverview;

namespace OpenCiv2.App;

/// <summary>P06 owned-city controls over an explicitly prepared report. Each callback
/// captures the report's stable target; rendering never prepares or mutates a city.</summary>
internal sealed partial class CityManagementView : Border
{
    private readonly MapControl? map;
    private readonly Action<CityTarget, UnitTarget, string>? unitAction;
    private readonly Action<CityTarget, bool>? cycle;
    private readonly Grid shell = new();
    private CityPanorama? panorama;
    internal CityPanorama? Panorama => panorama;
    internal bool Viewing => panorama is not null;
    internal bool ViewKey(Avalonia.Input.Key key) => panorama?.Handle(key) == true;
    private void Dismiss()
    {
        if (panorama is null)
        {
            return;
        }

        shell.Children.Remove(panorama);
        panorama = null;
        shell.Children[0].IsVisible = true;
        Focus();
    }
    private readonly StackPanel actions = new() { Orientation = Orientation.Horizontal };
    private readonly TextBlock title = new() { FontFamily = DesktopTheme.Display, Foreground = DesktopTheme.Gold, FontSize = 18, FontWeight = FontWeight.Bold };
    private readonly TextBox name = new() { MinWidth = 240, IsUndoEnabled = false };
    private readonly WrapPanel rename = new();
    private readonly Grid body = new() { RowDefinitions = new("Auto,3*,2*"), RowSpacing = 5 };
    private readonly TabControl tabs = new();
    private readonly TextBlock message = new() { Foreground = DesktopTheme.Cream, MaxLines = 1, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Action<string, CityTarget, NamedValue[]> submit;
    private CityManagementReport? shown;
    private RuleIconSource? shownIcons;
    private long iconVersion = -1;
    private CityProductionChoices? shownChoices;
    internal ProductionAdviceDisplay? Advice { get; private set; }
    private bool revealAdvice;
    private readonly Button exit;
    internal string ExitAction => (string)exit.Content!;
    internal void BeginTurnVisit()
    {
        exit.Content = "Proceed";
        ToolTip.SetTip(exit, "Return to play after this city review");
    }
    internal void SetAdvice(ProductionAdviceDisplay? value)
    {
        if (ReferenceEquals(value, Advice))
        {
            return;
        }

        Advice = value;
        revealAdvice = value is not null;
    }
    private ulong generation;
    private string? restoreFocus;
    private CityWorkMap? labor;
    private int? assigningTile;
    internal CityTarget? AssigningWorkersIn => assigningTile.HasValue ? shown?.City : null;
    internal string? Heading => IsVisible ? title.Text : null;
    internal string? Feedback => IsVisible ? message.Text : null;
    internal int? WorkTile => IsVisible ? labor?.Current : null;
    private Action? dismissOrders;
    internal bool OrdersOpen => dismissOrders is not null;
    internal void CancelOrders() => dismissOrders?.Invoke();
    public Dictionary<string, Control> Controls { get; } = [];

    public CityManagementView(Action<string, CityTarget, NamedValue[]> submit, Action close, MapControl? map = null, Action<CityTarget, bool>? cycle = null, Action<CityTarget, UnitTarget, string>? unitAction = null)
    {
        this.submit = submit;
        this.map = map;
        this.cycle = cycle;
        this.unitAction = unitAction;
        tabs.SelectionChanged += (_, _) =>
        {
            if (tabs.SelectedIndex != 0)
            {
                CancelOrders();
            }
        };
        IsVisible = false;
        Background = DesktopTheme.Gradient("#233B4C", "#111F32");
        BorderBrush = DesktopTheme.Gold;
        BorderThickness = new(3);
        Padding = new(8);
        Margin = new(10);
        MaxWidth = 1190;
        HorizontalAlignment = HorizontalAlignment.Stretch;
        VerticalAlignment = VerticalAlignment.Stretch;
        var header = new DockPanel();
        exit = Make("close", "Close city", close);
        DockPanel.SetDock(exit, Dock.Right);
        header.Children.Add(exit);
        DockPanel.SetDock(actions, Dock.Right);
        header.Children.Add(actions);
        header.Children.Add(title);
        var layout = new Grid { RowDefinitions = new("Auto,Auto,*"), RowSpacing = 3 };
        layout.Children.Add(header);
        layout.Children.Add(message);
        Grid.SetRow(message, 1);
        layout.Children.Add(body);
        Grid.SetRow(body, 2);
        shell.Children.Add(layout);
        Child = shell;
    }

    private bool CyclingTo(CityTarget? destination, LiveRecords<OwnCity>? roster)
    {
        if (!IsVisible || shown is not { } from || destination is not { } to || from.City == to ||
            roster is null || from.Owner != roster.Observation.Observer)
        { return false; }

        bool Owned(CityTarget city) => roster.Records.Any(c => c.Slot == city.Slot && c.Token == city.Token);
        return Owned(from.City) && Owned(to);
    }

    public void Show(CityManagementReport? report, bool open, bool enabled, string feedback, CityProductionChoices? productionChoices, RuleIconSource? icons = null,
        CityDisplayDetails? prepared = null, CityTarget? pending = null, SinglePlayerObservation? play = null, LiveRecords<OwnCity>? roster = null)
    {
        int initialTile = report is not null && report.City == shown?.City ? assigningTile ?? 20 : 20;
        assigningTile = null;
        body.IsHitTestVisible = actions.IsHitTestVisible = true;
        // Keep the last report inert behind its prompt or while cycling to
        // another owned city. Never reopen a hidden view or cross a seat change.
        if (open && IsVisible && report is null && pending is { } targetCity &&
            (shown?.City == targetCity || CyclingTo(targetCity, roster)))
        {
            body.IsEnabled = actions.IsEnabled = false;
            return;
        }
        IsVisible = open && report is not null;
        body.IsEnabled = actions.IsEnabled = enabled;
        message.Text = feedback;
        if (!IsVisible || !revealAdvice && ReferenceEquals(report, shown) && Equals(productionChoices, shownChoices) && ReferenceEquals(icons, shownIcons) && iconVersion == (icons?.Version ?? -1))
        { return; }
        dismissOrders = null;
        bool changedCity = shown?.City != report!.City;
        ++generation;
        if (changedCity && restoreFocus is not ("previous" or "next"))
        {
            restoreFocus = null;
        }

        if (changedCity || name.Text == shown?.Name)
        { name.Text = report.Name; }
        shown = report;
        shownIcons = icons;
        iconVersion = icons?.Version ?? -1;
        shownChoices = productionChoices;
        string tribe = CityReportView.OwnerName(report, play);
        title.Text = $"{report.Name}   ·   Size {report.Size}  ·  {tribe}" +
            (report.Disorder ? "   ·   Disorder" : report.Celebrating ? "   ·   Celebrating" : "");
        ToolTip.SetTip(title, title.Text);
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        foreach (var key in Controls.Keys.Where(key => key != "close").ToArray())
        { Controls.Remove(key); }
        actions.Children.Clear();
        EndGuide();
        Dismiss();
        actions.Children.Add(Make("previous", "Previous", () => cycle?.Invoke(report.City, false)));
        actions.Children.Add(Make("next", "Next", () => cycle?.Invoke(report.City, true)));
        actions.Children.Add(Make("view", "City View", () =>
        {
            if (panorama is not null)
            {
                return;
            }

            var scene = map?.Scene;
            var appearance = scene?.Contains(report.Position) == true ? scene.Objects(report.Position).City?.Details?.Appearance.Value : null;
            panorama = new CityPanorama(report, icons, appearance, Dismiss, prepared);
            shell.Children[0].IsVisible = false;
            shell.Children.Add(panorama);
        }));
        Controls.Add("name", name);
        AutomationProperties.SetAutomationId(name, "city-management.name");
        body.Children.Clear();
        if (rename.Parent is DockPanel previous)
        {
            previous.Children.Remove(rename);
        }

        rename.Children.Clear();
        rename.Children.Add(name);
        rename.Children.Add(Make("rename", "Rename", () => Command(SinglePlayerSession.RenameCity, "name", new CommandValue.Text(name.Text ?? ""))));
        rename.Children.Add(Make("refresh", "Refresh city", () => Command(SinglePlayerSession.PrepareCity)));
        var overview = new Grid { ColumnDefinitions = new("1.6*,*,1.12*"), ColumnSpacing = 5 };
        Grid.SetRow(overview, 1);
        body.Children.Add(overview);
        var detail = Text("Select center for automatic placement.");
        detail.FontSize = 12;
        detail.Height = 35;
        detail.TextTrimming = TextTrimming.CharacterEllipsis;
        detail.Margin = new(4, 0);
        var field = new DockPanel();
        DockPanel.SetDock(detail, Dock.Bottom);
        field.Children.Add(detail);
        labor = null;
        if (map?.Scene is { } scene)
        {
            labor = new CityWorkMap(map, scene, report, detail, icons, tile =>
            {
                var button = Make("tile." + tile.Index, tile.Worked && tile.Index != 20 ? "✓ Worked" : "Tile " + tile.Index,
                    () =>
                    {
                        if (tile.Worked || tile.Available || tile.Index == 20)
                        {
                            // Ignore duplicate pointer and keyboard commands without
                            // flashing the disabled theme over the entire report.
                            assigningTile = tile.Index;
                            body.IsHitTestVisible = actions.IsHitTestVisible = false;
                            Command(SinglePlayerSession.Worker, "tile", new CommandValue.Integer(tile.Index));
                        }
                        else
                        {
                            restoreFocus = null;
                            detail.Text = "Blocked · A citizen cannot work this tile.";
                        }
                    });
                return button;
            }, initialTile);
            field.Children.Add(labor);
        }
        Place(overview, Panel("Labor (W) · Auto at center", field), 0, 0);
        Place(overview, Balance(report, icons), 1, 0);
        var people = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var c = report.Citizens;
        int workers = report.Size - c.Specialists.Count;
        bool compact = workers * 26 + c.Specialists.Count * 100 > 320;
        int Mood(int index) => index < c.Happy ? 1 : index < workers - c.Unhappy ? 0 :
            index < workers - c.ExcessUnhappy ? -1 : -2;
        for (int index = 0; index < workers;)
        {
            int mood = Mood(index++);
            int count = 1;
            while (compact && index < workers && Mood(index) == mood)
            {
                ++index;
                ++count;
            }
            var face = Portrait(icons, mood, index - count, prepared?.CitizenStyle ?? 0);
            string feeling = mood switch { 1 => "Happy", 0 => "Content", -1 => "Unhappy", _ => "Very unhappy" };
            string label = compact ? $"{count} {feeling}" : feeling;
            AutomationProperties.SetName(face, label);
            ToolTip.SetTip(face, label);
            people.Children.Add(face);
            if (compact)
            {
                people.Children.Add(new TextBlock { Text = count.ToString(), Foreground = DesktopTheme.Ink, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 4, 0) });
            }
        }
        var specialists = new WrapPanel();
        for (int i = 0; i < report.Citizens.Specialists.Count; ++i)
        {
            int citizen = report.Size - report.Citizens.Specialists.Count + i;
            string role = report.Citizens.Specialists[i] switch { 1 => "Entertainer", 2 => "Tax collector", 3 => "Scientist", _ => "Specialist" };
            var specialist = Make("citizen." + citizen, role, () => Command(SinglePlayerSession.Citizen, "citizen", new CommandValue.Integer(citizen)));
            string hint = report.Size < 5 ? "Tax collectors and scientists require a city of size 5." : "Select to change this specialist’s role.";
            if (compact)
            {
                specialist.Content = role[..1];
                specialist.MinWidth = 23;
                specialist.Padding = new(3, 1);
                specialist.Margin = new(1);
                specialist.HorizontalContentAlignment = HorizontalAlignment.Center;
            }
            if (icons?.Citizen(7 + c.Specialists[i], prepared?.CitizenStyle ?? 0) is { } portrait)
            {
                var image = new RuleIconControl { Width = 23, Height = 25 };
                image.Show(portrait, role);
                specialist.Content = compact ? image : new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 3,
                    Children = { image, new TextBlock { Text = role, VerticalAlignment = VerticalAlignment.Center } }
                };
                specialist.Padding = new(3, 1);
            }
            AutomationProperties.SetName(specialist, $"Citizen {citizen + 1} · {role}");
            ToolTip.SetTip(specialist, $"{role} · {hint}");
            AutomationProperties.SetHelpText(specialist, hint);
            specialists.Children.Add(specialist);
        }
        if (compact && c.Specialists.Count > 0)
        {
            people.Children.Add(new TextBlock { Text = $"  {c.Specialists.Count} × ", Foreground = DesktopTheme.Ink, VerticalAlignment = VerticalAlignment.Center });
        }
        people.Children.Add(specialists);
        var strip = new DockPanel { Background = DesktopTheme.Cream };
        DockPanel.SetDock(rename, Dock.Right);
        strip.Children.Add(rename);
        strip.Children.Add(new ScrollViewer
        {
            Content = people,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled
        });
        body.Children.Add(strip);
        var production = new StackPanel { Spacing = 4 };
        var p = report.Production;
        if (Advice?.City != report.City)
        {
            production.Children.Add(RuleIconControl.Row($"{p.Name} · {p.Stock}/{p.Cost} shields · {ProductionDisplay.Turns(p.Turns)}" +
                (p.Automated ? $" · Automatic ({(p.UnitsOnly ? "units" : p.ImprovementsOnly ? "improvements" : "all")})" : ""),
                p.Item is >= -66 and < 0 ? icons?.Building(-p.Item) : p.Item >= 0 ? icons?.Unit(p.Item) : null, "city-management.production.icon"));
        }

        if (Advice is { } counsel && counsel.City == report.City)
        {
            if (counsel.Options.Count == 0)
            { production.Children.Add(Text("The advisors have no recommendation for this city.")); }
            foreach (var option in counsel.Options)
            {
                var lane = option.Military ? "Military" : "Domestic";
                var heading = lane + " · " + option.Name + (option.Preferred ? " · First choice" : "");
                production.Children.Add(RuleIconControl.Row(heading + "\n" + option.Explanation,
                    option.Item >= 0 ? icons?.Unit(option.Item) : icons?.Building(-option.Item),
                    "city-management.advice." + lane));
            }
        }
        var choices = new WrapPanel();
        choices.Children.Add(Make("production", "Change…", () => Command(SinglePlayerSession.ChooseProduction)));
        choices.Children.Add(Make("buy", "Buy…", () => Command(SinglePlayerSession.Buy)));
        choices.Children.Add(Make("advice", "Advice", () => Command(SinglePlayerSession.ProductionAdvice)));
        Place(overview, Stocks(report, icons, choices), 2, 0);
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
        string[] modes = ["All builds", "Units only", "Buildings only"];
        for (int i = 0; i < modes.Length; ++i)
        {
            int mode = i;
            automation.Children.Add(Make("automate." + mode, modes[i], () => Command(SinglePlayerSession.AutomateProduction, "mode", new CommandValue.Integer(mode))));
        }
        production.Children.Insert(0, automation);
        var facilities = new StackPanel { Spacing = 3 };
        if (report.Facilities.Count == 0)
        {
            facilities.Children.Add(Text("No improvements yet."));
        }

        foreach (var facility in report.Facilities)
        {
            var row = new DockPanel { LastChildFill = true };
            if (facility.Item is >= 1 and < 39)
            {
                var sell = Make("sell." + facility.Item, "Sell…", () => Command(SinglePlayerSession.Sell, "improvement", new CommandValue.Integer(facility.Item)));
                string? restriction = prepared?.UnrestrictedSales == true ? null : facility.Item == 1 ? "Palace cannot be sold" : report.ImprovementSold ? "Sold this turn" : null;
                if (restriction is not null)
                {
                    sell.IsEnabled = false;
                    sell.Content = facility.Item == 1 ? "Protected" : "Sold this turn";
                    ToolTip.SetTip(sell, restriction);
                    ToolTip.SetShowOnDisabled(sell, true);
                    AutomationProperties.SetName(sell, facility.Name + " · " + restriction);
                }
                DockPanel.SetDock(sell, Dock.Right);
                row.Children.Add(sell);
            }
            row.Children.Add(RuleIconControl.Row($"{facility.Name} · upkeep {facility.Upkeep}" + (facility.Expired ? " · expired" : ""), icons?.Building(facility.Item), "city-management.facility." + facility.Item));
            facilities.Children.Add(row);
        }
        var information = new CityReportView();
        information.Show(report, icons, play: play);
        int selected = changedCity ? 0 : tabs.SelectedIndex;
        tabs.Items.Clear();
        tabs.Background = DesktopTheme.Cream;
        var units = new Grid { ColumnDefinitions = new("*,*"), RowDefinitions = new("Auto,Auto"), ColumnSpacing = 6, RowSpacing = 5 };
        var present = new StackPanel();
        var support = new StackPanel();
        var orders = new StackPanel { Spacing = 3, IsVisible = false };
        void UnitRow(StackPanel container, string caption, UnitType type, OwnUnit? own, string prefix, bool presentHere)
        {
            if (own is { Orders: not UnitOrder.None })
            {
                caption += own.Orders == UnitOrder.GoTo ? " · Go to" : " · " + own.Orders;
            }
            var art = RuleIconControl.Row(caption, icons?.Unit(type.Value), prefix + ".icon");
            if (own is null)
            {
                container.Children.Add(art);
                return;
            }
            var target = new UnitTarget(own.Slot, own.Token);
            var button = Make(prefix, caption, () =>
            {
                orders.Children.Clear();
                units.IsVisible = false;
                orders.IsVisible = true;
                var status = play?.Units.FirstOrDefault(u => u.Unit.Slot == target.Slot && u.Unit.Token == target.Token);
                var home = roster?.Records.FirstOrDefault(c => c.Slot == own.Home);
                string station = roster?.Records.FirstOrDefault(c => c.Position == own.Position)?.Name ?? "Field";
                string condition = status is null ? $"Damage {own.Damage}" : $"HP {status.HitPoints}/{status.MaximumHitPoints} · Moves {status.MovesLeft}";
                string order = own.Orders switch { UnitOrder.None => "Ready", UnitOrder.GoTo => "Go to", _ => own.Orders.ToString() };
                string description = $"{status?.Name ?? caption} · {order} · {condition}\nHome {home?.Name ?? "None"} · {station} ({own.Position.X}, {own.Position.Y})";
                orders.Children.Add(RuleIconControl.Row(description, icons?.Unit(type.Value), prefix + ".preview"));
                var commands = new WrapPanel();
                ulong version = generation;
                void DismissOrders()
                {
                    dismissOrders = null;
                    foreach (var key in Controls.Keys.Where(k => k.StartsWith("order.", StringComparison.Ordinal)).ToArray())
                    { Controls.Remove(key); }
                    orders.IsVisible = false;
                    units.IsVisible = true;
                    if (tabs.SelectedIndex == 0)
                    {
                        Controls[prefix].Focus();
                    }
                }
                dismissOrders = DismissOrders;
                void Choice(string title, string? command)
                {
                    var choice = new Button { Content = title, Margin = new(1), Padding = new(5, 2), MinHeight = 26 };
                    string id = "order." + (command ?? "cancel");
                    Controls[id] = choice;
                    AutomationProperties.SetAutomationId(choice, "city-management." + id);
                    choice.Click += (_, _) =>
                    {
                        if (version != generation || !orders.IsEffectivelyVisible || !body.IsEffectivelyEnabled ||
                            Viewing || shown?.City != report.City || !ReferenceEquals(Controls.GetValueOrDefault(id), choice))
                        { return; }

                        DismissOrders();
                        if (command is not null)
                        { unitAction?.Invoke(report.City, target, command); }
                    };
                    commands.Children.Add(choice);
                }
                Choice("Locate", "locate");
                if (status is { MovesLeft: > 0 })
                {
                    Choice("Activate", SinglePlayerSession.Select);
                    Choice("Activate + close", "activate-close");
                }
                if (presentHere)
                {
                    if (own.Orders != UnitOrder.None)
                    {
                        Choice("Clear orders", SinglePlayerSession.CityClear);
                    }

                    if (own.Orders != UnitOrder.Sleeping)
                    {
                        Choice("Sleep", SinglePlayerSession.CitySleep);
                    }

                    if (own.Orders is not (UnitOrder.Fortified or UnitOrder.Fortifying))
                    {
                        Choice("Fortify", SinglePlayerSession.CityFortify);
                    }

                    if (own.Home != report.City.Slot)
                    {
                        Choice("Set home", SinglePlayerSession.CityHome);
                        if (home is not null)
                        {
                            Choice("Open home", "open-home");
                        }
                    }
                }
                else if (own.Position != report.Position)
                { Choice("Go home", SinglePlayerSession.CityRecall); }

                Choice("Disband…", SinglePlayerSession.Disband);
                Choice("Cancel", null);
                orders.Children.Add(commands);
                Avalonia.Threading.Dispatcher.UIThread.Post(() =>
                {
                    if (orders.IsEffectivelyVisible)
                    {
                        commands.Children[0].Focus();
                    }
                });
            });
            button.Content = art;
            button.HorizontalAlignment = HorizontalAlignment.Stretch;
            AutomationProperties.SetName(button, caption);
            container.Children.Add(button);
        }
        foreach (var unit in report.PresentUnits)
        {
            UnitRow(present, unit.Name, unit.Type, unit.Owned, "local." + present.Children.Count, true);
        }

        foreach (var unit in report.SupportedUnits)
        {
            var cost = prepared?.Support.FirstOrDefault(entry => entry.Unit == unit.Target);
            string extra = cost is null ? "" : $" · {ProductionDisplay.Shields(cost.Shields)} · {cost.Food} food · {cost.Unhappy} unhappy";
            UnitRow(support, $"{unit.Name} · {unit.Position.X}, {unit.Position.Y}{extra}", unit.Type, unit.Owned, "support." + unit.Target.Slot.Value, false);
        }
        if (present.Children.Count == 0)
        {
            present.Children.Add(Text("No units present"));
        }

        if (support.Children.Count == 0)
        {
            support.Children.Add(Text("No units supported"));
        }

        Place(units, Panel($"Support · {report.Resources.ShieldSupport} shields", support), 0, 0);
        Place(units, Panel("Present", present), 1, 0);
        var trade = new StackPanel { Spacing = 3 };
        string Commodity(int id) => Math.Abs(id) < report.CommodityNames.Count ? report.CommodityNames[Math.Abs(id)] + (id < 0 ? " *" : "") : id.ToString();
        foreach (var route in report.Routes)
        {
            trade.Children.Add(Text($"{route.PartnerName} · {(route.Commodity < 0 ? "Food" : Commodity(route.Commodity))} · {route.Trade}"));
        }

        if (report.Routes.Count == 0)
        {
            trade.Children.Add(Text("No trade routes"));
        }

        if (report.Supplies.Count > 0)
        {
            trade.Children.Add(Text("Supply   " + string.Join(", ", report.Supplies.Select(Commodity))));
        }

        if (report.Demands.Count > 0)
        {
            trade.Children.Add(Text("Demand   " + string.Join(", ", report.Demands.Select(Commodity))));
        }

        Place(units, Panel($"Trade · Pollution {report.Resources.Pollution}", trade), 0, 1, 2);
        var unitPanel = new StackPanel { Children = { orders, units } };
        Tab("units", "Units & trade", unitPanel);
        Tab("happiness", "Happiness", CityDetails.Happiness(report, prepared, icons));

        if (map is not null)
        {
            Tab("support-map", "Map", CityDetails.SupportMap(map, report));
        }

        Tab("production-tab", "Automation", production);
        Tab("information", "Info", information);
        tabs.SelectedIndex = revealAdvice && Advice?.City == report.City
            ? tabs.Items.IndexOf(Controls["production-tab"]) : Math.Max(0, selected);
        revealAdvice = false;
        // Give the tab content the available height so large custom-content lists scroll.
        var lower = new Grid { ColumnDefinitions = new("1.6*,2.12*"), ColumnSpacing = 5 };
        Place(lower, Panel(report.ImprovementSold && prepared?.UnrestrictedSales != true ? "Improvements · Sold this turn" : "Improvements and wonders",
            new ScrollViewer { Content = facilities }), 0, 0);
        if (tabs.Parent is Grid old)
        {
            old.Children.Remove(tabs);
        }

        Place(lower, tabs, 1, 0);
        Place(body, lower, 0, 2);

        if (restoreFocus is { } keyToFocus && Controls.TryGetValue(keyToFocus, out var target))
        {
            ulong version = generation;
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                if (version == generation && IsEffectivelyVisible && target.IsEffectivelyEnabled && !Viewing)
                {
                    target.Focus(Avalonia.Input.NavigationMethod.Directional);
                    restoreFocus = null;
                }
            }, Avalonia.Threading.DispatcherPriority.Loaded);
        }

        if (guideRequest == report.City)
        {
            guideRequest = null;
            if (report.Disorder)
            { ExplainDisorder(report, 0); }
        }

        void Tab(string id, string label, Control content)
        {
            var tab = new TabItem { Header = new TextBlock { Text = label, FontWeight = FontWeight.Bold, FontSize = 14 }, Padding = new(6, 2), Content = id == "support-map" ? content : new ScrollViewer { Content = content } };
            Controls.Add(id, tab);
            tabs.Items.Add(tab);
            AutomationProperties.SetAutomationId(tab, "city-management." + id);
        }
        void Command(string command, string? key = null, CommandValue? value = null) =>
            submit(command, report.City, key is null ? [] : [new(key, value!)]);
    }

    public void Close()
    {
        guideRequest = null;
        EndGuide();
        exit.Content = "Close city";
        ToolTip.SetTip(exit, null);
        SetAdvice(null);
        dismissOrders = null;
        IsVisible = false;
        Dismiss();
        shown = null;
        assigningTile = null;
        restoreFocus = null;
    }
    public void Conceal()
    {
        ++generation;
        Close();
        shownChoices = null;
        shownIcons = null;
        iconVersion = -1;
        actions.Children.Clear();
        title.Text = message.Text = name.Text = "";
        tabs.Items.Clear();
        labor = null;
        rename.Children.Clear();
        body.Children.Clear();
        foreach (var key in Controls.Keys.Where(key => key != "close").ToArray())
        { Controls.Remove(key); }
    }
    private Button Make(string id, string label, Action action)
    {
        var button = new Button
        {
            Content = label,
            Margin = new(2),
            Background = Brush.Parse("#E8D6AE"),
            BorderBrush = Brush.Parse("#886738"),
            BorderThickness = new(1),
            Padding = new(6, 3),
            MinHeight = 27,
            CornerRadius = new(2)
        };
        AutomationProperties.SetAutomationId(button, "city-management." + id);
        Controls.Add(id, button);
        ulong rendered = generation;
        button.Click += (_, _) =>
        {
            if (!IsVisible || !IsEffectivelyEnabled || Viewing || Guiding || !button.IsEnabled ||
                id != "close" && (assigningTile.HasValue || rendered != generation || !body.IsEnabled))
            {
                return;
            }

            if (id is "previous" or "next" || id.StartsWith("tile.", StringComparison.Ordinal) || id.StartsWith("citizen.", StringComparison.Ordinal))
            {
                restoreFocus = id;
            }

            action();
        };
        return button;
    }
    private static TextBlock Text(string value) => new() { Text = value, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
}
