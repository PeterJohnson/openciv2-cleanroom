using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // P08 / V03 §§5–6: navigation carries rule identity, never a translated label.
    private static void ResearchReferenceTargets()
    {
        foreach (var (kind, first, last) in new[] { (EncyclopediaSubjectKind.Advance, 0, 99),
            (EncyclopediaSubjectKind.Unit, 0, 61), (EncyclopediaSubjectKind.Improvement, 1, 66) })
        {
            foreach (int slot in new[] { first, last })
            {
                var subject = new EncyclopediaSubject(kind, slot);
                Equal(subject, EncyclopediaSubject.FromTarget(subject.Target()));
            }
            foreach (int slot in new[] { first - 1, last + 1 })
            { Throws<ArgumentOutOfRangeException>(() => new EncyclopediaSubject(kind, slot).Target()); }
        }
        Throws<ArgumentOutOfRangeException>(() => new EncyclopediaSubject((EncyclopediaSubjectKind)99, 1).Target());
        Equal(null, EncyclopediaSubject.FromTarget(null));
        Equal(null, EncyclopediaSubject.FromTarget(new CommandValue.Integer(1)));
        foreach (string text in new[] { "advance:1", "oc2:encyclopedia:Advance:1", "oc2:encyclopedia:advance:01",
            "oc2:encyclopedia:advance:+1", "oc2:encyclopedia:advance: 1", "oc2:encyclopedia:advance:100",
            "oc2:encyclopedia:unit:62", "oc2:encyclopedia:improvement:0", "oc2:encyclopedia:improvement:67",
            "oc2:encyclopedia:advance:1:extra", "oc2:encyclopedia:advance:999999999999" })
        { Equal(null, EncyclopediaSubject.FromTarget(new CommandValue.Text(text))); }
    }

    private static void ResearchReferencePreparedPages()
    {
        // The research-goal domain includes improvement zero; the P08 catalog does not.
        var zero = new ResearchFlowFixture(); zero.Enable(0, 1, 2);
        zero.Rules.Definitions.Improvements[0] = zero.Rules.Definitions.Improvements[0] with { Prerequisite = (AdvanceReference)2 };
        using (var operation = new ResearchSelectionOperation(zero.Select(1), new(1)))
        {
            var context = SelectionContext(zero.World, zero.Grant.Data.Process, zero.Random);
            operation.Resume(context, new());
            foreach (int answer in new[] { 100, 201, 1000, 0 })
            { Equal(CommandStatus.AwaitingInteraction, operation.Resume(context, new(OperationInputKind.Choice, answer)).Status); }
            var prompt = operation.Capture().Prepared!;
            Equal(null, prompt.Target);
            Equal(true, prompt.Prompt.Contains("No Civilopedia entry", StringComparison.Ordinal));
        }
        foreach (bool completion in new[] { false, true })
            foreach (var (path, expected) in new (int[], EncyclopediaSubject)[]
            {
                ([1001], new(EncyclopediaSubjectKind.Advance, 1)),
                ([100, 200, 1002, 0], new(EncyclopediaSubjectKind.Unit, 2)),
                ([100, 200, 1002, 1], new(EncyclopediaSubjectKind.Advance, 1)),
                ([100, 201, 1001, 0], new(EncyclopediaSubjectKind.Improvement, 1)),
                ([100, 201, 1039, 0], new(EncyclopediaSubjectKind.Improvement, 39))
            })
            {
                var f = new ResearchFlowFixture(retainGrants: true); f.Enable(0, 1, 2);
                f.World.Civilizations[1].Researching = -1;
                f.Rules.Definitions.Units[2] = f.Rules.Definitions.Units[2] with { Prerequisite = (AdvanceReference)1 };
                foreach (int slot in new[] { 1, 39 })
                { f.Rules.Definitions.Improvements[slot] = f.Rules.Definitions.Improvements[slot] with { Prerequisite = (AdvanceReference)2 }; }
                var context = SelectionContext(f.World, f.Grant.Data.Process, f.Random);
                using var selection = completion ? null : new ResearchSelectionOperation(f.Select(1), new(1));
                using var complete = completion ? new ResearchCompletionOperation(f.Flow.Complete(1, 0, "reference"), new(1), CompletionIntelligence) : null;
                IContinuation operation = selection is not null ? selection : complete!;
                operation.Resume(context, new()); var rng = f.Random.Capture();
                foreach (int answer in path)
                {
                    // The Help submenu has already captured prerequisite 1.
                    if (answer == path[^1])
                    { f.Rules.Definitions.Units[2] = f.Rules.Definitions.Units[2] with { Prerequisite = (AdvanceReference)2 }; }
                    Equal(CommandStatus.AwaitingInteraction, operation.Resume(context, new(OperationInputKind.Choice, answer)).Status);
                }
                var prompt = selection?.Capture().Prepared ?? complete!.Capture().Prepared!;
                Equal(expected, EncyclopediaSubject.FromTarget(prompt!.Target));
                Equal(rng, f.Random.Capture());
                foreach (CommandValue? target in new CommandValue?[] { null, expected.Target(),
                    new EncyclopediaSubject(EncyclopediaSubjectKind.Advance, 99).Target(), new CommandValue.Integer(1) })
                {
                    var altered = prompt with { Target = target };
                    void Validate()
                    {
                        if (selection is not null) ResearchSelectionOperation.ValidateState(selection.Capture() with { Prepared = altered });
                        else ResearchCompletionOperation.ValidateState(complete!.Capture() with { Prepared = altered });
                    }
                    if (target is null || target == expected.Target()) Validate();
                    else Throws<ArgumentException>(Validate);
                }
                // Legacy prompts retain their exact null target on restore, without rerunning Help.
                var legacy = prompt with { Target = null };
                using IContinuation restored = selection is not null
                    ? ResearchSelectionOperation.Restore(f.World, f.Rules, f.Random, f, selection.Capture() with { Prepared = legacy })
                    : ResearchCompletionOperation.Restore(f.Flow, complete!.Capture() with { Prepared = legacy }, CompletionIntelligence);
                Equal(legacy, restored.Resume(context, new()).Interaction); Equal(rng, f.Random.Capture());
            }
    }
}
