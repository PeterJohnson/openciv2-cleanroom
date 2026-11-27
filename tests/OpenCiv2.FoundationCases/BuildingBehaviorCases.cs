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

    // Ordered C06 diagnostics use stored facts and current installed prerequisite names.
    private static void BuildingBehaviorRejections()
    {
        var f = new AvailabilityFixture(); var d = f.Data; var document = BehaviorDocument();
        d.Rules.Improvements[BuildingIds.Temple] = d.Rules.Improvements[BuildingIds.Temple] with
        { Identity = new("authored.shrine", "House of Light"), Prerequisite = (AdvanceReference)AdvanceIds.Radio };
        d.Rules.Advances[AdvanceIds.Radio] = d.Rules.Advances[AdvanceIds.Radio] with { Identity = new("authored.signal", "Radio Craft") };
        BuildingBehaviorRow(document, "building.bank")["dependencies"] = new JsonObject
        { ["all"] = new JsonArray(new JsonObject { ["hasBuilding"] = "authored.shrine" }, new JsonObject { ["knowsBuildingPrerequisite"] = "authored.shrine" }) };
        BindBuildingBehavior(d.Rules, document);
        RuleRejection? Check(int item, CitySlot? city) => BuildingAvailability.CheckImprovement(d.World, d.Rules, 1, city, item);
        Equal(null, Check(BuildingIds.Bank, null));
        var rejected = Check(BuildingIds.Bank, new(0))!;
        Equal("requires_building", rejected.Code); Equal("authored.shrine", rejected.RuleIdentity);
        Equal(new RuleReference(RuleReferenceKind.Building, BuildingIds.Temple), rejected.Reference!.Value);
        Equal("Requires House of Light in this city.", RuleRejectionPresentation.Describe(rejected, d.Rules));
        f.Has(BuildingIds.Temple); rejected = Check(BuildingIds.Bank, new(0))!;
        Equal("requires_building_advance", rejected.Code);
        Equal("Requires Radio Craft, the prerequisite for House of Light.", RuleRejectionPresentation.Describe(rejected, d.Rules));
        d.World.Civilizations[1].Advances = default(AdvanceSet).With(AdvanceIds.Radio);
        Equal(null, Check(BuildingIds.Bank, new(0)));
        d.Rules.Improvements[BuildingIds.Temple] = d.Rules.Improvements[BuildingIds.Temple] with { Prerequisite = AdvanceReference.Never };
        Equal("The prerequisite for House of Light is unavailable.", RuleRejectionPresentation.Describe(Check(BuildingIds.Bank, new(0))!, d.Rules));
        f.Has(BuildingIds.Temple, BuildingIds.Bank); Equal("already_building", Check(BuildingIds.Bank, new(0))!.Code);
        f.Has(); d.Rules.Improvements[39 + WonderIds.Pyramids] = d.Rules.Improvements[39 + WonderIds.Pyramids] with { Identity = new("authored.vault", "Seed Vault") };
        d.World.Globals.WonderCity[WonderIds.Pyramids] = 0;
        var excluded = Check(BuildingIds.Granary, new(0))!;
        Equal("excludes_wonder", excluded.Code); Equal("wonder.pyramids", excluded.RuleIdentity);
        Equal("Cannot build while Seed Vault has an active effect.", RuleRejectionPresentation.Describe(excluded, d.Rules));
        Equal(null, Check(BuildingIds.Granary, null));
        d.Rules.WonderObsolescence[WonderIds.Pyramids] = (AdvanceReference)AdvanceIds.Radio;
        d.World.Civilizations[2].Advances = default(AdvanceSet).With(AdvanceIds.Radio);
        Equal(null, Check(BuildingIds.Granary, new(0)));
        for (int item = 1; item < d.Rules.Improvements.Length; ++item)
            Equal(BuildingAvailability.Improvement(d.World, d.Rules, 1, new(0), item), Check(item, new(0)) is null);
    }

    // Owned menus and actual commands share a configured reason without disclosing foreign facts.
    private static void BuildingBehaviorProjectionMessages()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); ProductionRules(f, BuildingIds.Barracks); ExistingUnitProduction(f, 10);
        var rules = f.F.Data.Rules; rules.Advances[AdvanceIds.Radio] = rules.Advances[AdvanceIds.Radio] with { Identity = new("authored.signal", "Radio Craft") };
        var document = BehaviorDocument();
        BuildingBehaviorRow(document, "building.barracks")["dependencies"] = new JsonObject { ["knowsAdvance"] = "authored.signal" };
        BindBuildingBehavior(rules, document);
        var own = f.Player.OwnCities().Records.First(); var target = new CityTarget(own.Slot, own.Token);
        var before = SinglePlayerSnapshot.Capture(f.Player); var random = f.Runtime.GameplayRandom.Capture();
        var choices = f.Player.ObserveProductionChoices(target)!;
        var rejected = choices.Unavailable.Single(o => o.Id == -BuildingIds.Barracks);
        Equal("Requires Radio Craft.", rejected.Message); Equal("authored.signal", rejected.Rejection.RuleIdentity);
        for (int i = 0; i < 4; ++i) Equal(choices, f.Player.ObserveProductionChoices(target));
        Equal(null, f.Other.ObserveProductionChoices(target)); Equal(null, f.Player.ObserveProductionChoices(new(target.Slot, new(999))));
        Equal(null, f.Player.ObserveProductionChoices(new(new(65535), target.Token)));
        Equal(before, SinglePlayerSnapshot.Capture(f.Player)); Equal(random, f.Runtime.GameplayRandom.Capture());
        var result = f.Run(SetProduction(f, -BuildingIds.Barracks)); Equal(CommandStatus.Failed, result.Status);
        Equal(new CommandValue.Text("authored.signal"), result.Result.Single(v => v.Name == "rule").Value);
        Equal(new CommandValue.Text(rejected.Message!), result.Result.Single(v => v.Name == "message").Value);
        f.World.Civilizations[1].Advances = default(AdvanceSet).With(AdvanceIds.Radio);
        var allowed = f.Player.ObserveProductionChoices(target)!;
        Equal(true, allowed.Options.Any(o => o.Id == -BuildingIds.Barracks)); Equal(false, allowed.Unavailable.Any(o => o.Id == -BuildingIds.Barracks));
        f.World.Civilizations[1].Advances = default;
        Equal(CommandStatus.Failed, f.Run(SetProduction(f, -BuildingIds.Barracks)).Status);
        Equal(0, f.Other.ObserveNotices()!.Items.Count); f.Done();
    }

    // Actual generated owner, city founding, human/AI round, selected-source save and replay.
    private static void BuildingBehaviorOwnerTurn()
    {
        var document = BehaviorDocument(); BuildingBehaviorRow(document, "building.barracks")["dependencies"] = new JsonObject { ["knowsAdvance"] = "advance.radio" };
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
        var rejection = owner.Player.ObserveProductionChoices(city)!.Unavailable.Single(o => o.Id == -BuildingIds.Barracks);
        Equal("advance.radio", rejection.Rejection.RuleIdentity);
        var denied = DriveOwnedGame(owner, owner.Player, new(SinglePlayerSession.Production,
            new([new("city", new CommandValue.City(city)), new("type", new CommandValue.Integer(-BuildingIds.Barracks))])));
        Equal(CommandStatus.Failed, denied.Status);
        Equal(new CommandValue.Text(rejection.Message!), denied.Result.Single(v => v.Name == "message").Value);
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
