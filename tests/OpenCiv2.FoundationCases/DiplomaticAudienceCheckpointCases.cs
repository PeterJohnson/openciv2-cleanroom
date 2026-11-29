using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // V05 §6 / S02 §7: continuation regression evidence. Compare independent runs
    // with and without replacement at actual decisions, under identical scripted RNG.
    private static DiplomaticAudience.Operation ReplaceAudience(AudienceFixture f, DiplomaticAudience.Operation op, bool rebindEvents = false)
    {
        var saved = op.Capture(); var pending = op.Pending;
        DiplomaticAudience.ValidateState(saved); op.Dispose();
        if (rebindEvents) f.World.Events.Collection.Restore(f.World.Events.Collection.Capture());
        byte[] before = NativeWorldCodec.Encode(f.World, f.Data.Process);
        var random = f.T.T.Random.Capture();
        var restored = f.Service.Restore(saved);
        Equal(saved, restored.Capture()); Equal(pending, restored.Pending);
        if (pending is not null) Equal(pending, restored.Resume());
        Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process));
        Equal(random, f.T.T.Random.Capture());
        return restored;
    }
    private static void AudienceEmissaryCheckpoint()
    {
        foreach (bool accept in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new AudienceFixture(accept ? [AudienceGreeting()] : []);
                f.World.Civilizations[2].DiploRequestCount = 8;
                var op = f.Begin();
                if (restore) op = ReplaceAudience(f, op);
                f.Receive(op); Equal((sbyte)0, f.World.Civilizations[2].DiploRequestCount);
                var saved = op.Capture(); Equal(AudiencePhase.AfterOpeningEmissary, saved.ResumePhase);
                // The prepared emissary survives later workspace changes; entry must not rerun.
                f.World.Diplomacy.Fear = 3; f.World.Diplomacy.GiftsThisMeeting = 7;
                f.World.Civilizations[2].DiploRequestCount = 2;
                if (restore) op = ReplaceAudience(f, op);
                using (op)
                {
                    Equal(saved, op.Capture()); op.Resume(new(accept ? 0 : 1)); f.Done(op);
                    Equal(7, f.World.Diplomacy.GiftsThisMeeting);
                    using var done = f.Service.Restore(op.Capture()); Equal(null, done.Resume(new(0)));
                    Equal(1, f.C.Closed);
                }
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
            }
        }
    }
    private static void AudienceTributeCheckpoint()
    {
        foreach (int reply in new[] { 0, 1, 2 })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new AudienceFixture([AudienceGreeting(), AudienceSecondary("tribute", 3)]);
                var w = f.World; var op = f.Begin(); f.Receive(op);
                w.Diplomacy.Demand = 4000; w.Diplomacy.RequestMode = 2; w.Diplomacy.HadCeasefire = true;
                op.Resume(new(0)); Equal(4000, f.Offer(op).Gold);
                w.Diplomacy.Demand = 75; f.FailRefresh = true;
                if (restore) op = ReplaceAudience(f, op);
                using (op)
                {
                    Equal(4000, f.Offer(op).Gold); op.Resume(new(reply)); f.End(op);
                    Equal(reply == 1 ? 4925 : 5000, w.Civilizations[1].Gold);
                    Equal(reply == 1 ? 852 : 777, w.Civilizations[2].Gold);
                    Equal(reply == 1 ? 1 : 0, f.Refreshes); Equal(reply == 1 ? 1 : 0, op.PresentationFailures.Count);
                    using var terminal = f.Service.Restore(op.Capture());
                    Equal(op.Capture(), terminal.Capture()); Equal(null, terminal.Resume(new(reply)));
                }
                var after = NativeWorldCodec.Encode(w, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
            }
        }
    }
    private static void AudienceWarCheckpoint()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new AudienceFixture([AudienceGreeting(), AudiencePrimary("war-payment", 1)]);
            var w = f.World; var op = f.Begin(); f.Receive(op);
            w.Globals.CivsAlive = w.Globals.CivsAlive.With(3).With(4);
            w.Diplomacy.WarTarget = 3; op.Resume(new(0)); Equal(3, f.Offer(op).Target!.Civilization);
            w.Diplomacy.WarTarget = 4;
            if (restore) op = ReplaceAudience(f, op);
            using (op)
            {
                Equal(3, f.Offer(op).Target!.Civilization); op.Resume(new(1));
                Equal(false, w.Civilizations[1].Treaties[3].War); Equal(true, w.Civilizations[1].Treaties[4].War);
                f.End(op);
            }
            var after = NativeWorldCodec.Encode(w, f.Data.Process);
            if (expected is null) expected = after; else Sequence(expected, after);
        }
    }
    private static void AudienceTechnologyCheckpoint()
    {
        foreach (bool second in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new AudienceFixture([AudienceGreeting(), AudienceSecondary("technology", 2)]);
                f.T.Know(1, 94); f.T.Know(1, 95); f.T.Know(1, 93);
                var w = f.World; var op = f.Begin(); f.Receive(op);
                w.Diplomacy.Aggressive = true; w.Diplomacy.NearbyUnits = 1;
                op.Resume(new(0)); Equal(95, f.Offer(op).Advance!.Identity);
                w.Diplomacy.BestTechnology = 93;
                if (restore) op = ReplaceAudience(f, op);
                Equal(95, f.Offer(op).Advance!.Identity); op.Resume(new(1));
                Equal(true, w.Civilizations[2].Advances.Contains(93)); Equal(false, w.Civilizations[2].Advances.Contains(95));
                Equal(AudienceOfferKind.OverABarrel, f.Offer(op).Kind); Equal(94, f.Offer(op).Advance!.Identity);
                w.Diplomacy.BestTechnology = 95; if (!second) w.Diplomacy.Aggressive = false;
                if (restore) op = ReplaceAudience(f, op);
                using (op)
                {
                    Equal(94, f.Offer(op).Advance!.Identity); op.Resume(new(second ? 1 : 0)); f.End(op);
                    Equal(second, w.Civilizations[2].Advances.Contains(95)); Equal(false, w.Civilizations[2].Advances.Contains(94));
                }
                var after = NativeWorldCodec.Encode(w, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
            }
        }
    }
    private static void AudienceGrantCheckpoint()
    {
        foreach (bool second in new[] { false, true }) foreach (int reply in new[] { 0, 1 })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new AudienceFixture([AudienceGreeting(), AudienceSecondary("technology", 2)]);
                f.T.Know(1, AdvanceIds.Monarchy); var w = f.World;
                // Accepting revolution runs the real city recalculation for the recipient.
                for (int i = 0; i < f.Data.Rules.Terrain.Length; ++i)
                    f.Data.Rules.Terrain[i] = f.Data.Rules.Terrain[i] with { Food = 2, Shields = 1, Trade = 1, Work = new() };
                if (second) f.T.Know(1, 95);
                w.Globals.HumanPlayers = w.Globals.HumanPlayers.With(2); w.Multiplayer.LocalHuman = 2;
                var op = f.Begin(true); op.Resume(); Equal(AudienceOfferKind.Technology, f.Offer(op).Kind);
                if (restore) op = ReplaceAudience(f, op);
                if (second)
                {
                    w.Diplomacy.Aggressive = true; w.Diplomacy.NearbyUnits = 1; op.Resume(new(1));
                    Equal(AudienceOfferKind.OverABarrel, f.Offer(op).Kind);
                    if (restore) op = ReplaceAudience(f, op);
                }
                Equal(true, op.Resume(new(1)) is DiplomaticAudienceDecision.Grant { Value: ResearchGrantDecision.Government });
                var saved = op.Capture();
                Equal(second ? AudiencePhase.AfterSecondGrant : AudiencePhase.AfterTechnologyGrant, saved.ResumePhase);
                foreach (var bad in new[]
                {
                    saved with { Grant = saved.Grant! with { Source = 2 } },
                    saved with { Grant = saved.Grant! with { SkipPedia = true } },
                    saved with { ResumePhase = AudiencePhase.TechnologyOffer }
                }) Throws<ArgumentException>(() => f.Service.Restore(bad));
                Equal(true, w.Civilizations[2].Advances.Contains(AdvanceIds.Monarchy));
                int advances = w.Civilizations[2].NumAdvances;
                if (restore) op = ReplaceAudience(f, op);
                using (op)
                {
                    op.Resume(new(reply)); f.End(op); Equal(advances, (int)w.Civilizations[2].NumAdvances);
                    Equal(reply == 1 ? Government.Anarchy : Government.Despotism, w.Civilizations[2].Government);
                }
                var after = NativeWorldCodec.Encode(w, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
            }
        }
    }
    private static void AudiencePermissionCheckpoint()
    {
        foreach (bool library in new[] { false, true }) foreach (bool deny in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new EventFixture(); var e = library ? f.Library() : PermissionEvent(f, false, "permission");
                e.Values.Trigger = EventTrigger.Negotiation; e.Values.WhoCiv = 1; e.Values.WhomCiv = 2;
                e.Values.TalkerType = e.Values.ListenerType = 4; e.Values.DenyNegotiation = deny; e.Values.Actions.JustOnce = true;
                f.World.Events.Loaded = true; f.World.Diplomacy.GiftsThisMeeting = 7;
                f.World.Diplomacy.SelectedPair = (6, 7);
                var op = f.Contact.F.Begin();
                Equal(true, op.Resume() is DiplomaticAudienceDecision.Scenario);
                Equal(AudiencePhase.Permission, op.Capture().Phase);
                e.Values.DenyNegotiation = !deny;
                if (restore) op = ReplaceAudience(f.Contact.F, op, rebindEvents: true);
                using (op)
                {
                    Equal(true, f.World.Diplomacy.AiMeetingActive); var pending = op.Resume(new(0));
                    if (deny)
                    {
                        Equal(null, pending); Equal((6, 7), f.World.Diplomacy.SelectedPair);
                        Equal(7, f.World.Diplomacy.GiftsThisMeeting); Equal(0, f.Contact.F.C.Closed);
                    }
                    else
                    {
                        Equal(true, pending is DiplomaticAudienceDecision.Emissary);
                        Equal((2, 1), f.World.Diplomacy.SelectedPair); Equal(0, f.World.Diplomacy.GiftsThisMeeting);
                        f.World.Diplomacy.Fear = 3; Equal(null, op.Resume(new(1))); f.Contact.F.Done(op);
                    }
                    Equal(deny, op.ScenarioDenied); Equal(false, f.World.Diplomacy.AiMeetingActive);
                    Equal(true, f.World.Events.Collection.At(0).Values.Actions.Consumed);
                    using var done = f.Contact.F.Service.Restore(op.Capture()); Equal(null, done.Resume());
                }
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
                f.Consumed();
            }
        }
    }
    private static void AudienceCheckpointValidation()
    {
        var f = new AudienceFixture(); using var op = f.Begin(); var initial = op.Capture(); f.Receive(op); var saved = op.Capture();
        foreach (var bad in new[]
        {
            initial with { PresentationFailures = new(["not entered"]) }, initial with { Progress = initial.Progress with { Paid = true } },
            saved with { Actor = -1 }, saved with { Other = 8 }, saved with { Call = "wrong" },
            saved with { Phase = AudiencePhase.Setup }, saved with { Emissary = null }, saved with { ScenarioDenied = true },
            saved with { ResumePhase = AudiencePhase.Grant }, saved with { PresentationFailures = null! },
            saved with { Emissary = saved.Emissary! with { Actor = 2 } },
            saved with { Emissary = saved.Emissary! with { Accepted = true } }
        }) Throws<ArgumentException>(() => f.Service.Restore(bad));
        op.Dispose(); Equal(false, op.CanCapture); Throws<ObjectDisposedException>(() => op.Capture());
        var tribute = new AudienceFixture([AudienceGreeting(), AudienceSecondary("tribute", 3)]);
        using var demand = tribute.Begin(); tribute.Receive(demand);
        tribute.World.Diplomacy.Demand = 100; tribute.World.Diplomacy.RequestMode = 2; demand.Resume(new(0));
        saved = demand.Capture();
        foreach (var bad in new[]
        {
            saved with { Offer = null }, saved with { ResumePhase = AudiencePhase.WarReply },
            saved with { Offer = saved.Offer! with { Kind = AudienceOfferKind.JoinWar } },
            saved with { Offer = saved.Offer! with { Recipient = 2 } },
            saved with { Offer = saved.Offer! with { Advance = new(1, "wrong kind") } }
        }) Throws<ArgumentException>(() => tribute.Service.Restore(bad));
        demand.Resume(new(0));
        if (demand.Pending is DiplomaticAudienceDecision.Treaty)
        {
            Equal(true, demand.CanCapture); DiplomaticAudience.ValidateState(demand.Capture()); demand.Resume(new(1));
        }
        Equal(true, demand.CanCapture); DiplomaticAudience.ValidateState(demand.Capture()); tribute.End(demand);
        var exchange = new AudienceFixture([AudienceGreeting()]); exchange.T.Pair(); using var trade = exchange.Begin();
        exchange.Receive(trade); trade.Resume(new(0)); Equal(true, trade.Pending is DiplomaticAudienceDecision.Technology);
        Equal(true, trade.CanCapture); var state = trade.Capture(); trade.Dispose();
        using var resumed = exchange.Service.Restore(state); Equal(state, resumed.Capture()); Equal(true, resumed.Resume() is DiplomaticAudienceDecision.Technology);
    }
}
