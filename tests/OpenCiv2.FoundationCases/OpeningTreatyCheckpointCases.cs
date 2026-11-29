using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // V05 §6: authored continuation regressions, using actual reception/grant/treaty children.
    private static OpeningTreaties.Operation ReplaceOpening(OpeningTreatyFixture f, OpeningTreaties.Operation op)
    {
        var saved = op.Capture(); var pending = op.Pending; op.Dispose();
        var before = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.F.T.T.Random.Capture();
        var restored = f.Service.Restore(saved); Equal(saved, restored.Capture()); Equal(pending, restored.Pending);
        if (pending is not null) Equal(pending, restored.Resume());
        Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.F.T.T.Random.Capture());
        return restored;
    }
    private static void OpeningAllianceCheckpoint()
    {
        foreach (int reply in new[] { 0, 1 })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new OpeningTreatyFixture(); f.World.Diplomacy.WarTarget = 3;
                var op = f.Begin(); if (restore) op = ReplaceOpening(f, op);
                op.Resume(); if (restore) op = ReplaceOpening(f, op);
                op.Resume(new(0)); Equal(3, f.Offer(op).Target!.Civilization);
                f.World.Diplomacy.WarTarget = 4; // The prepared name stays, but acceptance reads the live target.
                if (restore) op = ReplaceOpening(f, op);
                using (op)
                {
                    op.Resume(new(reply)); f.Done(op);
                    Equal(false, f.World.Civilizations[1].Treaties[3].War);
                    Equal(reply == 1, f.World.Civilizations[1].Treaties[4].War);
                    Equal(true, op.Result!.TreatyMade);
                    using var done = f.Service.Restore(op.Capture()); Equal(op.Result, done.Result); Equal(null, done.Resume(new(1)));
                }
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
            }
        }
    }
    private static void OpeningCashCheckpoint()
    {
        foreach (bool war in new[] { false, true }) foreach (bool accept in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new OpeningTreatyFixture(); f.NoPeace(war); f.World.Diplomacy.Fear = 4; f.FailRefresh = true;
                var op = f.Begin(); op.Resume(); if (restore) op = ReplaceOpening(f, op);
                op.Resume(new(1)); Equal(war ? OpeningTreatyOfferKind.Gold : OpeningTreatyOfferKind.GoldForPeace, f.Offer(op).Kind);
                Equal(200, f.Offer(op).Gold); f.World.Civilizations[2].Gold = 1; f.World.Diplomacy.Fear = 20;
                if (restore) op = ReplaceOpening(f, op);
                op.Resume(new(accept ? -1 : 0));
                if (!op.Completed)
                {
                    Equal(OpeningTreatyOfferKind.Peace, f.Offer(op).Kind);
                    if (restore) op = ReplaceOpening(f, op);
                    op.Resume(new(0));
                }
                using (op)
                {
                    f.Done(op); Equal(accept ? 5200 : 5000, f.World.Civilizations[1].Gold);
                    Equal(accept ? -199 : 1, f.World.Civilizations[2].Gold); Equal(accept ? 1 : 0, f.Refreshes);
                    Equal(accept ? 1 : 0, op.PresentationFailures.Count); Equal(accept, op.Result!.Conceded);
                    using var done = f.Service.Restore(op.Capture()); Equal(op.Capture(), done.Capture());
                }
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
            }
        }
    }
    private static void OpeningGrantCheckpoint()
    {
        foreach (bool grovel in new[] { false, true }) foreach (bool failure in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new OpeningTreatyFixture(); f.NoPeace(true); var w = f.World;
                w.Diplomacy.Fear = grovel ? 1 : 4; w.Civilizations[2].CityCount = grovel ? (short)1 : (short)2;
                f.F.T.Know(2, AdvanceIds.Monarchy); f.F.T.T.Retained!.FailRevolution = failure;
                w.Diplomacy.WantedTechnology = grovel ? null : 94;
                f.FailRefresh = true;
                var op = f.Begin(); op.Resume(); op.Resume(new(1));
                Equal(grovel ? OpeningTreatyOfferKind.Grovel : OpeningTreatyOfferKind.Technology, f.Offer(op).Kind);
                w.Civilizations[2].Gold = 1234; w.Diplomacy.WantedTechnology = AdvanceIds.Monarchy;
                if (restore) op = ReplaceOpening(f, op);
                Equal(true, op.Resume(new(1)) is OpeningTreatyDecision.Grant { Value: ResearchGrantDecision.Government });
                Equal(true, w.Civilizations[1].Advances.Contains(AdvanceIds.Monarchy));
                Equal(true, w.Civilizations[1].Treaties[2].War);
                if (grovel)
                {
                    Equal(6234, w.Civilizations[1].Gold); Equal(1, op.PresentationFailures.Count);
                    Equal(AdvanceIds.Monarchy + 1, op.Capture().NextAdvance);
                    // A later live advance is granted; an earlier newly known advance is behind the retained cursor.
                    f.F.T.Know(2, 0); f.F.T.Know(2, 90);
                }
                else { Equal(false, op.Capture().Progress.Conceded); }
                if (restore) op = ReplaceOpening(f, op);
                using (op)
                {
                    if (failure)
                    {
                        Throws<InvalidOperationException>(() => op.Resume(new(1))); Equal(false, op.CanCapture);
                        Throws<InvalidOperationException>(() => op.Capture()); Equal(true, w.Civilizations[1].Treaties[2].War);
                    }
                    else
                    {
                        op.Resume(new(0)); if (!op.Completed) op.Resume(new(0)); f.Done(op);
                        Equal(true, op.Result!.Conceded); Equal(10, w.Diplomacy.LastContact);
                        if (grovel)
                        {
                            Equal(true, w.Civilizations[1].Advances.Contains(90)); Equal(false, w.Civilizations[1].Advances.Contains(0));
                            Equal(1, f.Refreshes); Equal(1, op.PresentationFailures.Count);
                        }
                    }
                }
                var after = NativeWorldCodec.Encode(w, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
            }
        }
    }
    private static void OpeningEmissaryCheckpoint()
    {
        foreach (string stage in new[] { "alliance", "ceasefire", "peace" })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new OpeningTreatyFixture([GreetingChoice("opening/" + stage + "-emissary/greet")]);
                if (stage != "alliance") f.NoPeace(stage == "ceasefire");
                f.World.Diplomacy.AskedEmissary = false; f.World.Diplomacy.EmissaryResponse = 0;
                var op = f.Begin(); Equal(true, op.Resume() is OpeningTreatyDecision.Emissary { Value: EmissaryDecision.Receive });
                if (restore) op = ReplaceOpening(f, op);
                Equal(true, op.Resume(new(2)) is OpeningTreatyDecision.Emissary { Value: EmissaryDecision.Intelligence });
                if (restore) op = ReplaceOpening(f, op);
                Equal(true, op.Resume(new(0)) is OpeningTreatyDecision.Emissary { Value: EmissaryDecision.Receive });
                if (restore) op = ReplaceOpening(f, op);
                Equal(true, op.Resume(new(0)) is OpeningTreatyDecision.Offer);
                if (restore) op = ReplaceOpening(f, op);
                using (op) { op.Resume(new(0)); if (!op.Completed) op.Resume(new(0)); f.Done(op); }
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
            }
        }
    }
    private static void OpeningSenateCheckpoint()
    {
        foreach (int first in new[] { 0, 1 }) foreach (int second in new[] { 0, 1 })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var choices = new List<Choice> { OpeningRoll("peace-wonder", 2, first) };
                if (first == 0) choices.Add(OpeningRoll("peace-senate", 2, second));
                var f = new OpeningTreatyFixture(choices); f.NoPeace(true); f.Wonder(WonderIds.GreatWall);
                f.World.Civilizations[1].Government = Government.Republic; f.World.Civilizations[1].Flags.SenateActive = true;
                var op = f.Begin(); op.Resume(); if (restore) op = ReplaceOpening(f, op);
                op.Resume(new(1)); Equal(OpeningTreatyOfferKind.Peace, f.Offer(op).Kind);
                Equal(true, op.Capture().Progress.SenateBlocked);
                if (restore) op = ReplaceOpening(f, op);
                using (op) { op.Resume(new(1)); f.Done(op); Equal(first == 1 || second == 1, f.World.Civilizations[1].Treaties[2].Peace); }
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
            }
        }
    }
    private static void OpeningCheckpointValidation()
    {
        var f = new OpeningTreatyFixture(); using var op = f.Begin(); var initial = op.Capture();
        op.Resume(); var offer = op.Capture();
        foreach (var bad in new[]
        {
            initial with { Actor = -1 }, initial with { Other = 8 }, initial with { Inputs = null! }, initial with { Call = "" },
            initial with { Phase = OpeningTreatyPhase.Cash }, initial with { Progress = null! }, initial with { NextAdvance = 1 },
            initial with { Progress = initial.Progress with { Conceded = true } }, initial with { PresentationFailures = new(["unentered"]) },
            offer with { Offer = null }, offer with { ResumePhase = OpeningTreatyPhase.PeaceOffer }, offer with { PresentationFailures = null! },
            offer with { Offer = offer.Offer! with { Kind = OpeningTreatyOfferKind.Peace } },
            offer with { Offer = offer.Offer! with { Recipient = 2 } }, offer with { Offer = offer.Offer! with { Gold = 10 } },
            offer with { Offer = offer.Offer! with { Target = new(3, "wrong", "wrong") } }
        }) Throws<ArgumentException>(() => f.Service.Restore(bad));
        op.Dispose(); Equal(false, op.CanCapture); Throws<ObjectDisposedException>(() => op.Capture());
        f = new(); f.NoPeace(true); f.World.Diplomacy.Fear = 1; f.World.Civilizations[2].CityCount = 1;
        f.F.T.Know(2, AdvanceIds.Monarchy); using var grovel = f.Begin(); grovel.Resume(); grovel.Resume(new(1)); grovel.Resume(new(1));
        var grant = grovel.Capture();
        foreach (var bad in new[]
        {
            grant with { Grant = null }, grant with { NextAdvance = 0 }, grant with { NextAdvance = 101 },
            grant with { NextAdvance = grant.NextAdvance + 1 }, grant with { ResumePhase = OpeningTreatyPhase.Peace },
            grant with { Grant = grant.Grant! with { Source = 3 } }, grant with { Progress = grant.Progress with { Conceded = false } }
        }) Throws<ArgumentException>(() => f.Service.Restore(bad));
        var reception = new OpeningTreatyFixture(); reception.World.Diplomacy.AskedEmissary = false; reception.World.Diplomacy.EmissaryResponse = 0;
        using var ask = reception.Begin(); ask.Resume(); var received = ask.Capture();
        foreach (var bad in new[] { received with { Emissary = null }, received with { ResumePhase = OpeningTreatyPhase.Grant }, received with { Call = "wrong" } })
            Throws<ArgumentException>(() => reception.Service.Restore(bad));
    }
    private static void ContactOpeningCheckpoint()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new ContactFixture([GreetingChoice("contact/first-audience/emissary/greet")]);
            var op = f.Begin(1, 2); op.Resume(); op.Resume(new(0));
            Equal(true, op.Pending is DiplomaticContactDecision.Audience { Value: DiplomaticAudienceDecision.Treaty });
            var saved = NativeContactRoundTrip(op.Capture()); var audience = saved.Audience!;
            foreach (var bad in new[]
            {
                audience with { Opening = null }, audience with { Progress = audience.Progress with { Stop = true } },
                audience with { Opening = audience.Opening! with { Other = 3 } },
                audience with { Opening = audience.Opening! with { Inputs = audience.Opening!.Inputs with { Paid = true } } }
            }) Throws<ArgumentException>(() => f.F.Service.Restore(bad));
            if (restore)
            {
                var pending = op.Pending; op.Dispose(); var before = NativeWorldCodec.Encode(f.World, f.Data.Process);
                var random = f.F.T.T.Random.Capture(); op = f.Service.Restore(saved);
                Equal(saved, op.Capture()); Equal(pending, op.Resume()); Equal(random, f.F.T.T.Random.Capture());
                Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process));
            }
            using (op)
            {
                op.Resume(new(1)); Equal(true, op.CanCapture); DiplomaticContact.ValidateState(op.Capture());
                op.Resume(new(0)); f.Done(op); Equal(1, f.F.C.Closed); Equal(true, f.World.Civilizations[1].Treaties[2].RecentContact);
            }
            var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
            if (expected is null) expected = after; else Sequence(expected, after);
        }
    }
}
