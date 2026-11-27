using System.Text.Json.Nodes;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static JsonNode TerrainBehavior(string site, JsonNode condition)
    {
        var document = BehaviorDocument(); document["requirements"]![site] = condition; return document;
    }
    private static JsonObject RadioGate() => new() { ["knowsAdvance"] = "advance.radio" };

    // W04/M4a-02: each replaced gate uses its configured reference, retaining rejection order.
    private static void TerrainBehaviorPlayerRequirements()
    {
        foreach (var (site, job, features, river) in new[] {
            ("fortress", UnitOrder.Fortress, MapFeatures.None, false),
            ("bridge", UnitOrder.Road, MapFeatures.None, true),
            ("railroad", UnitOrder.Road, MapFeatures.Road, false),
            ("farmland", UnitOrder.Irrigate, MapFeatures.Irrigation, false) })
        {
            var f = new WorkFixture(); BindBuildingBehavior(f.Rules, TerrainBehavior("terrain." + site + ".technology", RadioGate()));
            f.World.Map.TileAt(f.Point).Features = features; f.World.Map.TileAt(f.Point).River = river;
            for (int i = 0; i < 3; ++i)
            {
                var rejected = f.Check(job)!; Equal("requires_advance", rejected.Code); Equal("advance.radio", rejected.RuleIdentity);
                Equal(new RuleReference(RuleReferenceKind.Advance, AdvanceIds.Radio), rejected.Reference!.Value);
            }
            Equal(0, f.Effects.Count); Equal((byte)0, f.Data.Unit(0).MovesUsed); Equal((byte)0, f.Data.Unit(0).Counter);
            f.Know(AdvanceIds.Radio); Equal(null, f.Check(job));
            f.World.Civilizations[1].Advances = default; Equal("advance.radio", f.Check(job)!.RuleIdentity);
        }
        var air = new WorkFixture(); BindBuildingBehavior(air.Rules, TerrainBehavior("terrain.airbase.technology",
            new JsonObject { ["knowsAdvance"] = "advance.construction" }));
        air.Know(AdvanceIds.Radio); Equal("advance.construction", air.Check(UnitOrder.Airbase)!.RuleIdentity);
        air.Know(AdvanceIds.Construction); Equal(null, air.Check(UnitOrder.Airbase));
        var role = new WorkFixture(); BindBuildingBehavior(role.Rules, TerrainBehavior("terrain.worker.role", new JsonObject { ["unitRole"] = "attack" }));
        Equal("attack", role.Check(UnitOrder.Road)!.RuleIdentity);
        role.Rules.Units[0] = role.Rules.Units[0] with { Role = RuleRole.Attack }; Equal(null, role.Check(UnitOrder.Road));
        var type = new WorkFixture(); type.Rules.Units[0] = type.Rules.Units[0] with { Identity = new("authored.worker", "Custom Worker") };
        BindBuildingBehavior(type.Rules, TerrainBehavior("terrain.transform.type", new JsonObject { ["unitType"] = "authored.worker" }));
        Equal(null, type.Check(UnitOrder.Transform)); type.Data.Unit(0).Type = new(1);
        Equal("authored.worker", type.Check(UnitOrder.Transform)!.RuleIdentity);
    }

    // W04 direct/queued work does not acquire player gates. Completion rereads technology;
    // terrain conversion bypasses the in-place farmland condition and water test.
    private static void TerrainBehaviorCompletionAndBypasses()
    {
        var f = new WorkFixture(); BindBuildingBehavior(f.Rules, TerrainBehavior("terrain.railroad.technology", RadioGate()));
        f.World.Map.TileAt(f.Point).Features = MapFeatures.Road; f.Know(AdvanceIds.Radio);
        Equal(true, f.Work.Request(new(0), UnitOrder.Road));
        f.World.Civilizations[1].Advances = default; f.Data.Unit(0).Counter = 7;
        Equal(true, f.Work.Execute(new(0), UnitOrder.Road)); Equal(false, f.World.Map.TileAt(f.Point).Features.HasFlag(MapFeatures.Railroad));
        f.Know(AdvanceIds.Radio); f.Data.Unit(0).Counter = 7;
        Equal(true, f.Work.Execute(new(0), UnitOrder.Road)); Equal(true, f.World.Map.TileAt(f.Point).Features.HasFlag(MapFeatures.Railroad));
        var farm = new WorkFixture(); BindBuildingBehavior(farm.Rules, TerrainBehavior("terrain.farmland.technology", RadioGate()));
        farm.World.Map.TileAt(farm.Point).Features = MapFeatures.Irrigation; farm.Data.Unit(0).Counter = 2;
        Equal(true, farm.Work.Execute(new(0), UnitOrder.Irrigate)); Equal(false, farm.World.Map.TileAt(farm.Point).Features.HasFlag(MapFeatures.Mine));
        farm.Know(AdvanceIds.Radio); farm.Data.Unit(0).Counter = 2; Equal(true, farm.Work.Execute(new(0), UnitOrder.Irrigate));
        Equal(true, farm.World.Map.TileAt(farm.Point).Features.HasFlag(MapFeatures.Mine));
        var conversion = new WorkFixture(); BindBuildingBehavior(conversion.Rules, TerrainBehavior("terrain.farmland.technology", JsonValue.Create(false)!));
        conversion.Rules.Terrain[(int)Terrain.Grassland] = conversion.Rules.Terrain[(int)Terrain.Grassland] with
        { Work = new(new((TerrainResult)Terrain.Plains, 1), new(TerrainResult.ImproveInPlace, 1)) };
        Equal(null, conversion.Check(UnitOrder.Irrigate)); Equal(true, conversion.Work.Request(new(0), UnitOrder.Irrigate));
        Equal(Terrain.Plains, conversion.World.Map.TileAt(conversion.Point).Terrain);
        foreach (var job in new[] { UnitOrder.Fortress, UnitOrder.Airbase })
        {
            var queued = new OrderFixture(); var document = BehaviorDocument();
            document["requirements"]!["terrain.worker.role"] = false;
            document["requirements"]!["terrain.fortress.technology"] = false;
            document["requirements"]!["terrain.airbase.technology"] = false;
            BindBuildingBehavior(queued.Data.Rules, document);
            queued.Data.Unit(0).Orders = job; queued.Data.Unit(0).Counter = 100;
            using var op = queued.Begin(); queued.Complete(op);
            Equal(true, queued.Data.World.Map.TileAt(queued.Data.Unit(0).Position).Features.HasFlag(MapFeatures.Fortification));
            Equal(false, queued.Effects.Contains("notice"));
        }
    }

    // A03 consumers retain their own scans, scoring, role admission and order effects.
    private static void TerrainBehaviorAiCallers()
    {
        var farm = new AiProductionFixture(); var point = new MapPoint(12, 10);
        farm.Rules.Terrain[(int)Terrain.Grassland] = new() { Work = new(new(TerrainResult.ImproveInPlace, AiGovernmentThreshold: 1), new()) };
        farm.World.Map.TileAt(point).Features = MapFeatures.Irrigation;
        BindBuildingBehavior(farm.Rules, TerrainBehavior("terrain.farmland.technology", RadioGate()));
        Equal(0, TerrainImprovementChoice.Choose(farm.World, farm.Rules, 1, point));
        farm.World.Civilizations[1].Advances = default(AdvanceSet).With(AdvanceIds.Radio);
        Equal(1, TerrainImprovementChoice.Choose(farm.World, farm.Rules, 1, point)); farm.Random.RequireChoicesConsumed();

        var roads = TerrainGoalFixture(); roads.AddCity(1, 1, new(18, 10)); roads.World.Civilizations[1].ContinentCities[1] = 2;
        roads.World.Map.TileAt(new(12, 10)).River = true;
        var data = TerrainBehavior("terrain.bridge.technology", RadioGate()); data["requirements"]!["terrain.railroad.technology"] = RadioGate();
        BindBuildingBehavior(roads.Rules, data);
        Equal(true, TerrainGoals(roads).FindRoad(new(0))); Equal(new MapPoint(14, 10), roads.World.Calculation.JobPosition);
        roads.World.Civilizations[1].Advances = default(AdvanceSet).With(AdvanceIds.Radio);
        Equal(true, TerrainGoals(roads).FindRoad(new(0))); Equal(new MapPoint(12, 10), roads.World.Calculation.JobPosition);
        foreach (int x in new[] { 12, 14, 16 }) roads.World.Map.TileAt(new(x, 10)).Features |= MapFeatures.Road;
        Equal(true, TerrainGoals(roads).FindRoad(new(0))); Equal(new MapPoint(12, 10), roads.World.Calculation.JobPosition);
        var priority = TerrainGoalFixture(); BindBuildingBehavior(priority.Rules, TerrainBehavior("terrain.railroad.technology", RadioGate()));
        priority.World.Civilizations[1].Advances = default(AdvanceSet).With(AdvanceIds.Radio);
        TerrainGoals(priority).Publish(new(0)); Equal(3, priority.World.Calculation.JobPriority);

        var worker = new WorkerFixture(); worker.Rule(Terrain.Grassland, 0, 0); worker.Data.Unit(0).Flags.GoalReached = true;
        BindBuildingBehavior(worker.Rules, data);
        Equal(SpecialUnitRoute.Continue, worker.Choose().Route); worker.Know(AdvanceIds.Radio);
        Equal(SpecialUnitRoute.Finish, worker.Choose().Route); worker.WorkResult(UnitOrder.Road, AiTaskIds.RoadWork);
        worker.Data.Unit(0).Orders = UnitOrder.None; worker.World.Map.TileAt(worker.Point).Features |= MapFeatures.Road;
        Equal(SpecialUnitRoute.Finish, worker.Choose().Route); worker.WorkResult(UnitOrder.Road, AiTaskIds.RailroadWork);
        foreach (bool far in new[] { false, true })
        {
            var colonist = new WorkerFixture(far ? new(16, 10) : null); colonist.World.Map.TileAt(colonist.Point).Features |= MapFeatures.Irrigation;
            BindBuildingBehavior(colonist.Rules, TerrainBehavior("terrain.railroad.technology", RadioGate())); colonist.Know(AdvanceIds.Radio);
            var context = colonist.Context(true); context.SettlerType = false;
            Equal(SpecialUnitRoute.Finish, colonist.Choose(context).Route); colonist.WorkResult(UnitOrder.Road, AiTaskIds.RoadWork);
        }
        var fortress = new SettlementFixture(); fortress.Home(new(16, 10)); fortress.World.Map.TileAt(fortress.Position).Features |= MapFeatures.Road;
        BindBuildingBehavior(fortress.Data.Rules, TerrainBehavior("terrain.fortress.technology", RadioGate()));
        var c = fortress.Context(); c.SettlerType = true; c.Role = 21;
        fortress.Policy.ClassifyFortress(c); Equal(0, c.FortressNeed);
        fortress.World.Civilizations[1].Advances = default(AdvanceSet).With(AdvanceIds.Radio);
        fortress.Policy.ClassifyFortress(c); Equal(1, c.FortressNeed);
    }

    // Observer-safe menu and command values carry configured IDs and current display names.
    private static void TerrainBehaviorProjectionAndMessages()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        var rules = f.F.Data.Rules; var unit = f.World.Entities.Units.Storage[0]; var target = new UnitTarget(new(0), unit.Token);
        rules.Units[unit.Type.Value] = rules.Units[unit.Type.Value] with { Role = RuleRole.Settle, Identity = new("authored.crew", "Road Crew") };
        rules.Advances[AdvanceIds.Radio] = rules.Advances[AdvanceIds.Radio] with { Identity = new("authored.signals", "Radio Craft") };
        f.World.Map.TileAt(unit.Position).Features = MapFeatures.None;
        BindBuildingBehavior(rules, TerrainBehavior("terrain.fortress.technology", new JsonObject { ["knowsAdvance"] = "authored.signals" }));
        var before = SinglePlayerSnapshot.Capture(f.Player); var random = f.Runtime.GameplayRandom.Capture();
        var choices = f.Player.ObserveTerrainWorkChoices(target)!; var option = choices.Options.Single(o => o.Id == (int)UnitOrder.Fortress);
        Equal(true, choices.Ready); Equal("authored.signals", option.Rejection!.RuleIdentity); Equal("Requires Radio Craft.", option.Message);
        for (int i = 0; i < 4; ++i) Equal(choices, f.Player.ObserveTerrainWorkChoices(target));
        Equal(null, f.Other.ObserveTerrainWorkChoices(target)); Equal(null, f.Player.ObserveTerrainWorkChoices(new(target.Slot, new(999))));
        Equal(null, f.Player.ObserveTerrainWorkChoices(new(new(65535), target.Token)));
        Equal(before, SinglePlayerSnapshot.Capture(f.Player)); Equal(random, f.Runtime.GameplayRandom.Capture());
        f.World.Civilizations[1].Advances = f.World.Civilizations[1].Advances.With(AdvanceIds.Radio);
        Equal(null, f.Player.ObserveTerrainWorkChoices(target)!.Options.Single(o => o.Id == (int)UnitOrder.Fortress).Rejection);
        f.World.Civilizations[1].Advances = default;
        var result = f.Run(new CommandRequest(SinglePlayerSession.Work, new([new("unit", new CommandValue.Unit(target)), new("job", new CommandValue.Integer((int)UnitOrder.Fortress))])));
        Equal(CommandStatus.Failed, result.Status); Equal(new CommandValue.Text("authored.signals"), result.Result.Single(v => v.Name == "rule").Value);
        Equal(new CommandValue.Text(option.Message!), result.Result.Single(v => v.Name == "message").Value);
        Equal(true, f.Player.ObserveNotices()!.Items.Any(n => n.Text.Contains("Radio Craft", StringComparison.Ordinal)));
        Equal(0, f.Other.ObserveNotices()!.Items.Count); f.Done();
    }

    // Tutorial notices retain V03's independent installed Supermarket prerequisite.
    private static void TerrainBehaviorResearchNotice()
    {
        var f = new ResearchFlowFixture(); f.Enable(0, 18); f.World.Civilizations[1].Researching = 18; f.NoticeMode = 2;
        f.Rules.Definitions.Improvements[BuildingIds.Supermarket] = f.Rules.Definitions.Improvements[BuildingIds.Supermarket] with { Prerequisite = (AdvanceReference)18 };
        BindBuildingBehavior(f.Rules.Definitions, TerrainBehavior("terrain.farmland.technology", JsonValue.Create(false)!));
        using var operation = f.Flow.Complete(1, 0, "custom-notice"); var reply = (ResearchChoiceNotice)operation.Resume()!;
        Equal(true, f.Abilities.Any(a => a.Ability == ResearchAbility.Farmland && a.Advance == 18));
        operation.Resume(new(reply.Options[0].Identity)); Equal(true, operation.Finished);
    }

    private static void TerrainBehaviorOwnerTurnReplay()
    {
        var input = BehaviorBundle(TerrainBehavior("terrain.fortress.technology", JsonValue.Create(true)!)); input.Custom(); var bundle = input.Load();
        using var source = new GeneratedOwnerFixture(4); source.Services = source.Services with { Bundle = bundle };
        using var owner = source.Start()!; var recorder = owner.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status);
        var unit = owner.Player.OwnUnits().Records.First(u => u.Type.Value == 0); var target = new UnitTarget(unit.Slot, unit.Token);
        Equal(null, owner.Player.ObserveTerrainWorkChoices(target)!.Options.Single(o => o.Id == (int)UnitOrder.Fortress).Rejection);
        Equal(CommandStatus.Completed, DriveOwnedGame(owner, owner.Player, new(SinglePlayerSession.Work,
            new([new("unit", new CommandValue.Unit(target)), new("job", new CommandValue.Integer((int)UnitOrder.Fortress))]))).Status);
        for (int i = 0; i < 4; ++i)
        {
            Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.EndTurn).Status);
            Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status);
        }
        Equal(true, source.Loaded!.World.Map.TileAt(unit.Position).Features.HasFlag(MapFeatures.Fortification));
        Equal(CoreSaveStatus.Success, owner.SaveContinuation("terrain.oc2save", source.Storage));
        using var replay = new GeneratedOwnerFixture(4); replay.Services = replay.Services with { Bundle = bundle };
        using var replayed = replay.Start()!; SinglePlayerReplay.Run(RoundTripOwnerTape(recorder.Capture()), replayed, ReplayOwnerInitialization, _ => replay.Storage);
        BytesEqual(source.Files["terrain.oc2save"], replay.Files["terrain.oc2save"]);
        Equal(SinglePlayerSnapshot.Capture(owner.Player), SinglePlayerSnapshot.Capture(replayed.Player));
        Equal(source.Loaded.GameplayRandom.Capture(), replay.Loaded!.GameplayRandom.Capture());
        using var loaded = new LoadedOwnerFixture(); using var resumed = LoadRuleCandidate(loaded, source.Files["terrain.oc2save"]);
        Equal(CommandStatus.Completed, OwnedCommand(resumed, SinglePlayerSession.Advance).Status);
        Equal(bundle, RuleContinuationCodec.Decode(source.Files["terrain.oc2save"]).Bundle);
        Equal(true, loaded.Candidate!.World.Map.TileAt(unit.Position).Features.HasFlag(MapFeatures.Fortification));
    }
}
