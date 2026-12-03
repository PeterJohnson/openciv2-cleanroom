using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // V03/P03: choice identity and retained public classification, independent of names.
    private static void ResearchIllustrationDomains()
    {
        foreach (var (kind, first, last) in new[] { (RuleIllustrationKind.Technology, 0, 19),
            (RuleIllustrationKind.Unit, 0, 61), (RuleIllustrationKind.Building, 1, 66) })
        {
            foreach (int value in new[] { first, last }) { Equal(true, new RuleIllustration(kind, value).IsValid); }
            foreach (int value in new[] { int.MinValue, first - 1, last + 1, int.MaxValue })
            { Equal(false, new RuleIllustration(kind, value).IsValid); }
        }
        Equal(false, new RuleIllustration((RuleIllustrationKind)99, 1).IsValid);
    }
    private static void ResearchIllustrationPreparedChoices()
    {
        foreach (int path in new[] { 0, 1, 2 })
        {
            var f = new ResearchFlowFixture(); f.Enable(0, 1, 2);
            var rules = f.Rules.Definitions;
            rules.Advances[1] = rules.Advances[1] with { Category = (AdvanceCategory)4, Epoch = (AdvanceEpoch)3 };
            rules.Units[2] = rules.Units[2] with { Prerequisite = (AdvanceReference)1 };
            foreach (int slot in new[] { 0, 1, 39 }) { rules.Improvements[slot] = rules.Improvements[slot] with { Prerequisite = (AdvanceReference)2 }; }
            using var original = new ResearchSelectionOperation(f.Select(1), new(1));
            var context = SelectionContext(f.World, f.Grant.Data.Process, f.Random);
            var first = original.Resume(context, new()).Interaction!;
            var expected = new RuleIllustration(RuleIllustrationKind.Technology, 19);
            Equal(expected, first.Options.Single(o => o.Value == 1).Illustration);
            Equal(expected, first.Options.Single(o => o.Value == 1001).Illustration);
            Equal(null, first.Options.Single(o => o.Value == 100).Illustration);
            Equal(null, first.Options.Single(o => o.Value == -1).Illustration);
            if (path != 0)
            {
                original.Resume(context, new(OperationInputKind.Choice, 100));
                var list = original.Resume(context, new(OperationInputKind.Choice, path == 1 ? 200 : 201)).Interaction!;
                foreach (var option in list.Options)
                {
                    int id = option.Value >= 1000 ? option.Value - 1000 : option.Value;
                    RuleIllustration? art = option.Value is >= 200 and < 1000 || path == 2 && id == 0 ? null
                        : new(path == 1 ? RuleIllustrationKind.Unit : RuleIllustrationKind.Building, id);
                    Equal(art, option.Illustration);
                }
                if (path == 1)
                {
                    var help = original.Resume(context, new(OperationInputKind.Choice, 1002)).Interaction!;
                    Equal(new RuleIllustration(RuleIllustrationKind.Unit, 2), help.Options[0].Illustration);
                    Equal(expected, help.Options[1].Illustration);
                }
            }
            var saved = original.Capture(); var rng = f.Random.Capture();
            rules.Advances[1] = rules.Advances[1] with { Category = 0, Epoch = 0 };
            using var restored = ResearchSelectionOperation.Restore(f.World, f.Rules, f.Random, f, saved);
            Equal(saved.Prepared, restored.Resume(context, new()).Interaction); Equal(rng, f.Random.Capture());
            var legacy = saved with { Prepared = saved.Prepared! with { Options = new(saved.Prepared.Options.Select(o => o with { Illustration = null })) } };
            using var old = ResearchSelectionOperation.Restore(f.World, f.Rules, f.Random, f, legacy);
            Equal(legacy.Prepared, old.Resume(context, new()).Interaction); Equal(rng, f.Random.Capture());
            var invalid = saved with { Prepared = saved.Prepared! with { Options = new(saved.Prepared.Options.Select((o, i) => i == 0 ? o with { Illustration = new(RuleIllustrationKind.Unit, -1) } : o)) } };
            Throws<ArgumentException>(() => ResearchSelectionOperation.ValidateState(invalid));
        }
    }
}
