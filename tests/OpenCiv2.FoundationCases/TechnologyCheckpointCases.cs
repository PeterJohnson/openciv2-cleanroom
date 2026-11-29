using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // V03 §§6,12 and V05 §3. These are specification-derived continuation regressions.
    private static DiplomaticTechnology.Operation ReplaceTechnology(TechnologyFixture f, DiplomaticTechnology.Operation op)
    {
        var saved = op.Capture(); var pending = op.Pending; op.Dispose();
        var before = NativeWorldCodec.Encode(f.World, f.T.Data.Process); var random = f.T.Random.Capture();
        var restored = f.Service.Restore(saved); Equal(saved, restored.Capture()); Equal(pending, restored.Pending);
        if (pending is not null) Equal(pending, restored.Resume());
        Sequence(before, NativeWorldCodec.Encode(f.World, f.T.Data.Process)); Equal(random, f.T.Random.Capture());
        return restored;
    }
    private static CapturedTechnology.Operation ReplaceCaptured(TheftFixture f, CapturedTechnology.Operation op)
    {
        var saved = op.Capture(); var pending = op.Pending; op.Dispose();
        var before = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.Random.Capture();
        var restored = f.Captured.Restore(saved); Equal(saved, restored.Capture()); Equal(pending, restored.Pending);
        if (pending is not null) Equal(pending, restored.Resume());
        Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.Random.Capture());
        return restored;
    }
    private static void ResearchGoalCheckpoint()
    {
        var f = new ResearchFlowFixture(); f.Enable(0, 1, 12, 13);
        f.Rules.Definitions.Units[2] = f.Rules.Definitions.Units[2] with { Prerequisite = (AdvanceReference)12 };
        var op = f.Goals.Begin(1); var initial = op.Capture(); op.Dispose(); op = f.Goals.Restore(initial);
        void Replace()
        {
            var saved = op.Capture(); var pending = op.Pending; op.Dispose();
            op = f.Goals.Restore(saved); Equal(saved, op.Capture()); Equal(pending, op.Resume());
        }
        op.Resume(); Replace();
        Equal(ResearchTopic.Unit, ((ResearchGoalNotice)op.Resume(new(0, 2))!).Category); Replace();
        var help = (ResearchGoalHelp)op.Resume(new(2, 1))!; Equal(12, help.Prerequisite);
        f.Rules.Definitions.Units[2] = f.Rules.Definitions.Units[2] with { Prerequisite = (AdvanceReference)13 };
        Replace(); Equal(help, op.Pending);
        var page = (ResearchEncyclopediaNotice)op.Resume(new(1))!; Equal(12, page.Identity); Replace();
        var rebuilt = (ResearchGoalNotice)op.Resume(new(0))!; Equal(13, rebuilt.Options.Single().Prerequisite); Replace();
        var path = (ResearchPathNotice)op.Resume(new(2))!; Equal(13, path.Goal); Replace();
        Equal(null, op.Resume(new(0))); Replace(); Equal(true, op.Completed); op.Dispose();
        Equal(0UL, f.Random.Draws); Equal(0, f.GoalNotices.Count + f.Paths.Count + f.Order.Count);
    }
    private static void CapturedHelpCheckpoint()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new TheftFixture(retainGrants: true); f.Known(90, 91);
            var op = f.Captured.Begin(1, 2, "take");
            if (restore) op = ReplaceCaptured(f, op);
            Equal(91, ((CapturedTechnologyChoice)op.Resume()!).Recommendation);
            if (restore) op = ReplaceCaptured(f, op);
            f.World.Multiplayer.LocalHuman = 2;
            f.Rules.Advances[91] = f.Rules.Advances[91] with { AiValue = 1 };
            f.Rules.Advances[90] = f.Rules.Advances[90] with { AiValue = 1, Enabled = true };
            Equal(true, op.Resume(new(0, 9)) is CapturedTechnologyDecision.Goal { Decision: ResearchGoalNotice });
            if (restore) op = ReplaceCaptured(f, op);
            Equal(true, op.Resume(new(90)) is CapturedTechnologyDecision.Goal { Decision: ResearchPathNotice });
            if (restore) op = ReplaceCaptured(f, op);
            var rebuilt = (CapturedTechnologyChoice)op.Resume(new(0))!;
            Equal(91, rebuilt.Recommendation); Equal(true, rebuilt.Interactive); Equal(2, rebuilt.Options.Count);
            if (restore) op = ReplaceCaptured(f, op);
            using (op)
            {
                // A backed accepted choice need not be in the prepared table or donor knowledge.
                Equal(null, op.Resume(new(88))); Equal(88, op.Result); Equal((byte)1, f.World.Civilizations[1].NumAdvances);
                using var done = f.Captured.Restore(op.Capture()); Equal(null, done.Resume(new(90)));
            }
            var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
            if (expected is null) expected = after; else Sequence(expected, after);
            f.Random.RequireChoicesConsumed();
        }
    }
    private static void CapturedGrantCheckpoint()
    {
        foreach (int reply in new[] { 0, 1 })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new TheftFixture(retainGrants: true); f.Known(AdvanceIds.Monarchy);
                var op = f.Captured.Begin(1, 2, "take"); op.Resume();
                Equal(true, op.Resume(new(AdvanceIds.Monarchy)) is CapturedTechnologyDecision.Grant { Decision: ResearchGrantDecision.Government });
                if (restore) op = ReplaceCaptured(f, op);
                using (op)
                {
                    Equal(null, op.Resume(new(reply, 1))); Equal(AdvanceIds.Monarchy, op.Result);
                    Equal((byte)1, f.World.Civilizations[1].NumAdvances);
                    Equal(reply == 1 ? Government.Anarchy : Government.Despotism, f.World.Civilizations[1].Government);
                }
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
                f.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void TechnologySaleCheckpoint()
    {
        foreach (bool direct in new[] { false, true }) foreach (int reply in new[] { 0, 1 })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new TechnologyFixture(); f.Know(2, 90); var w = f.World;
                w.Diplomacy.WantedTechnology = 90; w.Diplomacy.Attitude = 70;
                w.Civilizations[2].Treaties[1].Peace = false;
                var op = direct ? f.Service.BeginSale(1, 2, 2, "sale") : f.Begin(2);
                if (restore) op = ReplaceTechnology(f, op);
                var offer = ((TechnologyNegotiationDecision.Sale)op.Resume()!).Offer;
                f.Know(2, AdvanceIds.Monarchy); w.Diplomacy.WantedTechnology = AdvanceIds.Monarchy;
                w.Civilizations[1].Gold = 10000; f.FailRefresh = true;
                if (restore) op = ReplaceTechnology(f, op);
                Equal(offer, ((TechnologyNegotiationDecision.Sale)op.Pending!).Offer);
                Equal(true, op.Resume(new(1)) is TechnologyNegotiationDecision.Grant { Decision: ResearchGrantDecision.Government });
                Equal(10000 - offer.Price, w.Civilizations[1].Gold); Equal(777, w.Civilizations[2].Gold);
                Equal(1, op.PresentationFailures.Count);
                if (restore) op = ReplaceTechnology(f, op);
                Equal(1, op.PresentationFailures.Count);
                using (op)
                {
                    Equal(null, op.Resume(new(reply))); Equal(direct ? 1 : 2, op.Result); Equal(1, op.PresentationFailures.Count);
                    Equal(true, w.Civilizations[1].Advances.Contains(AdvanceIds.Monarchy)); Equal(false, w.Civilizations[1].Advances.Contains(90));
                    using var done = f.Service.Restore(op.Capture()); Equal(op.Capture(), done.Capture()); Equal(null, done.Resume());
                    Equal(1, f.Refreshes);
                }
                var after = NativeWorldCodec.Encode(w, f.T.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
                f.T.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void TechnologyRepeatedCheckpoint()
    {
        foreach (int mode in new[] { 1, -1 }) foreach (bool alternative in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new TechnologyFixture([TradeGreeting()]); f.Pair(); var w = f.World;
                w.Civilizations[2].Treaties[1].Alliance = true;
                var op = f.Begin(mode); if (restore) op = ReplaceTechnology(f, op);
                Equal(true, op.Resume() is TechnologyNegotiationDecision.Emissary);
                if (restore) op = ReplaceTechnology(f, op);
                op.Resume(new(0));
                w.Civilizations[2].Treaties[1].Alliance = false;
                w.Diplomacy.CapturedCities = 1; // The captured alliance still bypasses this refusal on later rounds.
                f.T.Rules.Advances[95] = f.T.Rules.Advances[95] with { AiValue = 99 };
                for (int round = 0; round < 2; ++round)
                {
                    if (restore) op = ReplaceTechnology(f, op);
                    Equal(round, op.Capture().Iteration); Equal(true, op.Capture().Allied);
                    Equal(true, op.Resume(new(round == 0 && alternative ? 2 : 1)) is TechnologyNegotiationDecision.Captured);
                    if (restore) op = ReplaceTechnology(f, op);
                    if (round == 0)
                    {
                        f.T.Rules.Advances[90] = f.T.Rules.Advances[90] with { Enabled = true };
                        Equal(true, op.Resume(new(0, 2)) is TechnologyNegotiationDecision.Captured { Decision: CapturedTechnologyDecision.Goal });
                        if (restore) op = ReplaceTechnology(f, op);
                        op.Resume(new(90)); if (restore) op = ReplaceTechnology(f, op);
                        op.Resume(new(0)); if (restore) op = ReplaceTechnology(f, op);
                    }
                    op.Resume(new(90 + round));
                    if (round == 0) Equal((byte)(alternative ? 45 : 40), w.Civilizations[2].Attitude[1]); // The old survey benefit, despite changed valuation.
                }
                using (op) { Equal(true, op.Completed); Equal(0, op.Result); }
                foreach (int a in new[] { 90, 91, 94, 95 }) Equal(true, w.Civilizations[1].Advances.Contains(a) && w.Civilizations[2].Advances.Contains(a));
                Equal(1, f.Greetings.Count); f.T.Random.RequireChoicesConsumed();
                var after = NativeWorldCodec.Encode(w, f.T.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
            }
        }
    }
    private static void TechnologyGrantCheckpoint()
    {
        foreach (bool give in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new TechnologyFixture([TradeGreeting()]); f.Know(1, give ? AdvanceIds.Monarchy : 95); f.Know(2, give ? 90 : AdvanceIds.Monarchy);
                var op = f.Begin(); f.Offer(op);
                if (give) { f.World.Globals.HumanPlayers = f.World.Globals.HumanPlayers.With(2); f.World.Multiplayer.LocalHuman = 2; }
                op.Resume(new(1));
                if (!give) op.Resume(new(AdvanceIds.Monarchy));
                Equal(give ? TechnologyPhase.Grant : TechnologyPhase.Take, op.Capture().Phase);
                if (restore) op = ReplaceTechnology(f, op);
                op.Resume(new(0)); if (give) op.Resume(new(90));
                using (op) { Equal(true, op.Completed); Equal(1, op.Result); }
                Equal(true, f.World.Civilizations[give ? 2 : 1].Advances.Contains(AdvanceIds.Monarchy));
                f.T.Random.RequireChoicesConsumed();
                var after = NativeWorldCodec.Encode(f.World, f.T.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
            }
        }
        foreach (int mode in new[] { 0, 3 })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new TechnologyFixture(); f.Know(2, AdvanceIds.Monarchy);
                f.World.Civilizations[2].NumAdvances = 20; f.World.Civilizations[2].Treaties[1].Alliance = true;
                var op = f.Begin(mode);
                Equal(true, op.Resume() is TechnologyNegotiationDecision.Grant { Decision: ResearchGrantDecision.Government });
                Equal(TechnologyGrantPurpose.Gift, op.Capture().Purpose);
                if (restore) op = ReplaceTechnology(f, op);
                using (op) { Equal(null, op.Resume(new(0))); Equal(mode == 0 ? 0 : 1, op.Result); }
                Equal((sbyte)(mode == 0 ? 2 : 0), f.World.Civilizations[2].DiploRequestCount);
                Equal(null, f.World.Diplomacy.WantedTechnology); Equal(1, f.Notices.Count); f.T.Random.RequireChoicesConsumed();
                var after = NativeWorldCodec.Encode(f.World, f.T.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
            }
        }
    }
    private static void TechnologyCheckpointValidation()
    {
        var f = new TechnologyFixture([TradeGreeting()]); f.Pair(); using var op = f.Begin(); var initial = op.Capture();
        op.Resume(); var reception = op.Capture(); op.Resume(new(0)); var offer = op.Capture();
        op.Resume(new(1)); var take = op.Capture();
        foreach (var bad in new[]
        {
            initial with { Result = 0 }, initial with { Allied = true }, initial with { PresentationFailures = null! },
            reception with { Emissary = null }, reception with { Call = "wrong" }, reception with { Phase = TechnologyPhase.Survey },
            offer with { Survey = null }, offer with { Purpose = TechnologyGrantPurpose.Gift }, offer with { Offer = null },
            take with { Captured = take.Captured! with { Victim = 3 } }, take with { Actor = -1 }, take with { DirectSale = true }
        }) Throws<ArgumentException>(() => f.Service.Restore(bad));
        foreach (var bad in new[]
        {
            take.Captured! with { Choice = null }, take.Captured! with { Best = -1 }, take.Captured! with { Result = 90 },
            take.Captured! with { Choice = take.Captured!.Choice! with { Victim = 3 } }
        }) Throws<ArgumentException>(() => f.T.Captured.Restore(bad));
        f.T.Rules.Advances[90] = f.T.Rules.Advances[90] with { Enabled = true };
        var goals = new ResearchGoals(f.World, f.T.Rules, f.T); using var browse = goals.Begin(1); browse.Resume();
        var saved = browse.Capture();
        foreach (var bad in new[] { saved with { Completed = true }, saved with { Category = (ResearchTopic)99 }, saved with { Civilization = 8 } })
            Throws<ArgumentException>(() => goals.Restore(bad));
        op.Dispose(); Equal(false, op.CanCapture); Throws<ObjectDisposedException>(() => op.Capture());
        var failure = new TheftFixture(retainGrants: true); failure.Known(AdvanceIds.Monarchy); failure.Retained!.FailRevolution = true;
        using var fault = failure.Captured.Begin(1, 2, "failure"); fault.Resume(); fault.Resume(new(AdvanceIds.Monarchy));
        Throws<InvalidOperationException>(() => fault.Resume(new(1))); Equal(false, fault.CanCapture); Throws<InvalidOperationException>(() => fault.Capture());
    }
    private static void ContactExchangeCheckpoint()
    {
        var f = new ContactFixture([GreetingChoice("contact/first-audience/emissary/greet")]); f.F.T.Pair();
        var op = f.Begin(1, 2); op.Resume(); op.Resume(new(0)); int taken = 0, restored = 0;
        for (int step = 0; step < 12 && !op.Completed; ++step)
        {
            if (op.Pending is DiplomaticContactDecision.Audience { Value: DiplomaticAudienceDecision.Technology })
            {
                var saved = NativeContactRoundTrip(op.Capture()); var pending = op.Pending; op.Dispose();
                var before = NativeWorldCodec.Encode(f.World, f.Data.Process);
                op = f.Service.Restore(saved); Equal(saved, op.Capture()); Equal(pending, op.Resume());
                Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); ++restored;
            }
            int reply = op.Pending switch
            {
                DiplomaticContactDecision.Audience { Value: DiplomaticAudienceDecision.Technology { Value: TechnologyNegotiationDecision.Exchange } } => 1,
                DiplomaticContactDecision.Audience { Value: DiplomaticAudienceDecision.Technology { Value: TechnologyNegotiationDecision.Captured { Decision: CapturedTechnologyChoice } } } => 90 + taken++,
                DiplomaticContactDecision.Audience { Value: DiplomaticAudienceDecision.Treaty } => 1,
                DiplomaticContactDecision.Audience { Value: DiplomaticAudienceDecision.Conversation { Value: DiplomaticConversationDecision.Menu } } => 0,
                _ => throw new InvalidOperationException("Unexpected contact checkpoint decision: " + op.Pending)
            };
            op.Resume(new(reply));
        }
        using (op) f.Done(op);
        Equal(4, restored); Equal(2, taken); Equal(1, f.F.C.Closed); Equal(true, f.World.Civilizations[1].Treaties[2].RecentContact);
    }
}
