using System.Text.Json.Nodes;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // M5-R02/A03 §§2,6/U04/W04: actual AI selection and execution, not a policy query.
    private static void ScenarioRuleAiWorkerTurn()
    {
        foreach (bool open in new[] { false, true })
        {
            using var fixture = new LoadedOwnerFixture();
            ConfigureScenarioRuleCapture(fixture);
            var saved = ClassicFiles.DecodeStoredSave(fixture.Bytes);
            int rival = saved.Cities[2].Owner.Value;
            var geometry = new Geometry(saved.Map.Header.Width, saved.Map.Header.Height);
            var home = new MapPoint(saved.Cities[2].X, saved.Cities[2].Y);
            var point = MapNeighborhoods.Directions.Select(d => MapNeighborhoods.Offset(geometry, home, d, false))
                .First(p => geometry.InBounds(p) && saved.Map.Tiles[geometry.TileIndex(p)!.Value].Terrain == Terrain.Grassland
                    && (StateConversion.ToLive(saved.Map.Tiles[geometry.TileIndex(p)!.Value]).Features & (MapFeatures.Unit | MapFeatures.CitySite)) == 0);
            var tiles = saved.Map.Tiles.Select((stored, index) =>
            {
                var tile = StateConversion.ToLive(stored);
                tile.Fertility = 0; tile.Claimant = 0;
                if (geometry.Coordinates(index) == point)
                {
                    tile.Features = MapFeatures.Unit | MapFeatures.Irrigation | MapFeatures.Road | MapFeatures.Railroad;
                    tile.River = true; tile.Owner = (byte)rival;
                }
                return StateConversion.PreserveOpaque(StateConversion.ToStored(tile), stored);
            }).ToArray();
            var units = saved.Units.Append(new StoredUnit
            {
                Token = new(300),
                X = (short)point.X,
                Y = (short)point.Y,
                Owner = new((byte)rival),
                Type = new(UnitTypeIds.Settlers),
                Home = new(2),
                Visibility = saved.Globals.CivsAlive
            }).ToArray();
            var workerSlot = new UnitSlot((ushort)(units.Length - 1));
            fixture.Bytes = ClassicFiles.EncodeStoredSave(saved with
            {
                Globals = saved.Globals with { UnitEnd = (short)units.Length },
                Units = new(units),
                Civilizations = new(saved.Civilizations.Select((stored, index) =>
                {
                    if (index != rival) return stored;
                    var civ = StateConversion.ToLive(stored);
                    civ.Government = Government.Monarchy; civ.UnitsActive[UnitTypeIds.Settlers] = 1;
                    return StateConversion.PreserveOpaque(StateConversion.ToStored(civ), stored);
                })),
                Map = saved.Map with { Tiles = new(tiles), Remembered = new(saved.Map.Remembered.Select(_ => new OwnedList<byte>(tiles.Select(t => t.Features)))) }
            });
            var input = fixture.Source.Entry.Input;
            fixture.Source.Entry.Input = input with
            {
                Definitions = input.Definitions with
                {
                    Units = new(input.Definitions.Units.Select(rule => rule with { Prerequisite = AdvanceReference.Never })),
                    Improvements = new(input.Definitions.Improvements.Select(rule => rule with { CostRows = 200 })),
                    Terrain = new(input.Definitions.Terrain.Select((rule, index) => index == (int)Terrain.Grassland
                        ? rule with { Work = new(new(TerrainResult.ImproveInPlace, WorkTurns: 1, AiGovernmentThreshold: 1), new()) } : rule))
                }
            };
            var document = ScenarioVariableDocument();
            document["requirements"]!["terrain.farmland.technology"] = ScenarioEquals("campaign.open", JsonValue.Create(true)!);
            var bundle = BehaviorBundle(document); bundle.Custom();
            using var game = StartNativeOwner(fixture, NativeOwnerSelection(fixture, [], selectedBundle: bundle.Load(),
                configure: pack => pack.Manifest["files"]!["council"]!["en"] = pack.Source("council.en.json", new CouncilInput().Document.ToJsonString())));
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
            var runtime = fixture.Candidate!;
            var worker = new UnitTarget(workerSlot, runtime.World.Entities.Units.At(workerSlot).Token);
            Equal(false, runtime.World.Globals.HumanPlayers.Contains(rival));
            Equal(point, runtime.World.Entities.Units.At(workerSlot).Position);
            Equal(false, runtime.World.Map.TileAt(point).Features.HasFlag(MapFeatures.Mine));
            Equal(null, game.Player.ObserveTerrainWorkChoices(worker));
            Equal(UnitOrder.None, runtime.World.Entities.Units.At(worker.Slot).Orders);
            using var recording = BeginFixtureNativeReplay(game);
            var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.Variables, [SessionRuntime.ScenarioSetBoolean]));
            RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.open", new CommandValue.Boolean(true)));
            if (!open) RunScenarioRuleCommand(game, client, SetScenarioVariable("campaign.open", new CommandValue.Boolean(false)));
            var checkpoint = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
            RunScenarioRuleAiRound(game, runtime);
            Check(game, runtime);
            WithRestoredNativeOwnerState(checkpoint, (restored, state) =>
            {
                RunScenarioRuleAiRound(restored.Game, state);
                Check(restored.Game, state);
                SameNativeReplayWorld(runtime, state);
            });
            WithReplayedNativeScenario(recording.Capture(), (replayed, state) =>
            {
                Check(replayed, state);
                SameNativeReplayWorld(runtime, state);
            });

            void Check(SinglePlayerGame owner, SessionRuntime state)
            {
                Equal(open, state.World.Map.TileAt(point).Features.HasFlag(MapFeatures.Irrigation | MapFeatures.Mine));
                ref var actor = ref state.World.Entities.Units.At(worker.Slot);
                Equal(worker.Token, actor.Token);
                Equal(rival, (int)actor.Owner.Value);
                if (open)
                {
                    Equal(point, actor.Position);
                    Equal(AiTaskIds.LocalIrrigation, actor.AiTask);
                    Equal(UnitOrder.None, actor.Orders);
                    Equal((byte)0, actor.Counter);
                    Equal(true, actor.MovesUsed > 0);
                }
                Equal(open, state.World.ScenarioVariables.Read(0).Boolean);
                Equal(null, owner.Player.ObserveTerrainWorkChoices(worker));
            }
        }
    }
}
