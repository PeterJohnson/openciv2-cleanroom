using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using OpenCiv2.App.Map;
using OpenCiv2.Contracts;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

namespace OpenCiv2.App;

/// <summary>Status at the current player's published revision. No secondary camera input or city preparation.</summary>
internal sealed class TurnStatus : Grid
{
    private readonly MapControl map;
    private readonly RuleIconSource icons;
    private readonly TextBlock ruler = Heading();
    private readonly TextBlock economy = Detail();
    private readonly TextBlock research = Detail();
    private readonly TextBlock mode = Heading();
    private readonly TextBlock subject = Detail();
    private readonly TextBlock active = Detail();
    private readonly TextBlock terrain = Detail();
    private readonly ProgressBar progress = new() { Height = 9, Foreground = DesktopTheme.Highlight, Background = Brush.Parse("#CCBF9D") };
    private readonly RuleIconControl art = new() { Width = 56, Height = 42 };
    internal Button UnitHelp { get; } = new()
    {
        Width = 56,
        Height = 42,
        Background = Brushes.Transparent,
        BorderThickness = new(0),
        Padding = new(0),
        IsVisible = false
    };
    internal int? UnitType { get; private set; }
    private readonly MapOverview overview;
    internal Control Overview => overview;
    internal string? Subject => subject.IsVisible ? subject.Text : null;
    internal bool HasArtwork => art.IsVisible && art.Pixels is not null;

    private static TextBlock Heading() => new()
    {
        FontSize = 15,
        FontFamily = DesktopTheme.Display,
        FontWeight = FontWeight.Bold,
        Background = DesktopTheme.Highlight,
        Foreground = DesktopTheme.Cream,
        Padding = new(6, 3),
        TextTrimming = TextTrimming.CharacterEllipsis
    };
    private static TextBlock Detail() => new()
    {
        FontSize = 13,
        Foreground = DesktopTheme.Ink,
        TextWrapping = TextWrapping.Wrap,
        TextTrimming = TextTrimming.CharacterEllipsis,
        Margin = new(6, 3)
    };

    internal TurnStatus(MapControl map, MapPainter painter, RuleIconSource icons)
    {
        this.map = map;
        this.icons = icons;
        RowDefinitions = new("1*,Auto,1.35*");
        RowSpacing = 4;
        Background = DesktopTheme.Ink;
        overview = new(map, painter) { MinHeight = 96, MaxHeight = 245 };
        AutomationProperties.SetName(overview, "World overview");
        AutomationProperties.SetAutomationId(overview, "single-player.overview");
        Children.Add(overview);
        var empire = new StackPanel { Background = DesktopTheme.Cream, Children = { ruler, economy, RuleIconControl.WithSymbol(research, icons.Artwork("economy/science"), "Science"), progress } };
        CityOverview.Place(this, empire, 0, 1);
        AutomationProperties.SetName(UnitHelp, "Open unit in Civilopedia");
        AutomationProperties.SetAutomationId(UnitHelp, "single-player.unit-help");
        ToolTip.SetTip(UnitHelp, "Open unit in Civilopedia");
        var portrait = new Grid { Children = { art, UnitHelp } };
        var objectRow = new DockPanel { Children = { portrait, subject } };
        DockPanel.SetDock(portrait, Dock.Left);
        var location = new Grid { RowDefinitions = new("Auto,Auto,*,Auto"), Background = DesktopTheme.Cream };
        location.Children.Add(mode);
        CityOverview.Place(location, objectRow, 0, 1);
        CityOverview.Place(location, terrain, 0, 2);
        active.FontWeight = FontWeight.Bold;
        active.MaxLines = 3;
        CityOverview.Place(location, active, 0, 3);
        CityOverview.Place(this, location, 0, 2);
    }

    internal void Clear()
    {
        active.Text = ruler.Text = economy.Text = research.Text = mode.Text = subject.Text = terrain.Text = "";
        art.Show(null, "");
        art.IsVisible = false;
        UnitType = null;
        UnitHelp.IsVisible = false;
        progress.Value = 0;
        progress.Maximum = 1;
        foreach (var item in new[] { ruler, subject, terrain, research, active })
        { ToolTip.SetIsOpen(item, false); ToolTip.SetTip(item, null); }
    }

    internal void Show(SinglePlayerObservation play, string date, LiveRecords<OwnCity>? cities, MapPoint cursor, UnitTarget? target, MovementMode movement, CityProductionChoices? choices, string timer)
    {
        ruler.Text = play.Civilization + " · " + date;
        ToolTip.SetTip(ruler, $"{play.RulerTitle} {play.Ruler} · {play.Civilization}");
        long people = cities?.Records.Sum(c => c.Size <= 0 ? 10000L : 5000L * c.Size * (c.Size + 1)) ?? 0;
        economy.Text = $"Turn {play.Turn}   ·   {play.Government.Name}\n{people:N0} people   ·   {play.Gold} gold\nTax {play.Rates.Tax * 10}%   Lux {play.Rates.Luxury * 10}%   Sci {play.Rates.Science * 10}%"
            + (timer.Length == 0 ? "" : "\n" + timer);
        var study = play.Research;
        research.Text = study.Name is null ? "No research" : $"{study.Name}   {study.Progress}/{study.Cost}";
        research.MaxLines = 2;
        ToolTip.SetTip(research, research.Text);
        progress.Maximum = Math.Max(1, study.Cost);
        progress.Value = Math.Max(0, study.Progress);
        static string Orders(PlayerUnitStatus status) => status.Unit.Orders switch
        {
            UnitOrder.None when status.Automated => "Automated",
            UnitOrder.None when status.MovesLeft <= 0 => "Movement spent",
            UnitOrder.None => "Awaiting orders",
            UnitOrder.Fortress => "Building fortress",
            UnitOrder.Road => "Building road or rail",
            UnitOrder.Irrigate => "Irrigating",
            UnitOrder.Mine => "Mining",
            UnitOrder.Transform => "Transforming terrain",
            UnitOrder.Clean => "Cleaning pollution",
            UnitOrder.Airbase => "Building airbase",
            UnitOrder.GoTo => "Go to",
            _ => status.Unit.Orders.ToString()
        };
        string Home(OwnUnit unit) => unit.Home is { } slot
            ? cities?.Records.FirstOrDefault(c => c.Slot == slot)?.Name ?? "Unknown" : "None";
        var pick = map.Selection is { } at && at.Position == cursor ? at : new MapPick(cursor, MapPickKind.Tile);
        var scene = map.Scene;
        // Inspection in View can outlive the active unit. Follow the visible
        // representative without selecting it or granting it an order.
        PlayerUnitStatus? AtCursor(UnitTarget id) => play.Units.FirstOrDefault(u =>
            u.Unit.Position == cursor && u.Unit.Slot == id.Slot && u.Unit.Token == id.Token);
        var own = target is { } selected ? AtCursor(selected) : null;
        if (own is null && pick.Kind == MapPickKind.Unit && scene is not null && scene.PermitsPick(pick)
            && scene.Objects(cursor).Unit?.Target is { } representative)
        { own = AtCursor(representative); }
        terrain.Text = scene is null ? "" : MapInspection.Describe(scene, new(cursor, MapPickKind.Tile));
        var name = scene is null || pick.Kind == MapPickKind.Tile ? "" : MapInspection.Describe(scene, pick, target);
        mode.Text = $"{(play.CommandPending ? "Resolving" : movement == MovementMode.View ? "View" : play.ActiveUnit is null ? "No active unit" : "Orders")}  ·  {cursor.X}, {cursor.Y}";
        art.IsVisible = false;
        UnitType = pick.Kind != MapPickKind.City ? own?.Unit.Type.Value : null;
        UnitHelp.IsVisible = UnitType.HasValue;
        if (own is not null && pick.Kind != MapPickKind.City)
        {
            art.Show(icons.Unit(own.Unit.Type.Value), own.Name);
            art.IsVisible = true;
            name = $"{own.Name}{(own.Veteran ? " ★" : "")}\nHP {own.HitPoints}/{own.MaximumHitPoints}  Moves {own.MovesLeft}\n{Orders(own)}\nHome: {Home(own.Unit)}";
        }
        else if (pick.Kind == MapPickKind.Unit && scene is not null && scene.PermitsPick(pick)
            && scene.Objects(cursor) is { Unit: { Target: null } seen } stack)
        {
            string label = seen.TypeName ?? $"Unit type {seen.Type.Value}";
            art.Show(icons.Unit(seen.Type.Value), label);
            name = $"{label}\nCivilization {seen.Owner.Value}";
            if (seen.Details.Health.Value is { } health)
            { name += $"\nHP {health.Remaining}/{health.Maximum}"; }
            if (seen.Details.Order.Value is { } order)
            { name += order == UnitOrder.None ? "\nNo orders" : $"\n{order}"; }
            if (stack.Count > 1)
            { name += $"\n{stack.Count} visible in stack"; }
        }
        else if (pick.Kind == MapPickKind.City && cities?.Records.FirstOrDefault(c => c.Position == cursor) is { } city)
        {
            int build = city.Production;
            art.Show(build >= 0 ? icons.Unit(build) : icons.Building(-build), city.Name);
            art.IsVisible = true;
            var item = choices?.City == new CityTarget(city.Slot, city.Token)
                ? choices.Options.FirstOrDefault(o => o.Id == build)?.Name ?? choices.Unavailable.FirstOrDefault(o => o.Id == build)?.Name : null;
            name = $"{city.Name}  ·  Size {city.Size}\n{item ?? "Production"}\n{ProductionDisplay.Shields(city.ShieldBox)}";
        }
        var actor = play.ActiveUnit is { } acting ? play.Units.FirstOrDefault(u => u.Unit.Slot == acting.Slot && u.Unit.Token == acting.Token) : null;
        active.Text = actor is not null && (actor != own || pick.Kind == MapPickKind.City)
            ? $"{(actor.Automated ? "Auto" : "Active")} · {actor.Name} ({actor.Unit.Position.X}, {actor.Unit.Position.Y})\nHP {actor.HitPoints}/{actor.MaximumHitPoints}   Moves {actor.MovesLeft}\nHome: {Home(actor.Unit)}" : "";
        active.IsVisible = active.Text.Length > 0;
        ToolTip.SetTip(active, active.Text);
        subject.MaxLines = 4;
        subject.Text = name;
        subject.IsVisible = name.Length != 0;
        ToolTip.SetTip(subject, name);
        ToolTip.SetTip(terrain, terrain.Text);
    }
}
