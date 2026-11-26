using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    /// <summary>Authored G06/G12 encounter: the actual AI owns the attacking Armor,
    /// and the human owns its target city. No pending outcome or AI command is supplied.</summary>
    public static byte[] DesktopDefeatGame(byte[] input, bool defended)
    {
        var saved = ClassicFiles.DecodeStoredSave(DesktopConquestGame(input, defended));
        int human = saved.Cities[1].Owner.Value, rival = saved.Cities[0].Owner.Value;
        var globals = StateConversion.ToLive(saved.Globals);
        globals.HumanPlayers = CivilizationSet.Only(human);
        globals.SavedCurrentCiv = (sbyte)human;
        globals.ActiveUnit = defended ? new(1) : null;
        return ClassicFiles.EncodeStoredSave(saved with
        {
            Globals = StateConversion.PreserveOpaque(StateConversion.ToStored(globals), saved.Globals),
            Civilizations = new(saved.Civilizations.Select((stored, index) =>
            {
                var civ = StateConversion.ToLive(stored);
                if (index == human || index == rival)
                {
                    int other = index == human ? rival : human;
                    civ.Treaties[other].Contact = civ.Treaties[other].War = civ.Treaties[other].Vendetta = true;
                    // A04 also tests attitude before attacking a human garrison.
                    civ.Attitude[other] = 100;
                }
                return StateConversion.PreserveOpaque(StateConversion.ToStored(civ), stored);
            })),
            CursorX = saved.Cities[1].X,
            CursorY = saved.Cities[1].Y
        });
    }

    private static void ConfigureDefeatOwner(LoadedOwnerFixture fixture, bool defended)
    {
        ConfigureConquestOwner(fixture, defended);
        fixture.Bytes = DesktopDefeatGame(fixture.Bytes, defended);
    }

    // F04 -> A01/A04 -> U02/U06/C09 -> V01/V08. The human only ends turns and
    // answers real retained decisions; the ordinary AI must choose the attack.
    private static void LoadedOwnerAiDefeat()
    {
        foreach (bool defended in new[] { false, true })
        {
            using var f = new LoadedOwnerFixture(); ConfigureDefeatOwner(f, defended);
            using var game = f.Load().Game!;
            var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
            var world = f.Candidate!.World;
            int human = game.Player.Identity.Observer.Value, rival = world.Entities.Cities.Storage[0].Owner.Value;
            var headings = new List<string>(); int handled = 0;
            for (int command = 0; command < 32 && !game.Stopped; ++command)
            {
                var step = DriveOwnedGame(game, game.Player, new(game.Player.ObserveSinglePlayer()!.CanAct
                    ? SinglePlayerSession.EndTurn : SinglePlayerSession.Advance, new([])), true);
                while (step.Interaction is { } interaction && !step.Status.Terminal())
                {
                    headings.Add(interaction.Spec.Prompt.Split('\n')[0]);
                    step = ReplyOwnedOutcome(game, step, interaction.Spec.Prompt.StartsWith("Receive an emissary", StringComparison.Ordinal)
                        ? 1 : interaction.Spec.DefaultChoice ?? interaction.Spec.Choices[0]);
                }
                Equal(CommandStatus.Completed, step.Status);
                handled += step.Committed.Count(effect => effect.Name == "game.outcome.handled");
            }
            if (!game.Stopped)
            { throw new InvalidOperationException($"AI defeat did not complete (defended={defended}): {string.Join(" | ", headings)}; attacker={world.Entities.Units.Storage[0].Position}; city={world.Entities.Cities.Storage[1].Owner}; rounds={game.CompletedRounds}"); }
            Equal(true, !world.Entities.Cities.Storage[1].Token.Occupied || world.Entities.Cities.Storage[1].Owner.Value == rival);
            Equal(1, world.Eliminations.Count); Equal(rival, (int)world.Eliminations.Killers[0]);
            // C09 leaves census totals for their later refresh; owned entities,
            // rather than the retained civilization counter, prove last-city loss.
            Equal(0, game.Player.OwnCities().Records.Count);
            // Real upkeep can produce another defender before the AI finishes.
            if (defended) { Equal(true, world.Casualties[human].Count >= 1); }
            else { Equal(0, world.Casualties[human].Count); }
            Equal(true, world.Globals.Status.Scored); Equal(EndReason.None, world.PendingEndReason);
            Equal(false, world.TurnLoopActive); Equal(false, game.Player.ObserveSinglePlayer()!.InputRequired);
            Equal(1, handled); Equal(false, headings.Contains("Keep playing?"));
            int defeat = headings.IndexOf("Defeat"); Equal(true, defeat >= 0);
            Equal(new OwnedList<string>(["Defeat", "Power history", "Civilization score", "Civilization rating", "Hall of Fame"]), new(headings.Skip(defeat)));
            Equal(false, world.Entities.Units.Storage[..world.Entities.Units.End].ToArray().Any(value => value.Token.Occupied && value.Owner.Value == human));
            Equal(CoreSaveStatus.Success, game.SaveClassic("defeat.SAV", f.Source.Storage));
            var tape = RoundTripOwnerTape(recording.Capture());
            using var target = new LoadedOwnerFixture(); ConfigureDefeatOwner(target, defended);
            using var replayed = target.Load(999).Game!;
            SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => target.Source.Storage);
            BytesEqual(f.Source.Files["defeat.SAV"], target.Source.Files["defeat.SAV"]);
        }
    }
}
