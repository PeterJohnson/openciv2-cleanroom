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
    private static InteractionSpec CompletionIntelligence(EmissaryIntelligence _) =>
        new("Authored intelligence page", new(1), null, new([0]));

    // S03 §3 / V03 §§5–6,9: prepared private pages survive without redoing the completion prefix.
    private static void ResearchCompletionSessionPages()
    {
        foreach (bool initial in new[] { false, true })
        {
            OperationInput[] inputs = [new(), new(OperationInputKind.Choice, 100), new(OperationInputKind.Choice, 200),
                new(OperationInputKind.Choice, 1002), new(OperationInputKind.Choice, 1), new(OperationInputKind.Choice, 0),
                new(OperationInputKind.Choice, 2), new(OperationInputKind.Choice, 0), new(OperationInputKind.Choice, 1001),
                new(OperationInputKind.Choice, 0), new(OperationInputKind.Choice, 0), new(OperationInputKind.Choice, initial ? 1 : 0)];
            for (int boundary = 0; boundary < inputs.Length; ++boundary)
            {
                var f = new ResearchFlowFixture(retainGrants: true); f.Enable(0, 1, 54);
                f.World.Civilizations[1].Researching = (short)(initial ? -1 : 54);
                f.World.Civilizations[1].ResearchProgress = 123;
                f.Rules.Definitions.Units[2] = f.Rules.Definitions.Units[2] with { Prerequisite = (AdvanceReference)1 };
                var context = SelectionContext(f.World, f.Grant.Data.Process, f.Random);
                using var original = new ResearchCompletionOperation(f.Flow.Complete(1, 0, "complete"), new(1), CompletionIntelligence);
                foreach (var input in inputs.Take(boundary)) Equal(CommandStatus.AwaitingInteraction, original.Resume(context, input).Status);
                var saved = original.Capture();
                if (saved.Prepared is { } prompt)
                {
                    Equal(new ParticipantId(1), prompt.Recipient);
                    Equal(false, prompt.Choices.Contains(-1));
                    Equal(saved.Completion.Selection?.Choice is null, prompt.Cancellable);
                }
                f.Rules.Definitions.Advances[1] = f.Rules.Definitions.Advances[1] with { Identity = new("changed", "Changed after preparation") };
                var g = RestoreCompletionFixture(f); var restoredContext = SelectionContext(g.World, g.Grant.Data.Process, g.Random);
                using var resumed = ResearchCompletionOperation.Restore(g.Flow, saved, _ => throw new InvalidOperationException("Unexpected intelligence preparation"));
                Equal(saved, resumed.Capture()); Equal(0, g.Order.Count); Equal(0, g.Grant.Order.Count); SameCompletionWorld(f, g);
                if (boundary != 0)
                {
                    Equal(saved.Prepared, resumed.Resume(restoredContext, new()).Interaction);
                    Equal(0, g.Order.Count); Equal(0, g.Grant.Order.Count); SameCompletionWorld(f, g);
                }
                OperationStep? result = null;
                foreach (var input in inputs.Skip(boundary))
                {
                    result = original.Resume(context, input);
                    Equal(result, resumed.Resume(restoredContext, input)); SameCompletionWorld(f, g);
                    if (original.CanCapture) Equal(original.Capture(), resumed.Capture());
                }
                Equal(CommandStatus.Completed, result!.Status);
                Equal(new CommandValue.Integer(initial ? 0 : 54), result.Result![0].Value);
                Equal((short)(initial ? 1 : 0), g.World.Civilizations[1].Researching);
                Equal((short)0, g.World.Civilizations[1].ResearchProgress); Equal((byte)1, g.World.Civilizations[1].NumAdvances);
                Equal(result, resumed.Resume(restoredContext, new(OperationInputKind.Cancel))); Equal(false, resumed.CanCapture);
            }
        }
    }

    private static void ResearchCompletionSessionGrants()
    {
        foreach (bool library in new[] { false, true })
            foreach (bool intelligence in new[] { false, true })
            {
                var choices = library ? Array.Empty<Choice>() : [Choice.Create(new("V03.emissary", "complete/grant"),
                    new SamplingLaw.SecondaryRange(0, 2), ChoiceCode.Secondary(0))];
                var f = new ResearchFlowFixture(new GrantFixture(choices), retainGrants: true); f.Enable(0, 1, 54);
                f.World.Civilizations[2].Researching = 54; f.Retained!.FailClose = !library;
                if (library)
                {
                    f.Grant.Data.AddCity(0, 1, new(10, 8)); f.World.Civilizations[1].CityCount = 1;
                    f.World.Globals.WonderCity[WonderIds.GreatLibrary] = 0;
                    f.World.Civilizations[3].Advances = f.World.Civilizations[3].Advances.With(54);
                    f.World.Globals.AdvanceKnownBy[54] = CivilizationSet.Only(3);
                }
                var core = f.Flow.Complete(2, 0, "complete");
                // Direct core branch fixture, as in the grant checkpoint cases; session replies below use offered values.
                if (!library && intelligence) { core.Resume(); core.Resume(new(2)); }
                int preparations = 0, effects = 0, restoredEffects = 0;
                var context = SelectionContext(f.World, f.Grant.Data.Process, f.Random) with { Effect = (_, _) => ++effects };
                using var original = new ResearchCompletionOperation(core, new(7), visit => { ++preparations; return CompletionIntelligence(visit); });
                var first = original.Resume(context, new()); Equal(CommandStatus.AwaitingInteraction, first.Status);
                Equal(new ParticipantId(7), first.Interaction!.Recipient);
                var saved = original.Capture(); Equal(!library && intelligence ? 1 : 0, preparations);
                if (library) f.World.Globals.WonderCity[WonderIds.GreatLibrary] = -1;
                var g = RestoreCompletionFixture(f);
                var restoredContext = SelectionContext(g.World, g.Grant.Data.Process, g.Random) with { Effect = (_, _) => ++restoredEffects };
                using var resumed = ResearchCompletionOperation.Restore(g.Flow, saved, _ => throw new InvalidOperationException("Prepared report must be reused"));
                Equal(first, resumed.Resume(restoredContext, new())); Equal(saved, resumed.Capture());
                Equal(0, g.Order.Count); Equal(0, g.Grant.Order.Count); SameCompletionWorld(f, g);
                var result = first;
                for (int step = 0; step < 10 && result.Status == CommandStatus.AwaitingInteraction; ++step)
                {
                    // Cancellation closes intelligence, refuses an emissary, and declines government change.
                    var input = new OperationInput(OperationInputKind.Cancel);
                    result = original.Resume(context, input); Equal(result, resumed.Resume(restoredContext, input)); SameCompletionWorld(f, g);
                }
                Equal(library ? CommandStatus.Completed : CommandStatus.Failed, result.Status);
                Equal(library ? "" : "research_completion_presentation_failed", result.Code);
                Equal(new CommandValue.Integer(54), result.Result![0].Value);
                Equal((byte)1, g.World.Civilizations[2].NumAdvances); Equal(1, effects); Equal(1, restoredEffects);
                Equal(result, resumed.Resume(restoredContext, new())); Equal(1, restoredEffects);
                f.Grant.Random.RequireChoicesConsumed(); g.Grant.Random.RequireChoicesConsumed();
            }
    }

    private static void ResearchCompletionSessionRouting()
    {
        using var runtime = new SessionRuntime(new(), new(281));
        var f = new ResearchFlowFixture(new GrantFixture(new RevelationFixture(runtime.Process, runtime.World)), retainGrants: true);
        f.Enable(0, 1, 54); f.World.Civilizations[1].Researching = 54; f.World.Civilizations[1].ResearchProgress = 123;
        ParticipantId seat = default;
        runtime.RegisterCommand(new(new(1, "test.editor-completion", "Authored completion", AccessClass.Player, new([]), new([new("advance")])),
            (_, _, _) => new(), _ => new ResearchCompletionOperation(f.Flow.Complete(1, 0, "complete"), seat, CompletionIntelligence)));
        runtime.BeginClientSession(new()); var actor = SessionClient(runtime); var other = SessionClient(runtime, 2); seat = actor.Identity.Participant;
        var command = actor.Submit(new("test.editor-completion", new([]))).Correlation.Command; runtime.AdvanceOne();
        var first = RequiredInteraction(actor, command); Equal(false, other.Reply(first, 0).Accepted);
        Equal(false, actor.Cancel(command).Accepted); Equal(false, actor.Reply(first, -1).Accepted);
        Equal(true, actor.Reply(first, 100).Accepted); runtime.AdvanceOne();
        Equal(true, actor.Cancel(command).Accepted); runtime.AdvanceOne();
        var choice = RequiredInteraction(actor, command); Equal(false, actor.Reply(first, 0).Accepted);
        Equal(true, actor.Reply(choice, 0).Accepted); runtime.AdvanceOne();
        var government = RequiredInteraction(actor, command); Equal(false, other.Reply(government, 1).Accepted);
        Equal(false, actor.Reply(choice, 1).Accepted); Equal(true, actor.Cancel(command).Accepted); runtime.AdvanceOne();
        var result = RequiredResult(actor, command); Equal(CommandStatus.Completed, result.Status);
        Equal(new CommandValue.Integer(54), result.Result[0].Value);
        Equal((short)0, f.World.Civilizations[1].Researching); Equal((short)0, f.World.Civilizations[1].ResearchProgress);
        Equal(true, f.World.Civilizations[1].Advances.Contains(54)); Equal(Government.Despotism, f.World.Civilizations[1].Government);
    }

    private static void ResearchCompletionSessionValidation()
    {
        var f = new ResearchFlowFixture(retainGrants: true); f.Enable(0, 1, 54); f.World.Civilizations[1].Researching = 54;
        var context = SelectionContext(f.World, f.Grant.Data.Process, f.Random);
        using var original = new ResearchCompletionOperation(f.Flow.Complete(1, 0, "complete"), new(1), CompletionIntelligence);
        var initial = original.Capture(); original.Resume(context, new()); var saved = original.Capture();
        foreach (var bad in new[]
        {
            initial with { Completion = initial.Completion with { Source = 1 } }, initial with { Prepared = saved.Prepared },
            initial with { Recipient = default }, saved with { Recipient = new(2) }, saved with { Prepared = null },
            saved with { Prepared = saved.Prepared! with { Choices = new([999]) } },
            saved with { Prepared = saved.Prepared! with { Options = new([]) } },
            saved with { Prepared = saved.Prepared! with { Options = new([new(0, "wrong")]) } },
            saved with { Prepared = saved.Prepared! with { Cancellable = true } },
            saved with { Prepared = saved.Prepared! with { Prompt = " " } },
            saved with { Prepared = saved.Prepared! with { DefaultChoice = 0 } },
            saved with { Prepared = saved.Prepared! with { Target = new CommandValue.Integer(1) } },
            saved with { Prepared = saved.Prepared! with { Deadline = 1 } },
            saved with { Prepared = saved.Prepared! with { TextInput = new("unexpected", "", 10, 0) } }
        }) Throws<ArgumentException>(() => ResearchCompletionOperation.Restore(f.Flow, bad, CompletionIntelligence));
        original.Resume(context, new(OperationInputKind.Choice, 0)); var government = original.Capture();
        Throws<ArgumentException>(() => ResearchCompletionOperation.ValidateState(government with { Prepared = government.Prepared! with { Choices = new([0]) } }));
        Throws<ArgumentException>(() => ResearchCompletionOperation.ValidateState(government with { Prepared = government.Prepared! with { Cancellable = false } }));
        original.Dispose(); Equal(false, original.CanCapture); Throws<InvalidOperationException>(() => original.Capture());
        Throws<ObjectDisposedException>(() => original.Resume(context, new()));
    }

    private static void ResearchCompletionSessionLifecycle()
    {
        foreach (var input in new[] { OperationInputKind.Cancel, OperationInputKind.Timeout })
        {
            var f = new ResearchFlowFixture(retainGrants: true); f.Enable(0, 54); f.World.Civilizations[1].Researching = 54;
            var before = NativeWorldCodec.Encode(f.World, f.Grant.Data.Process); var rng = f.Random.Capture(); var grantRng = f.Grant.Random.Capture();
            var context = SelectionContext(f.World, f.Grant.Data.Process, f.Random) with { Effect = (_, _) => throw new InvalidOperationException("Cancelled effect") };
            using var op = new ResearchCompletionOperation(f.Flow.Complete(1, 0, "complete"), new(1), CompletionIntelligence);
            var result = op.Resume(context, new(input)); Equal(CommandStatus.Cancelled, result.Status);
            Equal(result, op.Resume(context, new())); Equal(false, op.CanCapture); Equal(0, f.Order.Count); Equal(0, f.Grant.Order.Count);
            BytesEqual(before, NativeWorldCodec.Encode(f.World, f.Grant.Data.Process)); Equal(rng, f.Random.Capture()); Equal(grantRng, f.Grant.Random.Capture());
        }
        foreach (bool fail in new[] { false, true })
        {
            var f = new ResearchFlowFixture(retainGrants: true); f.Enable(0, 54); f.World.Civilizations[1].Researching = 54;
            var context = SelectionContext(f.World, f.Grant.Data.Process, f.Random);
            using var op = new ResearchCompletionOperation(f.Flow.Complete(1, 0, "complete"), new(1), CompletionIntelligence);
            f.OnCompleted = () =>
            {
                Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture());
                Throws<InvalidOperationException>(() => op.Resume(context, new()));
                if (fail) throw new InvalidOperationException("Authored completion failure");
            };
            if (fail)
            {
                Throws<InvalidOperationException>(() => op.Resume(context, new())); Equal(false, op.CanCapture);
                Throws<InvalidOperationException>(() => op.Capture()); Throws<InvalidOperationException>(() => op.Resume(context, new()));
            }
            else { Equal(CommandStatus.AwaitingInteraction, op.Resume(context, new()).Status); Equal(true, op.CanCapture); }
            Equal(true, f.World.Civilizations[1].Advances.Contains(54)); Equal((short)-1, f.World.Civilizations[1].Researching);
        }
    }
}
