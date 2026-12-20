using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

public sealed partial class SinglePlayerDiplomacyPresentation
{
    internal static string Declaration(OperationContext context, string partner, string target) =>
        DiplomacyText.Read(context, DiplomacyTextKind.FavorNoticeDeclare,
            $"The {partner}: We have declared war on the {target}.", new(Name: partner, Target: target));

    public void Notice(TechnologyNegotiationNotice notice) => Tell(notice.Recipient,
        notice.Kind switch
        {
            TechnologyNegotiationNoticeKind.RefusedMedium => DiplomacyText.Read(Current, DiplomacyTextKind.TechnologyNoticeRefusedMedium, $"The {notice.Counterpart.Plural}: We decline to exchange knowledge.", new(Name: notice.Counterpart.Plural)),
            TechnologyNegotiationNoticeKind.RefusedMad => DiplomacyText.Read(Current, DiplomacyTextKind.TechnologyNoticeRefusedMad, $"The {notice.Counterpart.Plural}: We will not exchange knowledge with you!", new(Name: notice.Counterpart.Plural)),
            TechnologyNegotiationNoticeKind.WonderBlocked => DiplomacyText.Read(Current, DiplomacyTextKind.TechnologyNoticeWonderBlocked, $"The {notice.Counterpart.Plural}: We will not exchange technology while competing for {notice.Wonder ?? throw new InvalidOperationException("A wonder notice requires its name")}.", new(Name: notice.Counterpart.Plural, Wonder: notice.Wonder ?? throw new InvalidOperationException("A wonder notice requires its name"))),
            TechnologyNegotiationNoticeKind.NotNow => DiplomacyText.Read(Current, DiplomacyTextKind.TechnologyNoticeNotNow, $"The {notice.Counterpart.Plural}: We are not ready for another technology exchange.", new(Name: notice.Counterpart.Plural)),
            TechnologyNegotiationNoticeKind.Unavailable => DiplomacyText.Read(Current, DiplomacyTextKind.TechnologyNoticeUnavailable, $"The {notice.Counterpart.Plural}: We have no technology available for this exchange.", new(Name: notice.Counterpart.Plural)),
            TechnologyNegotiationNoticeKind.Gift => DiplomacyText.Read(Current, DiplomacyTextKind.TechnologyNoticeGift, $"The {notice.Counterpart.Plural}: We offer you {Technology(notice.Technology)} as a gift.", new(Name: notice.Counterpart.Plural, Advance: Technology(notice.Technology))),
            TechnologyNegotiationNoticeKind.Petty => DiplomacyText.Read(Current, DiplomacyTextKind.TechnologyNoticePetty, $"The {notice.Counterpart.Plural}: Your proposed technology exchange is insufficient.", new(Name: notice.Counterpart.Plural)),
            _ => throw new ArgumentOutOfRangeException(nameof(notice))
        }, notice is { Kind: TechnologyNegotiationNoticeKind.Gift, Technology: { } gift }
            ? AdvanceDisplay.Prepare(Current, gift.Identity, $"Gift from {notice.Counterpart.Plural}", false) : null);
    public void Notice(OpeningTreatyNotice notice) => Tell(notice.Recipient, notice.Kind switch
    {
        OpeningTreatyNoticeKind.DidNotProve => DiplomacyText.Read(Current, DiplomacyTextKind.OpeningNoticeDidNotProve, $"The {notice.Partner.Plural} are not convinced of your solidarity.", new(Name: notice.Partner.Plural)),
        OpeningTreatyNoticeKind.ContinueUN => DiplomacyText.Read(Current, DiplomacyTextKind.OpeningNoticeContinueUN, $"Your {Wonder(WonderIds.UnitedNations)} permits continued war with the {notice.Partner.Plural}.", new(Wonder: Wonder(WonderIds.UnitedNations), Name: notice.Partner.Plural)),
        OpeningTreatyNoticeKind.ContinueHawks => DiplomacyText.Read(Current, DiplomacyTextKind.OpeningNoticeContinueHawks, $"The senate permits continued war with the {notice.Partner.Plural}.", new(Name: notice.Partner.Plural)),
        OpeningTreatyNoticeKind.OverruleCease => DiplomacyText.Read(Current, DiplomacyTextKind.OpeningNoticeOverruleCease, $"The senate requires acceptance of a ceasefire with the {notice.Partner.Plural}.", new(Name: notice.Partner.Plural)),
        OpeningTreatyNoticeKind.WallOverCease => DiplomacyText.Read(Current, DiplomacyTextKind.OpeningNoticeWallOverCease, $"The {notice.Partner.Plural}' {Wonder(WonderIds.GreatWall)} requires a ceasefire.", new(Name: notice.Partner.Plural, Wonder: Wonder(WonderIds.GreatWall))),
        OpeningTreatyNoticeKind.UNOverCease => DiplomacyText.Read(Current, DiplomacyTextKind.OpeningNoticeUNOverCease, $"The {notice.Partner.Plural}' {Wonder(WonderIds.UnitedNations)} requires a ceasefire.", new(Name: notice.Partner.Plural, Wonder: Wonder(WonderIds.UnitedNations))),
        OpeningTreatyNoticeKind.ContinueWar => DiplomacyText.Read(Current, DiplomacyTextKind.OpeningNoticeContinueWar, $"War with the {notice.Partner.Plural} continues.", new(Name: notice.Partner.Plural)),
        OpeningTreatyNoticeKind.Worthless => DiplomacyText.Read(Current, DiplomacyTextKind.OpeningNoticeWorthless, $"The {notice.Partner.Plural} doubt that you will honor the ceasefire.", new(Name: notice.Partner.Plural)),
        OpeningTreatyNoticeKind.OverrulePeace => DiplomacyText.Read(Current, DiplomacyTextKind.OpeningNoticeOverrulePeace, $"The senate requires peace with the {notice.Partner.Plural}.", new(Name: notice.Partner.Plural)),
        OpeningTreatyNoticeKind.WallOverPeace => DiplomacyText.Read(Current, DiplomacyTextKind.OpeningNoticeWallOverPeace, $"The {notice.Partner.Plural}' {Wonder(WonderIds.GreatWall)} requires peace.", new(Name: notice.Partner.Plural, Wonder: Wonder(WonderIds.GreatWall))),
        OpeningTreatyNoticeKind.UNOverPeace => DiplomacyText.Read(Current, DiplomacyTextKind.OpeningNoticeUNOverPeace, $"The {notice.Partner.Plural}' {Wonder(WonderIds.UnitedNations)} requires peace.", new(Name: notice.Partner.Plural, Wonder: Wonder(WonderIds.UnitedNations))),
        OpeningTreatyNoticeKind.NoPeace => DiplomacyText.Read(Current, DiplomacyTextKind.OpeningNoticeNoPeace, $"No peace agreement was reached with the {notice.Partner.Plural}.", new(Name: notice.Partner.Plural)),
        _ => throw new ArgumentOutOfRangeException(nameof(notice))
    });
    public void Notice(TreatyNegotiationNotice notice)
    {
        Tell(notice.Recipient, notice.Kind switch
        {
            TreatyNegotiationNoticeKind.NoSmall => DiplomacyText.Read(Current, DiplomacyTextKind.TreatyNoticeNoSmall, $"The {notice.Partner.Plural}: Your civilization is too weak for {(notice.Alliance ? "an alliance" : "peace")}.", new(Name: notice.Partner.Plural, Treaty: DiplomacyText.Treaty(Current, notice.Alliance))),
            TreatyNegotiationNoticeKind.NoThanks => DiplomacyText.Read(Current, DiplomacyTextKind.TreatyNoticeNoThanks, $"The {notice.Partner.Plural}: We are not interested in {(notice.Alliance ? "an alliance" : "peace")}.", new(Name: notice.Partner.Plural, Treaty: DiplomacyText.Treaty(Current, notice.Alliance))),
            TreatyNegotiationNoticeKind.NoPatience => DiplomacyText.Read(Current, DiplomacyTextKind.TreatyNoticeNoPatience, $"The {notice.Partner.Plural}: We have no patience for further proposals of {(notice.Alliance ? "an alliance" : "peace")}.", new(Name: notice.Partner.Plural, Treaty: DiplomacyText.Treaty(Current, notice.Alliance))),
            TreatyNegotiationNoticeKind.NoDislike => DiplomacyText.Read(Current, DiplomacyTextKind.TreatyNoticeNoDislike, $"The {notice.Partner.Plural}: Our relations do not favor {(notice.Alliance ? "an alliance" : "peace")}.", new(Name: notice.Partner.Plural, Treaty: DiplomacyText.Treaty(Current, notice.Alliance))),
            TreatyNegotiationNoticeKind.NoWinning => DiplomacyText.Read(Current, DiplomacyTextKind.TreatyNoticeNoWinning, $"The {notice.Partner.Plural}: We will not strengthen your position by agreeing to {(notice.Alliance ? "an alliance" : "peace")}.", new(Name: notice.Partner.Plural, Treaty: DiplomacyText.Treaty(Current, notice.Alliance))),
            TreatyNegotiationNoticeKind.NoBetrayWeak or TreatyNegotiationNoticeKind.NoBetray => DiplomacyText.Read(Current, DiplomacyTextKind.TreatyNoticeNoBetrayWeak, $"The {notice.Partner.Plural}: We cannot trust you to honor {(notice.Alliance ? "an alliance" : "peace")}.", new(Name: notice.Partner.Plural, Treaty: DiplomacyText.Treaty(Current, notice.Alliance))),
            TreatyNegotiationNoticeKind.ThanksAnyway => DiplomacyText.Read(Current, DiplomacyTextKind.TreatyNoticeThanksAnyway, $"The {notice.Partner.Plural}: We appreciate your gift, but decline {(notice.Alliance ? "an alliance" : "peace")}.", new(Name: notice.Partner.Plural, Treaty: DiplomacyText.Treaty(Current, notice.Alliance))),
            TreatyNegotiationNoticeKind.Goodbye => DiplomacyText.Read(Current, DiplomacyTextKind.TreatyNoticeGoodbye, $"The {notice.Partner.Plural}: These negotiations are over.", new(Name: notice.Partner.Plural)),
            _ => throw new ArgumentOutOfRangeException(nameof(notice))
        });
    }
    public void Notice(DiplomaticFavorNotice notice) => Tell(notice.Recipient,
        notice.Kind switch
        {
            DiplomaticFavorNoticeKind.MapNo => DiplomacyText.Read(Current, DiplomacyTextKind.FavorNoticeMapNo, $"The {notice.Partner.Plural}: We decline to exchange maps.", new(Name: notice.Partner.Plural)),
            DiplomaticFavorNoticeKind.NoContact => DiplomacyText.Read(Current, DiplomacyTextKind.FavorNoticeNoContact, $"The {notice.Partner.Plural}: We have no contact with the {Third(notice.Target)}.", new(Name: notice.Partner.Plural, Target: Third(notice.Target))),
            DiplomaticFavorNoticeKind.AtWar => DiplomacyText.Read(Current, DiplomacyTextKind.FavorNoticeAtWar, $"The {notice.Partner.Plural}: We are already at war with the {Third(notice.Target)}.", new(Name: notice.Partner.Plural, Target: Third(notice.Target))),
            DiplomaticFavorNoticeKind.RefusedWar => DiplomacyText.Read(Current, DiplomacyTextKind.FavorNoticeRefusedWar, $"The {notice.Partner.Plural}: We will not go to war with the {Third(notice.Target)}.", new(Name: notice.Partner.Plural, Target: Third(notice.Target))),
            DiplomaticFavorNoticeKind.EternalAllies => DiplomacyText.Read(Current, DiplomacyTextKind.FavorNoticeEternalAllies, $"The {notice.Partner.Plural}: We will not betray our allies, the {Third(notice.Target)}.", new(Name: notice.Partner.Plural, Target: Third(notice.Target))),
            DiplomaticFavorNoticeKind.Unaffordable => DiplomacyText.Read(Current, DiplomacyTextKind.FavorNoticeUnaffordable, $"The {notice.Partner.Plural}: You cannot afford the agreed payment.", new(Name: notice.Partner.Plural)),
            DiplomaticFavorNoticeKind.Declare => Declaration(Current, notice.Partner.Plural, Third(notice.Target)),
            DiplomaticFavorNoticeKind.BetrayAlly => DiplomacyText.Read(Current, DiplomacyTextKind.FavorNoticeBetrayAlly, $"The {notice.Partner.Plural}: The {Third(notice.Target)} have learned of your betrayal of their alliance.", new(Name: notice.Partner.Plural, Target: Third(notice.Target))),
            DiplomaticFavorNoticeKind.BetrayPeace => DiplomacyText.Read(Current, DiplomacyTextKind.FavorNoticeBetrayPeace, $"The {notice.Partner.Plural}: The {Third(notice.Target)} have learned of your betrayal of the peace treaty.", new(Name: notice.Partner.Plural, Target: Third(notice.Target))),
            _ => throw new ArgumentOutOfRangeException(nameof(notice))
        });
    public void Notice(DiplomaticGiftNotice notice) => Tell(notice.Recipient,
        notice.Kind switch
        {
            DiplomaticGiftNoticeKind.KnowNo => AudienceText.Read(Current, AudienceTextKind.GiftNoticeKnowNo, $"The {notice.Counterpart.Plural}: You have no new knowledge to offer us.", new(Name: notice.Counterpart.Plural)),
            DiplomaticGiftNoticeKind.Wasting => AudienceText.Read(Current, AudienceTextKind.GiftNoticeWasting, $"The {notice.Counterpart.Plural}: We regret that you chose not to offer a gift.", new(Name: notice.Counterpart.Plural)),
            DiplomaticGiftNoticeKind.Accept => AudienceText.Read(Current, AudienceTextKind.GiftNoticeAccept, $"The {notice.Counterpart.Plural}: We accept your gift.", new(Name: notice.Counterpart.Plural)),
            DiplomaticGiftNoticeKind.MilitaryNone => AudienceText.Read(Current, AudienceTextKind.GiftNoticeMilitaryNone, $"The {notice.Counterpart.Plural}: There are no eligible military units to give us.", new(Name: notice.Counterpart.Plural)),
            DiplomaticGiftNoticeKind.MilitaryNo => AudienceText.Read(Current, AudienceTextKind.GiftNoticeMilitaryNo, $"The {notice.Counterpart.Plural}: We cannot accept that military unit.", new(Name: notice.Counterpart.Plural)),
            DiplomaticGiftNoticeKind.Breakthrough => AudienceText.Read(Current, AudienceTextKind.GiftNoticeBreakthrough, $"The {notice.Counterpart.Plural}: Your gift has made a breakthrough in {Technology(notice.Advance)} possible.", new(Name: notice.Counterpart.Plural, Advance: Technology(notice.Advance))),
            _ => throw new ArgumentOutOfRangeException(nameof(notice))
        });
    public void Notice(DiplomaticDemandNotice notice) => Tell(notice.Recipient,
        notice.Kind switch
        {
            DiplomaticDemandNoticeKind.Provoke => DiplomacyText.Read(Current, DiplomacyTextKind.DemandNoticeProvoke, $"The {notice.Other.Plural}: Your demands provoke us. We are at war!", new(Other: notice.Other.Plural)),
            DiplomaticDemandNoticeKind.Apologize => DiplomacyText.Read(Current, DiplomacyTextKind.DemandNoticeApologize, $"The {notice.Other.Plural}: We apologize and have withdrawn our intruding forces.", new(Other: notice.Other.Plural)),
            DiplomaticDemandNoticeKind.NoViolators => DiplomacyText.Read(Current, DiplomacyTextKind.DemandNoticeNoViolators, $"The {notice.Other.Plural}: We have no forces violating your territory.", new(Other: notice.Other.Plural)),
            DiplomaticDemandNoticeKind.Feeble => DiplomacyText.Read(Current, DiplomacyTextKind.DemandNoticeFeeble, $"The {notice.Other.Plural}: Your threats do not impress us.", new(Other: notice.Other.Plural)),
            DiplomaticDemandNoticeKind.Sympathy => DiplomacyText.Read(Current, DiplomacyTextKind.DemandNoticeSympathy, $"The {notice.Other.Plural}: We sympathize, but cannot meet your request.", new(Other: notice.Other.Plural)),
            DiplomaticDemandNoticeKind.FeebleAlly => DiplomacyText.Read(Current, DiplomacyTextKind.DemandNoticeFeebleAlly, $"The {notice.Other.Plural}: Even as allies, we cannot meet your demand.", new(Other: notice.Other.Plural)),
            DiplomaticDemandNoticeKind.TauntAlly => DiplomacyText.Read(Current, DiplomacyTextKind.DemandNoticeTauntAlly, $"The {notice.Other.Plural}: You demand too much of your allies.", new(Other: notice.Other.Plural)),
            DiplomaticDemandNoticeKind.GiveGold => DiplomacyText.Read(Current, DiplomacyTextKind.DemandNoticeGiveGold, $"The {notice.Other.Plural}: We will give you {notice.Gold} gold.", new(Other: notice.Other.Plural, Number: DiplomacyText.Number(notice.Gold))),
            DiplomaticDemandNoticeKind.GiveTechnology => DiplomacyText.Read(Current, DiplomacyTextKind.DemandNoticeGiveTechnology, $"The {notice.Other.Plural}: We will share {Technology(notice.Advance)} with you.", new(Other: notice.Other.Plural, Advance: Technology(notice.Advance))),
            _ => throw new ArgumentOutOfRangeException(nameof(notice))
        });
    public void Notice(AudienceNotice notice) => Tell(notice.Recipient, notice.Kind switch
    {
        AudienceNoticeKind.OutaHere or AudienceNoticeKind.OutaHereAlly => AudienceText.Read(Current, AudienceTextKind.AudienceOutaHere, $"The {notice.Partner.Plural} have ended this audience.", new(Name: notice.Partner.Plural)),
        AudienceNoticeKind.Begone => AudienceText.Read(Current, AudienceTextKind.AudienceBegone, $"The {notice.Partner.Plural} dismiss your emissary.", new(Name: notice.Partner.Plural)),
        AudienceNoticeKind.Provoke or AudienceNoticeKind.Reject or AudienceNoticeKind.Rid => AudienceText.Read(Current, AudienceTextKind.AudienceProvoke, $"The {notice.Partner.Plural} have declared war on you.", new(Name: notice.Partner.Plural)),
        AudienceNoticeKind.AccursedWall => AudienceText.Read(Current, AudienceTextKind.AudienceAccursedWall, $"The {notice.Partner.Plural} resent the protection of your {Wonder(WonderIds.GreatWall)}.", new(Name: notice.Partner.Plural, Wonder: Wonder(WonderIds.GreatWall))),
        AudienceNoticeKind.AccursedUN => AudienceText.Read(Current, AudienceTextKind.AudienceAccursedUN, $"The {notice.Partner.Plural} resent the protection of your {Wonder(WonderIds.UnitedNations)}.", new(Name: notice.Partner.Plural, Wonder: Wonder(WonderIds.UnitedNations))),
        _ => throw new ArgumentOutOfRangeException(nameof(notice))
    });
}
