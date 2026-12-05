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
    /// <summary>Authored V07/G12 input over a generated ordinary save. Retains the map,
    /// cities and opponents; installs a ready human ship or a rival arriving next year.
    /// This is not an original-game capture or a game played from initial settlement.</summary>
    public static byte[] DesktopSpaceshipGame(byte[] input, bool rival)
    {
        var saved = ClassicFiles.DecodeStoredSave(input);
        var globals = StateConversion.ToLive(saved.Globals);
        int human = globals.SavedCurrentCiv;
        if (human is < 1 or > 7 || globals.Status.Scenario)
        { throw new ArgumentException("Spaceship fixture requires an ordinary single-player save."); }
        globals.Status.Won = globals.Status.Scored = false;
        globals.GameOptions.Autosave = true;
        globals.FirstLaunchTurn = -1;
        globals.Turn = (short)Enumerable.Range(1, 2000).First(turn => Calendar.Year(turn, globals, new(), ClassicCalendar) == 1970);
        globals.Year = 1970;
        int owner = rival ? Enumerable.Range(1, 7).First(civ => civ != human && globals.CivsAlive.Contains(civ)) : human;
        if (rival) { globals.FirstLaunchTurn = globals.Turn; }
        var civilizations = saved.Civilizations.Select((stored, index) =>
        {
            var civ = StateConversion.ToLive(stored);
            civ.SpaceshipFlags = default; civ.SpaceshipParts = default;
            civ.SpaceshipArrivalYear = civ.SpaceshipLaunchYear = civ.SpaceshipPopulation = 0;
            if (index == owner)
            {
                civ.Advances = civ.Advances.With(AdvanceIds.FusionPower, false);
                globals.AdvanceKnownBy[AdvanceIds.FusionPower] = globals.AdvanceKnownBy[AdvanceIds.FusionPower].Except(CivilizationSet.Only(owner));
                civ.SpaceshipFlags.Exists = true;
                short modules = rival ? (short)1 : (short)4;
                short[] parts = [39, 8, 8, modules, modules, modules];
                for (int part = 0; part < 6; ++part) { civ.SpaceshipParts[part] = parts[part]; }
                if (rival)
                {
                    civ.SpaceshipFlags.Launched = true;
                    civ.SpaceshipLaunchYear = 1970; civ.SpaceshipArrivalYear = 1971; civ.SpaceshipPopulation = 1;
                }
            }
            return StateConversion.PreserveOpaque(StateConversion.ToStored(civ), stored);
        }).ToArray();
        return ClassicFiles.EncodeStoredSave(saved with
        {
            Globals = StateConversion.PreserveOpaque(StateConversion.ToStored(globals), saved.Globals),
            Civilizations = new(civilizations)
        });
    }

    private static CommandUpdate ReplyOwnedOutcome(SinglePlayerGame game, CommandUpdate update, int choice)
    {
        var previous = update.Interaction!.Id;
        Equal(true, game.Player.Reply(previous, choice).Accepted);
        for (int i = 0; i < 100_000; ++i)
        {
            var next = RequiredResult(game.Player, update.Correlation.Command);
            if (next.Status.Terminal() || next.Interaction is { } interaction && interaction.Id != previous) { return next; }
            Equal(true, game.AdvanceOne());
        }
        throw new InvalidOperationException("Outcome reply exceeded its execution budget.");
    }

    private static List<string> ConfigureShipOwner(LoadedOwnerFixture fixture, bool rival, byte paradigm)
    {
        fixture.Bytes = DesktopSpaceshipGame(fixture.Bytes, rival);
        var input = fixture.Source.Entry.Input;
        fixture.Source.Entry.Input = input with
        {
            Definitions = input.Definitions with
            { Cosmic = input.Definitions.Cosmic with { SpaceshipMassThrustParadigm = paradigm } }
        };
        var autosave = fixture.Services.Autosave;
        var directories = new List<string>();
        fixture.Services = fixture.Services with
        {
            Autosave = autosave with
            {
                Services = autosave.Services with
                {
                    ChangeDirectory = directory =>
                    {
                        Equal(autosave.Directory, directory);
                        directories.Add(directory);
                        autosave.Services.ChangeDirectory(directory);
                    }
                }
            }
        };
        return directories;
    }

    private static void LoadedOwnerSpaceshipOutcomes()
    {
        foreach (var (rival, paradigm) in new[] { (false, (byte)75), (false, (byte)151), (true, (byte)75) })
            foreach (bool keepPlaying in new[] { false, true })
                LoadedOwnerSpaceshipOutcome(rival, paradigm, keepPlaying, false);
    }

    private static void LoadedOwnerSpaceshipHallFailure() => LoadedOwnerSpaceshipOutcome(false, 75, false, true);

    private static void LoadedOwnerSpaceshipOutcome(bool rival, byte paradigm, bool keepPlaying, bool failHall)
    {
        using var f = new LoadedOwnerFixture(); var directories = ConfigureShipOwner(f, rival, paradigm);
        if (failHall) { f.Services = f.Services with { Hall = new(new CallbackStorage()) }; }
        using var game = f.Load().Game!;
        var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var world = f.Candidate!.World; int human = world.Multiplayer.LocalHuman;
        int owner = Enumerable.Range(1, 7).Single(civ => world.Civilizations[civ].SpaceshipFlags.Exists);
        if (!rival)
        {
            // Declining the first launch preserves the ship; retry launches exactly once.
            for (int attempt = 0; attempt < 2; ++attempt)
            {
                var step = DriveOwnedGame(game, game.Player, new(SinglePlayerSession.Spaceship, new([])), true);
                step = ReplyOwnedOutcome(game, step, human);
                Equal(true, step.Interaction!.Spec.Choices.Contains(1));
                step = ReplyOwnedOutcome(game, step, 1);
                Equal(true, step.Interaction!.Spec.Prompt.StartsWith("Launch spaceship?", StringComparison.Ordinal));
                step = ReplyOwnedOutcome(game, step, attempt);
                if (attempt == 1)
                { Equal(new CivilizationSlot((byte)owner), step.Interaction!.Spec.SpaceshipLaunch!.Value); step = ReplyOwnedOutcome(game, step, 0); }
                Equal(CommandStatus.Completed, step.Status);
                Equal(attempt == 1, world.Civilizations[owner].SpaceshipFlags.Launched);
                Equal(attempt, step.Committed.Count(effect => effect.Name == "spaceship.launched"));
            }
            Equal((short)(paradigm == 75 ? 1985 : 2001), world.Civilizations[owner].SpaceshipArrivalYear);
            Equal(world.Globals.Turn, world.Globals.FirstLaunchTurn);
        }
        Equal(CoreSaveStatus.Success, game.SaveClassic("launched.SAV", f.Source.Storage));
        var headings = new List<string>(); CommandUpdate? outcome = null;
        int arrivals = 0;
        for (int command = 0; command < 256 && outcome is null; ++command)
        {
            string name = game.Player.ObserveSinglePlayer()!.CanAct ? SinglePlayerSession.EndTurn : SinglePlayerSession.Advance;
            var step = DriveOwnedGame(game, game.Player, new(name, new([])), true);
            while (step.Interaction is { } interaction && !step.Status.Terminal())
            {
                headings.Add(interaction.Spec.Prompt.Split('\n')[0]);
                step = ReplyOwnedOutcome(game, step, interaction.Spec.Prompt == "Keep playing?" ? keepPlaying ? 1 : 0
                    : interaction.Spec.DefaultChoice ?? interaction.Spec.Choices[0]);
            }
            arrivals += step.Committed.Count(effect => effect.Name == "spaceship.arrived");
            if (step.Committed.Any(effect => effect.Name == "game.outcome.handled")) { outcome = step; }
            else if (step.Status != CommandStatus.Completed)
            { throw new InvalidOperationException($"Ship outcome failed (rival={rival}, paradigm={paradigm}): {step.Status}/{step.Code}; {string.Join(" | ", headings)}"); }
        }
        Equal(true, outcome is not null); Equal(1, arrivals);
        Equal(true, directories.Count > 0);
        Equal(failHall ? CommandStatus.Failed : CommandStatus.Completed, outcome!.Status);
        if (failHall) { Equal("hall_output_failed", outcome.Code); }
        Equal(true, headings.Contains(rival ? "Another civilization reaches Alpha Centauri" : "Arrival at Alpha Centauri"));
        int history = headings.IndexOf("Power history");
        Equal(true, history >= 0);
        Equal(new OwnedList<string>(["Power history", "Civilization score", "Civilization rating", "Hall of Fame", "Keep playing?"]), new(headings.Skip(history).Take(5)));
        Equal(true, world.Civilizations[owner].SpaceshipFlags.Arrived);
        Equal(true, world.Civilizations[owner].SpaceshipFlags.FirstArrivalVictory);
        Equal(owner, world.SpaceshipWinner); Equal(EndReason.None, world.PendingEndReason);
        Equal(true, world.Globals.Status.Won); Equal(true, world.Globals.Status.Scored);
        Equal(!keepPlaying, game.Stopped);
        if (keepPlaying)
        {
            long rounds = game.CompletedRounds;
            for (int command = 0; command < 16; ++command)
            {
                var later = OwnedCommand(game, game.Player.ObserveSinglePlayer()!.CanAct ? SinglePlayerSession.EndTurn : SinglePlayerSession.Advance);
                Equal(CommandStatus.Completed, later.Status);
                Equal(false, later.Committed.Any(effect => effect.Name is "spaceship.arrived" or "game.outcome.handled"));
                if (game.CompletedRounds > rounds && game.Player.ObserveSinglePlayer()!.CanAct) { break; }
            }
            Equal(true, game.CompletedRounds > rounds && game.Player.ObserveSinglePlayer()!.CanAct);
        }
        Equal(CoreSaveStatus.Success, game.SaveClassic("outcome.SAV", f.Source.Storage));
        var tape = RoundTripOwnerTape(recording.Capture());
        using var target = new LoadedOwnerFixture(); ConfigureShipOwner(target, rival, paradigm);
        if (failHall) { target.Services = target.Services with { Hall = new(new CallbackStorage()) }; }
        using var replayed = target.Load(999).Game!;
        SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => target.Source.Storage);
        BytesEqual(f.Source.Files["launched.SAV"], target.Source.Files["launched.SAV"]);
        BytesEqual(f.Source.Files["outcome.SAV"], target.Source.Files["outcome.SAV"]);
    }
}
