using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // V05 §4 / W03: restore actual children at real choices; compare independent uninterrupted runs.
    private static DiplomaticFavors.Operation ReplaceFavor(FavorFixture f, DiplomaticFavors.Operation op)
    {
        var saved = op.Capture(); var pending = op.Pending; op.Dispose();
        var before = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.T.T.Random.Capture();
        var restored = f.Favors.Restore(saved); Equal(saved, restored.Capture()); Equal(pending, restored.Pending);
        if (pending is not null) Equal(pending, restored.Resume());
        Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.T.T.Random.Capture());
        return restored;
    }
    private static void FavorMenuMapCheckpoint()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new FavorFixture(); f.World.Diplomacy.Attitude = 0; f.FailRedraw = true;
            f.T.Know(1, AdvanceIds.MapMaking); f.T.Know(2, AdvanceIds.MapMaking);
            f.World.Map.TileAt(new(2, 2)).RevealedTo = CivilizationSet.Only(2);
            var op = f.Favors.Begin(1, 2, new(10, 8), "favor"); if (restore) op = ReplaceFavor(f, op);
            op.Resume(); if (restore) op = ReplaceFavor(f, op);
            op.Resume(new(2)); var shown = op.Pending;
            f.World.Globals.CivsAlive = CivilizationSet.Only(1).With(2).With(4);
            if (restore) op = ReplaceFavor(f, op);
            Equal(shown, op.Pending); op.Resume(new(0)); Equal(1, op.Capture().Iteration);
            if (restore) op = ReplaceFavor(f, op);
            using (op)
            {
                op.Resume(new(3)); Equal(true, op.Completed); Equal(1, f.MapAccepted); Equal(1, f.Published);
                Equal(true, f.World.Map.TileAt(new(2, 2)).RevealedTo.Contains(1)); Equal(1, op.PresentationFailures.Count);
                using var done = f.Favors.Restore(op.Capture()); Equal(op.Capture(), done.Capture()); Equal(null, done.Resume(new(3)));
            }
            var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
            if (expected is null) expected = after; else Sequence(expected, after);
            f.T.T.Random.RequireChoicesConsumed();
        }
    }
    private static void FavorCashCheckpoint()
    {
        foreach (bool affordable in new[] { false, true }) foreach (bool alliance in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new FavorFixture(affordable ? [FavorBetray(alliance ? "alliance" : "peace", 0)] : []); var w = f.World;
                w.Civilizations[1].Gold = w.Civilizations[2].Gold = 1000; w.Civilizations[1].Reputation = 5;
                w.Civilizations[3].MilitaryStrength = 100; f.FailRefresh = true;
                var op = f.Begin(2); if (restore) op = ReplaceFavor(f, op);
                Equal(350, f.Offer(op).Gold);
                w.Civilizations[2].Gold = 6000; w.Civilizations[1].Gold = affordable ? 600 : 349;
                w.Civilizations[1].Treaties[3] = w.Civilizations[3].Treaties[1] = new() { Peace = true, Alliance = alliance };
                w.Diplomacy.WarTarget = 5; // War still uses the selected target, not the live audience workspace target.
                if (restore) op = ReplaceFavor(f, op);
                using (op)
                {
                    op.Resume(new(-1)); Equal(true, op.Completed);
                    Equal(affordable ? 250 : 349, w.Civilizations[1].Gold); Equal(affordable ? 6350 : 6000, w.Civilizations[2].Gold);
                    Equal(affordable, w.Civilizations[2].Treaties[3].War); Equal(false, w.Civilizations[2].Treaties[5].War);
                    Equal(affordable ? 2 : 0, f.Published); Equal(affordable ? 1 : 0, op.PresentationFailures.Count);
                    if (affordable) Equal(false, w.Civilizations[1].Treaties[3].Alliance);
                }
                var after = NativeWorldCodec.Encode(w, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
                f.T.T.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void FavorGrantCheckpoint()
    {
        foreach (int failure in new[] { 0, 1, 2 })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new FavorFixture(); var w = f.World;
                w.Diplomacy.BestTechnology = 94; w.Diplomacy.SecondTechnology = 95;
                w.Civilizations[2].Gold = 6000; w.Multiplayer.LocalHuman = 2; w.Globals.HumanPlayers = CivilizationSet.Only(1).With(2);
                w.Civilizations[2].Government = Government.Despotism;
                var op = f.Begin(2); var offer = f.Offer(op); Equal(94, offer.First!.Identity);
                w.Diplomacy.BestTechnology = AdvanceIds.Monarchy;
                if (restore) op = ReplaceFavor(f, op);
                Equal(true, op.Resume(new(1)) is DiplomaticFavorDecision.Grant { Decision: ResearchGrantDecision.Government });
                Equal(FavorPhase.FirstGrant, op.Capture().Phase); Equal(true, w.Civilizations[2].Advances.Contains(AdvanceIds.Monarchy));
                w.Diplomacy.SecondTechnology = AdvanceIds.Republic;
                if (restore) op = ReplaceFavor(f, op);
                if (failure == 1) f.T.T.Retained!.FailRevolution = true;
                using (op)
                {
                    if (failure == 1) { Throws<InvalidOperationException>(() => op.Resume(new(1))); }
                    else
                    {
                        Equal(true, op.Resume(new(0)) is DiplomaticFavorDecision.Grant { Decision: ResearchGrantDecision.Government });
                        Equal(FavorPhase.SecondGrant, op.Capture().Phase); Equal(true, w.Civilizations[2].Advances.Contains(AdvanceIds.Republic));
                        if (restore)
                        {
                            // Replace explicitly here because the enclosing using retains the earlier operation.
                            var current = ReplaceFavor(f, op);
                            if (failure == 2) f.T.T.Retained!.FailRevolution = true;
                            using (current)
                            {
                                if (failure == 2) { Throws<InvalidOperationException>(() => current.Resume(new(1))); Equal(false, current.CanCapture); }
                                else { current.Resume(new(0)); Equal(true, current.Completed); }
                            }
                        }
                        else
                        {
                            if (failure == 2) f.T.T.Retained!.FailRevolution = true;
                            if (failure == 2) { Throws<InvalidOperationException>(() => op.Resume(new(1))); Equal(false, op.CanCapture); }
                            else { op.Resume(new(0)); Equal(true, op.Completed); }
                        }
                    }
                    Equal(failure == 0, w.Civilizations[2].Treaties[3].War); Equal(failure == 0 ? 2 : 0, f.Published);
                    Equal(failure == 0 ? null : (int?)AdvanceIds.Monarchy, w.Diplomacy.BestTechnology);
                    Equal(failure == 0 ? null : (int?)AdvanceIds.Republic, w.Diplomacy.SecondTechnology);
                    Equal(false, w.Civilizations[2].Advances.Contains(94) || w.Civilizations[2].Advances.Contains(95));
                    Equal(5000, w.Civilizations[1].Gold); Equal(6000, w.Civilizations[2].Gold);
                }
                var after = NativeWorldCodec.Encode(w, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
                f.T.T.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void FavorExchangeCheckpoint()
    {
        foreach (sbyte count in new sbyte[] { 0, 3 })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new FavorFixture([GreetingChoice("favor/round-0/exchange/round-0/emissary/greet")]); f.T.Pair();
                f.World.Civilizations[2].DiploRequestCount = count;
                var op = f.Begin(1); if (restore) op = ReplaceFavor(f, op);
                op.Resume(new(0)); if (restore) op = ReplaceFavor(f, op);
                op.Resume(new(1)); if (restore) op = ReplaceFavor(f, op);
                op.Resume(new(90));
                if (count == 0)
                {
                    Equal(FavorPhase.Menu, op.Capture().Phase); Equal(1, op.Capture().Iteration);
                    if (restore) op = ReplaceFavor(f, op);
                    op.Resume(new(0));
                }
                using (op)
                {
                    Equal(true, op.Completed); Equal(count, f.World.Civilizations[2].DiploRequestCount);
                    Equal(count == 0 ? 0 : 1, f.Published); Equal(true, f.World.Civilizations[1].Advances.Contains(90));
                }
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
                f.T.T.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void FavorCheckpointFailurePrefixes()
    {
        foreach (int failure in new[] { 1, 2, 3 })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new FavorFixture(); f.FailPublish = failure < 3 ? failure : 0;
                if (failure == 3) f.FailNotice = DiplomaticFavorNoticeKind.Declare;
                var op = f.Begin(2); f.Offer(op); if (restore) op = ReplaceFavor(f, op);
                using (op)
                {
                    Throws<InvalidOperationException>(() => op.Resume(new(1))); Equal(false, op.CanCapture);
                    Throws<InvalidOperationException>(() => op.Capture()); Throws<InvalidOperationException>(() => op.Resume());
                    Equal(4950, f.World.Civilizations[1].Gold); Equal(true, f.World.Civilizations[2].Treaties[3].War);
                    Equal(failure == 2 ? 2 : 1, f.Published); Equal(1, f.Refreshed);
                }
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
            }
        }
    }
    private static void FavorCheckpointValidation()
    {
        var f = new FavorFixture(); using var op = f.Favors.Begin(1, 2, new(10, 8), "favor"); var initial = op.Capture();
        op.Resume(); var menu = op.Capture(); op.Resume(new(2)); var targets = op.Capture(); f.Offer(op); var war = op.Capture();
        foreach (var bad in new[]
        {
            initial with { Actor = -1 }, initial with { Other = 8 }, initial with { Iteration = 1 }, initial with { Phase = (FavorPhase)99 },
            initial with { PresentationFailures = new(["unentered"]) }, menu with { Choice = null }, menu with { Target = 3 },
            targets with { Choice = new DiplomaticFavorDecision.Target(1, new([new(2, "other", "other")])) },
            war with { Target = 0 }, war with { Target = 5 }, war with { Phase = FavorPhase.FirstGrant },
            war with { Choice = new DiplomaticFavorDecision.War(((DiplomaticFavorDecision.War)war.Choice!).Offer with { Gold = null }) }
        }) Throws<ArgumentException>(() => f.Favors.Restore(bad));
        op.Dispose(); Equal(false, op.CanCapture); Throws<ObjectDisposedException>(() => op.Capture());
        var x = new FavorFixture([GreetingChoice("favor/round-0/exchange/round-0/emissary/greet")]); x.T.Pair(); using var exchange = x.Begin(1);
        var saved = exchange.Capture();
        foreach (var bad in new[] { saved with { Exchange = null }, saved with { Iteration = 1 }, saved with { Exchange = saved.Exchange! with { Mode = 1 } } })
            Throws<ArgumentException>(() => x.Favors.Restore(bad));
        var g = new FavorFixture(); g.World.Diplomacy.BestTechnology = AdvanceIds.Monarchy; g.World.Diplomacy.SecondTechnology = 94;
        g.World.Civilizations[2].Gold = 6000; g.World.Multiplayer.LocalHuman = 2; g.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2);
        g.World.Civilizations[2].Government = Government.Despotism; using var grant = g.Begin(2); g.Offer(grant); grant.Resume(new(1)); saved = grant.Capture();
        foreach (var bad in new[] { saved with { Grant = null }, saved with { Target = null }, saved with { Phase = FavorPhase.SecondGrant }, saved with { Grant = saved.Grant! with { Source = 3 } } })
            Throws<ArgumentException>(() => g.Favors.Restore(bad));
    }
    private static void ContactFavorCheckpoint()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new ContactFixture([GreetingChoice("contact/first-audience/emissary/greet")]); var w = f.World;
            var op = f.Begin(1, 2); op.Resume(); op.Resume(new(0)); op.Resume(new(1));
            w.Globals.CivsAlive = w.Globals.CivsAlive.With(3); w.Civilizations[2].Treaties[3] = new() { Contact = true };
            w.Civilizations[1].Treaties[3] = new() { War = true };
            w.Diplomacy.BestTechnology = AdvanceIds.Monarchy; w.Diplomacy.SecondTechnology = AdvanceIds.Republic;
            w.Civilizations[2].Gold = 6000; w.Multiplayer.LocalHuman = 2; w.Globals.HumanPlayers = CivilizationSet.Only(1).With(2);
            w.Civilizations[2].Government = Government.Despotism;
            void Replace()
            {
                if (!restore) return;
                var saved = NativeContactRoundTrip(op.Capture()); var pending = op.Pending; var random = f.F.T.T.Random.Capture(); op.Dispose();
                var before = NativeWorldCodec.Encode(w, f.Data.Process); op = f.Service.Restore(saved);
                Equal(saved, op.Capture()); Equal(pending, op.Resume()); Equal(random, f.F.T.T.Random.Capture());
                Sequence(before, NativeWorldCodec.Encode(w, f.Data.Process));
            }
            op.Resume(new(7)); Replace();
            var conversation = op.Capture().Audience!.Conversation!;
            foreach (var bad in new[] { conversation with { Favor = null }, conversation with { Favor = conversation.Favor! with { Focus = new(2, 2) } }, conversation with { Round = 0 } })
                Throws<ArgumentException>(() => f.F.C.Conversation.Restore(bad));
            op.Resume(new(2)); Replace(); op.Resume(new(3)); Replace(); op.Resume(new(1));
            Equal(FavorPhase.FirstGrant, op.Capture().Audience!.Conversation!.Favor!.Phase); Replace();
            op.Resume(new(0)); Equal(FavorPhase.SecondGrant, op.Capture().Audience!.Conversation!.Favor!.Phase); Replace();
            op.Resume(new(0)); Equal(true, w.Civilizations[2].Treaties[3].War); Equal(2, f.F.C.Published); Replace();
            w.Multiplayer.LocalHuman = 1;
            using (op) { op.Resume(new(0)); f.Done(op); }
            Equal(1, f.F.C.Closed); Equal(true, w.Civilizations[1].Treaties[2].RecentContact);
            var after = NativeWorldCodec.Encode(w, f.Data.Process);
            if (expected is null) expected = after; else Sequence(expected, after);
        }
    }
}
