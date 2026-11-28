using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Automation;

public sealed partial class ScriptTask
{
    private static JsonNode ScenarioStamp(ReplyBuilder w, ScenarioIdentity identity) => w.Object(
        ("runtime", w.Text(Decimal(identity.Runtime.Value))), ("session", w.Text(Decimal(identity.Session.Value))),
        ("controller", w.Text(Decimal(identity.Controller.Value))), ("scenario_id", w.Text(identity.ScenarioId)),
        ("script_sha256", w.Text(identity.ScriptSha256)), ("api_version", w.Integer((int)identity.ApiVersion)));

    private static JsonNode ScenarioPageValue<T>(ReplyBuilder w, ScenarioPage<T> page, Func<T, JsonNode> write) => w.Object(
        ("identity", ScenarioStamp(w, page.Identity)), ("revision", w.Text(Decimal(page.Revision))),
        ("stale", w.Boolean(page.Stale)), ("offset", w.Integer(page.Offset)), ("total", w.Integer(page.Total)),
        ("next", !page.Stale && page.Offset < page.Total && page.Items.Count < page.Total - page.Offset
            ? w.Integer(page.Offset + page.Items.Count) : w.Nil()), ("items", w.Array(page.Items.Select(write))));

    private JsonNode? DispatchScenario(string operation, string argument, ReplyBuilder w)
    {
        var source = scenario ?? throw new InvalidOperationException("scenario_profile_required");
        if (operation == "scenario_dialog")
        {
            if (attempts++ >= limits.Commands)
            { throw new InvalidOperationException("command_budget"); }
            string[] parts = argument.Split(':', 2);
            if (parts.Length != 2)
            { throw new ArgumentException("invalid_scenario_recipient"); }
            string recipient = Decimal(Unsigned(parts[0]));
            _ = PlayerDialog.Parse(parts[1]);
            var request = new CommandRequest("scenario.dialog", new([
                new("recipient", new CommandValue.Text(recipient)), new("spec", new CommandValue.Text(parts[1]))]));
            var admitted = source.Submit(request);
            commandAttempts.Add(new(request, admitted.Correlation, admitted.Status, admitted.Code));
            if (admitted.Status == CommandStatus.Rejected)
            { throw new InvalidOperationException("dialog_rejected:" + admitted.Code); }
            commands.Add(admitted.Correlation.Command);
            waitingDialog = admitted.Correlation.Command;
            return null;
        }
        return ScenarioObservation(source, operation, argument, w);
    }

    internal static JsonNode? ScenarioObservation(IScenarioClient source, string operation, string argument, ReplyBuilder w)
    {
        if (operation == "scenario_identity")
        {
            Empty(argument);
            var grant = source.Grant;
            return w.Object(("identity", ScenarioStamp(w, source.Identity)), ("read", w.Integer((int)grant.Read)),
                ("operations", w.Array(grant.Operations.Select(w.Text))),
                ("recipients", w.Array(grant.Recipients.Select(r => w.Object(
                    ("participant", w.Text(Decimal(r.Participant.Value))), ("civilization", w.Integer(r.Civilization.Value)))))));
        }
        var page = ReadPage(argument.Split(':'), 0);
        return operation switch
        {
            "scenario_units_page" => ScenarioPageValue(w, source.Units(page.Offset, page.Limit, page.Revision), unit => w.Object(
                ("target", Unit(w, unit.Target)), ("owner", w.Integer(unit.Owner.Value)), ("position", Point(w, unit.Position)),
                ("type", w.Integer(unit.Type.Value)), ("moves_used", w.Integer(unit.MovesUsed)), ("damage", w.Integer(unit.Damage)),
                ("orders", w.Integer((int)unit.Orders)), ("home_slot", Optional(w, unit.Home?.Value)))),
            "scenario_cities_page" => ScenarioPageValue(w, source.Cities(page.Offset, page.Limit, page.Revision), city => w.Object(
                ("target", City(w, city.Target)), ("owner", w.Integer(city.Owner.Value)), ("position", Point(w, city.Position)),
                ("name", w.Text(city.Name)), ("size", w.Integer(city.Size)), ("production", w.Integer(city.Production)),
                ("food_stock", w.Integer(city.FoodBox)), ("shield_stock", w.Integer(city.ShieldBox)))),
            "scenario_civilizations_page" => ScenarioPageValue(w, source.Civilizations(page.Offset, page.Limit, page.Revision), civ => w.Object(
                ("slot", w.Integer(civ.Slot.Value)), ("alive", w.Boolean(civ.Alive)), ("human", w.Boolean(civ.Human)),
                ("gold", w.Integer(civ.Gold)), ("government", w.Integer(civ.Government)), ("researching", w.Integer(civ.Researching)),
                ("research_progress", w.Integer(civ.ResearchProgress)), ("advances", w.Array(civ.Advances.Select(w.Integer))))),
            "scenario_variables_page" => ScenarioPageValue(w, source.Variables(page.Offset, page.Limit, page.Revision), variable => w.Object(
                ("id", w.Text(variable.Id)), ("value", WriteValue(w, variable.Value)))),
            "scenario_map_page" => Map(source.Map(page.Offset, page.Limit, page.Revision)),
            _ => throw new ArgumentException("unknown_host_operation")
        };

        JsonNode Map(ScenarioMap map) => w.Object(("width", w.Integer(map.Width)), ("height", w.Integer(map.Height)),
            ("flat", w.Boolean(map.Flat)), ("tiles", ScenarioPageValue(w, map.Tiles, tile => w.Object(
                ("position", Point(w, tile.Position)), ("terrain", w.Integer(tile.Terrain)),
                ("river", w.Boolean(tile.River)), ("features", w.Integer((int)tile.Features))))));
    }
}
