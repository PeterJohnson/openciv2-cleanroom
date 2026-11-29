using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static ResearchFlowFixture RestoreCompletionFixture(ResearchFlowFixture original)
    {
        var grant = RestoreGrantFixture(original.Retained!);
        var target = new ResearchFlowFixture(grant.G, retainGrants: true, initialize: false)
        { NoticeMode = original.NoticeMode, SelectedCity = original.SelectedCity };
        target.Random.Restore(original.Random.Capture(), 1_000_000);
        target.Retained!.FailClose = original.Retained!.FailClose;
        return target;
    }
    private static void SameCompletionWorld(ResearchFlowFixture original, ResearchFlowFixture target)
    {
        BytesEqual(NativeWorldCodec.Encode(original.World, original.Grant.Data.Process),
            NativeWorldCodec.Encode(target.World, target.Grant.Data.Process));
        Equal(original.Random.Capture(), target.Random.Capture());
        Equal(original.Grant.Random.Capture(), target.Grant.Random.Capture());
    }
    // V03 §§5–6,9 / S03 §3: ordinary selection is a real child before and after completion.
    private static void ResearchCompletionCheckpointSelections()
    {
        foreach (bool initial in new[] { false, true })
        {
            ResearchReply?[] replies = [null, new(0, 2), new(0, 2), new(2, 1), new(1), new(0), new(2), new(0), new(1, 1), new(0), new(0), new(initial ? 1 : 0)];
            for (int boundary = 0; boundary <= replies.Length; ++boundary)
            {
                var f = new ResearchFlowFixture(retainGrants: true); f.Enable(0, 1, AdvanceIds.Monarchy);
                f.World.Civilizations[1].Researching = (short)(initial ? -1 : AdvanceIds.Monarchy);
                f.World.Civilizations[1].ResearchProgress = 123;
                f.Rules.Definitions.Units[2] = f.Rules.Definitions.Units[2] with { Prerequisite = (AdvanceReference)1 };
                using var original = f.Flow.Complete(1, 0, "complete");
                foreach (var reply in replies.Take(boundary)) original.Resume(reply);
                if (boundary == 4)
                    f.Rules.Definitions.Units[2] = f.Rules.Definitions.Units[2] with { Prerequisite = (AdvanceReference)0 };
                if (boundary == 9)
                    f.Rules.Definitions.Advances[1] = f.Rules.Definitions.Advances[1] with { Identity = new("changed", "Renamed after reference entry") };
                var saved = original.Capture(); var g = RestoreCompletionFixture(f);
                using var resumed = g.Flow.RestoreCompletion(saved);
                Equal(saved, resumed.Capture()); Equal(original.Decision, resumed.Decision); SameCompletionWorld(f, g);
                Equal(0, g.Order.Count); Equal(0, g.Grant.Order.Count);
                foreach (var reply in replies.Skip(boundary))
                {
                    Equal(original.Resume(reply), resumed.Resume(reply)); Equal(original.Capture(), resumed.Capture()); SameCompletionWorld(f, g);
                }
                Equal(true, resumed.Finished); Equal(initial ? 0 : AdvanceIds.Monarchy, resumed.Result);
                Equal((short)(initial ? 1 : 0), g.World.Civilizations[1].Researching);
                Equal((short)0, g.World.Civilizations[1].ResearchProgress); Equal((byte)1, g.World.Civilizations[1].NumAdvances);
                using var terminal = g.Flow.RestoreCompletion(resumed.Capture());
                int notices = g.Order.Count; Equal(null, terminal.Resume(new(2))); Equal(notices, g.Order.Count); SameCompletionWorld(f, g);
            }
        }
    }
    private static void ResearchCompletionCheckpointGrants()
    {
        foreach (bool library in new[] { false, true })
            foreach (bool intelligence in new[] { false, true })
            {
                var choices = library ? Array.Empty<Choice>() : [Choice.Create(new("V03.emissary", "complete/grant"),
                    new SamplingLaw.SecondaryRange(0, 2), ChoiceCode.Secondary(0))];
                var f = new ResearchFlowFixture(new GrantFixture(choices), retainGrants: true); f.Enable(0, 1, 54);
                f.World.Civilizations[2].Researching = 54; f.World.Civilizations[2].ResearchProgress = 321;
                f.Grant.Data.AddCity(1, 2, new(12, 10));
                f.Retained!.FailClose = !library;
                if (library)
                {
                    f.Grant.Data.AddCity(0, 1, new(10, 8)); f.World.Civilizations[1].CityCount = 1;
                    f.World.Globals.WonderCity[WonderIds.GreatLibrary] = 0;
                    f.World.Civilizations[3].Advances = f.World.Civilizations[3].Advances.With(54);
                    f.World.Globals.AdvanceKnownBy[54] = CivilizationSet.Only(3);
                }
                using var original = f.Flow.Complete(2, 0, "complete");
                var decision = original.Resume(); Equal(true, decision is ResearchDecision.Grant);
                // Direct core Help reply; session admission separately enforces offered choices.
                if (!library && intelligence)
                    Equal(true, original.Resume(new(2)) is ResearchDecision.Grant { Decision: ResearchGrantDecision.Emissary { Decision: EmissaryDecision.Intelligence } });
                if (library) f.World.Globals.WonderCity[WonderIds.GreatLibrary] = -1;
                var saved = original.Capture(); Equal(ResearchCompletionPhase.Grant, saved.Phase);
                foreach (var child in new[] { saved.Grant! with { Source = 1 }, saved.Grant! with { SkipPedia = true },
                    saved.Grant! with { Call = "different/grant" }, saved.Grant! with { Advance = 55 } })
                    Throws<ArgumentException>(() => f.Flow.RestoreCompletion(saved with { Grant = child }));
                var g = RestoreCompletionFixture(f); int originalResets = 0, restoredResets = 0;
                f.ChooseProduction = _ => { ++originalResets; return 2; };
                g.ChooseProduction = _ => { ++restoredResets; return 2; };
                using var resumed = g.Flow.RestoreCompletion(saved);
                Equal(original.Decision, resumed.Decision); Equal(saved, resumed.Capture()); Equal(0, g.Grant.Order.Count);
                for (int i = 0; i < 10 && !original.Finished; ++i)
                {
                    int reply = original.Decision is ResearchDecision.Grant { Decision: ResearchGrantDecision.Emissary { Decision: EmissaryDecision.Receive } } ? 1 : 0;
                    Equal(original.Resume(new(reply)), resumed.Resume(new(reply))); Equal(original.Capture(), resumed.Capture()); SameCompletionWorld(f, g);
                }
                Equal(true, resumed.Finished); Equal(54, resumed.Result); Equal(1, originalResets); Equal(1, restoredResets);
                Equal((short)-1, g.World.Civilizations[2].Researching); Equal((short)0, g.World.Civilizations[2].ResearchProgress);
                Equal((byte)1, g.World.Civilizations[2].NumAdvances); Equal(library ? 0 : 1, resumed.PresentationFailures.Count);
                using var terminal = g.Flow.RestoreCompletion(resumed.Capture());
                Sequence(resumed.PresentationFailures.Select(e => e.Message), terminal.PresentationFailures.Select(e => e.Message));
                Equal(null, terminal.Resume()); Equal(1, restoredResets); SameCompletionWorld(f, g);
                f.Grant.Random.RequireChoicesConsumed(); g.Grant.Random.RequireChoicesConsumed();
            }
    }
    private static void ResearchCompletionCheckpointModes()
    {
        foreach (bool preserve in new[] { false, true })
            foreach (int turn in new[] { 0, 10 })
                foreach (int advance in new[] { -1, 54, 89 })
                {
                    var f = new ResearchFlowFixture(retainGrants: true); f.NoticeMode = preserve ? 2 : 0;
                    if (advance >= 0) f.Enable(advance);
                    f.World.Globals.Turn = (short)turn; f.World.Civilizations[1].Researching = (short)advance;
                    f.World.Civilizations[1].ResearchProgress = 123; f.World.Civilizations[1].FutureTechs = 255;
                    using var original = f.Flow.Complete(1, 1, "complete");
                    var g = RestoreCompletionFixture(f); using var resumed = g.Flow.RestoreCompletion(original.Capture());
                    Equal(original.Resume(), resumed.Resume()); SameCompletionWorld(f, g);
                    for (int i = 0; i < 5 && !original.Finished; ++i)
                    {
                        ResearchReply reply = original.Decision is ResearchChoiceNotice choice ? new(choice.Options[0].Identity) : new(0);
                        Equal(original.Resume(reply), resumed.Resume(reply)); Equal(original.Capture(), resumed.Capture()); SameCompletionWorld(f, g);
                    }
                    Equal(true, resumed.Finished); Equal(advance, resumed.Result);
                    Equal((short)(preserve || advance < 0 ? 123 : 0), g.World.Civilizations[1].ResearchProgress);
                    if (advance == 89) Equal((byte)0, g.World.Civilizations[1].FutureTechs);
                    if (advance < 0) Equal(default(AdvanceSet), g.World.Civilizations[1].Advances);
                }
    }
    private static void ResearchCompletionCheckpointValidation()
    {
        var f = new ResearchFlowFixture(retainGrants: true); f.Enable(0, 1, 54); f.World.Civilizations[1].Researching = 54;
        using var op = f.Flow.Complete(1, 0, "complete"); var initial = op.Capture();
        foreach (var bad in new[] { initial with { Civilization = 8 }, initial with { Call = " " }, initial with { CompletedAdvance = 100 },
            initial with { Phase = ResearchCompletionPhase.BeginGrant }, initial with { Finished = true }, initial with { Result = 0 },
            initial with { Phase = ResearchCompletionPhase.Grant }, initial with { PresentationFailures = new(["unexpected prefix"]) } })
            Throws<ArgumentException>(() => f.Flow.RestoreCompletion(bad));
        op.Resume(); var selection = op.Capture();
        foreach (var bad in new[] { selection with { Selection = null }, selection with { CompletedAdvance = -1 },
            selection with { Selection = selection.Selection! with { Forced = 1 } },
            selection with { Selection = selection.Selection! with { Call = "other/next" } },
            selection with { Selection = selection.Selection! with { Civilization = 2 } } })
            Throws<ArgumentException>(() => ResearchFlow.ValidateCompletionState(bad));
        op.Resume(new(0)); var government = op.Capture();
        Throws<ArgumentException>(() => ResearchFlow.ValidateCompletionState(government with { Government = null }));
        Throws<ArgumentException>(() => ResearchFlow.ValidateCompletionState(government with { CompletedAdvance = 0 }));
        op.Dispose(); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture());
        Throws<ObjectDisposedException>(() => op.Resume());
        var g = new ResearchFlowFixture(retainGrants: true); g.Enable(0, 54); g.World.Civilizations[1].Researching = 54;
        using var guarded = g.Flow.Complete(1, 0, "guarded");
        g.OnCompleted = () =>
        {
            Equal(false, guarded.CanCapture); Throws<InvalidOperationException>(() => guarded.Capture());
            Throws<InvalidOperationException>(() => guarded.Resume());
        };
        guarded.Resume(); Equal(true, guarded.CanCapture);
        var h = new ResearchFlowFixture(retainGrants: true); h.Enable(0, 54); h.World.Civilizations[1].Researching = 54;
        using var failed = h.Flow.Complete(1, 0, "failed"); h.OnCompleted = () => throw new InvalidOperationException("Authored completion notice failure");
        Throws<InvalidOperationException>(() => failed.Resume()); Equal(false, failed.CanCapture);
        Equal((byte)1, h.World.Civilizations[1].NumAdvances); Equal((short)-1, h.World.Civilizations[1].Researching);
        Throws<InvalidOperationException>(() => failed.Capture()); Throws<InvalidOperationException>(() => failed.Resume());
    }
}
