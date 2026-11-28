using System.Globalization;
using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Automation;

public sealed partial class ScriptTask
{
    private const int MaximumPage = 32;
    private readonly record struct PageRequest(int Offset, int Limit, ulong? Revision);
    private static PageRequest ReadPage(string[] fields, int start)
    {
        if (fields.Length != start + 3)
        { throw new ArgumentException("invalid_page"); }
        ulong offset = Unsigned(fields[start]), limit = Unsigned(fields[start + 1]);
        if (offset > int.MaxValue || limit is < 1 or > MaximumPage)
        { throw new ArgumentException("invalid_page"); }
        return new((int)offset, (int)limit, fields[start + 2].Length == 0 ? null : Unsigned(fields[start + 2]));
    }
    private static CityTarget ReadCity(string[] fields)
    {
        if (fields.Length < 2)
        { throw new ArgumentException("invalid_city_target"); }
        ulong slot = Unsigned(fields[0]), token = Unsigned(fields[1]);
        if (slot > ushort.MaxValue || token > uint.MaxValue)
        { throw new ArgumentException("invalid_city_target"); }
        return new(new((ushort)slot), new((uint)token));
    }
    private static JsonNode Stamp(ReplyBuilder w, LiveObservation observation, string? provenance = null) => w.Object(
        ("runtime", w.Text(Decimal(observation.Runtime.Value))), ("session", w.Text(Decimal(observation.Session.Value))),
        ("revision", w.Text(Decimal(observation.Revision))), ("observer", w.Integer(observation.Observer.Value)),
        ("provenance", w.Text(provenance ?? observation.Provenance.ToString())));
    private static JsonNode? Optional(ReplyBuilder w, int? value) => value is { } number ? w.Integer(number) : w.Nil();
    private static JsonNode? Optional(ReplyBuilder w, string? value) => value is { } text ? w.Text(text) : w.Nil();
    private static JsonNode Point(ReplyBuilder w, MapPoint point) => w.Object(("x", w.Integer(point.X)), ("y", w.Integer(point.Y)));
    private static JsonNode City(ReplyBuilder w, CityTarget city) => WriteValue(w, new CommandValue.City(city));
    private static JsonNode Unit(ReplyBuilder w, UnitTarget unit) => WriteValue(w, new CommandValue.Unit(unit));
    private static JsonNode? Stale(ReplyBuilder w, LiveObservation observation, PageRequest page, string? provenance = null) =>
        page.Revision is { } expected && expected != observation.Revision
            ? w.Object(("stale", w.Boolean(true)), ("observation", Stamp(w, observation, provenance))) : null;
    private static JsonObject Page<T>(ReplyBuilder w, LiveObservation observation, PageRequest page,
        IReadOnlyList<T> values, Func<T, JsonNode?> write, string? provenance = null)
    {
        if (Stale(w, observation, page, provenance) is JsonObject stale)
        { return stale; }
        int count = Math.Min(page.Limit, Math.Max(0, values.Count - page.Offset));
        return (JsonObject)w.Object(("stale", w.Boolean(false)), ("observation", Stamp(w, observation, provenance)),
            ("offset", w.Integer(page.Offset)), ("total", w.Integer(values.Count)),
            ("next", page.Offset < values.Count && count < values.Count - page.Offset ? w.Integer(page.Offset + count) : w.Nil()),
            ("items", w.Array(Enumerable.Range(page.Offset, count).Select(i => write(values[i])))));
    }
    private static JsonNode OwnUnitValue(ReplyBuilder w, OwnUnit unit, PlayerUnitStatus? status = null) => w.Object(
        ("target", Unit(w, new(unit.Slot, unit.Token))), ("position", Point(w, unit.Position)), ("type", w.Integer(unit.Type.Value)),
        ("moves_used", w.Integer(unit.MovesUsed)), ("damage", w.Integer(unit.Damage)), ("orders", w.Integer((int)unit.Orders)),
        ("home_slot", Optional(w, unit.Home?.Value)),
        ("status", status is null ? w.Nil() : w.Object(("name", w.Text(status.Name)), ("domain", w.Integer(status.Domain)),
            ("movement_allowance", w.Integer(status.MovementAllowance)), ("moves_left", w.Integer(status.MovesLeft)),
            ("maximum_hit_points", w.Integer(status.MaximumHitPoints)), ("hit_points", w.Integer(status.HitPoints)),
            ("veteran", w.Boolean(status.Veteran)))));
    private static JsonNode OwnCityValue(ReplyBuilder w, OwnCity city) => w.Object(
        ("target", City(w, new(city.Slot, city.Token))), ("position", Point(w, city.Position)), ("name", w.Text(city.Name)),
        ("size", w.Integer(city.Size)), ("production", w.Integer(city.Production)),
        ("food_stock", w.Integer(city.FoodBox)), ("shield_stock", w.Integer(city.ShieldBox)));
    private static JsonNode Rates(ReplyBuilder w, PlayRates rates) => w.Object(("tax", w.Integer(rates.Tax)),
        ("science", w.Integer(rates.Science)), ("luxury", w.Integer(rates.Luxury)), ("maximum", w.Integer(rates.Maximum)));

    internal static JsonNode? Observe(IPlayerClient client, string operation, string argument, ReplyBuilder w)
    {
        string[] fields = argument.Split(':');
        switch (operation)
        {
            case "units_page":
                var unitsPage = ReadPage(fields, 0);
                var units = client.OwnUnits();
                var play = client.ObserveSinglePlayer();
                if (play is not null && play.Observation != units.Observation)
                { throw new InvalidOperationException("observation_changed"); }
                return Page(w, units.Observation, unitsPage, units.Records, unit => OwnUnitValue(w, unit,
                    play?.Units.FirstOrDefault(value => value.Unit.Slot == unit.Slot && value.Unit.Token == unit.Token)));
            case "cities_page":
                var citiesPage = ReadPage(fields, 0);
                var cities = client.OwnCities();
                return Page(w, cities.Observation, citiesPage, cities.Records, city => OwnCityValue(w, city));
            case "status":
                Empty(argument);
                var status = client.ObserveSinglePlayer();
                return status is null ? w.Nil() : w.Object(("observation", Stamp(w, status.Observation)),
                    ("turn", w.Integer(status.Turn)), ("year", w.Integer(status.Year)),
                    ("game_active", w.Boolean(status.GameActive)), ("stopped", w.Boolean(status.Stopped)),
                    ("local_player", w.Boolean(status.LocalPlayer)), ("player_phase", w.Boolean(status.PlayerPhase)),
                    ("input_required", w.Boolean(status.InputRequired)), ("command_pending", w.Boolean(status.CommandPending)),
                    ("can_act", w.Boolean(status.CanAct)), ("can_advance", w.Boolean(status.CanAdvance)),
                    ("completed_rounds", w.Text(status.CompletedRounds.ToString(CultureInfo.InvariantCulture))),
                    ("civilization", w.Text(status.Civilization)), ("ruler_title", w.Text(status.RulerTitle)), ("ruler", w.Text(status.Ruler)),
                    ("gold", w.Integer(status.Gold)), ("government", w.Object(("id", w.Integer(status.Government.Id)), ("name", w.Text(status.Government.Name)))),
                    ("rates", Rates(w, status.Rates)), ("can_revolt", w.Boolean(status.CanRevolt)),
                    ("active_unit", status.ActiveUnit is { } active ? Unit(w, active) : w.Nil()),
                    ("research", w.Object(("advance", Optional(w, status.Research.Advance)), ("name", Optional(w, status.Research.Name)),
                        ("progress", w.Integer(status.Research.Progress)), ("cost", w.Integer(status.Research.Cost)),
                        ("future_technologies", w.Integer(status.Research.FutureTechnologies)))));
            case "advances_page":
                var advancesPage = ReadPage(fields, 0);
                var science = client.ObserveSinglePlayer();
                return science is null ? w.Nil() : Page(w, science.Observation, advancesPage, science.Research.Discovered,
                    option => w.Object(("id", w.Integer(option.Id)), ("name", w.Text(option.Name))));
            case "notices":
                if (fields.Length != 2)
                { throw new ArgumentException("invalid_notice_cursor"); }
                ulong after = Unsigned(fields[0]), limit = Unsigned(fields[1]);
                if (limit is < 1 or > MaximumPage)
                { throw new ArgumentException("invalid_page"); }
                var notices = client.ObserveNotices();
                if (notices is null)
                { return w.Nil(); }
                var items = notices.Items.Where(notice => notice.Sequence > after).Take((int)limit).ToArray();
                return w.Object(("observation", Stamp(w, notices.Observation)), ("omitted", w.Text(Decimal(notices.Omitted))),
                    ("oldest", notices.Items.Count == 0 ? w.Nil() : w.Text(Decimal(notices.Items[0].Sequence))),
                    ("next", w.Text(Decimal(items.Length == 0 ? after : items[^1].Sequence))),
                    ("items", w.Array(items.Select(notice => w.Object(("sequence", w.Text(Decimal(notice.Sequence))),
                        ("turn", w.Integer(notice.Turn)), ("text", w.Text(notice.Text)))))));
            case "map_page":
                return MapPage(client, w, fields);
            case "city_report":
                return CityReport(client, w, fields);
            case "advisor_report":
                return Advisor(client, w, fields);
            default:
                throw new ArgumentException("unknown_host_operation");
        }
    }
    private static JsonNode Fact<T>(ReplyBuilder w, MapFact<T> fact, Func<T, JsonNode?> write) where T : struct =>
        w.Object(("state", w.Text(fact.State.ToString())), ("value", fact.Value is { } value ? write(value) : w.Nil()));
    private static JsonNode Presence(ReplyBuilder w, MapFact<MapPresence> fact) => Fact(w, fact, value => w.Boolean(value == MapPresence.Present));
    private static JsonNode Ownership(ReplyBuilder w, MapFact<MapTileOwnership> fact) => Fact(w, fact, value => Optional(w, value.Owner?.Value));
    private static JsonNode? MapPage(IPlayerClient client, ReplyBuilder w, string[] fields)
    {
        var page = ReadPage(fields, 1);
        string layer = fields[0];
        if (layer is not ("tiles" or "units" or "cities"))
        { throw new ArgumentException("invalid_map_layer"); }
        var map = client.ObserveMap();
        if (map is null)
        { return w.Nil(); }
        var stamp = new LiveObservation(map.Identity.Runtime, map.Identity.Session, map.Revision, map.Identity.Observer);
        if (Stale(w, stamp, page, "ObserverFiltered") is { } stale)
        { return stale; }
        JsonObject Rows<T>(IReadOnlyList<T> values, Func<T, JsonNode?> write) => Page(w, stamp, page, values, write, "ObserverFiltered");
        int tileIndex = page.Offset;
        JsonObject result = layer switch
        {
            "tiles" => Rows(map.Tiles, tile =>
            {
                int index = tileIndex++;
                int row = index / (map.Width / 2), x = 2 * (index % (map.Width / 2)) + (row & 1);
                return w.Object(("position", Point(w, new(x, row))), ("terrain", Optional(w, tile.Terrain)),
                    ("improvements", w.Integer((int)tile.Improvements)), ("river", w.Boolean(tile.River)),
                    ("resource", w.Integer(tile.Resource)), ("grassland_shield", w.Boolean(tile.GrasslandShield)),
                    ("hut", Presence(w, tile.Hut)), ("ownership", Ownership(w, tile.Ownership)), ("airbase_occupant", Ownership(w, tile.AirbaseOccupant)));
            }),
            "units" => Rows(map.Units, value => w.Object(("position", Point(w, value.Position)),
                ("type", w.Integer(value.Type.Value)), ("owner", w.Integer(value.Owner.Value)),
                ("target", value.Target is { } target ? Unit(w, target) : w.Nil()),
                ("health", Fact(w, value.Details.Health, health => w.Object(("rule_hit_points", w.Integer(health.RuleHitPoints)),
                    ("damage", w.Integer(health.Damage)), ("undamaged_display", w.Boolean(health.UndamagedDisplay))))),
                ("orders", Fact(w, value.Details.Order, order => w.Integer((int)order))),
                ("waiting", Presence(w, value.Details.Waiting)), ("veteran", Presence(w, value.Details.Veteran)),
                ("automated", Presence(w, value.Details.Automated)), ("work", Fact(w, value.Details.Work, w.Integer)),
                ("stationary_aircraft", Presence(w, value.Details.StationaryAircraft)))),
            _ => Rows(map.Cities, value => w.Object(("position", Point(w, value.Position)),
                ("name", w.Text(value.Name)), ("size", w.Integer(value.Size)),
                ("target", value.Details?.Knowledge == CityKnowledge.Own ? City(w, new(value.Slot, value.Token)) : w.Nil()),
                ("details", value.Details is not { } details ? w.Nil() : w.Object(("owner", w.Integer(details.Owner.Value)),
                    ("knowledge", w.Text(details.Knowledge.ToString())), ("population", Fact(w, details.Population, w.Integer)),
                    ("garrison", Presence(w, details.Garrison)), ("disorder", Presence(w, details.Disorder)),
                    ("appearance", Fact(w, details.Appearance, appearance => w.Object(("style", w.Integer(appearance.Style)),
                        ("size_class", w.Integer(appearance.SizeClass)), ("walled", w.Boolean(appearance.Walled)))))))))
        };
        w.Field(result, "map", w.Object(("width", w.Integer(map.Width)), ("height", w.Integer(map.Height)), ("flat", w.Boolean(map.Flat))));
        return result;
    }
}
