using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // M5-R02/R03: authored initial state, then real scenario/player commands only.
    private static void WithScenarioRuleIntegration(Action<SinglePlayerGame, SessionRuntime, IScenarioClient, CityTarget> run, bool aiTerrain = false, bool productionAdvice = false, Action<PackInput>? configureContent = null, bool preferenceAlternative = false, bool allModifiers = false, Government? moodGovernment = null, Action<JsonNode>? customizeModifiers = null)
    {
        using var f = new LoadedOwnerFixture();
        var settler = f.Active.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
        Equal(CommandStatus.Completed, DriveOwnedGame(f.Active, f.Active.Player, new(SinglePlayerSession.Found,
            new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))]))).Status);
        var source = f.Source.Loaded!; var city = f.Active.Player.OwnCities().Records.Single();
        foreach (int building in new[] { BuildingIds.Temple, BuildingIds.Barracks })
            BuildingQueries.SetBuilding(source.World, city.Slot, building, true);
        if (allModifiers)
            foreach (int building in new[] { BuildingIds.Colosseum, BuildingIds.Cathedral })
                BuildingQueries.SetBuilding(source.World, city.Slot, building, true);
        int actor = f.Active.Player.Identity.Observer.Value;
        source.World.Civilizations[actor].Government = moodGovernment ?? Government.Fundamentalism;
        if (moodGovernment is not null) source.World.Entities.Cities.At(city.Slot).Size = 12;
        source.World.Civilizations[actor].Advances = default;
        source.World.Civilizations[actor].Gold = 1000;
        source.World.Globals.Difficulty = Difficulty.Prince;
        var create = new UnitCreation(source.World, source.Process, new(source.World, new(5_000_000, 64)), new ModifierCreationEffects());
        Equal(true, create.Create(new(33), new((byte)actor), city.Position) is not null);
        var workPoint = MapNeighborhoods.Directions.Select(d => MapNeighborhoods.Offset(source.World.Map.Geometry, city.Position, d, source.World.Globals.Rules.FlatWorld))
            .First(point => source.World.Map.Geometry.InBounds(point) && source.World.Map.CityOwner(point) is null && source.World.Map.UnitOwner(point) is null);
        source.World.Map.TileAt(workPoint).Terrain = Terrain.Grassland;
        source.World.Map.TileAt(workPoint).Features = MapFeatures.None;
        Equal(true, create.Create(new(0), new((byte)actor), workPoint) is not null);
        if (productionAdvice)
        {
            BuildingQueries.SetBuilding(source.World, city.Slot, BuildingIds.Barracks, false);
            source.World.Entities.Cities.At(city.Slot).Size = 5;
        }
        Equal(CoreSaveStatus.Success, f.Active.SaveClassic("scenario-rules.SAV", f.Source.Storage));
        f.Bytes = f.Source.Files["scenario-rules.SAV"];
        var rules = f.Source.Entry.Input.Definitions; var units = rules.Units.ToArray(); var buildings = rules.Improvements.ToArray();
        var movement = f.Source.Entry.Input.MovementPoints.ToArray(); movement[33] = 2;
        units[33] = units[33] with { Movement = 6, Domain = RuleDomain.Sea };
        buildings[BuildingIds.Barracks] = buildings[BuildingIds.Barracks] with { Upkeep = 4 };
        if (productionAdvice)
        {
            if (preferenceAlternative)
                for (int i = 0; i < units.Length; ++i) units[i] = units[i] with { Prerequisite = AdvanceReference.Never };
            units[4] = units[4] with
            {
                Identity = new("guard", "City Guard"),
                Prerequisite = AdvanceReference.None,
                CostRows = 4,
                Attack = 1,
                Defense = 2,
                Firepower = 1,
                Role = RuleRole.Defend,
                Domain = RuleDomain.Land
            };
            if (preferenceAlternative) buildings[BuildingIds.Marketplace] = buildings[BuildingIds.Marketplace] with
            { Identity = new("market", "Market"), Prerequisite = AdvanceReference.None, CostRows = 100 };
            buildings[BuildingIds.Barracks] = buildings[BuildingIds.Barracks] with
            { Identity = new("facility", "Selected Facility"), Prerequisite = AdvanceReference.None, CostRows = 2 };
        }
        buildings[BuildingIds.Bank] = buildings[BuildingIds.Bank] with { Prerequisite = AdvanceReference.None };
        f.Source.Entry.Input = f.Source.Entry.Input with { MovementPoints = new(movement), Definitions = rules with { Units = new(units), Improvements = new(buildings) } };
        var document = ScenarioVariableDocument();
        if (aiTerrain)
        {
            document["requirements"]!["terrain.farmland.technology"] = ScenarioEquals("campaign.open", JsonValue.Create(true)!);
            var terrain = f.Source.Entry.Input.Definitions.Terrain.ToArray();
            terrain[(int)Terrain.Grassland] = terrain[(int)Terrain.Grassland] with
            { Work = new(new(TerrainResult.ImproveInPlace, AiGovernmentThreshold: 1), new()) };
            f.Source.Entry.Input = f.Source.Entry.Input with { Definitions = f.Source.Entry.Input.Definitions with { Terrain = new(terrain) } };
        }
        JsonObject Gate() => new() { ["all"] = new JsonArray(RadioGate(), new JsonObject { ["scenarioAtLeast"] = new JsonObject { ["id"] = "campaign.phase", ["value"] = 2 } }) };
        SetModifier(document, RuleModifierSite.TempleMysticismContent, 4, 0, Gate());
        SetModifier(document, RuleModifierSite.TempleBurialContent, 0);
        SetModifier(document, RuleModifierSite.TempleOracleFactor, 1);
        SetModifier(document, RuleModifierSite.BarracksGunpowderUpkeep, 3, 0, Gate());
        SetModifier(document, RuleModifierSite.BarracksMobileWarfareUpkeep, 0);
        SetModifier(document, RuleModifierSite.NavalNuclearMovement, 2, 0, Gate());
        if (allModifiers)
        {
            document["requirements"]!["building.cathedral.technology"] = Gate();
            SetModifier(document, RuleModifierSite.TempleMysticismContent, 2, 0, Gate());
            SetModifier(document, RuleModifierSite.TempleBurialContent, 3, 0, Gate());
            SetModifier(document, RuleModifierSite.TempleOracleFactor, 2, 1, Gate());
            SetModifier(document, RuleModifierSite.ColosseumTechnologyContent, 4, 0, Gate());
            SetModifier(document, RuleModifierSite.CathedralCommunismContent, -2, 0, Gate());
            SetModifier(document, RuleModifierSite.CathedralTheologyContent, 5, 0, Gate());
            SetModifier(document, RuleModifierSite.BarracksMobileWarfareUpkeep, 2, 0, Gate());
        }
        customizeModifiers?.Invoke(document);
        var input = BehaviorBundle(document); input.Custom();
        using var game = StartNativeOwner(f, NativeOwnerSelection(f, [], configure: configureContent, selectedBundle: input.Load()));
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.Variables,
            [SessionRuntime.ScenarioSetInteger, SessionRuntime.ScenarioSetBoolean, SessionRuntime.ScenarioTechnology, SessionRuntime.ScenarioDialog],
            new ScenarioRecipient(game.Player.Identity.Participant, game.Player.Identity.Observer)));
        var current = game.Player.OwnCities().Records.Single();
        run(game, f.Candidate!, client, new(current.Slot, current.Token));
    }
    private static void RunScenarioRuleCommand(SinglePlayerGame game, IScenarioClient client, CommandRequest request)
    {
        var command = client.Submit(request);
        for (int i = 0; i < 100 && !command.Status.Terminal(); ++i)
        {
            Equal(true, game.AdvanceOne());
            command = client.Result(command.Correlation.Command)!;
            if (command.Interaction is { } interaction)
                Equal(true, game.Player.Reply(interaction.Id, interaction.Spec.Choices[0]).Accepted);
        }
        Equal(CommandStatus.Completed, command.Status);
    }
    private static void InspectScenarioRuleOperands(SinglePlayerGame game, SessionRuntime runtime, CityTarget city, bool enabled, bool allModifiers = false)
    {
        Equal(CommandStatus.Completed, DriveOwnedGame(game, game.Player, new(SinglePlayerSession.PrepareCity,
            new([new("city", new CommandValue.City(city))]))).Status);
        // C03: Temple (2+3)*2, Colosseum 3+4, Cathedral -2+5 = 20.
        // With the gate closed only the Colosseum base contribution remains.
        Equal(allModifiers ? enabled ? 20 : 3 : enabled ? 4 : 0, runtime.World.Calculation.BuildingContent);
        Equal(enabled ? 12 : 6, game.Player.ObserveSinglePlayer()!.Units.Single(u => u.Unit.Type.Value == 33).MovementAllowance);
        var report = game.Player.ObserveCity(city)!.City;
        Equal(enabled ? allModifiers ? 9 : 7 : 4, report.Facilities.Single(b => b.Item == BuildingIds.Barracks).Upkeep);
        var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
        var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
        for (int i = 0; i < 3; ++i)
        {
            Equal(report, game.Player.ObserveCity(city)!.City);
            Equal(enabled ? 12 : 6, game.Player.ObserveSinglePlayer()!.Units.Single(u => u.Unit.Type.Value == 33).MovementAllowance);
        }
        BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
        Equal(random, runtime.GameplayRandom.Capture()); Equal(cosmetic, runtime.PresentationRandom.Capture());
    }
    private static void ScenarioRuleTechnologyOperands() => ScenarioRuleTechnologyOperands(false);
    private static void ScenarioRuleAllTechnologyOperands() => ScenarioRuleTechnologyOperands(true);
    private static void ScenarioRuleTechnologyOperands(bool allModifiers) => WithScenarioRuleIntegration((game, runtime, client, city) =>
    {
        using var recording = BeginFixtureNativeReplay(game);
        InspectScenarioRuleOperands(game, runtime, city, false, allModifiers);
        int initialTax = game.Player.ObserveCity(city)!.City.Resources.Tax;
        RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.phase", new CommandValue.Integer(2)));
        InspectScenarioRuleOperands(game, runtime, city, false, allModifiers); // State alone is insufficient.
        RunScenarioRuleCommand(game, client, ScenarioTechnologyRequest(game.Player.Identity.Observer.Value, AdvanceIds.Radio));
        Equal(true, runtime.World.Civilizations[game.Player.Identity.Observer.Value].Advances.Contains(AdvanceIds.Radio));
        InspectScenarioRuleOperands(game, runtime, city, true, allModifiers);
        Equal(initialTax + (allModifiers ? 17 : 4), game.Player.ObserveCity(city)!.City.Resources.Tax);
        RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.phase", new CommandValue.Integer(1)));
        InspectScenarioRuleOperands(game, runtime, city, false, allModifiers); // Known technology is retained, but the state gate is live.
        Equal(initialTax, game.Player.ObserveCity(city)!.City.Resources.Tax);
        var pending = client.Submit(SetScenarioVariable("campaign.phase", new CommandValue.Integer(2)));
        var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        WithRestoredNativeOwnerState(saved, (restored, target) =>
        {
            Equal(true, restored.Game.AdvanceOne());
            Equal(CommandStatus.Completed, restored.Scenarios[0].Result(pending.Correlation.Command)!.Status);
            InspectScenarioRuleOperands(restored.Game, target, city, true, allModifiers);
            Equal(3ul, target.World.ScenarioVariables.Revision);
        });
        Equal(true, game.AdvanceOne()); InspectScenarioRuleOperands(game, runtime, city, true, allModifiers);
        var cityReport = game.Player.ObserveCity(city)!.City;
        int actor = game.Player.Identity.Observer.Value;
        int expectedGold = runtime.World.Civilizations[actor].Gold + cityReport.Resources.Tax - cityReport.Facilities.Sum(f => f.Upkeep);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.EndTurn).Status);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(expectedGold, runtime.World.Civilizations[actor].Gold);
        InspectScenarioRuleOperands(game, runtime, city, true, allModifiers);
        WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
        {
            SameNativeReplayWorld(runtime, target);
            InspectScenarioRuleOperands(restored.Game, target, city, true, allModifiers);
        });
        WithReplayedNativeScenario(recording.Capture(), (replayed, target) => SameNativeReplayWorld(runtime, target));
    }, allModifiers: allModifiers);
    private static void ScenarioRuleBuildingCommands() => WithScenarioRuleIntegration((game, runtime, client, city) =>
    {
        using var recording = BeginFixtureNativeReplay(game);
        CommandRequest Build() => new(SinglePlayerSession.Production, new([new("city", new CommandValue.City(city)), new("type", new CommandValue.Integer(-BuildingIds.Bank))]));
        var rejected = game.Player.ObserveProductionChoices(city)!.Unavailable.Single(b => b.Id == -BuildingIds.Bank);
        Equal("campaign.open", rejected.Rejection.RuleIdentity);
        Equal(CommandStatus.Failed, DriveOwnedGame(game, game.Player, Build()).Status);
        RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.open", new CommandValue.Boolean(true)));
        Equal(true, game.Player.ObserveProductionChoices(city)!.Options.Any(b => b.Id == -BuildingIds.Bank));
        Equal(CommandStatus.Completed, DriveOwnedGame(game, game.Player, Build()).Status);
        // Scenario authority serializes a queued permission withdrawal before player admission.
        var closed = client.Submit(SetScenarioVariable("campaign.open", new CommandValue.Boolean(false)));
        var queued = game.Player.Submit(Build());
        Equal(true, game.AdvanceOne()); Equal(CommandStatus.Completed, client.Result(closed.Correlation.Command)!.Status);
        Equal(CommandStatus.Rejected, queued.Status); Equal("decision_or_command_pending", queued.Code);
        Equal(null, game.Player.Result(queued.Correlation.Command));
        Equal(CommandStatus.Failed, DriveOwnedGame(game, game.Player, Build()).Status);
        Equal(-BuildingIds.Bank, (int)runtime.World.Entities.Cities.At(city.Slot).Production);
        Equal(false, game.Player.ObserveProductionChoices(city)!.Options.Any(b => b.Id == -BuildingIds.Bank));
        WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
        { SameNativeReplayWorld(runtime, target); Equal(false, restored.Game.Player.ObserveProductionChoices(city)!.Options.Any(b => b.Id == -BuildingIds.Bank)); });
        WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
    });
    private static void ScenarioRuleTerrainCommands() => WithScenarioRuleIntegration((game, runtime, client, city) =>
    {
        using var recording = BeginFixtureNativeReplay(game);
        var unit = game.Player.OwnUnits().Records.Single(u => u.Type.Value == 0);
        var target = new UnitTarget(unit.Slot, unit.Token);
        CommandRequest Work() => new(SinglePlayerSession.Work, new([new("unit", new CommandValue.Unit(target)), new("job", new CommandValue.Integer((int)UnitOrder.Fortress))]));
        var option = game.Player.ObserveTerrainWorkChoices(target)!.Options.Single(o => o.Id == (int)UnitOrder.Fortress);
        Equal("campaign.open", option.Rejection!.RuleIdentity);
        Equal(CommandStatus.Failed, DriveOwnedGame(game, game.Player, Work()).Status);
        RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.open", new CommandValue.Boolean(true)));
        Equal(null, game.Player.ObserveTerrainWorkChoices(target)!.Options.Single(o => o.Id == (int)UnitOrder.Fortress).Rejection);
        var closing = client.Submit(SetScenarioVariable("campaign.open", new CommandValue.Boolean(false)));
        var queued = game.Player.Submit(Work());
        Equal(true, game.AdvanceOne()); Equal(CommandStatus.Completed, client.Result(closing.Correlation.Command)!.Status);
        Equal(CommandStatus.Rejected, queued.Status); Equal("decision_or_command_pending", queued.Code);
        Equal(null, game.Player.Result(queued.Correlation.Command));
        Equal(CommandStatus.Failed, DriveOwnedGame(game, game.Player, Work()).Status);
        Equal((byte)0, runtime.World.Entities.Units.At(unit.Slot).MovesUsed);
        RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.open", new CommandValue.Boolean(true)));
        Equal(CommandStatus.Completed, DriveOwnedGame(game, game.Player, Work()).Status);
        RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.open", new CommandValue.Boolean(false)));
        var pendingWork = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        CompleteScenarioFortress(game, runtime, unit.Position);
        WithRestoredNativeOwnerState(pendingWork, (restored, state) =>
        {
            CompleteScenarioFortress(restored.Game, state, unit.Position);
            SameNativeReplayWorld(runtime, state);
        });
        WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (_, state) => SameNativeReplayWorld(runtime, state));
        WithReplayedNativeScenario(recording.Capture(), (_, state) => SameNativeReplayWorld(runtime, state));
    });
    private static void CompleteScenarioFortress(SinglePlayerGame game, SessionRuntime runtime, MapPoint position)
    {
        // W04's already accepted direct/queued fortress work bypasses the player technology gate.
        // Sleep ordinary units so U04 selection reaches the worker before ending each turn.
        for (int i = 0; i < 100 && !runtime.World.Map.TileAt(position).Features.HasFlag(MapFeatures.Fortification); ++i)
        {
            var view = game.Player.ObserveSinglePlayer()!;
            if (view.CanAct && view.ActiveUnit is { } active
                && view.Units.Any(u => u.Unit.Slot == active.Slot && u.MovesLeft > 0 && u.Unit.Orders == UnitOrder.None))
                Equal(CommandStatus.Completed, DriveOwnedGame(game, game.Player, new(SinglePlayerSession.Sleep,
                    new([new("unit", new CommandValue.Unit(active))]))).Status);
            else
            {
                if (view.CanAct && view.ActiveUnit is null) Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.EndTurn).Status);
                Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
            }
        }
        Equal(true, runtime.World.Map.TileAt(position).Features.HasFlag(MapFeatures.Fortification));
        Equal(false, runtime.World.ScenarioVariables.Read(0).Boolean);
    }
}
