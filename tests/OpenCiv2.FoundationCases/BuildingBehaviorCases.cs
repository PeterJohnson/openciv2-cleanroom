using System.Text.Json.Nodes;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static JsonNode BuildingBehaviorRow(JsonNode document, string identity) =>
        document["buildings"]!.AsArray().Single(row => row!["building"]!.GetValue<string>() == identity)!;
    private static void BindBuildingBehavior(RuleTables rules, JsonNode document) =>
        rules.Behaviors = RuleBehaviorContent.Bind(RuleBehaviorContent.Parse(BehaviorBytes(document)), rules.Snapshot());

    // M4a-02/C06: the no-JSON Core defaults and the selected content binder produce identical data.
    private static void BuildingBehaviorClassicDefaults()
    {
        var definitions = new RuleDefinitions();
        Equal(RuleBehaviorContent.Bind(RuleBehaviorContent.Builtin, definitions), ClassicRuleBehaviors.Value);
        Equal(ClassicRuleBehaviors.Value, new RuleTables().Behaviors);
    }

    // C06 preserves mandatory own prerequisites/presence, no-city return, nonrecursive
    // dependency facts and the plant/spaceship distinction while replacing selected policy.
    private static void BuildingBehaviorLiveRequirements()
    {
        var f = new AvailabilityFixture(); var d = f.Data; var document = BehaviorDocument();
        BuildingBehaviorRow(document, "building.harbor")["location"] = new JsonObject { ["hasBuilding"] = "building.palace" };
        BuildingBehaviorRow(document, "building.bank")["dependencies"] = new JsonObject
        {
            ["all"] = new JsonArray(
            new JsonObject { ["hasBuilding"] = "building.temple" },
            new JsonObject { ["knowsBuildingPrerequisite"] = "building.temple" })
        };
        BuildingBehaviorRow(document, "building.power-plant")["plant"] = true;
        BuildingBehaviorRow(document, "building.temple")["location"] = false;
        BindBuildingBehavior(d.Rules, document);
        Equal(true, BuildingAvailability.Improvement(d.World, d.Rules, 1, null, BuildingIds.Harbor));
        Equal(false, f.Can(BuildingIds.Harbor)); f.Has(BuildingIds.Palace); Equal(true, f.Can(BuildingIds.Harbor));
        f.Has(BuildingIds.Palace, BuildingIds.Harbor); Equal(false, f.Can(BuildingIds.Harbor));
        d.Rules.Improvements[BuildingIds.Harbor] = d.Rules.Improvements[BuildingIds.Harbor] with { Prerequisite = AdvanceReference.Never };
        Equal(false, BuildingAvailability.Improvement(d.World, d.Rules, 1, null, BuildingIds.Harbor));
        f.Has(BuildingIds.Marketplace); Equal(false, f.Can(BuildingIds.Bank));
        f.Has(BuildingIds.Temple); Equal(false, f.Can(BuildingIds.Temple)); Equal(true, f.Can(BuildingIds.Bank)); // No recursive eligibility.
        d.Rules.Improvements[BuildingIds.Temple] = d.Rules.Improvements[BuildingIds.Temple] with { Prerequisite = (AdvanceReference)AdvanceIds.Radio };
        Equal(false, f.Can(BuildingIds.Bank));
        d.World.Civilizations[1].Advances = default(AdvanceSet).With(AdvanceIds.Radio);
        for (int i = 0; i < 4; ++i) Equal(true, f.Can(BuildingIds.Bank));
        d.World.Civilizations[1].Advances = default; Equal(false, f.Can(BuildingIds.Bank));
        f.Has(BuildingIds.HydroPlant); Equal(true, f.Can(BuildingIds.PowerPlant));
        Equal(false, f.Can(BuildingIds.NuclearPlant)); // Unchanged selected policy still applies.
        Equal(false, f.Can(BuildingIds.Structural)); // Raw Apollo/year/launch branch remains mandatory.
    }

    // The real production projection, command lane, AI advice and transfer repair all
    // share eligibility. Repeated queries consume neither RNG nor mutable city workspace.
    private static void BuildingBehaviorProductionCallers()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); ProductionRules(f, BuildingIds.Barracks); ExistingUnitProduction(f, 10);
        var document = BehaviorDocument();
        BuildingBehaviorRow(document, "building.barracks")["dependencies"] = new JsonObject { ["knowsAdvance"] = "advance.radio" };
        BindBuildingBehavior(f.F.Data.Rules, document);
        var own = f.Player.OwnCities().Records.First(); var target = new CityTarget(own.Slot, own.Token);
        var before = SinglePlayerSnapshot.Capture(f.Player); var random = f.Runtime.GameplayRandom.Capture();
        for (int i = 0; i < 4; ++i) Equal(false, f.Player.ObserveProductionChoices(target)!.Options.Any(o => o.Id == -BuildingIds.Barracks));
        Equal(before, SinglePlayerSnapshot.Capture(f.Player)); Equal(random, f.Runtime.GameplayRandom.Capture());
        Equal("production_not_available", f.Run(SetProduction(f, -BuildingIds.Barracks)).Code);
        f.World.Civilizations[1].Advances = f.World.Civilizations[1].Advances.With(AdvanceIds.Radio);
        Equal(true, f.Player.ObserveProductionChoices(target)!.Options.Any(o => o.Id == -BuildingIds.Barracks));
        f.World.Civilizations[1].Advances = default;
        Equal("production_not_available", f.Run(SetProduction(f, -BuildingIds.Barracks)).Code);
        f.World.Entities.Cities.Storage[0].Production = -BuildingIds.Barracks;
        TransferredCityProduction.Repair(f.World, f.F.Data.Rules, target.Slot, 1);
        Equal(false, f.World.Entities.Cities.Storage[0].Production == -BuildingIds.Barracks);
        f.Done();

        var ai = new AiProductionFixture(); ai.Ai(); ai.Garrison(); ai.Building(BuildingIds.Library); ai.World.Calculation.Trade = 12;
        document = BehaviorDocument();
        BuildingBehaviorRow(document, "building.library")["dependencies"] = new JsonObject { ["knowsAdvance"] = "advance.radio" };
        BindBuildingBehavior(ai.Rules, document);
        var recommendation = new ProductionRecommendation(); ai.Choose(building: recommendation); Equal(999, recommendation.Value);
        ai.World.Civilizations[1].Advances = default(AdvanceSet).With(AdvanceIds.Radio);
        ai.Choose(building: recommendation); Equal(-BuildingIds.Library, recommendation.Value);
        ai.Random.RequireChoicesConsumed();
    }

    // Actual generated owner, city founding, human/AI round, selected-source save and replay.
    private static void BuildingBehaviorOwnerTurn()
    {
        var document = BehaviorDocument(); BuildingBehaviorRow(document, "building.barracks")["dependencies"] = false;
        var input = BehaviorBundle(document); input.Custom(); var bundle = input.Load();
        GeneratedOwnerFixture Fixture(GameplayBundle selected)
        {
            var f = new GeneratedOwnerFixture(4); f.Services = f.Services with { Bundle = selected };
            var rules = f.Entry.Input.Definitions; var improvements = rules.Improvements.ToArray();
            improvements[BuildingIds.Barracks] = improvements[BuildingIds.Barracks] with { Prerequisite = AdvanceReference.None };
            f.Entry.Input = f.Entry.Input with { Definitions = rules with { Improvements = new(improvements) } }; return f;
        }
        CityTarget Found(SinglePlayerGame game)
        {
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
            var unit = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
            Equal(CommandStatus.Completed, DriveOwnedGame(game, game.Player, new(SinglePlayerSession.Found,
                new([new("unit", new CommandValue.Unit(new(unit.Slot, unit.Token)))]))).Status);
            var city = game.Player.OwnCities().Records.Single(); return new(city.Slot, city.Token);
        }
        using var source = Fixture(bundle); using var owner = source.Start()!;
        var recorder = owner.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        var city = Found(owner);
        Equal(false, owner.Player.ObserveProductionChoices(city)!.Options.Any(o => o.Id == -BuildingIds.Barracks));
        Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.EndTurn).Status);
        Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status);
        Equal(false, owner.Player.ObserveProductionChoices(city)!.Options.Any(o => o.Id == -BuildingIds.Barracks));
        Equal(CoreSaveStatus.Success, owner.SaveContinuation("buildings.oc2save", source.Storage));
        using var replay = Fixture(bundle); using var replayed = replay.Start()!;
        SinglePlayerReplay.Run(RoundTripOwnerTape(recorder.Capture()), replayed, ReplayOwnerInitialization, _ => replay.Storage);
        BytesEqual(source.Files["buildings.oc2save"], replay.Files["buildings.oc2save"]);
        Equal(SinglePlayerSnapshot.Capture(owner.Player), SinglePlayerSnapshot.Capture(replayed.Player));
        Equal(source.Loaded!.GameplayRandom.Capture(), replay.Loaded!.GameplayRandom.Capture());
        using var classic = Fixture(GameplayContent.Builtin); using var defaultOwner = classic.Start()!;
        var defaultCity = Found(defaultOwner);
        Equal(true, defaultOwner.Player.ObserveProductionChoices(defaultCity)!.Options.Any(o => o.Id == -BuildingIds.Barracks));
    }
}
