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
    // V05 §5 / W03: actual nested operations, without replaying their committed prefix.
    private static TreatyNegotiation.Operation ReplaceTreaty(TreatyFixture f, TreatyNegotiation.Operation op)
    {
        var saved = op.Capture(); var pending = op.Pending; op.Dispose();
        var before = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.T.T.Random.Capture();
        var restored = f.Negotiation.Restore(saved); Equal(saved, restored.Capture()); Equal(pending, restored.Pending);
        if (pending is not null) Equal(pending, restored.Resume());
        Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.T.T.Random.Capture());
        return restored;
    }
    private static DiplomaticDemands.Operation ReplaceDemand(DemandFixture f, DiplomaticDemands.Operation op)
    {
        var saved = op.Capture(); var pending = op.Pending; op.Dispose();
        var before = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.T.T.Random.Capture();
        var restored = f.Demands.Restore(saved); Equal(saved, restored.Capture()); Equal(pending, restored.Pending);
        if (pending is not null) Equal(pending, restored.Resume());
        Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.T.T.Random.Capture());
        return restored;
    }
    private static void TreatyGoldCheckpoint()
    {
        foreach (bool accept in new[] { false, true }) foreach (bool alliance in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new TreatyFixture([TreatyPayment("gold", uint.MaxValue)]); var w = f.World;
                w.Civilizations[2].DiploRequestCount = 2; w.Civilizations[1].Gold = 1000; f.FailRefresh = true;
                var op = f.Begin(alliance); if (restore) op = ReplaceTreaty(f, op);
                var offer = (TreatyNegotiationDecision.Gold)op.Resume()!; Equal(450, offer.Price); Equal(1, offer.Variant);
                w.Civilizations[1].Gold = 0; w.Civilizations[2].Gold = 1500; w.Civilizations[2].MilitaryStrength = 1;
                w.Diplomacy.Attitude = 99; w.Diplomacy.PeaceInclination = -100;
                if (restore) op = ReplaceTreaty(f, op);
                using (op)
                {
                    op.Resume(new(accept ? -1 : 0)); Equal(true, op.Completed); Equal(false, op.EndsAudience);
                    Equal(accept ? -450 : 0, w.Civilizations[1].Gold); Equal(accept ? 1950 : 1500, w.Civilizations[2].Gold);
                    Equal(accept ? 1 : 0, f.Agreements.Count); Equal(accept ? 1 : 0, op.PresentationFailures.Count);
                    using var done = f.Negotiation.Restore(op.Capture()); Equal(op.Capture(), done.Capture()); Equal(null, done.Resume(new(1)));
                }
                var after = NativeWorldCodec.Encode(w, f.Data.Process); if (expected is null) expected = after; else Sequence(expected, after);
                f.T.T.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void TreatyGrantCheckpoint()
    {
        foreach (int failure in new[] { 0, 1, 2 })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new TreatyFixture([TreatyPayment("secret")]); var w = f.World;
                f.T.Know(1, 93); f.T.Know(1, AdvanceIds.Monarchy); f.T.Know(1, 94, 9); f.T.Know(1, 95, 3);
                w.Diplomacy.BestTechnology = 93; w.Diplomacy.SecondTechnology = 95; w.Civilizations[2].DiploRequestCount = 2;
                w.Globals.Difficulty = Difficulty.Chieftain; w.Diplomacy.Attitude = 60; w.Civilizations[2].Attitude[1] = 60;
                w.Globals.HumanPlayers = CivilizationSet.Only(1).With(2); w.Multiplayer.LocalHuman = 2; w.Civilizations[2].Government = Government.Despotism;
                var op = f.Begin(); Equal(93, ((TreatyNegotiationDecision.Technology)op.Resume()!).Advance.Identity);
                w.Diplomacy.BestTechnology = AdvanceIds.Monarchy; if (restore) op = ReplaceTreaty(f, op);
                Equal(true, op.Resume(new(1)) is TreatyNegotiationDecision.Grant { Decision: ResearchGrantDecision.Government });
                Equal(true, w.Civilizations[2].Advances.Contains(AdvanceIds.Monarchy)); Equal(true, op.Capture().Paid);
                w.Diplomacy.BestTechnology = 94; if (restore) op = ReplaceTreaty(f, op);
                f.T.T.Retained!.FailRevolution = failure == 1; f.FailAgreement = failure == 2;
                using (op)
                {
                    if (failure != 0)
                    {
                        Throws<InvalidOperationException>(() => op.Resume(new(failure == 1 ? 1 : 0)));
                        Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture()); Throws<InvalidOperationException>(() => op.Resume());
                    }
                    else { op.Resume(new(0)); Equal(true, op.Completed); }
                    Equal((byte)(failure == 1 ? 60 : 17), w.Civilizations[2].Attitude[1]);
                    Equal(failure == 1 ? 94 : 95, w.Diplomacy.BestTechnology);
                    Equal(failure == 1 ? 95 : (int?)null, w.Diplomacy.SecondTechnology);
                    Equal(failure != 1, w.Civilizations[1].Treaties[2].Alliance);
                    Equal(false, w.Civilizations[2].Advances.Contains(93)); Equal(false, w.Civilizations[2].Advances.Contains(94));
                }
                var after = NativeWorldCodec.Encode(w, f.Data.Process); if (expected is null) expected = after; else Sequence(expected, after);
                f.T.T.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void TreatyWonderCheckpoint()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new TreatyFixture([TreatyPayment("secret"), TreatyPayment("gold")]); var w = f.World;
            f.Wonder(WonderIds.GreatWall); f.T.Know(1, 94); w.Diplomacy.BestTechnology = 94;
            w.Diplomacy.WarTarget = 3; w.Civilizations[2].DiploRequestCount = 2;
            var op = f.Begin(false); Equal(true, op.Resume() is TreatyNegotiationDecision.Technology);
            if (restore) op = ReplaceTreaty(f, op);
            Equal(true, op.Resume(new(0)) is TreatyNegotiationDecision.Gold); Equal(PeaceReasons.Wonder, op.Capture().PeaceReasons);
            w.Globals.WonderCity[WonderIds.GreatWall] = -1; w.Diplomacy.TargetIsLeader = true;
            if (restore) op = ReplaceTreaty(f, op);
            Equal(true, op.Resume(new(0)) is TreatyNegotiationDecision.Solidarity);
            if (restore) op = ReplaceTreaty(f, op);
            using (op) { op.Resume(new(0)); Equal(true, op.Completed); Equal(false, op.EndsAudience); }
            Equal(NegotiatedTreatyKind.Peace, f.Agreements.Single().Kind); Equal(5000, w.Civilizations[1].Gold);
            Equal(false, w.Civilizations[2].Advances.Contains(94));
            var after = NativeWorldCodec.Encode(w, f.Data.Process); if (expected is null) expected = after; else Sequence(expected, after);
            f.T.T.Random.RequireChoicesConsumed();
        }
    }
    private static void TreatySolidarityCheckpoint()
    {
        foreach (bool paid in new[] { false, true }) foreach (bool failure in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new TreatyFixture(paid ? [TreatyPayment("secret")] : []); var w = f.World;
                w.Diplomacy.WarTarget = 3; w.Globals.PowerRank[1] = 7; w.Globals.Difficulty = Difficulty.Chieftain;
                if (paid) { f.T.Know(1, 94); w.Diplomacy.BestTechnology = 94; w.Civilizations[2].DiploRequestCount = 2; }
                var op = f.Begin(false); op.Resume(); if (paid) op.Resume(new(1));
                Equal(true, op.Pending is TreatyNegotiationDecision.Solidarity); if (restore) op = ReplaceTreaty(f, op);
                f.FailNotice = failure;
                using (op)
                {
                    if (failure) { Throws<InvalidOperationException>(() => op.Resume(new(0))); Equal(false, op.CanCapture); }
                    else { op.Resume(new(0)); Equal(true, op.Completed); }
                    Equal(!failure && !paid, op.EndsAudience); Equal((sbyte)(paid ? 3 : 1), w.Civilizations[2].DiploRequestCount);
                }
                Equal(paid ? TreatyNegotiationNoticeKind.ThanksAnyway : TreatyNegotiationNoticeKind.Goodbye, f.Notices.Single().Kind);
                var after = NativeWorldCodec.Encode(w, f.Data.Process); if (expected is null) expected = after; else Sequence(expected, after);
                f.T.T.Random.RequireChoicesConsumed();
            }
        }
        foreach (bool alliance in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new TreatyFixture(); var w = f.World; w.Globals.Turn = 101; w.Globals.PowerRank[3] = 5;
                w.Civilizations[1].Treaties[3].Contact = true; w.Diplomacy.WarTarget = 3;
                var op = f.Begin(alliance); Equal(3, ((TreatyNegotiationDecision.Solidarity)op.Resume()!).Target.Civilization);
                w.Diplomacy.WarTarget = 4; if (restore) op = ReplaceTreaty(f, op);
                using (op) { op.Resume(new(1)); Equal(true, op.Completed); }
                Equal(true, w.Civilizations[1].Treaties[4].War); Equal(false, w.Civilizations[1].Treaties[3].War);
                Equal(alliance, w.Civilizations[2].Treaties[4].War); Equal(alliance, w.Civilizations[2].Treaties[4].ExtendedAggressor);
                Equal(null, w.Diplomacy.WarTarget);
                var after = NativeWorldCodec.Encode(w, f.Data.Process); if (expected is null) expected = after; else Sequence(expected, after);
                f.T.T.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void DemandExchangeCheckpoint()
    {
        foreach (sbyte captured in new sbyte[] { 1, 2 })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new DemandFixture(); var w = f.World; f.Alliance(); f.T.Know(2, AdvanceIds.Monarchy);
                w.Civilizations[2].NumAdvances = 20; w.Civilizations[2].DiploRequestCount = captured; w.Diplomacy.Fear = 0;
                var op = f.Begin(4); if (restore) op = ReplaceDemand(f, op); op.Resume();
                Equal(captured < 2 ? 3 : 2, op.Capture().Exchange!.Mode);
                w.Civilizations[2].DiploRequestCount = 120;
                if (restore) op = ReplaceDemand(f, op);
                if (captured == 2)
                {
                    Equal(true, op.Pending is DiplomaticDemandDecision.Technology { Decision: TechnologyNegotiationDecision.Sale });
                    op.Resume(new(1)); if (restore) op = ReplaceDemand(f, op);
                }
                Equal(true, op.Pending is DiplomaticDemandDecision.Technology { Decision: TechnologyNegotiationDecision.Grant { Decision: ResearchGrantDecision.Government } });
                using (op)
                {
                    op.Resume(new(0)); Equal(true, op.Completed); Equal(false, op.EndsAudience);
                    using var done = f.Demands.Restore(op.Capture()); Equal(op.Capture(), done.Capture()); Equal(null, done.Resume());
                }
                Equal(true, w.Civilizations[1].Advances.Contains(AdvanceIds.Monarchy)); Equal((sbyte)120, w.Civilizations[2].DiploRequestCount);
                Equal(0, f.Notices.Count);
                var after = NativeWorldCodec.Encode(w, f.Data.Process); if (expected is null) expected = after; else Sequence(expected, after);
                f.T.T.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void DemandGrantCheckpoint()
    {
        foreach (bool failure in new[] { false, true }) foreach (bool hadCeasefire in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new DemandFixture(); var w = f.World; f.Intruder(); f.FailRedraw = true;
                f.T.Know(2, AdvanceIds.Monarchy); w.Diplomacy.WantedTechnology = AdvanceIds.Monarchy; w.Diplomacy.Fear = 2;
                var op = f.Begin(); Equal(true, op.Resume() is DiplomaticDemandDecision.Grant { Decision: ResearchGrantDecision.Government });
                Equal(new MapPoint(20, 8), f.Data.Unit(0).Position); Equal(1, f.Redraws.Count); Equal(1, op.PresentationFailures.Count);
                w.Diplomacy.WantedTechnology = 94; w.Diplomacy.HadCeasefire = hadCeasefire; f.Peace(false);
                // Returning after a grant must neither repeat withdrawal nor recompute its tribute.
                f.Data.Stacks.Relocate(0, new(10, 8), false); w.Civilizations[2].DiploRequestCount = -50;
                if (restore) op = ReplaceDemand(f, op);
                f.T.T.Retained!.FailRevolution = failure;
                using (op)
                {
                    if (failure) { Throws<InvalidOperationException>(() => op.Resume(new(1))); Equal(false, op.CanCapture); }
                    else { op.Resume(new(0)); Equal(true, op.Completed); }
                    Equal(failure ? 94 : (int?)null, w.Diplomacy.WantedTechnology);
                    Equal(!failure, w.Civilizations[1].Treaties[2].Ceasefire); Equal(!failure && !hadCeasefire, w.Civilizations[1].Treaties[2].Tribute);
                }
                Equal(new MapPoint(10, 8), f.Data.Unit(0).Position); Equal(1, f.Redraws.Count); Equal((sbyte)-50, w.Civilizations[2].DiploRequestCount);
                Equal(true, w.Civilizations[1].Advances.Contains(AdvanceIds.Monarchy)); Equal(false, w.Civilizations[1].Advances.Contains(94));
                var after = NativeWorldCodec.Encode(w, f.Data.Process); if (expected is null) expected = after; else Sequence(expected, after);
                f.T.T.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void ProposalCheckpointValidation()
    {
        var f = new TreatyFixture([TreatyPayment("gold")]); f.World.Civilizations[2].DiploRequestCount = 2;
        using var treaty = f.Begin(); treaty.Resume(); var saved = treaty.Capture();
        foreach (var bad in new[] { saved with { Phase = TreatyNegotiationPhase.GoldOffer }, saved with { Paid = true }, saved with { Offer = null },
            saved with { Willing = false }, saved with { PeaceReasons = PeaceReasons.Wonder }, saved with { AllianceReasons = (AllianceReasons)8 },
            saved with { Offer = ((TreatyNegotiationDecision.Gold)saved.Offer!) with { Recipient = 3 } }, saved with { EndsAudience = true } })
            Throws<ArgumentException>(() => f.Negotiation.Restore(bad));
        treaty.Dispose(); Equal(false, treaty.CanCapture); Throws<ObjectDisposedException>(() => treaty.Capture());
        var d = new DemandFixture(); d.T.Know(2, AdvanceIds.Monarchy); d.World.Diplomacy.Fear = 2; d.World.Diplomacy.WantedTechnology = AdvanceIds.Monarchy;
        using var demand = d.Begin(); demand.Resume(); var ds = demand.Capture();
        foreach (var bad in new[] { ds with { Grant = null }, ds with { Proposal = 5 }, ds with { Moved = 1 }, ds with { EndsAudience = true },
            ds with { Grant = ds.Grant! with { Civilization = 2 } }, ds with { Grant = ds.Grant! with { Call = "wrong" } } })
            Throws<ArgumentException>(() => d.Demands.Restore(bad));
        var e = new DemandFixture(); e.Alliance(); e.T.Know(2, AdvanceIds.Monarchy); e.World.Civilizations[2].NumAdvances = 20;
        e.World.Civilizations[2].DiploRequestCount = 2;
        using var proposal = e.Proposals.BeginResponse(1, 2, 3, "proposal"); proposal.Resume(); var ps = proposal.Capture();
        foreach (var bad in new[] { ps with { Demand = null }, ps with { Proposal = 1 }, ps with { EndsAudience = true },
            ps with { Demand = ps.Demand! with { Exchange = ps.Demand.Exchange! with { Mode = 0 } } },
            ps with { Demand = ps.Demand! with { Other = 3 } } })
            Throws<ArgumentException>(() => e.Proposals.Restore(bad));
        proposal.Dispose(); Equal(false, proposal.CanCapture); Throws<ObjectDisposedException>(() => proposal.Resume(new(1)));
    }
    private static void ContactProposalCheckpoint()
    {
        foreach (bool treaty in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                List<Choice> choices = [GreetingChoice("contact/first-audience/emissary/greet")];
                if (treaty) choices.Add(Choice.Create(new("V05.treaty-secret", "contact/first-audience/conversation/round-0/proposal/treaty"),
                    new SamplingLaw.SecondaryRange(0, 1), ChoiceCode.Secondary(0)));
                var f = new ContactFixture(choices); var w = f.World;
                var op = f.Begin(1, 2); op.Resume(); op.Resume(new(0)); op.Resume(new(1));
                w.Civilizations[2].DiploRequestCount = 2; w.Diplomacy.Attitude = 20; w.Diplomacy.PeaceInclination = 10;
                if (treaty)
                {
                    w.Diplomacy.BestTechnology = AdvanceIds.Monarchy; f.F.T.Know(1, AdvanceIds.Monarchy);
                    w.Globals.HumanPlayers = CivilizationSet.Only(1).With(2); w.Multiplayer.LocalHuman = 2; w.Civilizations[2].Government = Government.Despotism;
                }
                else
                {
                    f.F.T.Know(2, AdvanceIds.Monarchy); w.Diplomacy.WantedTechnology = AdvanceIds.Monarchy; w.Diplomacy.Fear = 2;
                    w.Diplomacy.LastContact = -100;
                }
                void Replace()
                {
                    if (!restore) return;
                    var checkpoint = NativeContactRoundTrip(op.Capture()); var pending = op.Pending; var random = f.F.T.T.Random.Capture(); op.Dispose();
                    var before = NativeWorldCodec.Encode(w, f.Data.Process); op = f.Service.Restore(checkpoint);
                    Equal(checkpoint, op.Capture()); Equal(pending, op.Resume()); Equal(random, f.F.T.T.Random.Capture());
                    Sequence(before, NativeWorldCodec.Encode(w, f.Data.Process));
                }
                op.Resume(new(treaty ? 1 : 4)); Replace();
                var conversation = op.Capture().Audience!.Conversation!;
                foreach (var bad in new[] { conversation with { Proposal = null }, conversation with { Round = 0 },
                    conversation with { Proposal = conversation.Proposal! with { Call = "wrong" } } })
                    Throws<ArgumentException>(() => f.F.C.Conversation.Restore(bad));
                if (treaty) { op.Resume(new(1)); Replace(); }
                Equal(true, w.Civilizations[treaty ? 2 : 1].Advances.Contains(AdvanceIds.Monarchy));
                w.Multiplayer.LocalHuman = 1; op.Resume(new(0));
                if (!op.Completed) { Replace(); op.Resume(new(0)); }
                using (op) { f.Done(op); }
                Equal(1, f.F.C.Closed); Equal(1, f.F.C.F.BlinkClears); Equal(true, w.Civilizations[1].Treaties[2].RecentContact);
                var after = NativeWorldCodec.Encode(w, f.Data.Process); if (expected is null) expected = after; else Sequence(expected, after);
            }
        }
    }
}
