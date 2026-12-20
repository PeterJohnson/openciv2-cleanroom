using System.Globalization;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Session;

namespace OpenCiv2.App;

internal sealed partial class AdvisorView
{
    private static string StatusProduction(CityStatusRow city) =>
        $"{city.ProductionName} · {Number(city.ShieldStock)}/{Number(city.ShieldCost)} shields · {ProductionDisplay.Turns(city)}";

    private static (string Summary, IReadOnlyList<Row> Rows) Describe(AdvisorReport report)
    {
        static string CityKey(CityTarget city) => $"city.{city.Slot.Value}.{city.Token.Value}";
        static RuleIllustration? Production(int item) => item is >= 0 and < RuleLimits.UnitTypes ? new(RuleIllustrationKind.Unit, item)
            : item is >= -66 and < 0 ? new(RuleIllustrationKind.Building, -item) : null;
        static string Mood(CityAttitudeRow c) => $"{c.Attitude} · Size {Number(c.Size)} · {Number(c.Happy)} happy, {Number(c.Ordinary)} ordinary, {Number(c.Unhappy)} unhappy. "
            + "Specialists: " + string.Join(", ", c.Specialists.GroupBy(x => x).Select(g => $"{g.Count()} {g.Key switch { 1 => "entertainers", 2 => "tax collectors", 3 => "scientists", _ => "specialists" }}").DefaultIfEmpty("None"));
        switch (report)
        {
            case CityStatusReport r:
                return ("City resources and production.", r.Cities.Select(c => new Row(CityKey(c.City), c.Name,
                    $"Food {Number(c.Food)} · Shields {Number(c.Shields)} · Trade {Number(c.Trade)}\nProduction: {StatusProduction(c)}",
                    Production(c.Production), c.City, Status: c)).ToArray());
            case CityAttitudesReport r:
                return ("City mood and specialists.", r.Cities.Select(c => new Row(CityKey(c.City), c.Name, Mood(c),
                    City: c.Owner == r.Heading.Actor ? c.City : null, Mood: c)).ToArray());
            case TopCitiesReport r:
                return ("Leading cities in report rank order.", r.Cities.Select((c, i) => new Row(CityKey(c.City.City), c.City.Name,
                    $"Rank {i + 1} · Score {Number(c.Score)} · {c.Names?.Civilization ?? $"Civilization {c.City.Owner.Value}"}\n{Mood(c.City)}\nWonders: {string.Join(", ", (c.Names?.Wonders ?? new(c.Wonders.Select(w => $"Wonder {w + 1}"))).DefaultIfEmpty("None"))}",
                    City: c.City.Owner == r.Heading.Actor ? c.City.City : null, Top: c, Rank: i + 1)).ToArray());
            case MilitaryReport r:
                return ("Defense Minister   ·   Active and planned units.", r.Units.Select(u => new Row("unit." + u.Type, u.Name,
                    $"Owned {Number(u.Owned)} · In production {Number(u.InProduction)}\nAttack {Number(u.Attack)} · Defense {Number(u.Defense)} · Movement {Number(u.Movement)}\nHit points {Number(u.HitPoints)} · Firepower {Number(u.Firepower)} · Capacity {Number(u.Capacity)}\nAbilities: {string.Join(", ", u.Abilities.Select(Ability).DefaultIfEmpty("None"))}",
                    new(RuleIllustrationKind.Unit, u.Type), Unit: u)).ToArray());
            case MilitaryLossReport r:
                return ("Recorded losses for disclosed civilizations.", r.Units.Select(u => new Row("losses." + u.Type, u.Name,
                    string.Join('\n', u.Losses.Select(l => $"{l.Name}: {Number(l.Count)}").DefaultIfEmpty("No disclosed losses.")),
                    new(RuleIllustrationKind.Unit, u.Type), Comparison: u)).ToArray());
            case CasualtyReport r:
                return ("Your recorded combat losses, newest first.", r.Records.Select(c => new Row("casualty." + c.Record, c.Name,
                    $"{c.DateText ?? Number(c.Year)} · Location ({c.Position.X}, {c.Position.Y})\nOpponent: {c.OpponentName}",
                    c.Type is >= 0 and < RuleLimits.UnitTypes ? new(RuleIllustrationKind.Unit, c.Type) : null,
                    Loss: c)).ToArray());
            case TradeAdvisorReport r:
                return ($"Tax {Number(r.Tax)} · Science {Number(r.Science)} · Upkeep {Number(r.Upkeep)} · Estimated research turns {Number(r.ResearchTurns)}",
                    r.Cities.Select(c => new Row(CityKey(c.City), c.Name,
                        $"{(c.Disorder ? "Civil disorder · " : "")}Tax: {Optional(c.Tax)} · Science: {Optional(c.Science)}", City: c.City, TradeCity: c))
                    .Concat(r.Buildings.Select(b => new Row("building." + b.Building, b.Name,
                        $"Buildings {Number(b.Count)} · Upkeep {Number(b.Upkeep)}", new(RuleIllustrationKind.Building, b.Building), Building: b))).ToArray());
            case ScienceAdvisorReport r:
                return ($"Research: {r.ResearchName ?? "None"} · {Number(r.Progress)}/{Number(r.Cost)} science\nScience per turn: {Number(r.Science)} · Estimated turns: {Optional(r.ResearchTurns)}",
                    r.Advances.Select(a => new Row("advance." + a.Advance, a.Name, a.FirstDiscoverer ? "First discovered by your civilization." : "Known to your civilization.",
                        a.Category is >= 0 and < 5 && a.Epoch is >= 0 and < 4 ? new(RuleIllustrationKind.Technology, a.Category * 4 + a.Epoch) : null,
                        Reference: new(EncyclopediaSubjectKind.Advance, a.Advance))).ToArray());
            case WondersReport r:
                return ("Built and destroyed wonders.", r.Wonders.Select(w => new Row("wonder." + w.Wonder, w.Name,
                    $"{(w.Destroyed ? "Destroyed" : $"{w.CityName} · {w.OwnerAdjective}")} · Era {w.Era + 1}", new(RuleIllustrationKind.Building, w.Wonder + 39), Era: w.Era)).ToArray());
            case DemographicsReport r:
                return ("Civilization statistics and rankings.", r.Rows.Select(d => new Row("metric." + (int)d.Metric, Metric(d.Metric),
                    $"{MetricValue(d.Metric, d.Value)} · Rank {d.Rank}" + (d.Leader is { } leader ? $"\nLeader: {leader.Name} · {MetricValue(d.Metric, leader.Value, leader: true)}" : ""), MetricRow: d)).ToArray());
            default:
                throw new ArgumentException("Unknown advisor report");
        }
    }
    private static string Optional(int? value) => value is { } n ? Number(n) : "Unavailable";
    private static string Ability(MilitaryAbility value) => value switch
    {
        MilitaryAbility.AirToAir => "Air-to-air",
        MilitaryAbility.Air => "Air unit",
        MilitaryAbility.SeeTwo => "See two tiles",
        MilitaryAbility.IgnoreZonesOfControl => "Ignore zones of control",
        MilitaryAbility.IgnoreWalls => "Ignore city walls",
        MilitaryAbility.Amphibious => "Amphibious",
        MilitaryAbility.CarryMissiles => "Carry missiles",
        MilitaryAbility.CarryAircraft => "Carry aircraft",
        MilitaryAbility.Paradrop => "Paradrop",
        MilitaryAbility.Alpine => "Alpine",
        MilitaryAbility.AntiHorseDefense => "Defense against mounted units",
        MilitaryAbility.AntiAirDefense => "Defense against air units",
        MilitaryAbility.CoastBound => "Coastal waters only",
        MilitaryAbility.FundamentalismFreeSupport => "Free support under Fundamentalism",
        MilitaryAbility.SubmarineCharacteristics => "Submarine characteristics",
        _ => value.ToString()
    };
    private static string Metric(DemographicMetric value) => value switch
    {
        DemographicMetric.GrossNationalProduct => "Gross national product",
        DemographicMetric.LifeExpectancy => "Life expectancy",
        DemographicMetric.FamilySize => "Family size",
        DemographicMetric.MilitaryService => "Military service",
        DemographicMetric.AnnualIncome => "Annual income",
        _ => value.ToString()
    };
    private static string MetricValue(DemographicMetric metric, int value, bool leader = false) => metric switch
    {
        DemographicMetric.Approval or DemographicMetric.Literacy or DemographicMetric.Disease => Number(value) + "%",
        DemographicMetric.Population => Number((long)value * 10000) + " people",
        DemographicMetric.Land => Number((long)value * 1000) + " sq. miles",
        DemographicMetric.Pollution => Number((long)value * 10) + " tons",
        DemographicMetric.Manufacturing => Number(value) + " Mtons",
        DemographicMetric.LifeExpectancy or DemographicMetric.MilitaryService => Number(value) + " years",
        DemographicMetric.FamilySize => (leader ? (decimal)value : value / 10m).ToString("0.0", CultureInfo.InvariantCulture) + " children",
        DemographicMetric.AnnualIncome => "$" + Number(value) + " per capita",
        DemographicMetric.GrossNationalProduct => Number(value) + " M$",
        _ => Number(value)
    };
}
