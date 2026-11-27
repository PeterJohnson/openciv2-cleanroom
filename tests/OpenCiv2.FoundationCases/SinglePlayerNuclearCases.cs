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
    /// <summary>Authored G07 delivery encounter on generated terrain. The missile
    /// enters a foreign city with or without a garrison and an optional SDI defense.</summary>
    public static byte[] DesktopNuclearGame(byte[] input, bool defended, bool intercept)
    {
        var saved = ClassicFiles.DecodeStoredSave(DesktopConquestGame(input, defended));
        int human = saved.Cities[0].Owner.Value, rival = saved.Cities[1].Owner.Value;
        return ClassicFiles.EncodeStoredSave(saved with
        {
            Units = new(saved.Units.Select((unit, slot) => slot == 0 ? unit with { Type = new(UnitTypeIds.NuclearMissile) } : unit)),
            Cities = new(saved.Cities.Select((stored, slot) =>
            {
                var city = StateConversion.ToLive(stored); city.Size = 6;
                if (slot == 1 && intercept) { city.Improvements = city.Improvements.With(BuildingIds.SdiDefense); }
                return StateConversion.ToStored(city);
            })),
            Civilizations = new(saved.Civilizations.Select((stored, index) =>
            {
                var civ = StateConversion.ToLive(stored);
                if (index == human || index == rival)
                {
                    civ.TotalCitySize = 6;
                    int other = index == human ? rival : human;
                    civ.Treaties[other].Contact = civ.Treaties[other].War = true;
                }
                if (index == human)
                { civ.UnitsActive[UnitTypeIds.Armor] = 0; civ.UnitsActive[UnitTypeIds.NuclearMissile] = 1; }
                return StateConversion.PreserveOpaque(StateConversion.ToStored(civ), stored);
            }))
        });
    }

    private static void ConfigureNuclearOwner(LoadedOwnerFixture fixture, bool defended, bool intercept)
    {
        fixture.Bytes = DesktopNuclearGame(fixture.Bytes, defended, intercept);
        var input = fixture.Source.Entry.Input; var units = input.Definitions.Units.ToArray();
        units[UnitTypeIds.NuclearMissile] = units[UnitTypeIds.Warriors] with
        { Identity = units[UnitTypeIds.NuclearMissile].Identity, Role = RuleRole.Attack, Domain = RuleDomain.Air, Attack = 99, Defense = 0, Movement = 48, Range = 1, HitPoints = 10, Firepower = 1 };
        fixture.Source.Entry.Input = input with
        {
            Definitions = input.Definitions with { Units = new(units) },
            MovementPoints = new(units.Select(unit => (int)unit.Movement / 3))
        };
    }

    // G07: real player dispatch -> U02 foreign-city or U06 combat -> U07 blast/SDI,
    // U01 removal, W05 pollution and actual session publication, save and replay.
    private static void LoadedOwnerNuclearDelivery()
    {
        foreach (bool defended in new[] { false, true })
            foreach (bool intercept in new[] { false, true })
            {
                using var f = new LoadedOwnerFixture(); ConfigureNuclearOwner(f, defended, intercept);
                using var game = f.Load().Game!;
                var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
                Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
                Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
                var world = f.Candidate!.World; int human = game.Player.Identity.Observer.Value;
                int rival = world.Entities.Cities.Storage[1].Owner.Value;
                var features = world.Map.Tiles.ToArray().Select(tile => tile.Features).ToArray();
                int launchTile = world.Map.Geometry.TileIndex(world.Entities.Units.Storage[0].Position)!.Value;
                int pollution = world.Globals.PollutedTiles;
                var missile = game.Player.OwnUnits().Records.Single();
                var move = new CommandRequest(PlayerMovementCommands.Move, new([
                    new("unit", new CommandValue.Unit(new(missile.Slot, missile.Token))), new("direction", new CommandValue.Integer(1))]));
                var step = DriveOwnedGame(game, game.Player, move, true);
                while (step.Interaction is { } interaction && !step.Status.Terminal())
                {
                    step = ReplyOwnedOutcome(game, step, interaction.Spec.Prompt.StartsWith("Attack the ", StringComparison.Ordinal) ? 1
                        : interaction.Spec.DefaultChoice ?? interaction.Spec.Choices[0]);
                }
                Equal(CommandStatus.Completed, step.Status);
                Equal(false, world.Entities.Units.Storage[0].Token.Occupied);
                if (defended) { Equal(intercept, world.Entities.Units.Storage[1].Token.Occupied); }
                Equal((sbyte)(intercept ? 6 : 3), world.Entities.Cities.Storage[1].Size);
                Equal((sbyte)6, world.Entities.Cities.Storage[0].Size);
                Equal(rival, (int)world.Entities.Cities.Storage[1].Owner.Value);
                Equal(0, world.Casualties[rival].Count); Equal(0, world.Eliminations.Count);
                var afterFeatures = world.Map.Tiles.ToArray().Select(tile => tile.Features).ToArray();
                if (intercept)
                {
                    features[launchTile] &= ~MapFeatures.Unit;
                    Equal(new OwnedList<MapFeatures>(features), new(afterFeatures)); Equal(pollution, (int)world.Globals.PollutedTiles);
                }
                else
                {
                    int added = afterFeatures.Where((value, index) => value.HasFlag(MapFeatures.Pollution) && !features[index].HasFlag(MapFeatures.Pollution)).Count();
                    Equal(true, added > 0); Equal(pollution + added, (int)world.Globals.PollutedTiles);
                }
                if (defended) { Equal(!intercept, world.Civilizations[human].Treaties[rival].Nuked); }
                Equal(EndReason.None, world.PendingEndReason); Equal(false, game.Stopped);
                Equal(CoreSaveStatus.Success, game.SaveClassic("nuclear.SAV", f.Source.Storage));
                var tape = RoundTripOwnerTape(recording.Capture());
                using var target = new LoadedOwnerFixture(); ConfigureNuclearOwner(target, defended, intercept);
                using var replayed = target.Load(999).Game!;
                SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => target.Source.Storage);
                BytesEqual(f.Source.Files["nuclear.SAV"], target.Source.Files["nuclear.SAV"]);
            }
    }
}
