using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void ConfigureScenarioRuleCapture(LoadedOwnerFixture fixture)
    {
        ConfigureConquestOwner(fixture, false);
        var saved = ClassicFiles.DecodeStoredSave(fixture.Bytes);
        var globals = StateConversion.ToLive(saved.Globals);
        int rival = saved.Cities[1].Owner.Value;
        var geometry = new Geometry(saved.Map.Header.Width, saved.Map.Header.Height);
        var target = new MapPoint(saved.Cities[1].X, saved.Cities[1].Y);
        var refuge = Enumerable.Range(0, geometry.Area).Select(geometry.Coordinates).First(p =>
            p.Y >= 2 && p.Y < geometry.Height - 2 && saved.Map.Tiles[geometry.TileIndex(p)!.Value].Terrain == Terrain.Grassland
            && Math.Abs(p.X - target.X) + Math.Abs(p.Y - target.Y) > 12
            && (StateConversion.ToLive(saved.Map.Tiles[geometry.TileIndex(p)!.Value]).Features & (MapFeatures.CitySite | MapFeatures.Unit)) == MapFeatures.None);
        var reserve = StateConversion.ToLive(saved.Cities[1]);
        reserve.Token = new(102); reserve.Position = refuge; reserve.Name = "Reserve";
        var cities = saved.Cities.Append(StateConversion.PreserveOpaque(StateConversion.ToStored(reserve), saved.Cities[1])).ToArray();
        cities[1] = cities[1] with { Production = -BuildingIds.Bank };
        globals.CityEnd = (short)cities.Length;
        globals.AdvanceKnownBy = default;
        globals.AdvanceKnownBy[AdvanceIds.Radio] = CivilizationSet.Only(rival);
        var civilizations = saved.Civilizations.Select((stored, index) =>
        {
            var civ = StateConversion.ToLive(stored);
            civ.Advances = index == rival ? default(AdvanceSet).With(AdvanceIds.Radio) : default;
            if (index == rival)
            {
                civ.CityCount = 2; civ.TotalCitySize = 6;
            }
            return StateConversion.PreserveOpaque(StateConversion.ToStored(civ), stored);
        }).ToArray();
        var tiles = saved.Map.Tiles.ToArray();
        var tile = StateConversion.ToLive(tiles[geometry.TileIndex(refuge)!.Value]);
        tile.Features |= MapFeatures.CitySite; tile.Owner = (byte)rival;
        tiles[geometry.TileIndex(refuge)!.Value] = StateConversion.PreserveOpaque(StateConversion.ToStored(tile), tiles[geometry.TileIndex(refuge)!.Value]);
        fixture.Bytes = ClassicFiles.EncodeStoredSave(saved with
        {
            Globals = StateConversion.PreserveOpaque(StateConversion.ToStored(globals), saved.Globals),
            Cities = new(cities),
            Civilizations = new(civilizations),
            Map = saved.Map with { Tiles = new(tiles), Remembered = new(saved.Map.Remembered.Select(_ => new OwnedList<byte>(tiles.Select(t => t.Features)))) }
        });
        var input = fixture.Source.Entry.Input;
        var definitions = input.Definitions;
        var rules = definitions.Units.Select(rule => rule.Role == RuleRole.Defend ? rule with { Role = RuleRole.Attack } : rule).ToArray();
        rules[UnitTypeIds.Warriors] = rules[UnitTypeIds.Warriors] with
        { Prerequisite = AdvanceReference.None, Role = RuleRole.Defend, Defense = 2, CostRows = 2 };
        var buildings = definitions.Improvements.ToArray();
        buildings[BuildingIds.Bank] = buildings[BuildingIds.Bank] with { Prerequisite = AdvanceReference.None };
        fixture.Source.Entry.Input = input with { Definitions = definitions with { Units = new(rules), Improvements = new(buildings) } };
    }

    // C09/C06/M5-R02: capture repairs production against the new owner and live scenario facts.
    private static void ScenarioRuleCapturedProduction()
    {
        foreach (var (open, known) in new[] { (false, true), (true, false), (true, true) })
        {
            using var fixture = new LoadedOwnerFixture(); ConfigureScenarioRuleCapture(fixture);
            var document = ScenarioVariableDocument();
            document["scenario"]!["variables"]!.AsArray().Single(v => v!["id"]!.GetValue<string>() == "campaign.open")!["initial"] = true;
            BuildingBehaviorRow(document, "building.bank")["dependencies"] = new JsonObject
            { ["all"] = new JsonArray(ScenarioEquals("campaign.open", JsonValue.Create(true)!), RadioGate()) };
            var bundle = BehaviorBundle(document); bundle.Custom();
            using var game = StartNativeOwner(fixture, NativeOwnerSelection(fixture, [], selectedBundle: bundle.Load()));
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
            var runtime = fixture.Candidate!; int human = game.Player.Identity.Observer.Value;
            var captured = new CityTarget(new(1), runtime.World.Entities.Cities.Storage[1].Token);
            int oldOwner = runtime.World.Entities.Cities.Storage[1].Owner.Value;
            Equal(null, game.Player.ObserveProductionChoices(captured));
            using var recording = BeginFixtureNativeReplay(game);
            Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
            var options = game.Editor.InspectScenario()!;
            Equal(true, game.Editor.ApplyScenario(new(ScenarioWorldEditKind.NoConquestTechnology, options.Revision)).Accepted);
            var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.Variables,
                [SessionRuntime.ScenarioSetBoolean, SessionRuntime.ScenarioTechnology],
                new ScenarioRecipient(game.Player.Identity.Participant, game.Player.Identity.Observer)));
            RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.open", new CommandValue.Boolean(open)));
            if (known) RunScenarioRuleCommand(game, client, ScenarioTechnologyRequest(human, AdvanceIds.Radio));
            Equal(true, runtime.World.Civilizations[oldOwner].Advances.Contains(AdvanceIds.Radio));
            Equal(known, runtime.World.Civilizations[human].Advances.Contains(AdvanceIds.Radio));
            Equal(-BuildingIds.Bank, (int)runtime.World.Entities.Cities.Storage[1].Production);
            var attacker = game.Player.OwnUnits().Records.Single();
            var move = new CommandRequest(PlayerMovementCommands.Move, new([
                new("unit", new CommandValue.Unit(new(attacker.Slot, attacker.Token))), new("direction", new CommandValue.Integer(1))]));
            bool visited = false;
            for (int attempt = 0; attempt < 3 && runtime.World.Entities.Cities.Storage[1].Owner.Value != human; ++attempt)
            {
                var step = DriveOwnedGame(game, game.Player, move, true);
                while (step.Interaction is { } interaction && !step.Status.Terminal())
                {
                    if (interaction.Spec.CityReport is not null)
                    {
                        visited = true;
                        Equal(captured, ((CommandValue.City)interaction.Spec.Target!).Value);
                        Equal(captured.Token, runtime.World.Entities.Cities.Storage[1].Token);
                        Equal(human, (int)runtime.World.Entities.Cities.Storage[1].Owner.Value);
                        Equal(open && known ? -BuildingIds.Bank : UnitTypeIds.Warriors, (int)runtime.World.Entities.Cities.Storage[1].Production);
                    }
                    step = ReplyOwnedOutcome(game, step,
                        interaction.Spec.Prompt.StartsWith("Attack the ", StringComparison.Ordinal) ? 1
                        : interaction.Spec.Prompt.StartsWith("Receive an emissary", StringComparison.Ordinal) ? 0
                        : interaction.Spec.DefaultChoice ?? interaction.Spec.Choices[0]);
                }
                Equal(CommandStatus.Completed, step.Status);
            }
            Equal(true, visited);
            Equal(true, runtime.World.Globals.CivsAlive.Contains(oldOwner));
            Equal(known, runtime.World.Civilizations[human].Advances.Contains(AdvanceIds.Radio));
            var choices = game.Player.ObserveProductionChoices(captured)!;
            Equal(open && known, choices.Options.Any(o => o.Id == -BuildingIds.Bank));
            if (!open || !known)
                Equal(open ? "advance.radio" : "campaign.open", choices.Unavailable.Single(o => o.Id == -BuildingIds.Bank).Rejection.RuleIdentity);
            WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, state) =>
            {
                SameNativeReplayWorld(runtime, state);
                Equal(open && known, restored.Game.Player.ObserveProductionChoices(captured)!.Options.Any(o => o.Id == -BuildingIds.Bank));
            });
            WithReplayedNativeScenario(recording.Capture(), (_, state) => SameNativeReplayWorld(runtime, state));
        }
    }
}
