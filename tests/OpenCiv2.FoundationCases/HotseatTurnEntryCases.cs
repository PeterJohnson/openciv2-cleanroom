using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static HotseatTurnEntryOperation HotseatEntry(TurnEntryFixture f, Func<int, ParticipantId>? recipient = null) =>
        new(f.Global.Turn, () => { ++f.EventFactories; return f.Events.Triggers; }, new(new BufferedHallStorage()),
            recipient ?? (c => new((ulong)c)), "entry");

    // N04 §4: use actual global resets and S02 actions; saved/runtime resume fields stay distinct.
    private static void HotseatEntryAdmission()
    {
        foreach (int resume in new[] { 0, 3 })
            foreach (int reprocess in new[] { 0, 1, -7 })
                foreach (bool loaded in new[] { false, true })
                {
                    var f = new TurnEntryFixture(); var context = f.Context(); var w = f.World;
                    w.Globals.Multiplayer = GameMode.Hotseat;
                    w.Globals.HumanPlayers = CivilizationSet.Only(1).With(2);
                    w.Multiplayer.HotseatParticipants = CivilizationSet.Only(5);
                    w.Multiplayer.ResumeCiv = resume; w.Multiplayer.ResumeEvent = reprocess;
                    w.Multiplayer.Saved.ResumeCiv = 6; w.Multiplayer.Saved.ResumeEvent = -19;
                    w.Globals.Turn = (short)(resume == 0 ? 0 : 37); w.Events.Loaded = loaded;
                    w.TurnLoopActive = false; // No initial active gate around opening work.
                    w.Civilizations[1].WondersByGroup[0] = 7; w.Civilizations[2].WondersByGroup[0] = 3;
                    w.HumanWonders.Minimum[0] = 99;
                    foreach (var kind in EntryTriggers) EntryEvent(f, kind);
                    using var operation = HotseatEntry(f);
                    var result = operation.Resume(context, new());
                    Equal(CommandStatus.Completed, result.Status); Equal(false, operation.Quit);
                    Equal(result, operation.Resume(context, AcknowledgeOutcome));
                    Equal((short)(resume == 0 ? 1 : 37), w.Globals.Turn);
                    bool admitted = loaded && (resume == 0 || reprocess != 0);
                    Equal(admitted ? 14 : 10, w.Civilizations[1].Gold); Equal(admitted ? 1 : 0, f.EventFactories);
                    Equal(3, w.HumanWonders.Minimum[0]); Equal(7, w.HumanWonders.Maximum[0]);
                    Equal(resume, w.Multiplayer.ResumeCiv); Equal(reprocess, w.Multiplayer.ResumeEvent);
                    Equal((byte)6, w.Multiplayer.Saved.ResumeCiv); Equal((short)-19, w.Multiplayer.Saved.ResumeEvent);
                    Equal(CivilizationSet.Only(5), w.Multiplayer.HotseatParticipants);
                    Equal(false, w.TurnLoopActive); f.Consumed();
                }
    }

    private static void HotseatEntryEvents()
    {
        var f = new TurnEntryFixture(); var context = f.Context(); var w = f.World;
        w.Globals.Multiplayer = GameMode.Hotseat;
        w.Multiplayer.ResumeCiv = 1; w.Multiplayer.ResumeEvent = 1; w.Globals.Turn = 12;
        var entries = EntryTriggers.Select(t => EntryEvent(f, t, true)).ToArray();
        foreach (var e in entries) e.Values.Actions.JustOnce = true;
        entries[0].Values.Turn = 12; entries[1].Values.Turn = 20;
        using var operation = HotseatEntry(f); var step = operation.Resume(context, new());
        for (int i = 0; i < entries.Length; ++i)
        {
            Equal(CommandStatus.AwaitingInteraction, step.Status);
            Equal(true, step.Interaction!.Prompt.Contains(EntryTriggers[i].ToString(), StringComparison.Ordinal));
            Equal(false, entries[i].Values.Actions.Consumed);
            Equal(step, operation.Resume(context, new()));
            if (i == 0)
            {
                w.Globals.Turn = 20; w.Events.Loaded = false;
                w.Multiplayer.ResumeCiv = 3; w.Multiplayer.ResumeEvent = 0;
                w.Globals.HumanPlayers = default; // Does not reopen the earlier all-humans-dead gate.
            }
            step = operation.Resume(context, AcknowledgeOutcome);
            Equal(true, entries[i].Values.Actions.Consumed);
        }
        Equal(CommandStatus.Completed, step.Status); Equal(false, operation.Quit); Equal(1, f.EventFactories); f.Consumed();

        var dead = new TurnEntryFixture(); var deadContext = dead.Context();
        dead.World.Globals.Multiplayer = GameMode.Hotseat; dead.World.Globals.HumanPlayers = default;
        EntryEvent(dead, EventTrigger.Turn);
        using var noHumans = HotseatEntry(dead);
        var notice = noHumans.Resume(deadContext, new());
        Equal(CommandStatus.AwaitingInteraction, notice.Status);
        Equal("All human civilizations have been eliminated.", notice.Interaction!.Prompt);
        Equal((short)1, dead.World.Globals.Turn); Equal(0, dead.EventFactories);
        Equal(notice, noHumans.Resume(deadContext, new()));
        dead.World.Globals.HumanPlayers = CivilizationSet.Only(1);
        Equal(CommandStatus.Completed, noHumans.Resume(deadContext, AcknowledgeOutcome).Status);
        Equal(true, noHumans.Quit); Equal(0, dead.EventFactories); Equal(10, dead.World.Civilizations[1].Gold); dead.Consumed();
    }

    private static void HotseatOutcomeRoster()
    {
        foreach (bool twoBefore in new[] { false, true })
            foreach (bool twoAfter in new[] { false, true })
                foreach (int localAfter in new[] { 1, 2 })
                {
                    var f = WorkingFixture(); var context = OutcomeContext(f); var w = f.World;
                    w.Globals.Multiplayer = GameMode.Hotseat; w.Globals.Status.Scored = true;
                    w.PendingEndReason = EndReason.Retirement;
                    w.Globals.HumanPlayers = twoBefore ? CivilizationSet.Only(1).With(2) : CivilizationSet.Only(1);
                    w.Multiplayer.HotseatParticipants = CivilizationSet.Only(1).With(2).With(3);
                    using var operation = new HotseatOutcomeOperation(new(new BufferedHallStorage()));
                    var step = operation.Resume(context, new());
                    Equal(true, step.Interaction!.Prompt.StartsWith("Power history", StringComparison.Ordinal));
                    var after = twoAfter ? CivilizationSet.Only(1).With(2) : CivilizationSet.Only(1);
                    w.Globals.HumanPlayers = after; w.Multiplayer.LocalHuman = localAfter;
                    step = operation.Resume(context, AcknowledgeOutcome);
                    Equal(CommandStatus.Completed, step.Status); Equal(!twoBefore, operation.Quit);
                    Equal(after.With(localAfter, false).Count == 0 ? after : after.With(localAfter, false), w.Globals.HumanPlayers);
                    Equal(CivilizationSet.Only(1).With(2).With(3), w.Multiplayer.HotseatParticipants);
                    Equal(EndReason.None, w.PendingEndReason);
                    Equal(step, operation.Resume(context, new()));
                }

        foreach (bool failOutput in new[] { false, true })
        {
            var f = new TurnEntryFixture(); var context = f.Context(); var w = f.World;
            w.Globals.Multiplayer = GameMode.Hotseat; w.Globals.HumanPlayers = CivilizationSet.Only(1).With(2);
            w.PendingEndReason = EndReason.Retirement; w.Globals.Status.Won = true;
            using var operation = new HotseatOutcomeOperation(failOutput ? new(new CallbackStorage()) : new(new BufferedHallStorage()));
            var step = operation.Resume(context, new());
            foreach (string title in new[] { "Power history", "Civilization score", "Civilization rating", "Hall of Fame" })
            {
                Equal(CommandStatus.AwaitingInteraction, step.Status);
                Equal(true, step.Interaction!.Prompt.StartsWith(title, StringComparison.Ordinal));
                Equal(CivilizationSet.Only(1).With(2), w.Globals.HumanPlayers);
                step = operation.Resume(context, AcknowledgeOutcome);
            }
            Equal(failOutput ? CommandStatus.Failed : CommandStatus.Completed, step.Status);
            Equal(failOutput ? "hall_output_failed" : "", step.Code);
            Equal(false, operation.Quit); Equal(false, w.Globals.Status.Scored);
            Equal(CivilizationSet.Only(2), w.Globals.HumanPlayers); Equal(EndReason.None, w.PendingEndReason);
        }

        var switched = WorkingFixture(); var changedContext = OutcomeContext(switched); var changed = switched.World;
        changed.Globals.Multiplayer = GameMode.Hotseat; changed.Globals.Status.Scored = true;
        changed.Globals.HumanPlayers = CivilizationSet.Only(1).With(2);
        changed.PendingEndReason = EndReason.Retirement; changed.Globals.Year = 2020;
        using var local = new HotseatOutcomeOperation(new(new BufferedHallStorage()));
        Equal(CommandStatus.AwaitingInteraction, local.Resume(changedContext, new()).Status);
        changed.Globals.Multiplayer = GameMode.SinglePlayer;
        Equal("Keep playing?", local.Resume(changedContext, AcknowledgeOutcome).Interaction!.Prompt);
        Equal(CommandStatus.Completed, local.Resume(changedContext, AcknowledgeOutcome).Status);
        Equal(true, local.Quit); Equal(CivilizationSet.Only(1).With(2), changed.Globals.HumanPlayers);
    }

    private static void HotseatEntryRetirement()
    {
        foreach (bool two in new[] { false, true })
        {
            var f = new TurnEntryFixture(); var context = f.Context(); var w = f.World;
            w.Globals.Multiplayer = GameMode.Hotseat;
            w.Globals.HumanPlayers = two ? CivilizationSet.Only(1).With(2) : CivilizationSet.Only(1);
            w.Multiplayer.ResumeCiv = 1; w.Multiplayer.ResumeEvent = 1;
            w.Globals.Status.Scored = true; w.Globals.Year = 2020; EntryEvent(f, EventTrigger.Turn);
            using var operation = HotseatEntry(f); var step = operation.Resume(context, new());
            Equal(true, step.Interaction!.Prompt.StartsWith("Scheduled retirement", StringComparison.Ordinal));
            Equal(EndReason.None, w.PendingEndReason); Equal(false, w.Globals.Status.Won);
            Equal(0, f.EventFactories);
            step = operation.Resume(context, AcknowledgeOutcome);
            Equal(true, step.Interaction!.Prompt.StartsWith("Power history", StringComparison.Ordinal));
            Equal(EndReason.Retirement, w.PendingEndReason); Equal(true, w.Globals.Status.Won);
            step = operation.Resume(context, AcknowledgeOutcome);
            Equal(CommandStatus.Completed, step.Status); Equal(!two, operation.Quit);
            Equal(two ? 11 : 10, w.Civilizations[1].Gold); Equal(two ? 1 : 0, f.EventFactories);
            Equal(two ? CivilizationSet.Only(2) : CivilizationSet.Only(1), w.Globals.HumanPlayers); f.Consumed();
        }
        var warning = new TurnEntryFixture(); var ctx = warning.Context();
        warning.World.Globals.Multiplayer = GameMode.Hotseat; warning.World.Multiplayer.ResumeCiv = 1;
        warning.World.Multiplayer.ResumeEvent = 1; warning.World.Globals.Year = 2000;
        EntryEvent(warning, EventTrigger.Turn);
        using var warned = HotseatEntry(warning); var notice = warned.Resume(ctx, new());
        Equal(true, notice.Interaction!.Prompt.StartsWith("Retirement warning", StringComparison.Ordinal));
        Equal(CommandStatus.Completed, warned.Resume(ctx, AcknowledgeOutcome).Status);
        Equal(false, warned.Quit); Equal(11, warning.World.Civilizations[1].Gold);
        Equal(false, warning.World.Globals.Status.Won); warning.Consumed();
    }

    private static void HotseatEntryPrivateSession()
    {
        using var runtime = new SessionRuntime(new(), new(839)); var f = new TurnEntryFixture(new(runtime.Process, runtime.World));
        var e = f.Events.Library(); e.Values.Trigger = EventTrigger.Turn; e.Values.Turn = -1; e.Values.Actions.JustOnce = true;
        f.World.Globals.Multiplayer = GameMode.Hotseat;
        f.World.Globals.CivsAlive = f.World.Globals.CivsAlive.With(3);
        f.World.Civilizations[1].Government = Government.Despotism;
        f.World.Civilizations[1].Treaties[2].Embassy = true;
        f.World.Globals.Turn = 37; // V03 skips acquisition presentation during turn-zero initialization.
        f.World.Multiplayer.ResumeCiv = 1; f.World.Multiplayer.ResumeEvent = 1;
        ParticipantId recipient = default;
        runtime.RegisterCommand(new(new(1, "test.hotseat-entry", "Hotseat turn entry", AccessClass.Player, new([]), new([])),
            (_, _, _) => new(), _ => HotseatEntry(f, _ => recipient)));
        runtime.BeginClientSession(new()); var actor = SessionClient(runtime, 2); var human = SessionClient(runtime, 1);
        recipient = human.Identity.Participant;
        var command = actor.Submit(new("test.hotseat-entry", new([]))).Correlation.Command; runtime.AdvanceOne();
        Equal(CommandStatus.AwaitingInteraction, RequiredResult(actor, command).Status);
        var grant = RequiredInteraction(human, command); Equal(false, actor.Reply(grant, 0).Accepted);
        Equal(null, RequiredResult(actor, command).Interaction); Equal(false, e.Values.Actions.Consumed);
        Equal(true, human.Reply(grant, 0).Accepted); runtime.AdvanceOne(); Equal(false, human.Reply(grant, 0).Accepted);
        Equal(CommandStatus.Completed, RequiredResult(actor, command).Status); Equal(true, e.Values.Actions.Consumed); f.Consumed();
    }

    private static void HotseatEntryFailures()
    {
        var invalid = new TurnEntryFixture(); using var rejected = HotseatEntry(invalid);
        Throws<InvalidOperationException>(() => rejected.Resume(invalid.Context(), new()));
        invalid.World.Globals.Multiplayer = GameMode.Hotseat;
        Throws<InvalidOperationException>(() => rejected.Resume(invalid.Context(), new()));
        Equal((short)0, invalid.World.Globals.Turn);
        invalid.World.Globals.Multiplayer = GameMode.Tcp;
        Equal("local_game_required", new ScheduledRetirementOperation().Resume(invalid.Context(), new()).Code);
        Equal("local_game_required", new HallOfFameOperation(new(new BufferedHallStorage())).Resume(invalid.Context(), new()).Code);

        var f = new TurnEntryFixture(); var context = f.Context(); f.World.Globals.Multiplayer = GameMode.Hotseat;
        EntryEvent(f, EventTrigger.Turn);
        var text = EntryEvent(f, EventTrigger.Turn, true); text.Values.Actions.JustOnce = true;
        using var operation = HotseatEntry(f); Equal(CommandStatus.AwaitingInteraction, operation.Resume(context, new()).Status);
        operation.Dispose(); Throws<ObjectDisposedException>(() => operation.Resume(context, AcknowledgeOutcome));
        Equal((short)1, f.World.Globals.Turn); Equal(11, f.World.Civilizations[1].Gold);
        Equal(false, text.Values.Actions.Consumed); f.Consumed();

        var failed = new TurnEntryFixture(); var failedContext = failed.Context(); failed.World.Globals.Multiplayer = GameMode.Hotseat;
        EntryEvent(failed, EventTrigger.Turn);
        var wave = EntryEvent(failed, EventTrigger.Turn, true); wave.Values.Actions.PlayWaveFile = true;
        wave.Values.Actions.JustOnce = true; wave.SetString(34, new("bad.wav"));
        failed.Events.Media.FailProbe = true; failed.World.Globals.GameOptions.Sound = true;
        using var broken = HotseatEntry(failed); Throws<IOException>(() => broken.Resume(failedContext, new()));
        Equal((short)1, failed.World.Globals.Turn); Equal(11, failed.World.Civilizations[1].Gold);
        Equal(false, wave.Values.Actions.Consumed);
        Throws<InvalidOperationException>(() => broken.Resume(failedContext, AcknowledgeOutcome)); failed.Consumed();
    }
}
