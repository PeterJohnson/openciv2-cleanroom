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
    // V05 §§4,6: specification-derived continuation regressions, not native-file qualification.
    private static DiplomaticGifts.Operation ReplaceGift(GiftFixture f, DiplomaticGifts.Operation op)
    {
        var saved = op.Capture(); var pending = op.Pending; op.Dispose();
        var before = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.T.T.Random.Capture();
        var restored = f.Gifts.Restore(saved); Equal(saved, restored.Capture()); Equal(pending, restored.Pending);
        if (pending is not null) Equal(pending, restored.Resume());
        Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.T.T.Random.Capture());
        return restored;
    }
    private static DiplomaticConversation.Operation ReplaceConversation(ConversationFixture f, DiplomaticConversation.Operation op)
    {
        var saved = op.Capture(); var pending = op.Pending; op.Dispose();
        var before = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.F.T.T.Random.Capture();
        var restored = f.Conversation.Restore(saved); Equal(saved, restored.Capture()); Equal(pending, restored.Pending);
        if (pending is not null) Equal(pending, restored.Resume());
        Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.F.T.T.Random.Capture());
        return restored;
    }
    private static void GiftCashCheckpoint()
    {
        foreach (int amount in new[] { 150, -150, 0 })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new GiftFixture(); f.World.Civilizations[1].Gold = 150; f.FailRefresh = true;
                var op = f.Gifts.Begin(1, 2, "gift"); if (restore) op = ReplaceGift(f, op);
                op.Resume(); if (restore) op = ReplaceGift(f, op);
                op.Resume(new(2)); var shown = op.Pending;
                f.World.Civilizations[1].Gold = 1;
                if (restore) op = ReplaceGift(f, op);
                Equal(shown, op.Pending);
                using (op)
                {
                    op.Resume(new(amount)); Equal(true, op.Completed);
                    Equal(1 - amount, f.World.Civilizations[1].Gold); Equal(777 + amount, f.World.Civilizations[2].Gold);
                    Equal(amount == 0 ? 0 : 1, op.PresentationFailures.Count);
                    using var done = f.Gifts.Restore(op.Capture()); Equal(null, done.Resume(new(500)));
                }
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
                f.T.T.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void GiftTechnologyCheckpoint()
    {
        foreach (int selected in new[] { 1, 2 }) foreach (bool failure in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new GiftFixture(); f.T.Know(1, 94, 4); f.T.Know(1, 95, 9);
                f.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2); f.World.Multiplayer.LocalHuman = 2;
                f.World.Civilizations[2].Government = Government.Despotism; f.T.T.Retained!.FailRevolution = failure;
                var op = f.Begin(1); var shown = op.Pending;
                // Reply values live best for either choice, but transfers live best/second respectively.
                f.World.Diplomacy.BestTechnology = selected == 1 ? AdvanceIds.Monarchy : 94;
                f.World.Diplomacy.SecondTechnology = AdvanceIds.Monarchy;
                if (restore) op = ReplaceGift(f, op);
                Equal(shown, op.Pending);
                Equal(true, op.Resume(new(selected)) is DiplomaticGiftDecision.Grant { Decision: ResearchGrantDecision.Government });
                int benefit = op.Capture().Benefit;
                f.World.Diplomacy.BestTechnology = 95;
                f.Data.Rules.Advances[94] = f.Data.Rules.Advances[94] with { AiValue = 99 };
                if (restore) op = ReplaceGift(f, op);
                using (op)
                {
                    if (failure)
                    {
                        Throws<InvalidOperationException>(() => op.Resume(new(1))); Equal(false, op.CanCapture);
                        Equal(0, f.World.Diplomacy.GiftsThisMeeting); Equal((byte)50, f.World.Civilizations[2].Attitude[1]);
                    }
                    else
                    {
                        op.Resume(new(0)); Equal(true, op.Completed); Equal(1, f.World.Diplomacy.GiftsThisMeeting);
                        Equal((byte)Math.Clamp(50 - benefit, 0, 100), f.World.Civilizations[2].Attitude[1]);
                    }
                    Equal(true, f.World.Civilizations[2].Advances.Contains(AdvanceIds.Monarchy));
                }
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
                f.T.T.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void GiftMilitaryCheckpoint()
    {
        foreach (bool breakthrough in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new GiftFixture(breakthrough ? [Choice.Create(new("V05.gift-breakthrough", "gift"), new SamplingLaw.PrimaryModulo(2), ChoiceCode.Primary(0))] : []);
                f.Military(breakthrough ? 95 : -1); f.FailRefresh = true;
                if (breakthrough)
                {
                    f.Data.Rules.Advances[95] = f.Data.Rules.Advances[95] with { Prerequisites = new([(AdvanceReference)AdvanceIds.Monarchy, AdvanceReference.None]) };
                    f.Data.Rules.Advances[AdvanceIds.Monarchy] = f.Data.Rules.Advances[AdvanceIds.Monarchy] with { Prerequisites = new([AdvanceReference.None, AdvanceReference.None]) };
                    f.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2); f.World.Multiplayer.LocalHuman = 2;
                    f.World.Civilizations[2].Government = Government.Despotism;
                }
                var op = f.Begin(3); if (restore) op = ReplaceGift(f, op);
                op.Resume(new(0)); Equal(new CitySlot(1), op.Capture().Target);
                f.World.Entities.Cities.Storage[1].Position = new(22, 8);
                f.Data.AddCity(2, 2, new(10, 8)); // A new nearer city must not replace the captured destination.
                if (restore) op = ReplaceGift(f, op);
                op.Resume(new(0));
                Equal((byte)2, f.Data.Unit(0).Owner.Value); Equal(new MapPoint(22, 8), f.Data.Unit(0).Position);
                Sequence(new[] { 1, 0 }, f.Refreshed); Equal(2, op.PresentationFailures.Count);
                if (breakthrough)
                {
                    Equal(true, op.Pending is DiplomaticGiftDecision.Grant { Decision: ResearchGrantDecision.Government });
                    Equal(GiftGrantPurpose.Breakthrough, op.Capture().Purpose);
                    if (restore) op = ReplaceGift(f, op);
                    op.Resume(new(0));
                }
                using (op)
                {
                    Equal(true, op.Completed); Equal(0, f.World.Diplomacy.GiftsThisMeeting);
                    Equal((byte)1, f.World.Civilizations[2].UnitsActive[0]); Equal(2, f.Refreshed.Count);
                    Equal(breakthrough, f.World.Civilizations[2].Advances.Contains(AdvanceIds.Monarchy));
                }
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
                f.T.T.Random.RequireChoicesConsumed();
            }
        }
    }
    private static void ConversationMenuCheckpoint()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new ConversationFixture(); f.FailRefresh = true;
            f.World.Civilizations[1].ReputationCredit[7] = -2;
            var op = f.Begin(opening: QuietAudience with { TreatyMade = true });
            if (restore) op = ReplaceConversation(f, op);
            op.Resume(); var shown = (DiplomaticConversationDecision.Menu)op.Pending!;
            if (restore) op = ReplaceConversation(f, op);
            Equal((sbyte)-1, f.World.Civilizations[1].ReputationCredit[7]); Equal(1, f.Notices.Count);
            // Changing relations does not rebuild the prepared menu. An accepted unsupported value still dispatches.
            f.World.Civilizations[2].Treaties[1].Alliance = true;
            if (restore) op = ReplaceConversation(f, op);
            Equal(shown, op.Pending); op.Resume(new(99)); Equal(1, op.Capture().Round);
            Equal(true, ((DiplomaticConversationDecision.Menu)op.Pending!).Options.Contains(6));
            if (restore) op = ReplaceConversation(f, op);
            op.Resume(new(8)); Equal(2, op.Capture().Round); if (restore) op = ReplaceConversation(f, op);
            op.Resume(new(2)); if (restore) op = ReplaceConversation(f, op);
            op.Resume(new(150)); Equal(1, op.PresentationFailures.Count); if (restore) op = ReplaceConversation(f, op);
            using (op)
            {
                op.Resume(new(0)); f.Done(op); Equal(1, f.World.Diplomacy.GiftsThisMeeting); Equal(1, f.Refreshed);
                using var done = f.Conversation.Restore(op.Capture()); Equal(null, done.Resume()); Equal(1, f.Closed);
            }
            var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
            if (expected is null) expected = after; else Sequence(expected, after);
        }
    }
    private static void ConversationEmissaryCheckpoint()
    {
        foreach (bool accept in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new ConversationFixture(accept ? [GreetingChoice("conversation/emissary/greet")] : []);
                f.F.Peace(false); f.World.Diplomacy.AskedEmissary = false; f.World.Diplomacy.EmissaryResponse = 0;
                f.World.Civilizations[2].Treaties[1].Contact = false;
                var op = f.Begin(false, QuietAudience with { NoContact = true });
                Equal(true, op.Resume() is DiplomaticConversationDecision.Emissary { Decision: EmissaryDecision.Receive });
                if (restore) op = ReplaceConversation(f, op);
                if (accept)
                {
                    op.Resume(new(2)); if (restore) op = ReplaceConversation(f, op);
                    op.Resume(new(0)); if (restore) op = ReplaceConversation(f, op);
                }
                op.Resume(new(accept ? 0 : 1));
                using (op) { if (accept) op.Resume(new(0)); f.Done(op); }
                var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
            }
        }
    }
    private static void ConversationCleanupCheckpoint()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new ConversationFixture(); f.F.Peace(false); var w = f.World;
            w.Diplomacy.HadCeasefire = true; w.Diplomacy.DeclareWar = true; w.Civilizations[2].DiploRequestCount = -128;
            w.Civilizations[1].Treaties[2].Incident = true;
            var op = f.Cleanup(opening: QuietAudience with { Ended = true, Conceded = true });
            if (restore) op = ReplaceConversation(f, op);
            op.Resume(); Equal((sbyte)-64, w.Civilizations[2].DiploRequestCount); Equal(false, op.Completed);
            if (restore) op = ReplaceConversation(f, op);
            // The accepted cleanup prefix is not replayed at its cooperative continuation boundary.
            w.Civilizations[1].Treaties[2].Incident = true; w.Civilizations[2].Treaties[1].HostileIntent = false;
            op.Resume(new(99)); Equal((sbyte)0, w.Civilizations[2].DiploRequestCount); Equal(false, op.Completed);
            if (restore) op = ReplaceConversation(f, op);
            w.Diplomacy.Attitude = 100;
            using (op) { op.Resume(); f.Done(op); }
            Equal((sbyte)1, w.Civilizations[2].DiploRequestCount); Equal(true, w.Civilizations[1].Treaties[2].Incident);
            Equal(false, w.Civilizations[2].Treaties[1].HostileIntent); Equal(ConversationNoticeKind.CeaseExpire, f.Notices.Single().Kind);
            var after = NativeWorldCodec.Encode(w, f.Data.Process);
            if (expected is null) expected = after; else Sequence(expected, after);
        }
    }
    private static void ConversationIntelligenceCheckpoint()
    {
        foreach (bool failTutorial in new[] { false, true })
        {
            byte[]? expected = null;
            foreach (bool restore in new[] { false, true })
            {
                var f = new ConversationFixture(); var w = f.World; f.FailClose = true;
                w.Globals.Difficulty = Difficulty.Chieftain; f.F.T.Know(2, AdvanceIds.Writing); w.Multiplayer.LocalHuman = 3;
                var op = f.Cleanup(); Equal(true, op.Resume() is DiplomaticConversationDecision.Intelligence);
                Equal(1, f.Closed); Equal(1, op.PresentationFailures.Count); Equal(true, w.Civilizations[1].Treaties[2].Embassy);
                if (restore) op = ReplaceConversation(f, op);
                w.Globals.GameOptions.Tutorial = true; f.War(); w.Civilizations[2].CityCount = 5;
                w.Globals.PowerRank[1] = 1; w.Globals.PowerRank[2] = 4;
                if (failTutorial) f.FailNotice = ConversationNoticeKind.SchismTutorial;
                using (op)
                {
                    if (failTutorial)
                    {
                        Throws<InvalidOperationException>(() => op.Resume(new(0))); Equal(false, op.CanCapture);
                        Equal(true, w.Diplomacy.AiMeetingActive); Throws<InvalidOperationException>(() => op.Capture());
                    }
                    else { op.Resume(new(0)); f.Done(op); }
                    Equal(1, f.Closed); Equal(1, op.PresentationFailures.Count); Equal(2, f.Notices.Count);
                }
                var after = NativeWorldCodec.Encode(w, f.Data.Process);
                if (expected is null) expected = after; else Sequence(expected, after);
            }
        }
    }
    private static void ConversationCheckpointValidation()
    {
        var f = new ConversationFixture(); using var op = f.Begin(); var initial = op.Capture(); op.Resume(); var menu = op.Capture();
        foreach (var bad in new[]
        {
            initial with { Actor = -1 }, initial with { Other = 8 }, initial with { Opening = null! }, initial with { Focus = null },
            initial with { Phase = ConversationPhase.Greeting }, initial with { Round = -1 }, initial with { Ended = true },
            initial with { PresentationFailures = new(["unentered"]) }, menu with { Menu = null }, menu with { CleanupOnly = true },
            menu with { Menu = menu.Menu! with { Options = new([0, 0, 7, 8]) } }, menu with { Menu = menu.Menu! with { Recipient = 2 } }
        }) Throws<ArgumentException>(() => f.Conversation.Restore(bad));
        op.Resume(new(7)); Equal(true, op.CanCapture); DiplomaticConversation.ValidateState(op.Capture());
        op.Resume(new(0)); Equal(true, op.CanCapture); op.Dispose(); Throws<ObjectDisposedException>(() => op.Capture());
        var g = new GiftFixture(); g.Military(); using var gift = g.Begin(3); var city = gift.Capture(); gift.Resume(new(0)); var unit = gift.Capture();
        foreach (var bad in new[]
        {
            city with { Choice = null }, city with { Source = new(0) }, city with { Purpose = GiftGrantPurpose.Technology },
            unit with { Target = null }, unit with { Target = new(256) }, unit with { Benefit = 10 }, unit with { Phase = GiftPhase.Gold },
            unit with { Choice = new DiplomaticGiftDecision.Unit(1, new([new(new(2048), "outside")])) }
        }) Throws<ArgumentException>(() => g.Gifts.Restore(bad));
        var tech = new GiftFixture(); tech.T.Know(1, AdvanceIds.Monarchy);
        tech.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2); tech.World.Multiplayer.LocalHuman = 2;
        tech.World.Civilizations[2].Government = Government.Despotism;
        using var grant = tech.Begin(1); grant.Resume(new(1)); var saved = grant.Capture();
        foreach (var bad in new[] { saved with { Grant = null }, saved with { Purpose = GiftGrantPurpose.None }, saved with { Grant = saved.Grant! with { Source = 3 } } })
            Throws<ArgumentException>(() => tech.Gifts.Restore(bad));
    }
    private static void ContactConversationCheckpoint()
    {
        byte[]? expected = null;
        foreach (bool restore in new[] { false, true })
        {
            var f = new ContactFixture([GreetingChoice("contact/first-audience/emissary/greet")]);
            var op = f.Begin(1, 2); op.Resume(); op.Resume(new(0)); op.Resume(new(1));
            Equal(true, op.Pending is DiplomaticContactDecision.Audience { Value: DiplomaticAudienceDecision.Conversation { Value: DiplomaticConversationDecision.Menu } });
            f.F.T.Know(1, AdvanceIds.Monarchy); f.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2);
            f.World.Multiplayer.LocalHuman = 2; f.World.Civilizations[2].Government = Government.Despotism;
            void Replace()
            {
                if (!restore) return;
                var saved = NativeContactRoundTrip(op.Capture()); var pending = op.Pending; var random = f.F.T.T.Random.Capture(); op.Dispose();
                var before = NativeWorldCodec.Encode(f.World, f.Data.Process); op = f.Service.Restore(saved);
                Equal(saved, op.Capture()); Equal(pending, op.Resume()); Equal(random, f.F.T.T.Random.Capture());
                Sequence(before, NativeWorldCodec.Encode(f.World, f.Data.Process));
            }
            var audience = op.Capture().Audience!;
            foreach (var bad in new[]
            {
                audience with { Conversation = null }, audience with { Progress = audience.Progress with { Stop = true } },
                audience with { Conversation = audience.Conversation! with { PlayerInitiated = true } },
                audience with { Conversation = audience.Conversation! with { Opening = audience.Conversation!.Opening with { Paid = true } } }
            }) Throws<ArgumentException>(() => f.F.Service.Restore(bad));
            Replace(); op.Resume(new(8)); Replace(); op.Resume(new(1)); Replace(); op.Resume(new(1));
            Equal(true, op.Pending is DiplomaticContactDecision.Audience
            {
                Value: DiplomaticAudienceDecision.Conversation
                { Value: DiplomaticConversationDecision.Gift { Decision: DiplomaticGiftDecision.Grant } }
            });
            Replace(); op.Resume(new(0)); Replace();
            // Keep the second ordered audience unadmitted; this case isolates the retained first conversation.
            f.World.Multiplayer.LocalHuman = 1;
            using (op) { op.Resume(new(0)); f.Done(op); }
            Equal(1, f.World.Diplomacy.GiftsThisMeeting); Equal(1, f.F.C.Closed); Equal(true, f.World.Civilizations[1].Treaties[2].RecentContact);
            var after = NativeWorldCodec.Encode(f.World, f.Data.Process);
            if (expected is null) expected = after; else Sequence(expected, after);
        }
    }
}
