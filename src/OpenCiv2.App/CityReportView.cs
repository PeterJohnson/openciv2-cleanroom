using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using OpenCiv2.Contracts;

namespace OpenCiv2.App;

/// <summary>P06 read-only city information, including authorized investigation visits.
/// Rendering receives an immutable report and has no gameplay or command capability.</summary>
internal sealed class CityReportView : StackPanel
{
    private CityManagementReport? shown;
    public CityReportView()
    {
        Spacing = 8;
        IsVisible = false;
        AutomationProperties.SetAutomationId(this, "city-report");
        AutomationProperties.SetName(this, "City information");
    }
    public void Show(CityManagementReport? report)
    {
        if (ReferenceEquals(report, shown))
        { return; }
        shown = report;
        Children.Clear();
        IsVisible = report is not null;
        if (report is null)
        { return; }
        var r = report.Resources;
        var p = report.Production;
        var c = report.Citizens;
        Add($"Civilization {report.Owner.Value} · Tile {report.Position.X}, {report.Position.Y} · Size {report.Size}" +
            (report.Disorder ? " · Civil disorder" : "") + (report.Celebrating ? " · Celebrating" : ""));
        Add($"Citizens: {c.Happy} happy, {report.Size - c.Happy - c.Unhappy - c.Specialists.Count} ordinary, " +
            $"{c.Unhappy - c.ExcessUnhappy} unhappy, {c.ExcessUnhappy} very unhappy.");
        Add("Specialists: " + List(c.Specialists.GroupBy(kind => kind).Select(group => $"{group.Count()} {Specialist(group.Key)}")));
        Add($"Food: {r.Food} produced, {r.FoodRequired} consumed, {r.Food - r.FoodRequired} surplus. " +
            $"Stock {report.FoodStock}/{r.FoodCapacity}. Routes: {r.FoodIn} in, {r.FoodOut} out.");
        Add($"Shields: {r.Shields} produced, {r.ShieldSupport} support, {r.ShieldWaste} waste, {r.Shields - r.ShieldSupport} surplus. Pollution: {r.Pollution}.");
        Add($"Trade: {r.Trade}, corruption: {r.Corruption}. Tax: {r.Tax} ({report.Rates.Tax * 10}%), " +
            $"science: {r.Science} ({report.Rates.Science * 10}%), luxury: {r.Luxury} ({report.Rates.Luxury * 10}%).");
        Add($"Production: {p.Name} · {p.Stock}/{p.Cost} shields · {p.Turns} turns" +
            (p.Automated ? $" · Automatic ({(p.UnitsOnly ? "units" : p.ImprovementsOnly ? "improvements" : "all")})" : ""));
        if (report.ImprovementSold)
        { Add("An improvement has been sold this turn."); }
        Section("Worked tiles and yields", report.Tiles.Select(tile =>
            $"{(tile.Index == 20 ? "City center" : $"Tile {tile.Index}")} ({tile.Position.X}, {tile.Position.Y}): " +
            $"{(tile.Worked ? "worked" : "unworked")}, {(tile.Available ? "available" : "unavailable")}; " +
            $"food {Yield(tile.Food)}, shields {Yield(tile.Shields)}, trade {Yield(tile.Trade)}"));
        Section("Improvements and wonders", report.Facilities.Select(item => $"{item.Name} · upkeep {item.Upkeep}" + (item.Expired ? " · expired" : "")));
        Section("Units present", report.PresentUnits.Select(unit => $"{unit.Name} · civilization {unit.Owner.Value}"));
        Section("Supported units", report.SupportedUnits.Select(unit =>
            $"{unit.Name} · civilization {unit.Owner.Value} · tile {unit.Position.X}, {unit.Position.Y}"));
        Section("Trade routes", report.Routes.Select(route => $"{route.PartnerName} · " +
            (route.Commodity < 0 ? "Food route: −1" : $"{Commodity(route.Commodity)}: {route.Trade}")));
        if (report.Supplies.Count != 0 || report.Demands.Count != 0)
        {
            Add("Supply commodities: " + List(report.Supplies.Select(Commodity)));
            Add("Demand commodities: " + List(report.Demands.Select(Commodity)));
        }
        string Commodity(int value)
        {
            int index = Math.Abs(value);
            string name = index < report.CommodityNames.Count && !string.IsNullOrWhiteSpace(report.CommodityNames[index])
                ? report.CommodityNames[index] : $"Commodity {index}";
            return name + (value < 0 ? " (marked)" : "");
        }
    }
    private static string Specialist(int value) => value switch
    { 1 => "entertainers", 2 => "tax collectors", 3 => "scientists", _ => $"specialists ({value})" };
    private static string Yield(int? value) => value?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "unknown";
    private static string List(IEnumerable<string> values) => string.Join(", ", values.DefaultIfEmpty("None"));
    private static TextBlock Text(string value) => new() { Text = value, TextWrapping = TextWrapping.Wrap };
    private void Add(string value) => Children.Add(Text(value));
    private void Section(string title, IEnumerable<string> lines) => Children.Add(new Expander
    { Header = title, Content = Text(string.Join('\n', lines.DefaultIfEmpty("None"))) });
}
