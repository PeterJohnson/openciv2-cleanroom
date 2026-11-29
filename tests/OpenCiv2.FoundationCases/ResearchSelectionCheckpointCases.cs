using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static (NativeWorldState State, GameplayRandom Random, ResearchFlowFixture Effects) SelectionWorld(ResearchFlowFixture f)
    {
        var state = NativeWorldCodec.Decode(NativeWorldCodec.Encode(f.World, f.Grant.Data.Process));
        var random = new GameplayRandom(1, f.Random.Context);
        random.Restore(f.Random.Capture(), 1_000_000);
        return (state, random, new ResearchFlowFixture());
    }
    // V03 §§5–6 / S03 §6: snapshots retain the actual recommendation and nested goal state.
    private static void ResearchSelectionCheckpointChoices()
    {
        foreach (int forced in new[] { 0, 1 })
        {
            var f = new ResearchFlowFixture(); f.Enable(0, 1, 2, 89);
            f.World.Globals.GameOptions.Advice = true;
            using var original = f.Select(forced);
            var initial = original.Capture(); var unstarted = SelectionWorld(f);
            using var begin = ResearchSelection.Restore(unstarted.State.World, unstarted.State.Process.Rules, unstarted.Random, unstarted.Effects, initial);
            Equal(initial, begin.Capture()); Equal(0UL, unstarted.Random.Draws);
            Equal(original.ResumeDecision(), begin.ResumeDecision()); Equal(f.Random.Capture(), unstarted.Random.Capture());
            var saved = original.Capture(); ulong draws = f.Random.Draws;
            var choice = saved.Choice!; int selected = choice.Options[0].Identity;
            // An accepted old option is not revalidated against subsequently changed definitions.
            f.Rules.Definitions.Advances[selected] = f.Rules.Definitions.Advances[selected] with { Enabled = false };
            var restored = SelectionWorld(f);
            using var resumed = ResearchSelection.Restore(restored.State.World, restored.State.Process.Rules, restored.Random, restored.Effects, saved);
            Equal(saved, resumed.Capture()); Equal(choice, resumed.ResumeDecision()); Equal(choice, resumed.ResumeDecision());
            Equal(0, restored.Effects.Order.Count); Equal(draws, restored.Random.Draws);
            Equal(null, original.ResumeDecision(new(selected))); Equal(null, resumed.ResumeDecision(new(selected)));
            Equal((short)selected, restored.State.World.Civilizations[1].Researching);
            Sequence(NativeWorldCodec.Encode(f.World, f.Grant.Data.Process), NativeWorldCodec.Encode(restored.State.World, restored.State.Process));
            Equal(original.Capture(), resumed.Capture()); Equal(draws, restored.Random.Draws);
            using var terminal = ResearchSelection.Restore(restored.State.World, restored.State.Process.Rules, restored.Random, restored.Effects, resumed.Capture());
            int notices = restored.Effects.Order.Count; Equal(null, terminal.ResumeDecision(new(-1))); Equal(notices, restored.Effects.Order.Count);
        }
        var empty = new ResearchFlowFixture(); using var noOptions = empty.Select(1);
        Equal(null, noOptions.ResumeDecision()); Equal(-1, noOptions.Result); ResearchSelection.ValidateState(noOptions.Capture());
    }
    private static void ResearchSelectionCheckpointGoalPages()
    {
        ResearchReply?[] replies = [null, new(0, 2), new(0, 2), new(2, 1), new(1), new(0), new(2), new(0), new(1, 1), new(0), new(1)];
        for (int boundary = 0; boundary <= replies.Length; ++boundary)
        {
            var f = new ResearchFlowFixture(); f.Enable(0, 1);
            f.Rules.Definitions.Units[2] = f.Rules.Definitions.Units[2] with { Prerequisite = (AdvanceReference)1 };
            using var original = f.Select(1);
            foreach (var reply in replies.Take(boundary)) { original.ResumeDecision(reply); }
            var saved = original.Capture(); var target = SelectionWorld(f);
            using var resumed = ResearchSelection.Restore(target.State.World, target.State.Process.Rules, target.Random, target.Effects, saved);
            Equal(saved, resumed.Capture()); Equal(original.Decision, resumed.Decision); Equal(0, target.Effects.Order.Count);
            foreach (var reply in replies.Skip(boundary))
            {
                Equal(original.ResumeDecision(reply), resumed.ResumeDecision(reply));
                Equal(original.Capture(), resumed.Capture()); Equal(f.Random.Capture(), target.Random.Capture());
                Sequence(NativeWorldCodec.Encode(f.World, f.Grant.Data.Process), NativeWorldCodec.Encode(target.State.World, target.State.Process));
            }
            Equal(true, resumed.Finished); Equal(1, resumed.Result); Equal(false, target.State.World.Civilizations[1].Advances.Contains(1));
        }
    }
    private static void ResearchSelectionCheckpointRejection()
    {
        var f = new ResearchFlowFixture(); f.Enable(0, 1);
        using var operation = f.Select(1); var initial = operation.Capture(); operation.ResumeDecision(); var saved = operation.Capture();
        var choice = saved.Choice!;
        foreach (var bad in new[]
        {
            initial with { Started = true }, initial with { Finished = true }, initial with { Result = 0 },
            saved with { Civilization = 8 }, saved with { Call = "" }, saved with { Recommendation = 100 },
            saved with { Finished = true }, saved with { Choice = null }, saved with { Started = false },
            saved with { Choice = choice with { Civilization = 2 } }, saved with { Choice = choice with { Recommendation = -1 } },
            saved with { Choice = choice with { Options = new([]) } },
            saved with { Choice = choice with { Options = new([choice.Options[0], choice.Options[0]]) } },
            saved with { Choice = choice with { Options = new([new(89, "Future", 0)]) } },
            saved with { Choice = choice with { Options = new([new(1, "Ordinary", 1)]) } }
        }) { Throws<ArgumentException>(() => ResearchSelection.ValidateState(bad)); }
        operation.ResumeDecision(new(0, 2)); var goal = operation.Capture();
        Throws<ArgumentException>(() => ResearchSelection.ValidateState(goal with { Goal = goal.Goal! with { OtherCivilization = 2 } }));
        Throws<ArgumentException>(() => ResearchSelection.ValidateState(goal with { Goal = goal.Goal! with { Civilization = 2 } }));
        operation.ResumeDecision(new(-1)); operation.ResumeDecision(new(1, 1)); var page = operation.Capture();
        Throws<ArgumentException>(() => ResearchSelection.ValidateState(page with { Encyclopedia = page.Encyclopedia! with { Topic = ResearchTopic.Unit } }));
        operation.Dispose(); Equal(false, operation.CanCapture); Throws<InvalidOperationException>(() => operation.Capture());
        var guarded = new ResearchFlowFixture(); guarded.Enable(0); guarded.World.Globals.GameOptions.Advice = true;
        using var selection = guarded.Select();
        guarded.OnAdvice = () =>
        {
            Equal(false, selection.CanCapture); Throws<InvalidOperationException>(() => selection.Capture());
            Throws<InvalidOperationException>(() => selection.ResumeDecision());
        };
        selection.ResumeDecision(); Equal(true, selection.CanCapture);
        guarded.OnSelected = () => throw new InvalidOperationException("Authored selected presentation failure");
        Throws<InvalidOperationException>(() => selection.ResumeDecision(new(0)));
        Equal((short)0, guarded.World.Civilizations[1].Researching); Equal(false, selection.CanCapture);
        Throws<InvalidOperationException>(() => selection.ResumeDecision()); Throws<InvalidOperationException>(() => selection.Capture());
    }
    private static void ResearchSelectionEditorSession()
    {
        using var runtime = new SessionRuntime(new(), new(280));
        var f = new ResearchFlowFixture(new GrantFixture(new RevelationFixture(runtime.Process, runtime.World))); f.Enable(0, 1, 2);
        f.World.Globals.Turn = 0; f.World.Multiplayer.Saved.AutoplayActive = true;
        f.World.Civilizations[2].Researching = 73; f.World.Civilizations[2].ResearchProgress = 123;
        ParticipantId seat = default;
        runtime.RegisterCommand(new(new(1, "test.editor-research", "Authored editor selection", AccessClass.Player, new([]), new([new("advance")])),
            (_, _, _) => new(), _ => new ResearchSelectionOperation(new(f.World, f.Rules, f.Random, f, 2, 1, "editor"), seat)));
        runtime.BeginClientSession(new()); var actor = SessionClient(runtime); var other = SessionClient(runtime, 2); seat = actor.Identity.Participant;
        var command = actor.Submit(new("test.editor-research", new([]))).Correlation.Command; runtime.AdvanceOne();
        var first = RequiredInteraction(actor, command); Equal(false, other.Reply(first, 1).Accepted);
        Equal(false, actor.Cancel(command).Accepted); Equal(false, actor.Reply(first, -2).Accepted);
        Equal(true, actor.Reply(first, 100).Accepted); runtime.AdvanceOne();
        Equal(true, actor.Cancel(command).Accepted); runtime.AdvanceOne();
        Equal((short)73, f.World.Civilizations[2].Researching);
        var choice = RequiredInteraction(actor, command); Equal(false, actor.Reply(first, -1).Accepted);
        Equal(true, actor.Reply(choice, -1).Accepted); runtime.AdvanceOne();
        Equal(CommandStatus.Completed, RequiredResult(actor, command).Status);
        Equal((short)-1, f.World.Civilizations[2].Researching); Equal((short)123, f.World.Civilizations[2].ResearchProgress);
        Equal(false, f.World.Civilizations[2].Advances.Contains(1)); Equal(0, f.AdviceNotices.Count);
    }
    private static void ResearchSelectionEditorPreparedCheckpoint()
    {
        foreach (bool page in new[] { false, true })
        {
            var f = new ResearchFlowFixture(); f.Enable(0, 1); f.World.Civilizations[1].Researching = 73;
            var context = SelectionContext(f.World, f.Grant.Data.Process, f.Random);
            using var original = new ResearchSelectionOperation(f.Select(1), new(1));
            ResearchSelectionOperation.ValidateState(original.Capture());
            var first = original.Resume(context, new());
            if (page) first = original.Resume(context, new(OperationInputKind.Choice, 1001));
            var saved = original.Capture();
            f.Rules.Definitions.Advances[1] = f.Rules.Definitions.Advances[1] with { Identity = new("new", "Changed after prompt preparation") };
            var target = SelectionWorld(f); var targetContext = SelectionContext(target.State.World, target.State.Process, target.Random);
            using var resumed = ResearchSelectionOperation.Restore(target.State.World, target.State.Process.Rules, target.Random, target.Effects, saved);
            Equal(saved, resumed.Capture()); Equal(first.Interaction, resumed.Resume(targetContext, new()).Interaction);
            Equal(0, target.Effects.Order.Count); Equal(f.Random.Capture(), target.Random.Capture());
            if (page)
            {
                Equal(original.Resume(context, new(OperationInputKind.Choice, 0)), resumed.Resume(targetContext, new(OperationInputKind.Choice, 0)));
                Equal(true, resumed.Capture().Prepared!.Options.Any(o => o.Label.Contains("Changed after prompt preparation", StringComparison.Ordinal)));
            }
            var result = original.Resume(context, new(OperationInputKind.Choice, 1));
            Equal(result, resumed.Resume(targetContext, new(OperationInputKind.Choice, 1))); Equal(CommandStatus.Completed, result.Status);
            Equal(result, resumed.Resume(targetContext, new(OperationInputKind.Choice, -1))); Equal(false, resumed.CanCapture);
            Sequence(NativeWorldCodec.Encode(f.World, f.Grant.Data.Process), NativeWorldCodec.Encode(target.State.World, target.State.Process));
            foreach (var bad in new[]
            {
                saved with { Prepared = null }, saved with { Recipient = new(2) }, saved with { Selection = saved.Selection with { Forced = 0 } },
                saved with { Prepared = saved.Prepared! with { Choices = new([999]) } },
                saved with { Prepared = saved.Prepared! with { Cancellable = !saved.Prepared.Cancellable } },
                saved with { Prepared = saved.Prepared! with { Deadline = 1 } }
            }) { Throws<ArgumentException>(() => ResearchSelectionOperation.ValidateState(bad)); }
        }
    }
    private static OperationContext SelectionContext(OpenCiv2.Core.State.GameState world, OpenCiv2.Core.State.ProcessContext process, GameplayRandom random) =>
        new(world, process, random, new PresentationRandom(1, "selection"), new(new(1), new(1)), default, (_, _) => { }, () => { });
}
