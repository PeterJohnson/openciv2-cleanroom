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
    /// <summary>Authored G06/G12 encounter on generated terrain, not an original capture:
    /// two civilizations, one city each, and a human Armor next to the last rival city.</summary>
    public static byte[] DesktopConquestGame(byte[] input, bool defended)
    {
        var saved = ClassicFiles.DecodeStoredSave(input);
        var globals = StateConversion.ToLive(saved.Globals);
        int human = globals.SavedCurrentCiv;
        if (human is < 1 or > 7 || globals.Status.Scenario)
        { throw new ArgumentException("Conquest fixture requires an ordinary single-player save."); }
        int rival = Enumerable.Range(1, 7).First(civ => civ != human && globals.CivsAlive.Contains(civ));
        var geometry = new Geometry(saved.Map.Header.Width, saved.Map.Header.Height);
        var origin = Enumerable.Range(0, geometry.Area).Select(geometry.Coordinates).First(p =>
            p.X >= 4 && p.X < geometry.Width - 8 && p.Y >= 4 && p.Y < geometry.Height - 4
            && Enumerable.Range(0, 3).All(i => saved.Map.Tiles[geometry.TileIndex(new(p.X + i * 2, p.Y))!.Value].Terrain == Terrain.Grassland));
        var army = new MapPoint(origin.X + 2, origin.Y); var target = new MapPoint(origin.X + 4, origin.Y);
        var alive = CivilizationSet.Only(human).With(rival);
        globals.CivsAlive = globals.CivsAtStart = alive;
        globals.HumanPlayers = CivilizationSet.Only(human);
        globals.NumEnemies = 1; globals.BarbarianActivity = 0;
        globals.Status.Won = globals.Status.Scored = false;
        globals.Rules.NoRestart = globals.Rules.NormalCombat = true;
        globals.FirstLaunchTurn = -1; globals.Turn = 100;
        globals.Year = (short)Calendar.Year(100, globals, new(), ClassicCalendar);
        globals.UnitEnd = (short)(defended ? 2 : 1); globals.CityEnd = 2;
        globals.ActiveUnit = new(0); globals.MovingUnit = null;
        for (int wonder = 0; wonder < RuleLimits.Wonders; ++wonder) { globals.WonderCity[wonder] = -1; }
        var cities = new[] { (human, origin, "Homeland"), (rival, target, "Last Citadel") }.Select((row, slot) =>
            StateConversion.ToStored(new City
            {
                Token = new((uint)slot + 100),
                Position = row.Item2,
                Owner = new((byte)row.Item1),
                Founder = new((byte)row.Item1),
                Size = 3,
                Name = row.Item3,
                KnownTo = alive,
                Production = UnitTypeIds.Warriors,
                Flags = new() { TradeDirty = true }
            })).ToArray();
        var units = new List<StoredUnit> { new() { Token = new(200), X = (short)army.X, Y = (short)army.Y,
            Owner = new((byte)human), Type = new(UnitTypeIds.Armor), Home = new(0), Visibility = StateConversion.EncodeCivilizations(alive) } };
        if (defended)
        {
            units.Add(new()
            {
                Token = new(201),
                X = (short)target.X,
                Y = (short)target.Y,
                Owner = new((byte)rival),
                Type = new(UnitTypeIds.Warriors),
                Home = new(1),
                Visibility = StateConversion.EncodeCivilizations(alive)
            });
        }
        var tiles = saved.Map.Tiles.Select((stored, index) =>
        {
            var tile = StateConversion.ToLive(stored); var p = geometry.Coordinates(index);
            tile.Features &= ~(MapFeatures.Unit | MapFeatures.CitySite);
            tile.Owner = null; tile.Claimant = 0; tile.RevealedTo = alive;
            if (p == origin || p == target)
            { tile.Features |= MapFeatures.CitySite; tile.Owner = (byte)(p == origin ? human : rival); }
            if (p == army || defended && p == target)
            { tile.Features |= MapFeatures.Unit; tile.Owner = (byte)(p == army ? human : rival); }
            return StateConversion.PreserveOpaque(StateConversion.ToStored(tile), stored) with { RadiusOther = 0 };
        }).ToArray();
        var civilizations = saved.Civilizations.Select((stored, index) =>
        {
            var civ = StateConversion.ToLive(stored);
            civ.CityCount = (short)(alive.Contains(index) ? 1 : 0); civ.TotalCitySize = (short)(civ.CityCount * 3);
            civ.MilitaryCount = (short)(index == human || defended && index == rival ? 1 : 0);
            civ.Gold = 100; civ.SpaceshipFlags = default; civ.SpaceshipParts = default;
            civ.UnitsActive = civ.UnitsInProduction = default;
            civ.ContinentCities = civ.ContinentCitySize = default;
            civ.ContinentMilitary = civ.ContinentAttack = default;
            civ.Treaties = default;
            if (index == human) { civ.UnitsActive[UnitTypeIds.Armor] = 1; }
            if (index == rival && defended) { civ.UnitsActive[UnitTypeIds.Warriors] = 1; }
            if (alive.Contains(index)) { civ.UnitsInProduction[UnitTypeIds.Warriors] = 1; }
            return StateConversion.PreserveOpaque(StateConversion.ToStored(civ), stored);
        }).ToArray();
        return ClassicFiles.EncodeStoredSave(saved with
        {
            Globals = StateConversion.PreserveOpaque(StateConversion.ToStored(globals), saved.Globals),
            Civilizations = new(civilizations),
            Cities = new(cities),
            Units = new(units),
            Eliminations = new(),
            CursorX = (short)army.X,
            CursorY = (short)army.Y,
            Map = saved.Map with { Tiles = new(tiles), Remembered = new(saved.Map.Remembered.Select(_ => new OwnedList<byte>(tiles.Select(t => t.Features)))) }
        });
    }

    private static void ConfigureConquestOwner(LoadedOwnerFixture fixture, bool defended)
    {
        fixture.Bytes = DesktopConquestGame(fixture.Bytes, defended);
        var input = fixture.Source.Entry.Input; var units = input.Definitions.Units.ToArray();
        units[UnitTypeIds.Armor] = units[UnitTypeIds.Warriors] with
        { Identity = units[UnitTypeIds.Armor].Identity, Role = RuleRole.Attack, Attack = 20, Defense = 10, Movement = 9, HitPoints = 30, Firepower = 3 };
        fixture.Source.Entry.Input = input with
        {
            Definitions = input.Definitions with { Units = new(units) },
            MovementPoints = new(units.Select(unit => (int)unit.Movement / 3))
        };
    }

    private static void LoadedOwnerConquestOutcomes()
    {
        foreach (bool defended in new[] { false, true })
            foreach (bool keepPlaying in new[] { false, true })
                LoadedOwnerConquestOutcome(defended, keepPlaying);
    }

    private static void LoadedOwnerConquestOutcome(bool defended, bool keepPlaying)
    {
        using var f = new LoadedOwnerFixture(); ConfigureConquestOwner(f, defended);
        using var game = f.Load().Game!;
        var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var world = f.Candidate!.World; int human = game.Player.Identity.Observer.Value;
        int rival = world.Entities.Cities.Storage[1].Owner.Value;
        var unit = game.Player.OwnUnits().Records.Single();
        var move = new CommandRequest(PlayerMovementCommands.Move, new([
            new("unit", new CommandValue.Unit(new(unit.Slot, unit.Token))), new("direction", new CommandValue.Integer(1))]));
        CommandUpdate? step = null; var headings = new List<string>();
        for (int action = 0; action < 3 && world.Entities.Cities.Storage[1].Owner.Value != human; ++action)
        {
            if (!game.Player.ObserveSinglePlayer()!.CanAct)
            { Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status); }
            step = DriveOwnedGame(game, game.Player, move, true);
            while (step.Interaction is { } interaction && !step.Status.Terminal())
            {
                headings.Add(interaction.Spec.Prompt.Split('\n')[0]);
                step = ReplyOwnedOutcome(game, step, interaction.Spec.Prompt == "Keep playing?" ? keepPlaying ? 1 : 0
                    : interaction.Spec.Prompt.StartsWith("Attack the ", StringComparison.Ordinal) ? 1
                    : interaction.Spec.Prompt.StartsWith("Receive an emissary", StringComparison.Ordinal) ? 0
                    : interaction.Spec.DefaultChoice ?? interaction.Spec.Choices[0]);
            }
            Equal(CommandStatus.Completed, step.Status);
        }
        Equal(CommandStatus.Completed, step!.Status);
        if (world.Entities.Cities.Storage[1].Owner.Value != human)
        { throw new InvalidOperationException($"Capture failed (defended={defended}): {step.Code}; {string.Join(" | ", headings)}; unit={world.Entities.Units.Storage[0].Position}, moves={world.Entities.Units.Storage[0].MovesUsed}; {string.Join(",", step.Committed.Select(effect => effect.Name))}"); }
        Equal(human, (int)world.Entities.Cities.Storage[1].Owner.Value);
        Equal(CivilizationSet.Only(human), world.Globals.CivsAlive.Except(CivilizationSet.Only(0)));
        Equal(1, world.Eliminations.Count); Equal(human, (int)world.Eliminations.Killers[0]);
        Equal(defended ? 1 : 0, world.Casualties[rival].Count);
        Equal(true, world.Globals.Status.Won); Equal(true, world.Globals.Status.Scored);
        Equal(EndReason.None, world.PendingEndReason);
        if (!keepPlaying)
        {
            Equal(false, world.TurnLoopActive);
            Equal(false, game.Player.ObserveSinglePlayer()!.InputRequired);
            Equal(true, game.Player.ObserveSinglePlayer()!.CanAdvance);
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        }
        Equal(!keepPlaying, game.Stopped);
        Equal(1, step.Committed.Count(effect => effect.Name == "game.outcome.handled"));
        Equal(true, headings.Contains("Conquered civilizations"));
        int history = headings.IndexOf("Power history"); Equal(true, history >= 0);
        Equal(new OwnedList<string>(["Power history", "Civilization score", "Civilization rating", "Hall of Fame", "Keep playing?"]), new(headings.Skip(history).Take(5)));
        Equal(false, world.Entities.Units.Storage[..world.Entities.Units.End].ToArray().Any(value => value.Token.Occupied && value.Owner.Value == rival));
        if (keepPlaying)
        {
            long rounds = game.CompletedRounds;
            for (int i = 0; i < 16; ++i)
            {
                var later = OwnedCommand(game, game.Player.ObserveSinglePlayer()!.CanAct ? SinglePlayerSession.EndTurn : SinglePlayerSession.Advance);
                Equal(CommandStatus.Completed, later.Status);
                Equal(false, later.Committed.Any(effect => effect.Name == "game.outcome.handled"));
                if (game.CompletedRounds > rounds && game.Player.ObserveSinglePlayer()!.CanAct) { break; }
            }
            Equal(true, game.CompletedRounds > rounds && game.Player.ObserveSinglePlayer()!.CanAct);
        }
        Equal(CoreSaveStatus.Success, game.SaveClassic("conquest.SAV", f.Source.Storage));
        var tape = RoundTripOwnerTape(recording.Capture());
        using var target = new LoadedOwnerFixture(); ConfigureConquestOwner(target, defended);
        using var replayed = target.Load(999).Game!;
        SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => target.Source.Storage);
        BytesEqual(f.Source.Files["conquest.SAV"], target.Source.Files["conquest.SAV"]);
    }
}
