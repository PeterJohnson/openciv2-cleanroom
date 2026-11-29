using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // A08 §6, V05 §5 and V04 §10: actual children survive replacement without replaying prefixes.
    private static AiAdvanceExchange.Operation ReplaceAiExchange(RetainedGrantFixture f, AiAdvanceExchange service, AiAdvanceExchange.Operation op)
    {
        var saved = op.Capture(); var pending = op.Pending; op.Dispose();
        var before = NativeWorldCodec.Encode(f.World, f.G.Data.Process); var random = f.G.Random.Capture();
        var restored = service.Restore(saved); Equal(saved, restored.Capture()); Equal(pending, restored.Pending);
        if (pending is not null) Equal(pending, restored.Resume());
        Sequence(before, NativeWorldCodec.Encode(f.World, f.G.Data.Process)); Equal(random, f.G.Random.Capture());
        return restored;
    }
    private static AllyHelp.Operation ReplaceAllyHelp(AllyHelpFixture f, AllyHelp.Operation op)
    {
        var saved = op.Capture(); var pending = op.Pending; op.Dispose();
        var before = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.Random.Capture();
        var restored = f.Help.Restore(saved); Equal(saved, restored.Capture()); Equal(pending, restored.Pending);
        if (pending is not null) Equal(pending, restored.Resume());
        Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.Random.Capture());
        return restored;
    }
    private static void AiExchangeGrantCheckpoint()
    {
        foreach (int failure in new[] { 0, 1, 2 })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new RetainedGrantFixture([ExchangeDraw(AdvanceIds.Monarchy), ExchangeDraw(AdvanceIds.Republic, true)]); var w = f.World;
                ExchangeKnowledge(f.G, 2, AdvanceIds.Monarchy); ExchangeKnowledge(f.G, 1, AdvanceIds.Republic);
                w.Globals.HumanPlayers = CivilizationSet.Only(1).With(2); w.Civilizations[2].Government = Government.Despotism;
                var service = ExchangeService(f); var op = service.Begin(1, 2, "exchange"); if (restore) op = ReplaceAiExchange(f, service, op);
                Equal(1, ((ResearchGrantDecision.Government)op.Resume()!).Choice.Civilization); Equal(0, op.Capture().Next);
                Equal(true, w.Civilizations[1].Advances.Contains(AdvanceIds.Monarchy)); Equal(false, w.Civilizations[2].Advances.Contains(AdvanceIds.Republic));
                // The selected reverse advance survives changes to knowledge, rules and scenario admission.
                w.Civilizations[1].Advances = w.Civilizations[1].Advances.With(AdvanceIds.Republic, false);
                w.Globals.Status.Scenario = true; w.Scenario.Flags.NoConquestTechnology = true;
                w.Multiplayer.LocalHuman = 2; if (restore) op = ReplaceAiExchange(f, service, op);
                if (failure == 1) f.FailRevolution = true;
                if (failure == 1)
                {
                    Throws<InvalidOperationException>(() => op.Resume(1)); Equal(false, op.CanCapture);
                    Throws<InvalidOperationException>(() => op.Capture()); Equal(false, w.Civilizations[2].Advances.Contains(AdvanceIds.Republic));
                }
                else
                {
                    Equal(2, ((ResearchGrantDecision.Government)op.Resume(0)!).Choice.Civilization); Equal(1, op.Capture().Next);
                    if (restore) op = ReplaceAiExchange(f, service, op);
                    f.FailRevolution = failure == 2;
                    if (failure == 2) { Throws<InvalidOperationException>(() => op.Resume(1)); Equal(false, op.CanCapture); }
                    else
                    {
                        op.Resume(0); Equal(true, op.Completed); Equal(true, op.Result);
                        using var done = service.Restore(op.Capture()); Equal(op.Capture(), done.Capture()); Equal(null, done.Resume(1));
                    }
                    Equal(true, w.Civilizations[2].Advances.Contains(AdvanceIds.Republic));
                }
                op.Dispose(); Equal((byte)1, w.Civilizations[1].NumAdvances); Equal((byte)(failure == 1 ? 0 : 1), w.Civilizations[2].NumAdvances);
                var after = NativeWorldCodec.Encode(w, f.G.Data.Process); if (expected is null) expected = after; else Sequence(expected, after);
                f.G.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void AiExchangeGiftCheckpoint()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new RetainedGrantFixture([ExchangeDraw(AdvanceIds.Monarchy)]); var w = f.World;
            ExchangeKnowledge(f.G, 2, AdvanceIds.Monarchy); w.Globals.Difficulty = Difficulty.Emperor;
            w.Civilizations[2].NumAdvances = 20; w.Civilizations[1].Treaties[2].Alliance = true;
            var service = ExchangeService(f); var op = service.Begin(1, 2, "exchange"); op.Resume();
            Equal(true, w.Civilizations[1].Treaties[2].Tribute && w.Civilizations[2].Treaties[1].Tribute); Equal(1, op.Capture().Selections!.Count);
            w.Civilizations[1].Treaties[2].Tribute = w.Civilizations[2].Treaties[1].Tribute = false;
            w.Civilizations[1].Treaties[2].Alliance = false; w.Civilizations[2].NumAdvances = 0;
            if (restore) op = ReplaceAiExchange(f, service, op);
            using (op) { op.Resume(0); Equal(true, op.Result); }
            Equal(false, w.Civilizations[1].Treaties[2].Tribute || w.Civilizations[2].Treaties[1].Tribute); Equal((byte)1, w.Civilizations[1].NumAdvances);
            var after = NativeWorldCodec.Encode(w, f.G.Data.Process); if (expected is null) expected = after; else Sequence(expected, after);
            f.G.Random.RequireChoicesConsumed();
        }
        var empty = new RetainedGrantFixture(); var e = ExchangeService(empty); using var ignored = e.Begin(1, 2, "empty"); ignored.Resume();
        using var completed = e.Restore(ignored.Capture()); Equal(false, completed.Result); Equal(null, completed.Resume());
    }
    private static void AllyHelpReceptionCheckpoint()
    {
        foreach (bool refuse in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new AllyHelpFixture(refuse ? [] : [GreetingChoice("help/emissary/greet")]); var w = f.World;
                w.Civilizations[1].Treaties[2].Embassy = true; var op = f.Request(); if (restore) op = ReplaceAllyHelp(f, op);
                Equal(true, op.Resume() is AllyHelpDecision.Emissary); if (restore) op = ReplaceAllyHelp(f, op);
                Equal(true, op.Resume(2) is AllyHelpDecision.Emissary { Decision: EmissaryDecision.Intelligence });
                w.Multiplayer.LocalHuman = 4; w.Globals.HumanPlayers = CivilizationSet.Only(4);
                if (restore) op = ReplaceAllyHelp(f, op);
                Equal(true, op.Resume(0) is AllyHelpDecision.Emissary { Decision: EmissaryDecision.Receive });
                if (restore) op = ReplaceAllyHelp(f, op);
                if (refuse) op.Resume(1);
                else
                {
                    var request = (AllyHelpDecision.Demand)op.Resume(0)!; Equal(1, request.Request.Recipient);
                    if (restore) op = ReplaceAllyHelp(f, op);
                    f.Failure = "close"; op.Resume(1); Equal(1, op.PresentationFailures.Count);
                }
                using (op)
                {
                    Equal(true, op.Completed && op.Admitted); Equal(!refuse, op.Helped); Equal(1, f.Closed);
                    Equal(!refuse, w.Civilizations[1].Treaties[3].War); Equal(false, w.Civilizations[4].Treaties[3].War);
                    using var done = f.Help.Restore(op.Capture()); Equal(op.Capture(), done.Capture()); Equal(null, done.Resume(1));
                }
                var after = NativeWorldCodec.Encode(w, f.Data.Process); if (expected is null) expected = after; else Sequence(expected, after);
                f.Random.RequireChoicesConsumed();
            }
        }
        var denied = new AllyHelpFixture(); denied.World.Globals.HumanPlayers = default;
        using var no = denied.Request(); no.Resume(); using var restored = denied.Help.Restore(no.Capture()); restored.Resume();
        Equal(false, restored.Admitted); Equal(0, denied.Closed);
    }
    private static void AllyHelpPaymentCheckpoint()
    {
        foreach (int gold in new[] { 1000, -75 }) foreach (bool pay in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new AllyHelpFixture([GreetingChoice("help/emissary/greet")]); var w = f.World;
                var op = f.Demand(); if (restore) op = ReplaceAllyHelp(f, op);
                // Threat is read after the demand reply; its resulting price is retained thereafter.
                f.Threat(); w.Civilizations[2].Gold = gold;
                var offer = (AllyHelpDecision.Bonus)op.Resume(0)!; int price = gold > 0 ? 500 : -50; Equal(price, offer.Request.Payment);
                w.Civilizations[2].Gold = 7; w.Civilizations[1].Gold = int.MaxValue; w.Multiplayer.LocalHuman = 4;
                w.Civilizations[3].ContinentAttack[1] = 0; w.Diplomacy.Attitude = 51; f.Failure = "status";
                if (restore) op = ReplaceAllyHelp(f, op);
                using (op)
                {
                    op.Resume(pay ? 1 : 0); Equal(true, op.Completed); Equal(pay, op.Helped);
                    Equal(pay ? unchecked(7 - price) : 7, w.Civilizations[2].Gold);
                    Equal(pay ? unchecked(int.MaxValue + price) : int.MaxValue, w.Civilizations[1].Gold);
                    Equal(pay ? 1 : 0, op.PresentationFailures.Count); Equal(pay ? 1 : 0, f.Status); Equal(1, f.Closed);
                }
                Equal(pay, w.Civilizations[2].Treaties[1].Alliance); Equal(pay, w.Civilizations[1].Treaties[3].War);
                Equal(false, w.Civilizations[4].Treaties[3].War);
                var after = NativeWorldCodec.Encode(w, f.Data.Process); if (expected is null) expected = after; else Sequence(expected, after);
                f.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void AiContactCheckpointValidation()
    {
        var f = new RetainedGrantFixture([ExchangeDraw(AdvanceIds.Monarchy), ExchangeDraw(94, true)]);
        ExchangeKnowledge(f.G, 2, AdvanceIds.Monarchy); ExchangeKnowledge(f.G, 1, 94);
        var service = ExchangeService(f); using var op = service.Begin(1, 2, "exchange"); op.Resume(); var saved = op.Capture();
        foreach (var bad in new[] { saved with { Next = 2 }, saved with { Grant = null }, saved with { Result = true },
            saved with { Selections = new([saved.Selections![1], saved.Selections[0]]) },
            saved with { Grant = saved.Grant! with { Advance = 94 } }, saved with { First = 3 } })
            Throws<ArgumentException>(() => service.Restore(bad));
        op.Dispose(); Equal(false, op.CanCapture); Throws<ObjectDisposedException>(() => op.Capture());
        var h = new AllyHelpFixture([GreetingChoice("help/emissary/greet")]); var help = h.Request(); help.Resume(); var hs = help.Capture();
        foreach (var bad in new[] { hs with { Admitted = false }, hs with { Emissary = null }, hs with { Recipient = 4 }, hs with { Helped = true } })
            Throws<ArgumentException>(() => h.Help.Restore(bad));
        help.Resume(0); h.Threat(); help.Resume(0); hs = help.Capture();
        foreach (var bad in new[] { hs with { Offer = null }, hs with { Phase = AllyHelpPhase.Demand },
            hs with { Offer = new AllyHelpDecision.Bonus(((AllyHelpDecision.Bonus)hs.Offer!).Request with { Payment = 0 }) } })
            Throws<ArgumentException>(() => h.Help.Restore(bad));
        help = ReplaceAllyHelp(h, help); h.Failure = "refusal";
        using (help)
        {
            Throws<InvalidOperationException>(() => help.Resume(0)); Equal(false, help.CanCapture);
            Throws<InvalidOperationException>(() => help.Capture()); Throws<InvalidOperationException>(() => help.Resume()); Equal(0, h.Closed);
        }
        h.Random.RequireChoicesConsumed();
    }
    private static void ContactAiExchangeCheckpoint()
    {
        foreach (bool failure in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new ContactFixture([ExchangeDraw(AdvanceIds.Monarchy, call: "contact/exchange"), ExchangeDraw(AdvanceIds.Republic, true, call: "contact/exchange")]); var w = f.World;
                f.F.T.Know(3, AdvanceIds.Monarchy); f.F.T.Know(2, AdvanceIds.Republic);
                f.Data.AddCity(0, 1, new(10, 8)); w.Civilizations[1].CityCount = 1; w.Globals.WonderCity[WonderIds.GreatLibrary] = 0;
                w.Globals.RevealMap = 1; f.FailNotice = failure ? ContactNoticeKind.SignPeace : null;
                var op = f.Begin(); Equal(true, op.Resume() is DiplomaticContactDecision.Grant { Value: ResearchGrantDecision.Government });
                void Replace()
                {
                    if (!restore) return;
                    var saved = NativeContactRoundTrip(op.Capture()); var pending = op.Pending; var random = f.F.T.T.Random.Capture(); op.Dispose();
                    var before = NativeWorldCodec.Encode(w, f.Data.Process); op = f.Service.Restore(saved);
                    Equal(saved, op.Capture()); Equal(pending, op.Resume()); Equal(random, f.F.T.T.Random.Capture());
                    Sequence(before, NativeWorldCodec.Encode(w, f.Data.Process));
                }
                Equal(DiplomaticContactPhase.Exchange, op.Capture().Phase); Equal(0, op.Capture().Exchange!.Next); Replace();
                var checkpoint = op.Capture();
                foreach (var bad in new[] { checkpoint with { Exchange = null }, checkpoint with { Phase = DiplomaticContactPhase.Completed },
                    checkpoint with { Exchange = checkpoint.Exchange! with { Call = "wrong" } } })
                    Throws<ArgumentException>(() => f.Service.Restore(bad));
                w.Civilizations[2].Treaties[3].RecentContact = false;
                Equal(true, op.Resume(new(0)) is DiplomaticContactDecision.Grant { Value: ResearchGrantDecision.Government });
                Equal(1, op.Capture().Exchange!.Next); Replace();
                using (op)
                {
                    if (failure) { Throws<InvalidOperationException>(() => op.Resume(new(0))); Equal(false, op.CanCapture); }
                    else { op.Resume(new(0)); f.Done(op); }
                }
                Equal(true, w.Civilizations[1].Advances.Contains(AdvanceIds.Monarchy) && w.Civilizations[1].Advances.Contains(AdvanceIds.Republic));
                Equal(true, w.Civilizations[3].Advances.Contains(AdvanceIds.Republic)); Equal(!failure, w.Civilizations[2].Treaties[3].Peace);
                Equal(false, w.Civilizations[2].Treaties[3].RecentContact); Equal(ContactNoticeKind.SignPeace, f.Notices.Single().Kind);
                var after = NativeWorldCodec.Encode(w, f.Data.Process); if (expected is null) expected = after; else Sequence(expected, after);
                f.F.T.T.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void ContactAllyHelpCheckpoint()
    {
        foreach (bool failure in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new ContactFixture([GreetingChoice("contact/ally-help/emissary/greet")]); var w = f.World; f.Pair();
                w.Civilizations[2].Government = w.Civilizations[3].Government = Government.Despotism;
                w.Civilizations[3].UnitsActive[UnitTypeIds.NuclearMissile] = 1;
                w.Civilizations[1].Treaties[2].Alliance = w.Civilizations[2].Treaties[1].Alliance = true; w.Diplomacy.EmissaryResponse = 0;
                w.Civilizations[2].ContinentCities[1] = 2; w.Civilizations[2].ContinentMilitary[1] = 1; w.Civilizations[3].ContinentAttack[1] = 10;
                if (failure) f.FailNotice = ContactNoticeKind.AllyMakesWar;
                var op = f.Begin(); op.Resume();
                void Replace()
                {
                    if (!restore) return;
                    var saved = NativeContactRoundTrip(op.Capture()); var pending = op.Pending; var random = f.F.T.T.Random.Capture(); op.Dispose();
                    var before = NativeWorldCodec.Encode(w, f.Data.Process); op = f.Service.Restore(saved);
                    Equal(saved, op.Capture()); Equal(pending, op.Resume()); Equal(random, f.F.T.T.Random.Capture());
                    Sequence(before, NativeWorldCodec.Encode(w, f.Data.Process));
                }
                Equal(DiplomaticContactPhase.AllyHelp, op.Capture().Phase); Replace(); op.Resume(new(0)); Replace();
                op.Resume(new(0)); Equal(AllyHelpPhase.Bonus, op.Capture().Help!.Phase); Replace();
                var saved = op.Capture();
                foreach (var bad in new[] { saved with { Help = null }, saved with { First = 4 }, saved with { Help = saved.Help! with { Call = "wrong" } } })
                    Throws<ArgumentException>(() => f.Service.Restore(bad));
                w.Multiplayer.LocalHuman = 4; w.Civilizations[2].Treaties[3].RecentContact = false; w.Civilizations[2].Treaties[3].Vendetta = true;
                using (op)
                {
                    if (failure) { Throws<InvalidOperationException>(() => op.Resume(new(1))); Equal(false, op.CanCapture); }
                    else { op.Resume(new(1)); f.Done(op); }
                }
                Equal(true, w.Civilizations[1].Treaties[3].War); Equal(!failure, w.Civilizations[2].Treaties[3].War);
                Equal(failure, w.Civilizations[2].Treaties[3].Vendetta); Equal(!failure, w.Civilizations[2].Treaties[3].Aggressor);
                Equal(false, w.Civilizations[2].Treaties[3].RecentContact); Equal(1, f.Refreshed); Equal(1, f.F.C.Closed);
                Equal(ContactNoticeKind.AllyMakesWar, f.Notices.Single().Kind);
                var after = NativeWorldCodec.Encode(w, f.Data.Process); if (expected is null) expected = after; else Sequence(expected, after);
                f.F.T.T.Random.RequireChoicesConsumed();
            }
        }
    }
}
