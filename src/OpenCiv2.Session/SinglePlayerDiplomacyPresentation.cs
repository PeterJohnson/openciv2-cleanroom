using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>V04/V05 informational presentation. Core owns disclosure gates and gameplay;
/// retained Session operations own choices. The viewer receives announcements with no
/// explicit recipient, independently of the participant who initiated the command.</summary>
public sealed partial class SinglePlayerDiplomacyPresentation(Func<OperationContext> current, Func<int> viewer) :
    IDiplomaticWarEffects, IAllyHelpEffects, IDiplomaticTechnologyEffects, IOpeningTreatyEffects,
    ITreatyNegotiationEffects, IDiplomaticProposalEffects, IDiplomaticFavorEffects, IDiplomaticGiftEffects,
    IDiplomaticDemandEffects, INegotiatedMapEffects, IDiplomaticAudienceEffects
{
    private OperationContext Current => current();
    public SinglePlayerDiplomacyEffects Effects(IResearchChoiceEffects research) => new(
        this, this, this, this, this, this, this, this, this, this, this, research,
        Notice, Notice, Notice, Notice, Notice);
    private void Tell(int recipient, string text, AdvanceDisplay? display = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(recipient);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(recipient, EntityLimits.Civilizations);
        var context = Current;
        string message = context.DiplomacyText is null ? text : DiplomacyText.Bound(text);
        var notify = context.Notify ?? throw new InvalidOperationException("Diplomacy presentation requires a scoped notice publisher");
        if (display is not null && context.NoticeSource is { } source)
        { source.PublishAdvance(notify, new((byte)recipient), message, display); }
        else
        { notify(new((byte)recipient), message); }
        (context.Statements ??= []).Add((recipient, message));
    }
    private string Wonder(int wonder) => RuleText.Display(Current.Process.Rules.Definitions.Improvements[39 + wonder].Identity.Name);
    private static string Technology(ResearchOption? advance) => advance is { } value ? RuleText.Display(value.Name)
        : throw new InvalidOperationException("A technology notice requires its advance");
    private static string Third(DiplomaticParty? party) => party?.Plural
        ?? throw new InvalidOperationException("A diplomatic notice requires its third party");
    public void Publish() => Current.Publish();
    public void RefreshStatus() => Publish();
    public void RefreshCity(CitySlot city) => Publish();
    public void Redraw(MapPoint position) => Publish();
    public void RedrawMaps(int localHuman) => Publish();
    // The desktop has no separate active-unit blink queue to drain.
    public void ClearActiveUnitBlink() => Publish();
    public void MoveCursor(MapPoint position) => new SinglePlayerEmissaryPresentation(current).EnsureVisible(position, viewer());

    public void Notice(DiplomaticWarNotice notice)
    {
        string a = notice.First.Plural, b = notice.Second.Plural;
        Tell(notice.Participant ?? viewer(), notice.Kind switch
        {
            DiplomaticWarNoticeKind.AllianceCancelled => DiplomacyText.Read(Current, DiplomacyTextKind.WarNoticeAllianceCancelled, $"The alliance between the {a} and the {b} has ended.", new(Name: a, Other: b)),
            DiplomaticWarNoticeKind.AllyHelps => AllyText(Current, notice.Kind, a, Third(notice.Third), b),
            DiplomaticWarNoticeKind.AllyActivated => AllyText(Current, notice.Kind, a, Third(notice.Third), b),
            DiplomaticWarNoticeKind.JoinedWar => DiplomacyText.Read(Current, DiplomacyTextKind.WarNoticeJoinedWar, $"The {a} are joining their allies, the {Third(notice.Third)}, in war against the {b}.", new(Name: a, Target: Third(notice.Third), Other: b)),
            _ => throw new ArgumentOutOfRangeException(nameof(notice))
        });
    }

    internal static string AllyText(OperationContext context, DiplomaticWarNoticeKind kind,
        string a, string ally, string b) => kind switch
        {
            DiplomaticWarNoticeKind.AllyHelps => DiplomacyText.Read(context, DiplomacyTextKind.WarNoticeAllyHelps, $"The {ally} are joining the {a} against the {b}.", new(Target: ally, Name: a, Other: b)),
            DiplomaticWarNoticeKind.AllyActivated => DiplomacyText.Read(context, DiplomacyTextKind.WarNoticeAllyActivated, $"The {a} have called on the {ally} to join the war against the {b}.", new(Name: a, Target: ally, Other: b)),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };

    public void Notice(AttackNotice notice) => Tell(notice.Actor.Civilization, notice.Kind switch
    {
        AttackNoticeKind.Allied => DiplomacyText.Read(Current, DiplomacyTextKind.AttackNoticeAllied, $"You cannot attack your allies, the {notice.Victim.Plural}.", new(Name: notice.Victim.Plural)),
        AttackNoticeKind.Overruled => DiplomacyText.Read(Current, DiplomacyTextKind.AttackNoticeOverruled, $"The senate under {RuleText.Display(Current.Process.Rules.Definitions.Governments[(int)notice.Government].Identity.Name)} blocks an attack on the {notice.Victim.Plural}.", new(Government: RuleText.Display(Current.Process.Rules.Definitions.Governments[(int)notice.Government].Identity.Name), Name: notice.Victim.Plural)),
        AttackNoticeKind.UnitedNations => DiplomacyText.Read(Current, DiplomacyTextKind.AttackNoticeUnitedNations, $"An attack on the {notice.Victim.Plural} is permitted despite their {Wonder(WonderIds.UnitedNations)}.", new(Name: notice.Victim.Plural, Wonder: Wonder(WonderIds.UnitedNations))),
        AttackNoticeKind.Hawks => DiplomacyText.Read(Current, DiplomacyTextKind.AttackNoticeHawks, $"The senate permits an attack on the {notice.Victim.Plural}.", new(Name: notice.Victim.Plural)),
        AttackNoticeKind.Aggressor => DiplomacyText.Read(Current, DiplomacyTextKind.AttackNoticeAggressor, $"The senate permits an attack on the {notice.Victim.Plural} because of their aggression.", new(Name: notice.Victim.Plural)),
        _ => throw new ArgumentOutOfRangeException(nameof(notice))
    });
    public void Notice(NegotiatedTreatyNotice notice)
    {
        string treaty = notice.Kind switch
        {
            NegotiatedTreatyKind.Alliance => DiplomacyText.Read(Current, DiplomacyTextKind.TreatyAlliance, "an alliance"),
            NegotiatedTreatyKind.Peace => DiplomacyText.Read(Current, DiplomacyTextKind.TreatyPeace, "a peace treaty"),
            NegotiatedTreatyKind.Ceasefire => DiplomacyText.Read(Current, DiplomacyTextKind.TreatyCeasefire, "a ceasefire"),
            _ => throw new ArgumentOutOfRangeException(nameof(notice))
        };
        Tell(notice.Actor.Civilization, DiplomacyText.Read(Current, DiplomacyTextKind.TreatyAgreed, $"The {notice.Actor.Plural} and the {notice.Other.Plural} have agreed to {treaty}.", new(Name: notice.Actor.Plural, Other: notice.Other.Plural, Treaty: treaty)));
    }
    public void DidNotHelp(AllyHelpRequest request) => Tell(request.Recipient,
        DiplomacyText.Read(Current, DiplomacyTextKind.DidNotHelp, $"The {request.Ally.Plural} are disappointed that you did not help against the {request.Enemy.Plural}.", new(Name: request.Ally.Plural, Target: request.Enemy.Plural)));
    public void CancelledAlliance(int actor, DiplomaticParty other) => Tell(actor, DiplomacyText.Read(Current, DiplomacyTextKind.AllianceCancelled, $"Your alliance with the {other.Plural} has ended.", new(Name: other.Plural)));
    public void Accepted(int requester, DiplomaticParty grantor) => Tell(requester, DiplomacyText.Read(Current, DiplomacyTextKind.MapsAccepted, $"The {grantor.Plural} agree to exchange maps.", new(Name: grantor.Plural)));
    public void Notice(TakenTechnologyNotice notice) => Tell(notice.Victim,
        TakenText(Current, notice.CivilizationName, notice.AdvanceName));
    internal static string TakenText(OperationContext context, string civilization, string advance) =>
        DiplomacyText.Read(context, DiplomacyTextKind.TechnologyTaken, $"The {civilization} have taken your knowledge of {advance}.",
            new(Name: civilization, Advance: advance));
    public void Notice(ContactNotice notice)
    {
        string a = notice.First.Plural, b = notice.Second.Plural;
        Tell(viewer(), notice.Kind switch
        {
            ContactNoticeKind.UNForce => DiplomacyText.Read(Current, DiplomacyTextKind.ContactNoticeUNForce, $"The {a} must make peace with the {b} because of {Wonder(WonderIds.UnitedNations)}.", new(Name: a, Other: b, Wonder: Wonder(WonderIds.UnitedNations))),
            ContactNoticeKind.WallForce => DiplomacyText.Read(Current, DiplomacyTextKind.ContactNoticeWallForce, $"The {a} must make peace with the {b} because of {Wonder(WonderIds.GreatWall)}.", new(Name: a, Other: b, Wonder: Wonder(WonderIds.GreatWall))),
            ContactNoticeKind.AllyMakesPeace => DiplomacyText.Read(Current, DiplomacyTextKind.ContactNoticeAllyMakesPeace, $"Your allies, the {a}, are making peace with the {b}.", new(Name: a, Other: b)),
            ContactNoticeKind.SignPeace => DiplomacyText.Read(Current, DiplomacyTextKind.ContactNoticeSignPeace, $"The {a} and the {b} are signing a peace treaty.", new(Name: a, Other: b)),
            ContactNoticeKind.CancelAllied => DiplomacyText.Read(Current, DiplomacyTextKind.ContactNoticeCancelAllied, $"The alliance between the {a} and the {b} is ending.", new(Name: a, Other: b)),
            ContactNoticeKind.SignNato or ContactNoticeKind.SignAllied => DiplomacyText.Read(Current, DiplomacyTextKind.ContactSignAlliance, $"The {a} and the {b} are forming an alliance against the {Third(notice.Target)}.", new(Name: a, Other: b, Target: Third(notice.Target))) + (notice.CityName is { } city ? DiplomacyText.Read(Current, DiplomacyTextKind.ContactCity, $" City: {city}.", new(City: city)) : ""),
            ContactNoticeKind.AllyMakesWar => DiplomacyText.Read(Current, DiplomacyTextKind.ContactNoticeAllyMakesWar, $"Your allies, the {a}, are going to war with the {b}.", new(Name: a, Other: b)),
            ContactNoticeKind.DeclareWar => DiplomacyText.Read(Current, DiplomacyTextKind.ContactNoticeDeclareWar, $"The {a} and the {b} are going to war.", new(Name: a, Other: b)),
            ContactNoticeKind.CancelPeace => DiplomacyText.Read(Current, DiplomacyTextKind.ContactNoticeCancelPeace, $"The peace treaty between the {a} and the {b} is ending in war.", new(Name: a, Other: b)),
            _ => throw new ArgumentOutOfRangeException(nameof(notice))
        });
    }
}
