using System.Text.Json.Nodes;
using OpenCiv2.Contracts;

namespace OpenCiv2.Automation;

public sealed partial class ScriptTask
{
    private static JsonNode? CityReport(IPlayerClient client, ReplyBuilder w, string[] fields)
    {
        var page = ReadPage(fields, 3);
        var target = ReadCity(fields);
        string section = fields[2];
        if (section is not ("summary" or "tiles" or "specialists" or "facilities" or "units" or "supported" or "routes" or "supplies" or "demands"))
        { throw new ArgumentException("invalid_city_section"); }
        var prepared = client.ObserveCity(target);
        if (prepared is null)
        { return w.Nil(); }
        if (Stale(w, prepared.Observation, page) is { } stale)
        { return stale; }
        var city = prepared.City;
        JsonObject Rows<T>(IReadOnlyList<T> rows, Func<T, JsonNode?> write) => Page(w, prepared.Observation, page, rows, write);
        JsonNode Commodity(int id) => w.Object(("id", w.Integer(id)),
            ("name", id >= 0 && id < city.CommodityNames.Count ? w.Text(city.CommodityNames[id]) : w.Nil()));
        JsonObject result = section switch
        {
            "summary" => (JsonObject)w.Object(("stale", w.Boolean(false)), ("observation", Stamp(w, prepared.Observation)),
                ("name", w.Text(city.Name)), ("owner", w.Integer(city.Owner.Value)), ("position", Point(w, city.Position)),
                ("size", w.Integer(city.Size)), ("food_stock", w.Integer(city.FoodStock)), ("disorder", w.Boolean(city.Disorder)),
                ("celebrating", w.Boolean(city.Celebrating)), ("improvement_sold", w.Boolean(city.ImprovementSold)),
                ("rates", Rates(w, city.Rates)),
                ("citizens", w.Object(("happy", w.Integer(city.Citizens.Happy)), ("unhappy", w.Integer(city.Citizens.Unhappy)),
                    ("excess_unhappy", w.Integer(city.Citizens.ExcessUnhappy)), ("specialists", w.Integer(city.Citizens.Specialists.Count)))),
                ("resources", w.Object(("food", w.Integer(city.Resources.Food)), ("food_required", w.Integer(city.Resources.FoodRequired)),
                    ("food_capacity", w.Integer(city.Resources.FoodCapacity)), ("food_in", w.Integer(city.Resources.FoodIn)), ("food_out", w.Integer(city.Resources.FoodOut)),
                    ("shields", w.Integer(city.Resources.Shields)), ("shield_support", w.Integer(city.Resources.ShieldSupport)), ("shield_waste", w.Integer(city.Resources.ShieldWaste)),
                    ("trade", w.Integer(city.Resources.Trade)), ("corruption", w.Integer(city.Resources.Corruption)), ("luxury", w.Integer(city.Resources.Luxury)),
                    ("science", w.Integer(city.Resources.Science)), ("tax", w.Integer(city.Resources.Tax)), ("pollution", w.Integer(city.Resources.Pollution)))),
                ("production", w.Object(("item", w.Integer(city.Production.Item)), ("name", w.Text(city.Production.Name)), ("stock", w.Integer(city.Production.Stock)),
                    ("cost", w.Integer(city.Production.Cost)), ("turns", w.Integer(city.Production.Turns)), ("automated", w.Boolean(city.Production.Automated)),
                    ("units_only", w.Boolean(city.Production.UnitsOnly)), ("improvements_only", w.Boolean(city.Production.ImprovementsOnly))))),
            "tiles" => Rows(city.Tiles, tile => w.Object(("index", w.Integer(tile.Index)), ("position", Point(w, tile.Position)),
                ("worked", w.Boolean(tile.Worked)), ("available", w.Boolean(tile.Available)), ("food", Optional(w, tile.Food)),
                ("shields", Optional(w, tile.Shields)), ("trade", Optional(w, tile.Trade)))),
            "specialists" => Rows(city.Citizens.Specialists, w.Integer),
            "facilities" => Rows(city.Facilities, item => w.Object(("item", w.Integer(item.Item)), ("name", w.Text(item.Name)),
                ("upkeep", w.Integer(item.Upkeep)), ("expired", w.Boolean(item.Expired)))),
            "units" => Rows(city.PresentUnits, unit => w.Object(("target", unit.Target is { } id ? Unit(w, id) : w.Nil()),
                ("type", w.Integer(unit.Type.Value)), ("owner", w.Integer(unit.Owner.Value)), ("name", w.Text(unit.Name)),
                ("owned", unit.Owned is { } own ? OwnUnitValue(w, own) : w.Nil()))),
            "supported" => Rows(city.SupportedUnits, unit => w.Object(("target", Unit(w, unit.Target)),
                ("type", w.Integer(unit.Type.Value)), ("owner", w.Integer(unit.Owner.Value)), ("name", w.Text(unit.Name)),
                ("position", Point(w, unit.Position)), ("owned", unit.Owned is { } own ? OwnUnitValue(w, own) : w.Nil()))),
            "routes" => Rows(city.Routes, route => w.Object(("partner", route.Partner is { } id ? City(w, id) : w.Nil()),
                ("partner_name", w.Text(route.PartnerName)), ("commodity", Commodity(route.Commodity)), ("trade", w.Integer(route.Trade)))),
            "supplies" => Rows(city.Supplies, Commodity),
            _ => Rows(city.Demands, Commodity)
        };
        w.Field(result, "city", City(w, city.City));
        w.Field(result, "section", w.Text(section));
        return result;
    }

    private static JsonNode Heading(ReplyBuilder w, AdvisorHeading heading) => w.Object(
        ("actor", w.Integer(heading.Actor.Value)), ("civilization", w.Text(heading.Civilization)),
        ("ruler_title", w.Text(heading.RulerTitle)), ("ruler", w.Text(heading.Ruler)),
        ("government", w.Text(heading.Government)), ("year", w.Integer(heading.Year)));
    private static JsonNode Attitude(ReplyBuilder w, CityAttitudeRow city) => w.Object(
        ("city", City(w, city.City)), ("owner", w.Integer(city.Owner.Value)), ("name", w.Text(city.Name)),
        ("size", w.Integer(city.Size)), ("attitude", w.Text(city.Attitude.ToString())), ("happy", w.Integer(city.Happy)),
        ("ordinary", w.Integer(city.Ordinary)), ("unhappy", w.Integer(city.Unhappy)),
        ("specialists", w.Array(city.Specialists.Select(w.Integer))));
    private static JsonNode? Advisor(IPlayerClient client, ReplyBuilder w, string[] fields)
    {
        var page = ReadPage(fields, 2);
        ulong kindValue = Unsigned(fields[0]);
        if (kindValue > (ulong)AdvisorKind.Demographics)
        { throw new ArgumentException("invalid_advisor_kind"); }
        var kind = (AdvisorKind)kindValue;
        string section = fields[1];
        if (section != "rows" && !(kind == AdvisorKind.Trade && section == "buildings"))
        { throw new ArgumentException("invalid_advisor_section"); }
        var prepared = client.ObserveAdvisor(kind);
        if (prepared is null)
        { return w.Nil(); }
        if (Stale(w, prepared.Observation, page) is { } stale)
        { return stale; }
        var report = prepared.Report;
        JsonObject Rows<T>(IReadOnlyList<T> rows, Func<T, JsonNode?> write) => Page(w, prepared.Observation, page, rows, write);
        JsonObject result = report switch
        {
            CityStatusReport value => Rows(value.Cities, city => w.Object(("city", City(w, city.City)), ("name", w.Text(city.Name)),
                ("food", w.Integer(city.Food)), ("shields", w.Integer(city.Shields)), ("trade", w.Integer(city.Trade)),
                ("production", w.Integer(city.Production)), ("production_name", w.Text(city.ProductionName)),
                ("shield_stock", w.Integer(city.ShieldStock)), ("shield_cost", w.Integer(city.ShieldCost)))),
            CityAttitudesReport value => Rows(value.Cities, city => Attitude(w, city)),
            TopCitiesReport value => Rows(value.Cities, city => w.Object(("city", Attitude(w, city.City)), ("score", w.Integer(city.Score)),
                ("wonders", w.Array(city.Wonders.Select(w.Integer))))),
            MilitaryReport value => Rows(value.Units, unit => w.Object(("type", w.Integer(unit.Type)), ("name", w.Text(unit.Name)),
                ("attack", w.Integer(unit.Attack)), ("defense", w.Integer(unit.Defense)), ("movement", w.Integer(unit.Movement)),
                ("hit_points", w.Integer(unit.HitPoints)), ("firepower", w.Integer(unit.Firepower)), ("capacity", w.Integer(unit.Capacity)),
                ("owned", w.Integer(unit.Owned)), ("in_production", w.Integer(unit.InProduction)),
                ("abilities", w.Array(unit.Abilities.Select(ability => w.Text(ability.ToString())))))),
            MilitaryLossReport value => Rows(value.Units, unit => w.Object(("type", w.Integer(unit.Type)), ("name", w.Text(unit.Name)),
                ("losses", w.Array(unit.Losses.Select(loss => w.Object(("civilization", w.Integer(loss.Civilization.Value)),
                    ("name", w.Text(loss.Name)), ("count", w.Integer(loss.Count)))))))),
            TradeAdvisorReport value when section == "buildings" => Rows(value.Buildings, building => w.Object(("building", w.Integer(building.Building)),
                ("name", w.Text(building.Name)), ("count", w.Integer(building.Count)), ("upkeep", w.Integer(building.Upkeep)))),
            TradeAdvisorReport value => Rows(value.Cities, city => w.Object(("city", City(w, city.City)), ("name", w.Text(city.Name)),
                ("disorder", w.Boolean(city.Disorder)), ("tax", Optional(w, city.Tax)), ("science", Optional(w, city.Science)))),
            ScienceAdvisorReport value => Rows(value.Advances, advance => w.Object(("advance", w.Integer(advance.Advance)),
                ("name", w.Text(advance.Name)), ("category", w.Integer(advance.Category)), ("epoch", w.Integer(advance.Epoch)),
                ("first_discoverer", w.Boolean(advance.FirstDiscoverer)))),
            WondersReport value => Rows(value.Wonders, wonder => w.Object(("wonder", w.Integer(wonder.Wonder)), ("era", w.Integer(wonder.Era)),
                ("name", w.Text(wonder.Name)), ("destroyed", w.Boolean(wonder.Destroyed)), ("location_slot", Optional(w, wonder.Location?.Value)),
                ("city_name", Optional(w, wonder.CityName)), ("owner", w.Integer(wonder.Owner.Value)), ("owner_adjective", w.Text(wonder.OwnerAdjective)))),
            DemographicsReport value => Rows(value.Rows, row => w.Object(("metric", w.Text(row.Metric.ToString())), ("value", w.Integer(row.Value)),
                ("rank", w.Integer(row.Rank)), ("leader", row.Leader is not { } leader ? w.Nil() : w.Object(
                    ("civilization", w.Integer(leader.Civilization.Value)), ("name", w.Text(leader.Name)), ("value", w.Integer(leader.Value)))))),
            _ => throw new InvalidOperationException("unsupported_advisor_report")
        };
        w.Field(result, "kind", w.Integer((int)report.Kind));
        w.Field(result, "section", w.Text(section));
        w.Field(result, "heading", Heading(w, report.Heading));
        if (report is TradeAdvisorReport trade)
        {
            w.Field(result, "totals", w.Object(("tax", w.Integer(trade.Tax)), ("science", w.Integer(trade.Science)),
                ("upkeep", w.Integer(trade.Upkeep)), ("research_turns", w.Integer(trade.ResearchTurns))));
        }
        if (report is ScienceAdvisorReport science)
        {
            w.Field(result, "research", w.Object(("advance", Optional(w, science.Research)), ("name", Optional(w, science.ResearchName)),
                ("cost", w.Integer(science.Cost)), ("progress", w.Integer(science.Progress)), ("science", w.Integer(science.Science)),
                ("turns", Optional(w, science.ResearchTurns))));
        }
        return result;
    }
}
