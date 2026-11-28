using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static CommandUpdate DepartureReply(PlaySessionFixture s, CommandUpdate prompt, int choice = 0)
    {
        Equal(CommandStatus.AwaitingInteraction, prompt.Status);
        Equal(s.FirstSeat, prompt.Interaction!.Recipient);
        Equal(true, s.Player.Reply(prompt.Interaction.Id, choice).Accepted);
        return s.Drive(prompt.Correlation.Command);
    }

    // N04 §7 / V08 §7: actual V01 removal owns policy; the next human retains a game.
    private static void HotseatDepartureNextSeat()
    {
        foreach (bool kill in new[] { false, true })
        {
            using var f = new HotseatPlayFixture(); var s = f.Shared; var w = s.World; f.Begin();
            w.Multiplayer.Saved.KillOnRetirement = kill;
            w.Multiplayer.Saved.Passwords = new(Enumerable.Repeat("secret", 8));
            var outgoing = s.Player;
            var result = DepartureReply(s, s.Run(LocalGameplaySession.Quit), 1);
            Equal(CommandStatus.Completed, result.Status);
            Equal(CivilizationSet.Only(2), w.Multiplayer.HotseatParticipants);
            Equal(CivilizationSet.Only(1), w.Globals.HumanPlayers);
            Equal(true, w.Multiplayer.PlayerHasQuit); Equal(false, w.PlayerPhaseActive);
            Equal(true, w.TurnLoopActive); Equal(false, f.Session.NeedsInput);
            Equal(!kill, w.Entities.Cities.Storage[0].Token.Occupied);
            Equal(!kill, w.Entities.Units.Storage[0].Token.Occupied);
            Equal(!kill, w.Globals.CivsAlive.Contains(1)); Equal("", w.Multiplayer.Saved.Passwords[1]);
            Equal("secret", w.Multiplayer.Saved.Passwords[2]);
            Equal(false, w.Globals.Status.Won); Equal(false, w.Globals.Status.Scored); Equal(EndReason.None, w.PendingEndReason);
            Equal("player_input_required", s.Run(LocalGameplaySession.Quit).Code);
            Equal(CommandStatus.Completed, f.Round().Status); Equal(2, f.Session.PendingHandoff!.Civilization);
            f.Handoff(); CheckRevoked(outgoing, AccessFailure.Revoked);
            Equal(CommandStatus.Completed, f.Round().Status); Equal(true, f.Session.NeedsInput);
            Equal(2, s.Player.Identity.Observer.Value); Equal(true, ObservePlay(s).CanAct); s.Done();
        }
    }

    private static void HotseatDepartureCancelAndLast()
    {
        using var f = new HotseatPlayFixture([], twoHumans: false); var s = f.Shared; var w = s.World; f.Begin();
        foreach (string name in new[] { LocalGameplaySession.Quit, LocalGameplaySession.Retire })
        {
            Equal(CommandStatus.Cancelled, DepartureReply(s, s.Run(name)).Status);
            Equal(true, f.Session.NeedsInput); Equal(true, w.PlayerPhaseActive); Equal(false, w.Multiplayer.PlayerHasQuit);
            Equal(CivilizationSet.Only(1), w.Multiplayer.HotseatParticipants);
        }
        w.Multiplayer.Saved.KillOnRetirement = true;
        w.Multiplayer.Saved.Passwords = new(Enumerable.Repeat("retained", 8));
        Equal(CommandStatus.Completed, DepartureReply(s, s.Run(LocalGameplaySession.Quit), 1).Status);
        Equal(false, w.TurnLoopActive); Equal(false, w.PlayerPhaseActive); Equal(true, w.Multiplayer.PlayerHasQuit);
        Equal(default(CivilizationSet), w.Multiplayer.HotseatParticipants); Equal(CivilizationSet.Only(1), w.Globals.HumanPlayers);
        // No V01 child in the last-human branch, even with the destructive option enabled.
        Equal(true, w.Entities.Units.Storage[0].Token.Occupied); Equal(true, w.Entities.Cities.Storage[0].Token.Occupied);
        Equal("retained", w.Multiplayer.Saved.Passwords[1]);
        Equal(CommandStatus.Completed, f.Round().Status); Equal(true, f.Session.Stopped); Equal(1, s.TimerStops); s.Done();
    }

    private static void HotseatDepartureReports()
    {
        foreach (bool failOutput in new[] { false, true })
        {
            var storage = new BufferedHallStorage();
            using var f = new HotseatPlayFixture([], hall: failOutput ? new(new CallbackStorage()) : new(storage));
            var s = f.Shared; var w = s.World; f.Begin();
            var result = DepartureReply(s, s.Run(LocalGameplaySession.Retire), 1);
            foreach (string title in new[] { "Power history", "Civilization score", "Civilization rating", "Hall of Fame" })
            {
                Equal(true, result.Interaction!.Spec.Prompt.StartsWith(title, StringComparison.Ordinal));
                Equal(CivilizationSet.Only(1).With(2), w.Multiplayer.HotseatParticipants);
                Equal(false, w.Multiplayer.PlayerHasQuit);
                Throws<InvalidOperationException>(() => f.Session.SubmitRound(s.FirstSeat));
                result = DepartureReply(s, result);
            }
            Equal(failOutput ? CommandStatus.Failed : CommandStatus.Completed, result.Status);
            Equal(CivilizationSet.Only(2), w.Multiplayer.HotseatParticipants); Equal(true, w.TurnLoopActive);
            Equal(true, w.Multiplayer.PlayerHasQuit); Equal(false, w.Globals.Status.Scored); Equal(false, w.Globals.Status.Won);
            Equal(EndReason.None, w.PendingEndReason); Equal(false, f.Session.NeedsInput); s.Done();
        }
    }

    private static void HotseatDepartureLiveReports()
    {
        foreach (bool singlePlayer in new[] { false, true })
        {
            using var f = new HotseatPlayFixture([]); var s = f.Shared; var w = s.World; f.Begin();
            var history = DepartureReply(s, s.Run(LocalGameplaySession.Retire), 1);
            // A real retained report is the interleaving boundary. Capture happens afterwards.
            w.Globals.Status.Scored = true;
            w.Globals.HumanPlayers = CivilizationSet.Only(3);
            w.Multiplayer.LocalHuman = 2;
            if (singlePlayer) { w.Globals.Multiplayer = GameMode.SinglePlayer; }
            Equal(CommandStatus.Completed, DepartureReply(s, history).Status);
            Equal(CivilizationSet.Only(3), w.Globals.HumanPlayers);
            Equal(singlePlayer ? CivilizationSet.Only(1).With(2) : CivilizationSet.Only(1), w.Multiplayer.HotseatParticipants);
            Equal(!singlePlayer, w.Multiplayer.PlayerHasQuit); Equal(!singlePlayer, w.TurnLoopActive); s.Done();
        }
    }

    private static void HotseatDepartureRemovalFailure()
    {
        var f = new RemovalFixture { FailRedraw = true }; var w = f.World;
        w.Globals.Multiplayer = GameMode.Hotseat; w.Multiplayer.LocalHuman = 2;
        w.Multiplayer.HotseatParticipants = CivilizationSet.Only(1).With(2);
        w.Globals.HumanPlayers = CivilizationSet.Only(2); w.TurnLoopActive = w.PlayerPhaseActive = true;
        var effects = new List<string>();
        var context = new OperationContext(w, f.Data.Process, f.Life.Random, new PresentationRandom(2, "departure"),
            new(default, new(2)), default, (name, _) => effects.Add(name), () => { });
        using var operation = new HotseatDepartureOperation(false, new(new BufferedHallStorage()), f.Service, c => new((ulong)c), "departure");
        Equal(CommandStatus.AwaitingInteraction, operation.Resume(context, new()).Status);
        var result = operation.Resume(context, new(OperationInputKind.Choice, 1));
        Equal(CommandStatus.Failed, result.Status); Equal("civilization_removal_presentation_failed", result.Code);
        Equal(CivilizationSet.Only(1), w.Multiplayer.HotseatParticipants); Equal(CivilizationSet.Only(2), w.Globals.HumanPlayers);
        Equal(true, w.TurnLoopActive); Equal(false, w.PlayerPhaseActive); Equal(true, w.Multiplayer.PlayerHasQuit);
        Equal("", w.Multiplayer.Saved.Passwords[2]); Equal(1, f.Redraws);
        Sequence(new[] { "game.cursor.reset", "civilization.removal.completed", "hotseat.player.departed" }, effects);
        Equal(result, operation.Resume(context, new())); Equal(1, f.Redraws); f.Life.Random.RequireChoicesConsumed();
    }

    private static void HotseatDepartureNativeRecords()
    {
        var w = NativeRecordWorld(); var legacy = NativeWorldRecordCodec.Encode(w);
        Equal(true, legacy.AsSpan().StartsWith("OC2REC01"u8));
        foreach (short introduced in new short[] { 1, -2 })
        {
            w.Multiplayer.Saved.Introduced[2] = introduced;
            w.Multiplayer.PlayerHasQuit = true;
            var bytes = NativeWorldRecordCodec.Encode(w);
            Equal(true, bytes.AsSpan().StartsWith("OC2REC03"u8));
            var target = NativeRecordWorld(); NativeWorldRecordCodec.Decode(bytes).Apply(target); AssertWorldRecords(w, target);
            NativeWorldRecordCodec.Decode(legacy).Apply(target); Equal(false, target.Multiplayer.PlayerHasQuit);
            var invalid = bytes[..^32]; invalid[^1] = 2;
            Throws<InvalidDataException>(() => NativeWorldRecordCodec.Decode(NativeRecordSeal(invalid)));
            Throws<InvalidDataException>(() => NativeWorldRecordCodec.Decode(NativeRecordSeal(bytes[..^33])));
            Throws<InvalidDataException>(() => NativeWorldRecordCodec.Decode(NativeRecordSeal([.. bytes[..^32], 0])));
            w.Multiplayer.PlayerHasQuit = false;
            var compatible = NativeWorldRecordCodec.Encode(w);
            Equal(true, compatible.AsSpan().StartsWith(introduced == 1 ? "OC2REC01"u8 : "OC2REC02"u8));
            NativeWorldRecordCodec.Decode(compatible).Apply(target); AssertWorldRecords(w, target);
        }
    }

    // V01's nested foreign-spy loss/restart grants Library technology to another
    // human. V03 does not prompt for government when that recipient is not local.
    private static void HotseatDepartureForeignSpy()
    {
        var f = new RemovalFixture(); var grants = new RestartGrantFixture(f.Data, owner: 3); var w = f.World;
        f.Life.Recreate = owner => { Equal(3, owner); return grants.Create(); };
        w.Globals.Multiplayer = GameMode.Hotseat; w.Multiplayer.LocalHuman = 2;
        w.Multiplayer.HotseatParticipants = CivilizationSet.Only(1).With(2).With(4);
        w.Globals.HumanPlayers = CivilizationSet.Only(2); w.TurnLoopActive = w.PlayerPhaseActive = true;
        w.Multiplayer.Saved.KillOnRetirement = true;
        f.Data.AddUnit(0, 3, 0, new(12, 8)); w.Civilizations[3].UnitsActive[0] = 1;
        f.Data.Unit(0).Flags.SpyMission = true; f.Data.Unit(0).Counter = 2;
        f.Data.AddUnit(1, 2, 4, new(16, 8));
        var context = new OperationContext(w, f.Data.Process, f.Life.Random, new PresentationRandom(2, "departure"),
            new(default, new(2)), default, (_, _) => { }, () => { });
        using var operation = new HotseatDepartureOperation(false, new(new BufferedHallStorage()), f.Service, c => new((ulong)c), "departure");
        Equal(CommandStatus.AwaitingInteraction, operation.Resume(context, new()).Status);
        Equal(CommandStatus.Completed, operation.Resume(context, new(OperationInputKind.Choice, 1)).Status);
        Equal(false, f.Data.Unit(0).Token.Occupied); Equal(false, f.Data.Unit(1).Token.Occupied);
        Equal("", w.Multiplayer.Saved.Passwords[2]); Equal(true, w.Multiplayer.PlayerHasQuit);
        Equal(true, w.Civilizations[1].Advances.Contains(AdvanceIds.Monarchy));
        Equal(Government.Despotism, w.Civilizations[1].Government);
        Equal(true, w.TurnLoopActive); Equal(false, w.PlayerPhaseActive);
        Equal(CivilizationSet.Only(1).With(4), w.Multiplayer.HotseatParticipants); Equal(CivilizationSet.Only(2), w.Globals.HumanPlayers);
        Equal(1, f.Life.Restarts); Equal(1, f.Redraws); grants.Random.RequireChoicesConsumed(); f.Life.Random.RequireChoicesConsumed();
    }
}
