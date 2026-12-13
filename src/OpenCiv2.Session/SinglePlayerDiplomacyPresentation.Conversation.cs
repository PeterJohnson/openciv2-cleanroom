using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

public sealed partial class SinglePlayerDiplomacyPresentation
{
    public void Notice(ConversationNotice notice)
    {
        string partner = notice.Partner.Plural;
        string text = notice.Kind switch
        {
            ConversationNoticeKind.ContinueUN => AudienceText.Read(Current, AudienceTextKind.NoticeContinueUN, $"Your {Wonder(WonderIds.UnitedNations)} permits continued war with the {partner}.", new(Name: partner, Wonder: Wonder(WonderIds.UnitedNations))),
            ConversationNoticeKind.ContinueHawks => AudienceText.Read(Current, AudienceTextKind.NoticeContinueHawks, $"The senate permits continued war with the {partner}.", new(Name: partner)),
            ConversationNoticeKind.SenateCease => AudienceText.Read(Current, AudienceTextKind.NoticeSenateCease, $"The senate requires a ceasefire with the {partner}.", new(Name: partner)),
            ConversationNoticeKind.WallPeace => AudienceText.Read(Current, AudienceTextKind.NoticeWallPeace, $"The {partner}' {Wonder(WonderIds.GreatWall)} requires peace.", new(Name: partner, Wonder: Wonder(WonderIds.GreatWall))),
            ConversationNoticeKind.UNPeace => AudienceText.Read(Current, AudienceTextKind.NoticeUNPeace, $"The {partner}' {Wonder(WonderIds.UnitedNations)} requires peace.", new(Name: partner, Wonder: Wonder(WonderIds.UnitedNations))),
            ConversationNoticeKind.WallCease => AudienceText.Read(Current, AudienceTextKind.NoticeWallCease, $"The {partner}' {Wonder(WonderIds.GreatWall)} requires a ceasefire.", new(Name: partner, Wonder: Wonder(WonderIds.GreatWall))),
            ConversationNoticeKind.UNCease => AudienceText.Read(Current, AudienceTextKind.NoticeUNCease, $"The {partner}' {Wonder(WonderIds.UnitedNations)} requires a ceasefire.", new(Name: partner, Wonder: Wonder(WonderIds.UnitedNations))),
            ConversationNoticeKind.NotoriousBig or ConversationNoticeKind.NotoriousSmall => AudienceText.Read(Current, AudienceTextKind.NoticeNotoriousBig, $"The {partner} denounce the conduct of the {Third(notice.Third)}.", new(Name: partner, Target: Third(notice.Third))),
            ConversationNoticeKind.NotoriousHate => AudienceText.Read(Current, AudienceTextKind.NoticeNotoriousHate, $"The {partner} denounce their enemies, the {Third(notice.Third)}.", new(Name: partner, Target: Third(notice.Third))),
            ConversationNoticeKind.AttitudeAlly => AudienceText.Read(Current, AudienceTextKind.NoticeAttitudeAlly, $"Your allies, the {partner}, are displeased with you.", new(Name: partner)),
            ConversationNoticeKind.AttitudePeace => AudienceText.Read(Current, AudienceTextKind.NoticeAttitudePeace, $"The {partner} express displeasure despite your treaty.", new(Name: partner)),
            ConversationNoticeKind.Attitude => AudienceText.Read(Current, AudienceTextKind.NoticeAttitude, $"The {partner} express their displeasure.", new(Name: partner)),
            ConversationNoticeKind.WelcomeAlly or ConversationNoticeKind.HowdyAlly => AudienceText.Read(Current, AudienceTextKind.NoticeWelcomeAlly, $"Your allies, the {partner}, welcome you.", new(Name: partner)),
            ConversationNoticeKind.WelcomePeace or ConversationNoticeKind.HowdyPeace => AudienceText.Read(Current, AudienceTextKind.NoticeWelcomePeace, $"The {partner} welcome you in peace.", new(Name: partner)),
            ConversationNoticeKind.Welcome or ConversationNoticeKind.Howdy => AudienceText.Read(Current, AudienceTextKind.NoticeWelcome, $"The {partner} welcome you.", new(Name: partner)),
            ConversationNoticeKind.DoodyAlly => AudienceText.Read(Current, AudienceTextKind.NoticeDoodyAlly, $"Your allies, the {partner}, receive you again.", new(Name: partner)),
            ConversationNoticeKind.Doody => AudienceText.Read(Current, AudienceTextKind.NoticeDoody, $"The {partner} receive you again.", new(Name: partner)),
            ConversationNoticeKind.PleaseCity or ConversationNoticeKind.PleaseCities => AudienceText.Read(Current, AudienceTextKind.NoticePleaseCity, $"The {partner} ask you to withdraw forces near {notice.CityName ?? throw new InvalidOperationException("A border notice requires its city name")}.", new(Name: partner, City: notice.CityName ?? throw new InvalidOperationException("A border notice requires its city name"))),
            ConversationNoticeKind.AllyPlea => AudienceText.Read(Current, AudienceTextKind.NoticeAllyPlea, $"Your allies, the {partner}, need help against their enemies.", new(Name: partner)),
            ConversationNoticeKind.AllyBrag => AudienceText.Read(Current, AudienceTextKind.NoticeAllyBrag, $"Your allies, the {partner}, report an advantage over their enemies.", new(Name: partner)),
            ConversationNoticeKind.PatienceAlly or ConversationNoticeKind.Patience => AudienceText.Read(Current, AudienceTextKind.NoticePatienceAlly, $"The {partner} have no patience for further requests.", new(Name: partner)),
            ConversationNoticeKind.CeaseExpire => AudienceText.Read(Current, AudienceTextKind.NoticeCeaseExpire, $"Your ceasefire with the {partner} has expired.", new(Name: partner)),
            ConversationNoticeKind.Ambassadors => AudienceText.Read(Current, AudienceTextKind.NoticeAmbassadors, $"You are exchanging ambassadors with the {partner}. {notice.UnitName ?? throw new InvalidOperationException("An embassy guide requires its unit name")} units can establish embassies.", new(Name: partner, Unit: notice.UnitName ?? throw new InvalidOperationException("An embassy guide requires its unit name"))),
            ConversationNoticeKind.SchismTutorial => TutorialText.Read(Current, TutorialTextKind.Schism,
                "Capturing a rival's capital may split their civilization in a civil war."),
            _ => throw new ArgumentOutOfRangeException(nameof(notice))
        };
        if (notice.Kind is ConversationNoticeKind.AttitudeAlly or ConversationNoticeKind.AttitudePeace or ConversationNoticeKind.Attitude
            or ConversationNoticeKind.WelcomeAlly or ConversationNoticeKind.WelcomePeace or ConversationNoticeKind.Welcome
            or ConversationNoticeKind.HowdyAlly or ConversationNoticeKind.HowdyPeace or ConversationNoticeKind.Howdy
            or ConversationNoticeKind.DoodyAlly or ConversationNoticeKind.Doody)
        {
            int category = DiplomaticAttitudes.Category(Current.World.Diplomacy.Attitude);
            text += AudienceText.Read(Current, AudienceTextKind.Attitude, $" Attitude: {RuleText.Display(Current.Process.Rules.Definitions.DiplomaticAttitudes[category].Name)}.", new(Attitude: RuleText.Display(Current.Process.Rules.Definitions.DiplomaticAttitudes[category].Name)));
        }
        string message = Current.AudienceText is null ? text : AudienceText.Bound(text);
        if (notice.Kind == ConversationNoticeKind.SchismTutorial)
        {
            new TutorialGuide("Civil war", new(OpenCiv2.Contracts.EncyclopediaSubjectKind.Improvement, BuildingIds.Palace))
                .Publish(Current, notice.Recipient, Current.DiplomacyText is null ? message : DiplomacyText.Bound(message));
        }
        else
        { Tell(notice.Recipient, message); }
    }
}
