using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // Authored cleanroom regression content, not original-game observations.
    private static void AddNativeProductionMessages(JsonObject document)
    {
        foreach (var (id, template) in new[] {
            ("choose", "Choose production for {city}"),
            ("option", "{turns} turns · {stock} shields"),
            ("option-expired", "{turns} turns · {stock} shields · Expired wonder"),
            ("change", "Change {previous} to {name}? The {percent}% category penalty leaves {stock} shields."),
            ("change-production", "Change production"),
            ("purchase-disorder", "Units cannot be purchased while this city is in disorder."),
            ("purchase-insufficient", "Buying {name} costs {price} gold; treasury has {treasury}."),
            ("purchase", "Buy shields for {name} for {price} gold? Treasury: {treasury}. Production completes during the city turn."),
            ("buy", "Buy shields"),
            ("sell", "Sell {name} for {price} gold?"),
            ("sell-improvement", "Sell improvement"),
            ("cancel", "Cancel"),
            ("close", "Close"),
            ("abandon", "Abandon {city} to keep the new {unit}? Keeping the city removes the new unit without refunding its shields."),
            ("keep-city", "Keep city"),
            ("abandon-city", "Abandon city"),
            ("cargo-load", "Load {name}"),
            ("cargo-report-label", "Report: {name}"),
            ("cargo-menu", "Choose cargo in {city}."),
            ("cargo-confirm", "Load {name}?"),
            ("cargo-load-confirm", "Load cargo"),
            ("cargo-again", "Choose again"),
            ("cargo-food", "No commodity-city report is available for Food."),
            ("cargo-empty", "No known cities supply or demand {name}."),
            ("cargo-row", "{city} ({size}): {text}"),
            ("cargo-row-nationality", "{city} ({adjective}, {size}): {text}"),
            ("cargo-demand", "Demands {name}"),
            ("cargo-supply", "Supplies {name}"),
            ("cargo-back", "Back to cargo"),
            ("ship-structural", "Structural"),
            ("ship-propulsion", "Propulsion"),
            ("ship-fuel", "Fuel"),
            ("ship-habitation", "Habitation"),
            ("ship-life-support", "Life support"),
            ("ship-solar-energy", "Solar energy"),
            ("ship-count", "Current count: {number}"),
            ("ship-component", "Choose a spaceship component."),
            ("ship-module", "Choose a spaceship module."),
            ("ship-full", "{text}\n{name} is already full. Choose another part.") })
        {
            var parameters = new JsonObject(); var body = new JsonArray(); int cursor = 0;
            foreach (Match match in Regex.Matches(template, "\\{([a-z0-9]+)\\}"))
            {
                if (cursor < match.Index) body.Add((JsonNode)new JsonObject { ["text"] = template[cursor..match.Index] });
                string name = match.Groups[1].Value; parameters[name] = "text"; body.Add((JsonNode)new JsonObject { ["parameter"] = name });
                cursor = match.Index + match.Length;
            }
            if (cursor < template.Length) body.Add((JsonNode)new JsonObject { ["text"] = template[cursor..] });
            document["messages"]!.AsArray().Add((JsonNode)new JsonObject
            { ["id"] = "production." + id, ["parameters"] = parameters, ["body"] = body, ["choices"] = new JsonArray() });
        }
    }
    private static void AuthorProductionMessages(JsonObject document)
    {
        foreach (var message in document["messages"]!.AsArray().Where(m => ((string?)m!["id"])!.StartsWith("production.", StringComparison.Ordinal)))
        {
            var body = new JsonArray(new JsonObject { ["text"] = (string?)message!["id"] + " café %STRING0 ^" });
            foreach (string parameter in message!["parameters"]!.AsObject().Select(p => p.Key))
            { body.Add((JsonNode)new JsonObject { ["text"] = " | " + parameter + "=" }); body.Add((JsonNode)new JsonObject { ["parameter"] = parameter }); }
            message["body"] = body;
        }
    }




    private static ResolvedPack ProductionTextPack(Action<JsonObject>? edit = null, string locale = "en")
    {
        var document = NativeThroneDocument(); AuthorProductionMessages(document); edit?.Invoke(document);
        return NativeThronePack(document, locale);
    }
    private static void NativeProductionTextCatalog()
    {
        foreach (string locale in new[] { "en", "fr" })
        {
            var reader = new NativeProductionText(ProductionTextPack(locale: locale));
            var values = new ProductionTextValues(Adjective: "Coastal", City: "Town ^", Name: "Guard %STRING1", Number: "-23",
                Percent: "50", Previous: "Temple", Price: "105", Size: "8", Stock: "20", Text: "Cargo", Treasury: "1000", Turns: "6", Unit: "Settler");
            foreach (var kind in Enum.GetValues<ProductionTextKind>())
            {
                string text = reader.Read(kind, values); Equal(true, text.StartsWith("production.", StringComparison.Ordinal));
                Equal(true, text.Contains("café %STRING0 ^", StringComparison.Ordinal));
            }
            Equal("production.purchase café %STRING0 ^ | name=Guard %STRING1 | price=105 | treasury=1000", reader.Read(ProductionTextKind.Purchase, values));
        }
        void Reject(Action<JsonObject, JsonObject> edit)
        {
            var pack = ProductionTextPack(d => edit(d, d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "production.purchase")!.AsObject()));
            ContentError("invalid-content", () => new NativeProductionText(pack).Read(ProductionTextKind.Purchase, new(Name: "Guard", Price: "105", Treasury: "1000")));
        }
        Reject((d, m) => d["messages"]!.AsArray().Remove(m)); Reject((d, m) => d["messages"]!.AsArray().Add(m.DeepClone()));
        Reject((_, m) => m["parameters"]!["invented"] = "text"); Reject((_, m) => m["parameters"]!["price"] = "integer");
        Reject((_, m) => m["choices"] = new JsonArray(new JsonObject { ["id"] = "buy" })); Reject((_, m) => m["body"] = new JsonArray());
        Reject((_, m) => m["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', NativeProductionText.MaximumCharacters + 1) }));
        Throws<InvalidDataException>(() => new NativeProductionText(ProductionTextPack()).Read(ProductionTextKind.Purchase, new()));
        ContentError("invalid-content", () => new NativeProductionText(ProductionTextPack()).Read(ProductionTextKind.CargoRow, new(City: new string('x', 40000), Size: "8", Text: new string('y', 40000))));
    }

    // C06/P06: selected native text preserves captured quotes, reply ownership and transaction timing.
    private static void NativeProductionTextTransactions()
    {
        var reader = new NativeProductionText(ProductionTextPack());
        foreach (bool accept in new[] { false, true })
        {
            using var f = new PlaySessionFixture([], productionText: reader.Read); BeginOrders(f); ProductionRules(f); ExistingUnitProduction(f, 40);
            f.World.Globals.Difficulty = Difficulty.Prince; f.World.Entities.Cities.Storage[0].Flags.Autobuild = true;
            var step = f.Run(CityRequest(f, SinglePlayerSession.ChooseProduction)); var prompt = step.Interaction!;
            Equal(true, prompt.Spec.Prompt.StartsWith("production.choose café", StringComparison.Ordinal));
            Equal(true, prompt.Spec.Options!.All(o => o.Detail!.StartsWith("production.option", StringComparison.Ordinal)));
            Equal(false, f.Other.Reply(prompt.Id, -BuildingIds.Temple).Accepted);
            step = ReplyOrder(f, step, -BuildingIds.Temple);
            Equal(true, step.Interaction!.Spec.Prompt.Contains("percent=50 | stock=20", StringComparison.Ordinal));
            Equal(false, f.World.Entities.Cities.Storage[0].Flags.Autobuild);
            step = ReplyOrder(f, step, accept ? 1 : 0); Equal(accept ? CommandStatus.Completed : CommandStatus.Cancelled, step.Status);
            Equal((short)(accept ? 20 : 40), f.World.Entities.Cities.Storage[0].ShieldBox);
            Equal((sbyte)(accept ? -BuildingIds.Temple : 4), f.World.Entities.Cities.Storage[0].Production); f.Done();
        }
        foreach (bool accept in new[] { false, true })
        {
            using var f = new PlaySessionFixture([], productionText: reader.Read); BeginOrders(f); ProductionRules(f); ExistingUnitProduction(f, 10);
            int units = f.World.Entities.Units.End; var step = f.Run(CityRequest(f, SinglePlayerSession.Buy)); var prompt = step.Interaction!;
            Equal(true, prompt.Spec.Prompt.Contains("price=105 | treasury=1000", StringComparison.Ordinal));
            Equal("production.buy café %STRING0 ^", prompt.Spec.Options!.Single(o => o.Value == 1).Label);
            Equal(false, f.Other.Reply(prompt.Id, 1).Accepted); f.World.Civilizations[1].Gold = 5;
            step = ReplyOrder(f, step, accept ? 1 : 0); Equal(accept ? -100 : 5, f.World.Civilizations[1].Gold);
            Equal((short)(accept ? 40 : 10), f.World.Entities.Cities.Storage[0].ShieldBox); Equal(units, f.World.Entities.Units.End);
            Equal(accept ? 1 : 0, step.Committed.Count(e => e.Name == "city.production_bought")); Equal(false, f.Player.Reply(prompt.Id, 1).Accepted); f.Done();
        }
        foreach (bool accept in new[] { false, true })
        {
            using var f = new PlaySessionFixture([], productionText: reader.Read); BeginOrders(f); ProductionRules(f);
            BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.Temple, true);
            var step = f.Run(CityRequest(f, SinglePlayerSession.Sell, 0, new NamedValue("improvement", new CommandValue.Integer(BuildingIds.Temple))));
            Equal(true, step.Interaction!.Spec.Prompt.Contains("production.sell café %STRING0 ^ | name=Selected Facility | price=20", StringComparison.Ordinal));
            step = ReplyOrder(f, step, accept ? 1 : 0); Equal(accept ? 1020 : 1000, f.World.Civilizations[1].Gold);
            Equal(!accept, BuildingQueries.HasBuilding(f.World, new(0), BuildingIds.Temple)); Equal(accept, f.World.Entities.Cities.Storage[0].Flags.ImprovementSold); f.Done();
        }
    }
    private static void NativeProductionTextFailures()
    {
        // Denied quotes need only the offered Close label, not an unoffered Buy label.
        var sparse = new NativeProductionText(ProductionTextPack(d => d["messages"]!.AsArray().Remove(d["messages"]!.AsArray().Single(m => (string?)m!["id"] == "production.buy"))));
        foreach (bool disorder in new[] { false, true })
        {
            using var f = new PlaySessionFixture([], productionText: sparse.Read); BeginOrders(f); ProductionRules(f); ExistingUnitProduction(f, 10);
            f.World.Civilizations[1].Gold = 1; f.World.Entities.Cities.Storage[0].Flags.Disorder = disorder;
            var step = f.Run(CityRequest(f, SinglePlayerSession.Buy));
            Equal(true, step.Interaction!.Spec.Prompt.StartsWith(disorder ? "production.purchase-disorder" : "production.purchase-insufficient", StringComparison.Ordinal));
            Sequence(new[] { 0 }, step.Interaction.Spec.Choices); Equal("production.close café %STRING0 ^", step.Interaction.Spec.Options!.Single().Label);
            step = ReplyOrder(f, step, 0); Equal(1, f.World.Civilizations[1].Gold); Equal((short)10, f.World.Entities.Cities.Storage[0].ShieldBox); f.Done();
        }
        using (var f = new PlaySessionFixture([], productionText: sparse.Read))
        {
            BeginOrders(f); ProductionRules(f); ExistingUnitProduction(f, 10);
            var step = f.Run(CityRequest(f, SinglePlayerSession.Buy)); Equal(CommandStatus.Failed, step.Status);
            Equal(1000, f.World.Civilizations[1].Gold); Equal((short)10, f.World.Entities.Cities.Storage[0].ShieldBox); f.Done();
        }
    }

    public static void WithNativeProductionTextOwner(Action<SinglePlayerGame, SessionRuntime, CityTarget> run) => WithNativeCityContentOwner((game, runtime) =>
    {
        Equal(CommandStatus.Completed, FoundNativeCity(game).Status);
        var record = game.Player.OwnCities().Records.Single(); var city = new CityTarget(record.Slot, record.Token);
        int actor = game.Player.Identity.Observer.Value; var rules = runtime.Process.Rules.Definitions;
        for (int i = 0; i < RuleLimits.UnitTypes; ++i) rules.Units[i] = rules.Units[i] with { Prerequisite = AdvanceReference.Never };
        for (int i = 1; i < rules.Improvements.Length; ++i) rules.Improvements[i] = rules.Improvements[i] with { Prerequisite = AdvanceReference.Never };
        rules.Units[4] = rules.Units[4] with { Identity = new("guard", "Native Guard"), Prerequisite = AdvanceReference.None, CostRows = 4, Attack = 1, Defense = 2, Firepower = 1 };
        rules.Improvements[BuildingIds.Temple] = rules.Improvements[BuildingIds.Temple] with { Identity = new("temple", "Native Temple"), Prerequisite = AdvanceReference.None, CostRows = 2 };
        rules.Cosmic = rules.Cosmic with { ShieldBoxRows = 10, ProductionSwitchLossPercent = 50 };
        ref var value = ref runtime.World.Entities.Cities.At(city.Slot); value.Production = 4; value.ShieldBox = 10; value.Flags.Disorder = false; value.Flags.ImprovementSold = false;
        runtime.World.Civilizations[actor].Gold = 1000; runtime.World.Globals.Difficulty = Difficulty.Prince;
        foreach (ref byte count in runtime.World.Civilizations[actor].UnitsInProduction) count = 0;
        runtime.World.Civilizations[actor].UnitsInProduction[4] = 1;
        run(game, runtime, city);
    }, AuthorProductionMessages);

    private static void NativeProductionTextOwner() => WithNativeProductionTextOwner((game, runtime, city) =>
    {
        using var recording = BeginFixtureNativeReplay(game); var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        CommandUpdate Buy(SinglePlayerGame owner)
        {
            var step = DriveOwnedGame(owner, owner.Player, new(SinglePlayerSession.Buy, new([new("city", new CommandValue.City(city))])), true);
            Equal(true, step.Interaction!.Spec.Prompt.StartsWith("production.purchase café", StringComparison.Ordinal));
            Equal(false, owner.CanCaptureNativeScenarioOwner); return ReplyOwnedOutcome(owner, step, 1);
        }
        var completed = Buy(game); Equal(CommandStatus.Completed, completed.Status);
        Equal(895, runtime.World.Civilizations[game.Player.Identity.Observer.Value].Gold); Equal((short)40, runtime.World.Entities.Cities.At(city.Slot).ShieldBox);
        WithRestoredNativeOwnerState(saved, (restored, state) => { Equal(completed.Result, Buy(restored.Game).Result); SameNativeReplayWorld(runtime, state); });
        WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (_, state) => SameNativeReplayWorld(runtime, state));
        WithReplayedNativeScenario(recording.Capture(), (_, state) => SameNativeReplayWorld(runtime, state));
    });

    private static void NativeProductionTextChildren()
    {
        var reader = new NativeProductionText(ProductionTextPack());
        {
            var f = new CityProductionFixture(); PrepareSettler(f.Units);
            var context = OutcomeContext(f.Units.Data) with { ProductionText = reader.Read };
            using var op = new CityProductionOperation(f.Production.Begin(new(0), "production", f.Units.Lifecycle.Elimination,
                new IncidentFixture(f.Units.Lifecycle.Random, f.Units.Data).Incidents), c => new((ulong)c));
            var prompt = op.Resume(context, new()).Interaction!;
            Equal(true, prompt.Prompt.StartsWith("production.abandon café", StringComparison.Ordinal));
            Equal("production.keep-city café %STRING0 ^", prompt.Options![0].Label);
            Equal(CommandStatus.Completed, op.Resume(context, new(OperationInputKind.Timeout)).Status);
            Equal(UnitProductionOutcome.SettlerCancelled, op.Result!.Unit!.Outcome); Equal((short)7, f.City.ShieldBox);
        }
        {
            var life = new EliminationFixture(); var f = new CityProductionFixture(units: new(life, retainedCargo: true)); CargoNames(life.Data);
            f.Rules.Units[4] = f.Rules.Units[4] with { Role = RuleRole.Trade }; f.City.ShieldBox = 29;
            f.City.Supplies[0] = 3; f.City.Supplies[1] = -4; f.City.Supplies[2] = 5;
            var context = OutcomeContext(life.Data) with { ProductionText = reader.Read };
            using var op = new CityProductionOperation(f.Production.Begin(new(0), "production", life.Elimination, new IncidentFixture(life.Random, life.Data).Incidents), c => new((ulong)c));
            var prompt = op.Resume(context, new()).Interaction!;
            Equal(true, prompt.Prompt.StartsWith("production.cargo-menu café", StringComparison.Ordinal));
            Equal(true, prompt.Options!.All(o => o.Label.StartsWith("production.cargo-", StringComparison.Ordinal)));
            Equal((short)13, f.City.ShieldBox); Equal(1, f.World.Entities.Units.End);
            prompt = op.Resume(context, new(OperationInputKind.Choice, 7)).Interaction!;
            Equal("production.cargo-food café %STRING0 ^", prompt.Prompt);
            op.Resume(context, new(OperationInputKind.Choice, 0));
            prompt = op.Resume(context, new(OperationInputKind.Choice, 4)).Interaction!;
            Equal(true, prompt.Prompt.Contains("production.cargo-row", StringComparison.Ordinal));
            op.Resume(context, new(OperationInputKind.Choice, 0));
            prompt = op.Resume(context, new(OperationInputKind.Choice, 2)).Interaction!;
            Equal("production.cargo-confirm café %STRING0 ^ | name=Cargo 5", prompt.Prompt);
            Equal(CommandStatus.Completed, op.Resume(context, new(OperationInputKind.Choice, 0)).Status);
            Equal((byte)5, life.Data.Unit(0).Counter); Equal((sbyte)-5, f.City.Supplies[2]); Equal((short)0, f.City.ShieldBox);
            Equal(1, f.World.Entities.Units.End); life.Random.RequireChoicesConsumed();
        }
        {
            var f = new CityProductionFixture(); f.World.Civilizations[1].SpaceshipParts[1] = 8; f.World.Civilizations[1].SpaceshipParts[2] = 7;
            using var op = new CityProductionOperation(BeginRetainedShipProduction(f), c => new((ulong)c));
            var context = OutcomeContext(f.Units.Data) with { ProductionText = reader.Read };
            var prompt = op.Resume(context, new()).Interaction!;
            Equal("production.ship-component café %STRING0 ^", prompt.Prompt); Equal(false, prompt.Cancellable);
            Equal("production.ship-propulsion café %STRING0 ^", prompt.Options![0].Label);
            Equal("production.ship-count café %STRING0 ^ | number=8", prompt.Options[0].Detail);
            prompt = op.Resume(context, new(OperationInputKind.Choice, 0)).Interaction!;
            Equal(true, prompt.Prompt.StartsWith("production.ship-full café", StringComparison.Ordinal));
            Equal(CommandStatus.Completed, op.Resume(context, new(OperationInputKind.Choice, 1)).Status);
            Equal((short)8, f.World.Civilizations[1].SpaceshipParts[2]); Equal((short)0, f.City.ShieldBox); Equal(1, f.Notices.Count);
        }
    }

    private static void NativeProductionTextReportBound()
    {
        var reader = new NativeProductionText(ProductionTextPack(d =>
        {
            foreach (string id in new[] { "production.cargo-row", "production.cargo-row-nationality" })
                d["messages"]!.AsArray().Single(m => (string?)m!["id"] == id)!["body"] = new JsonArray(new JsonObject { ["text"] = new string('x', 40000) });
        }));
        var life = new EliminationFixture(); var f = new CityProductionFixture(units: new(life, retainedCargo: true)); CargoNames(life.Data);
        f.Rules.Units[4] = f.Rules.Units[4] with { Role = RuleRole.Trade }; f.City.ShieldBox = 29; f.City.Supplies[0] = 3;
        life.Data.AddCity(1, 1, new(12, 8)); f.World.Entities.Cities.Storage[1].Supplies[0] = 3;
        var context = OutcomeContext(life.Data) with { ProductionText = reader.Read };
        using var op = new CityProductionOperation(f.Production.Begin(new(0), "production", life.Elimination, new IncidentFixture(life.Random, life.Data).Incidents), c => new((ulong)c));
        Equal(CommandStatus.AwaitingInteraction, op.Resume(context, new()).Status);
        Throws<InvalidDataException>(() => op.Resume(context, new(OperationInputKind.Choice, 4)));
        Equal(1, f.World.Entities.Units.End); Equal((short)13, f.City.ShieldBox); Equal((byte)0, life.Data.Unit(0).Counter);
        Throws<InvalidOperationException>(() => op.Resume(context, new(OperationInputKind.Choice, 0)));
    }
}
