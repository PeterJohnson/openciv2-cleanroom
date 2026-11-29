using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // N04 §4 and S02: replace the actual turn-entry child without replaying its prefix.
    private static HotseatTurnEntryOperation RestoreHotseatEntry(TurnEntryFixture f, HotseatTurnEntryState saved,
        Func<EmissaryIntelligence, InteractionSpec>? intelligence = null) =>
        HotseatTurnEntryOperation.Restore(f.Global.Turn, () => { ++f.EventFactories; return f.Events.Triggers; },
            new(new BufferedHallStorage()), c => new((ulong)c), saved, intelligence);

    private static void HotseatEntryCheckpointPasses()
    {
        for (int target = 0; target < EntryTriggers.Length; ++target)
        {
            var f = new TurnEntryFixture(); var w = f.World;
            w.Globals.Multiplayer = GameMode.Hotseat;
            int effects = 0, publications = 0, globals = 0;
            var context = f.Context() with
            {
                Effect = (name, _) => { if (name == "scenario.trigger.completed") ++effects; if (name == "turn.global.advanced") ++globals; },
                Publish = () => ++publications
            };
            foreach (var kind in EntryTriggers)
            {
                var e = EntryEvent(f, kind, true); e.Values.Actions.ChangeMoney = e.Values.Actions.JustOnce = true;
                e.Values.MoneyReceiverCiv = 1; e.Values.MoneyAmount = 1;
            }
            w.Civilizations[1].WondersByGroup[0] = 7;
            var op = HotseatEntry(f); var result = op.Resume(context, new());
            for (int pass = 0; pass < EntryTriggers.Length; ++pass)
            {
                Equal(CommandStatus.AwaitingInteraction, result.Status);
                Equal(EntryTriggers[pass].ToString(), result.Interaction!.Prompt); Equal(11 + pass, w.Civilizations[1].Gold);
                if (pass == target)
                {
                    var saved = op.Capture(); Equal(pass + 6, saved.Stage); op.Dispose();
                    w.Events.Collection.Restore(w.Events.Collection.Capture());
                    w.Civilizations[1].WondersByGroup[0] = 99;
                    w.Events.Loaded = false; w.Multiplayer.ResumeCiv = 3; w.Multiplayer.ResumeEvent = 0;
                    w.Globals.HumanPlayers = default; // Neither the entry gate nor its selected roster check repeats.
                    w.Globals.Multiplayer = GameMode.SinglePlayer;
                    var before = NativeWorldCodec.Encode(w, f.Events.Data.Process);
                    int oldEffects = effects, oldPublications = publications, texts = f.Events.Texts.Count;
                    op = RestoreHotseatEntry(f, saved);
                    Sequence(before, NativeWorldCodec.Encode(w, f.Events.Data.Process));
                    Equal(oldEffects, effects); Equal(oldPublications, publications); Equal(texts, f.Events.Texts.Count);
                    Equal(result.Interaction, op.Resume(context, new()).Interaction);
                    Equal((short)1, w.Globals.Turn); Equal(7, w.HumanWonders.Minimum[0]);
                }
                result = op.Resume(context, AcknowledgeOutcome);
            }
            using (op)
            {
                Equal(CommandStatus.Completed, result.Status); Equal(14, w.Civilizations[1].Gold);
                Equal(4, effects); Equal(2, f.EventFactories); Equal(1, globals);
                var saved = op.Capture(); int oldPublications = publications;
                using var done = RestoreHotseatEntry(f, saved);
                Equal(result, done.Resume(context, new())); Equal(oldPublications, publications);
                Equal(4, effects); Equal(2, f.EventFactories); Equal(1, globals);
            }
            f.Consumed();
        }
    }

    private static void HotseatEntryCheckpointChildren()
    {
        var f = new TurnEntryFixture(); var w = f.World; var entry = CreationDispatchEvent(f.Events);
        entry.Values.Trigger = EventTrigger.Turn; entry.Values.Turn = -1;
        w.Globals.Multiplayer = GameMode.Hotseat; w.Globals.Turn = 10; w.Multiplayer.ResumeCiv = 1; w.Multiplayer.ResumeEvent = 1;
        uint token = f.Events.Data.Process.Tokens.NextUnit; int gold = w.Civilizations[1].Gold, prepared = 0;
        var context = f.Context();
        InteractionSpec Intelligence(EmissaryIntelligence _) { ++prepared; return new("Retained hotseat intelligence", new(1), null, new([0])); }
        var op = new HotseatTurnEntryOperation(f.Global.Turn, () => f.Events.Triggers,
            new(new BufferedHallStorage()), c => new((ulong)c), "entry", Intelligence);
        Equal(CommandStatus.AwaitingInteraction, op.Resume(context, new()).Status);
        var prompt = op.Resume(context, new(OperationInputKind.Choice, 2)).Interaction!;
        Equal("Retained hotseat intelligence", prompt.Prompt); Equal(1, prepared);
        var saved = op.Capture(); op.Dispose();
        w.Events.Collection.Restore(w.Events.Collection.Capture()); entry = w.Events.Collection.Find(entry.Identity)!;
        var before = NativeWorldCodec.Encode(w, f.Events.Data.Process); var random = f.Events.Contact.F.T.T.Random.Capture();
        using var restored = RestoreHotseatEntry(f, saved, _ => throw new InvalidOperationException("Repeated intelligence preparation"));
        Sequence(before, NativeWorldCodec.Encode(w, f.Events.Data.Process)); Equal(random, f.Events.Contact.F.T.T.Random.Capture());
        Equal(prompt, restored.Resume(context, new()).Interaction); Equal(1, prepared);
        Equal(gold, w.Civilizations[1].Gold); Equal(token + 1, f.Events.Data.Process.Tokens.NextUnit);
        Equal(CommandStatus.AwaitingInteraction, restored.Resume(context, AcknowledgeOutcome).Status);
        Equal("after creation", restored.Resume(context, new(OperationInputKind.Choice, 1)).Interaction!.Prompt);
        Equal(gold + 7, w.Civilizations[1].Gold); Equal(false, entry.Values.Actions.Consumed);
        var text = restored.Capture(); restored.Dispose();
        using var tail = RestoreHotseatEntry(f, text);
        Equal(CommandStatus.Completed, tail.Resume(context, AcknowledgeOutcome).Status);
        Equal(true, entry.Values.Actions.Consumed); Equal(token + 1, f.Events.Data.Process.Tokens.NextUnit); f.Consumed();

        var g = new TurnEntryFixture(); var grant = g.Events.Library();
        grant.Values.Trigger = EventTrigger.Turn; grant.Values.Turn = -1; grant.Values.Actions.JustOnce = true;
        g.World.Globals.Multiplayer = GameMode.Hotseat; g.World.Globals.CivsAlive = g.World.Globals.CivsAlive.With(3);
        g.World.Civilizations[1].Government = Government.Despotism; g.World.Civilizations[1].Treaties[2].Embassy = true;
        g.World.Globals.Turn = 37; g.World.Multiplayer.ResumeCiv = 1; g.World.Multiplayer.ResumeEvent = 1;
        using var initial = HotseatEntry(g); var choice = initial.Resume(g.Context(), new()).Interaction;
        var retained = initial.Capture(); initial.Dispose();
        using var continued = RestoreHotseatEntry(g, retained);
        Equal(choice, continued.Resume(g.Context(), new()).Interaction);
        Equal(CommandStatus.Completed, continued.Resume(g.Context(), AcknowledgeOutcome).Status);
        Equal(true, grant.Values.Actions.Consumed); g.Consumed();
    }

    private static void HotseatEntryCheckpointBoundaries()
    {
        foreach (bool noHumans in new[] { false, true })
        {
            var f = new TurnEntryFixture(); var w = f.World; w.Globals.Multiplayer = GameMode.Hotseat;
            w.Events.Loaded = false;
            if (noHumans) w.Globals.HumanPlayers = default;
            using var initial = HotseatEntry(f); var start = initial.Capture();
            using var active = RestoreHotseatEntry(f, start); Equal(0, f.EventFactories);
            var result = active.Resume(f.Context(), new());
            var saved = active.Capture(); active.Dispose();
            if (noHumans)
            {
                Equal(4, saved.Stage); Equal(CommandStatus.AwaitingInteraction, result.Status);
                foreach (var bad in new[] { saved with { Stage = 5 }, saved with { Completed = true },
                    saved with { Quit = true }, saved with { NoHumans = saved.NoHumans! with { Prompt = "Changed notice" } } })
                { Throws<ArgumentException>(() => RestoreHotseatEntry(f, bad)); }
                w.Globals.HumanPlayers = CivilizationSet.Only(1); w.Globals.Multiplayer = GameMode.SinglePlayer;
                using var notice = RestoreHotseatEntry(f, saved);
                Equal(result, notice.Resume(f.Context(), new()));
                result = notice.Resume(f.Context(), AcknowledgeOutcome); Equal(true, notice.Quit);
                saved = notice.Capture(); Equal(5, saved.Stage);
            }
            else { Equal(6, saved.Stage); }
            using var done = RestoreHotseatEntry(f, saved);
            Equal(result, done.Resume(f.Context(), new())); Equal(noHumans, done.Quit);
            Equal((short)1, w.Globals.Turn); Equal(0, f.EventFactories); f.Consumed();
        }
        var failed = new TurnEntryFixture(); failed.World.Globals.Multiplayer = GameMode.Hotseat;
        failed.World.Globals.Turn = 3; failed.World.Globals.BarbarianActivity = 2;
        failed.World.Globals.WarmingCounter = 11; failed.World.Globals.PollutedTiles = 10;
        failed.Global.FailPresentation = true; EntryEvent(failed, EventTrigger.Turn, true);
        using var broken = HotseatEntry(failed); Equal(CommandStatus.AwaitingInteraction, broken.Resume(failed.Context(), new()).Status);
        var state = broken.Capture(); Equal(true, state.Failure.Length != 0); broken.Dispose();
        using var resumed = RestoreHotseatEntry(failed, state);
        var end = resumed.Resume(failed.Context(), AcknowledgeOutcome);
        Equal(CommandStatus.Failed, end.Status); Equal(state.Failure, end.Code); Equal((short)4, failed.World.Globals.Turn);
        using var terminal = RestoreHotseatEntry(failed, resumed.Capture()); Equal(end, terminal.Resume(failed.Context(), new())); failed.Consumed();
    }

    private static void HotseatEntryCheckpointValidation()
    {
        var f = new TurnEntryFixture(); f.World.Globals.Multiplayer = GameMode.Hotseat;
        EntryEvent(f, EventTrigger.Turn, true);
        using var initial = HotseatEntry(f); var start = initial.Capture(); initial.Resume(f.Context(), new()); var saved = initial.Capture();
        foreach (var bad in new[]
        {
            saved with { Stage = 0 }, saved with { Stage = 5 }, saved with { Stage = 7 }, saved with { Trigger = null },
            saved with { Call = "other" }, saved with { Failure = null! }, saved with { Completed = true }, saved with { Quit = true },
            saved with { NoHumans = new("Unexpected", null, null, new([0])) },
            start with { Failure = "unexpected" }, start with { Quit = true }, start with { Completed = true }, start with { Call = "" }
        }) { Throws<ArgumentException>(() => RestoreHotseatEntry(f, bad)); }
        Equal(1, f.EventFactories); initial.Dispose(); Throws<ObjectDisposedException>(() => initial.Capture()); f.Consumed();
        var retirement = new TurnEntryFixture(); retirement.World.Globals.Multiplayer = GameMode.Hotseat;
        retirement.World.Multiplayer.ResumeCiv = 1; retirement.World.Globals.Year = 2020; retirement.World.Globals.Status.Scored = true;
        using var report = HotseatEntry(retirement);
        Equal(CommandStatus.AwaitingInteraction, report.Resume(retirement.Context(), new()).Status);
        Equal(false, report.CanCapture); Throws<InvalidOperationException>(() => report.Capture());
        report.Resume(retirement.Context(), AcknowledgeOutcome);
        Equal(CommandStatus.Completed, report.Resume(retirement.Context(), AcknowledgeOutcome).Status);
        var quit = report.Capture(); Equal(3, quit.Stage); Equal(true, quit.Quit);
        using var completed = RestoreHotseatEntry(retirement, quit); Equal(true, completed.Quit); retirement.Consumed();
    }
}
