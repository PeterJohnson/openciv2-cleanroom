using System.Globalization;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>V03 informational presentation through recipient-scoped Session notices.
/// The owner supplies the viewer for local announcements/advice lacking an explicit recipient.
/// Decisions remain in the retained research/government/emissary operations.</summary>
public sealed class SinglePlayerResearchPresentation(Func<OperationContext> current, Func<int> viewer,
    Func<CitySlot?>? selectedCity = null, int noticeMode = 0) :
    IResearchGrantEffects, IResearchGovernmentEffects, IResearchChoiceEffects, IResearchCompletionEffects
{
    private OperationContext Current => current();
    public bool DiplomacyActive => Current.World.Diplomacy.MeetingActive;
    public int NoticeMode => noticeMode;
    public CitySlot? SelectedCity => selectedCity?.Invoke();
    private void Tell(int recipient, string text, AdvanceDisplay? display = null, CityTarget? expiredCity = null, int? expiredItem = null)
    {
        if (recipient is < 0 or >= EntityLimits.Civilizations)
        { throw new ArgumentOutOfRangeException(nameof(recipient)); }
        if (Current.ResearchInformationText is not null && text.Length > NativeResearchInformationText.MaximumCharacters)
        { throw new InvalidDataException("Research notice exceeds the supported message bound"); }
        var notify = Current.Notify ?? throw new InvalidOperationException("Research presentation requires a scoped notice publisher");
        if (expiredCity is not null && Current.NoticeSource is { } news)
        { news.Publish(notify, new((byte)recipient), text, Current.World.Globals.MessageOptions.ZoomToCity ? null : expiredCity, new(expiredItem, "", false)); }
        else if (display is not null && Current.NoticeSource is { } source)
        { source.PublishAdvance(notify, new((byte)recipient), text, display); }
        else
        { notify(new((byte)recipient), text); }
    }
    private void Tell(string text) => Tell(viewer(), text);
    private void Record(int recipient, string name, params NamedValue[] values)
    {
        // Player command effects are visible to the initiator; foreign decisions are not.
        // Host/scenario effects have their own authority owner, without a player actor.
        if (Current.PlayerActor is not { } actor || actor.Civilization.Value == recipient)
        {
            Current.Effect(name, new(values));
        }
        else
        {
            Current.Publish();
        }
    }
    private string Advance(int identity) => RuleText.Display(Current.Process.Rules.Definitions.Advances[identity].Identity.Name);
    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
    private string Text(ResearchInformationKind kind, string stock, ResearchInformationValues? values = null)
        => ResearchText.Information(Current, kind, stock, values);
    private string Name(string name, int? number) => number is { } n
        ? ResearchText.Read(Current, ResearchTextKind.FutureOption, $"{name} {n}", new(Name: name, Number: Number(n))) : name;
    public void Completed(ResearchCompletionNotice notice)
    {
        Record(notice.Civilization, "research.completed", new NamedValue("advance", new CommandValue.Integer(notice.Advance)));
        string name = Name(notice.Name, notice.FutureNumber);
        Tell(notice.Civilization, Text(ResearchInformationKind.Completed, $"Research completed: {name}.", new(Name: name)), AdvanceDisplay.Prepare(Current, notice.Advance, "Research completed"));
    }
    public void Selected(int civilization, int advance) => Record(civilization, "research.selected",
        new NamedValue("advance", new CommandValue.Integer(advance)));
    public void Ability(ResearchAbilityNotice notice)
    {
        Record(notice.Civilization, "research.ability", new NamedValue("ability", new CommandValue.Text(notice.Ability.ToString())));
        var (kind, ability) = notice.Ability switch
        {
            ResearchAbility.Transform => (ResearchInformationKind.Transform, "terrain transformation"),
            ResearchAbility.Fortress => (ResearchInformationKind.Fortress, "fortresses"),
            ResearchAbility.Airlift => (ResearchInformationKind.Airlift, "airlifts"),
            ResearchAbility.Railroad => (ResearchInformationKind.Railroad, "railroads"),
            ResearchAbility.Farmland => (ResearchInformationKind.Farmland, "farmland"),
            ResearchAbility.Paradrop => (ResearchInformationKind.Paradrop, "paradrops"),
            _ => throw new ArgumentOutOfRangeException(nameof(notice))
        };
        string name = Advance(notice.Advance);
        Tell(notice.Civilization, Text(kind, $"{name} enables {ability}"
            + (notice.Range is { } range ? $" with range {range}." : "."),
            new(Name: name, Range: notice.Range is { } value ? Number(value) : null)), AdvanceDisplay.Prepare(Current, notice.Advance, "New ability"));
    }

    public void FirstCivilization(int civilization)
    {
        Record(civilization, "research.first_civilization");
        new TutorialGuide("Research", new(EncyclopediaSubjectKind.Improvement, BuildingIds.Library)) { ResearchChoice = true }.Publish(Current, civilization, TutorialText.Read(Current, TutorialTextKind.FirstResearch,
            "Choose an advance to direct your civilization's research."));
    }
    public void Advice(ResearchAdvice advice)
    {
        Record(viewer(), "research.advice", new NamedValue("advance", new CommandValue.Integer(advice.Recommendation)));
        var (kind, extra) = advice.Kind switch
        {
            ResearchAdviceKind.Unlocks => (ResearchInformationKind.AdviceUnlocks, " Unlocks: "),
            ResearchAdviceKind.SubsequentAdvances => (ResearchInformationKind.AdviceFollowing, " Leads to: "),
            _ => (ResearchInformationKind.Advice, "")
        };
        string name = Name(advice.Name, advice.FutureNumber);
        string items = extra.Length == 0 ? "" : string.Join(", ", advice.Items.Select(option => ResearchText.Label(Current, option)));
        var message = Text(kind, $"Recommended research: {name}." + (extra.Length == 0 ? "" : extra + items + "."), new(Name: name, Items: items));
        Tell(message);
        Current.Advice = (viewer(), advice.Recommendation, message);
    }

    // Advice is retained in the recent-notices view; closing the choice has no separate window to close.
    public void CloseAdvice() { }
    public void Encyclopedia(ResearchTopic topic, int identity) => Tell(ResearchReference.Text(Current, topic, identity));
    public void Encyclopedia(int advance)
    {
        var recipient = viewer();
        if (recipient is < 0 or >= EntityLimits.Civilizations)
        {
            throw new ArgumentOutOfRangeException(nameof(recipient));
        }

        ref var owner = ref Current.World.Civilizations[recipient];
        int source = advance is >= 0 and < RuleLimits.Advances ? owner.AdvanceSource[advance] : 0;
        string subject = source > 0 && source < EntityLimits.Civilizations && source != recipient
            ? $"Acquired from {OutcomeText.Plural(Current, source)}" : "Civilopedia";
        Tell(recipient, ResearchReference.Text(Current, ResearchTopic.Advance, advance),
            AdvanceDisplay.Prepare(Current, advance, subject));
    }
    public void Acquired(AdvanceAcquisitionNotice notice)
    {
        string text = notice.SourceName is { } source
            ? Text(ResearchInformationKind.AcquiredFrom, $"{notice.CivilizationName} acquired {notice.AdvanceName} from {source}.",
                new(Name: notice.AdvanceName, Civilization: notice.CivilizationName, Source: source))
            : Text(ResearchInformationKind.Acquired, $"{notice.CivilizationName} acquired {notice.AdvanceName}.",
                new(Name: notice.AdvanceName, Civilization: notice.CivilizationName));
        if (notice.Unlocks.Count != 0)
        {
            string items = string.Join(", ", notice.Unlocks.Select(u => u.Name));
            text += " " + Text(ResearchInformationKind.Unlocks, $"Unlocks: {items}.", new(Items: items));
        }
        Tell(viewer(), text, AdvanceDisplay.Prepare(Current, notice.Advance,
            notice.Source == 0 ? "Discovery" : "Advance acquired", notice.IncludeImage));
    }
    public void EmissaryKnowledge(int civilization, int advance)
    {
        string people = OutcomeText.Plural(Current, civilization), name = Advance(advance);
        Tell(Text(ResearchInformationKind.Emissary, $"The {people} emissary reports knowledge of {name}.", new(Name: name, Civilization: people)));
    }
    public void BarracksSold(BarracksSaleNotice notice)
    {
        string name = Advance(notice.Advance);
        Tell(notice.Civilization, Text(ResearchInformationKind.Barracks,
            $"{name} made {notice.Count} barracks obsolete. Their sale returns {notice.Value} gold.",
            new(Name: name, Count: Number(notice.Count), Value: Number(notice.Value))));
    }
    public void GoldenAge(GoldenAgeNotice notice) => Tell(GoldenAgeText(Current, notice.Adjective, notice.CityName));
    internal static string GoldenAgeText(OperationContext context, string adjective, string city) =>
        ResearchText.Information(context, ResearchInformationKind.GoldenAge,
            $"{city} celebrates a golden age of {adjective} philosophy.", new(City: city, Civilization: adjective));
    public void WonderExpired(WonderExpiryNotice notice)
    {
        string name = RuleText.Display(Current.Process.Rules.Definitions.Improvements[39 + notice.Wonder].Identity.Name);
        string city = Current.World.Entities.Cities.At(notice.City).Name, advance = Advance(notice.Advance);
        Tell(notice.Owner, Text(ResearchInformationKind.WonderExpired,
            $"{name} in {city} is obsolete after the discovery of {advance}.", new(Name: name, City: city, Advance: advance)),
            expiredCity: new(notice.City, Current.World.Entities.Cities.At(notice.City).Token), expiredItem: -(39 + notice.Wonder));
    }
    public void RefreshStatus() => Current.Publish();
    public void RevolutionStarting(int civilization)
    {
        Record(civilization, "government.revolution_started", new NamedValue("civilization", new CommandValue.Integer(civilization)));
        Tell(civilization, Text(ResearchInformationKind.Revolution, "A revolution is beginning. Your civilization enters Anarchy."));
    }
    public void Tutorial(int civilization, ResearchTutorial tutorial)
    {
        int advance = tutorial switch
        {
            ResearchTutorial.Republic => AdvanceIds.Republic,
            ResearchTutorial.Railroad => AdvanceIds.Railroad,
            ResearchTutorial.Refrigeration => AdvanceIds.Refrigeration,
            ResearchTutorial.Trade => AdvanceIds.Trade,
            ResearchTutorial.Seafaring => AdvanceIds.Seafaring,
            ResearchTutorial.Writing => AdvanceIds.Writing,
            _ => throw new ArgumentOutOfRangeException(nameof(tutorial))
        };
        var kind = tutorial switch
        {
            ResearchTutorial.Republic => TutorialTextKind.Republic,
            ResearchTutorial.Railroad => TutorialTextKind.Railroad,
            ResearchTutorial.Refrigeration => TutorialTextKind.Refrigeration,
            ResearchTutorial.Trade => TutorialTextKind.Trade,
            ResearchTutorial.Seafaring => TutorialTextKind.Seafaring,
            ResearchTutorial.Writing => TutorialTextKind.Writing,
            _ => throw new ArgumentOutOfRangeException(nameof(tutorial))
        };
        string details = ResearchReference.Text(Current, ResearchTopic.Advance, advance);
        new TutorialGuide(Advance(advance), new(EncyclopediaSubjectKind.Advance, advance)).Publish(Current, civilization, TutorialText.Read(Current, kind, "Research guide: " + details, new(Advance(advance), details)));
    }
    private static InvalidOperationException Retained() => new("Player research decisions require their retained operation");
    public int ConfirmGovernment(ResearchGovernmentChoice choice) => throw Retained();
    public bool ReceiveEmissary(int civilization) => throw Retained();
    public void ResetDiplomacy() => throw Retained();
    public ResearchReply GoalChoice(ResearchGoalNotice notice) => throw Retained();
    public int GoalHelp(ResearchTopic topic, int identity, int prerequisite) => throw Retained();
    public void GoalPath(ResearchPathNotice notice) => throw Retained();
}
