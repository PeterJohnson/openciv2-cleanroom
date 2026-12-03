using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;

namespace OpenCiv2.Session;

/// <summary>Projects the pending private choice from validated owned state without restoring a
/// world, evaluating rules or preparing a report. Text and labels remain the captured presentation.</summary>
internal static class ContactCheckpointInteraction
{
    internal sealed record Choice(int Observer, OwnedList<int> Values, bool? Cancellable = true, CommandValue? Target = null);
    private static object? First(params object?[] values) => values.FirstOrDefault(value => value is not null);
    internal static Choice? Describe(ScenarioUnitCreationState saved) => DescribeCore(saved);
    internal static Choice? Describe(UnitCreationState saved) => DescribeCore(saved);
    internal static Choice? Describe(CivilizationEliminationState saved) => DescribeCore(saved);
    internal static Choice? Describe(DiplomaticAudienceState saved) => DescribeCore(saved);
    internal static Choice? Describe(ScenarioPermissionState saved) => DescribeCore(saved);
    private static Choice? DescribeCore(object saved)
    {
        object? value = saved;
        for (int depth = 0; value is not null; ++depth)
        {
            if (depth >= NativeContactStateCodec.MaximumDepth)
            { throw new ArgumentException("Contact prompt nesting budget exceeded"); }
            switch (value)
            {
                case CivilizationEliminationState v:
                    if (v.Result is not null)
                    {
                        return null;
                    }

                    value = v.Frames[^1];
                    break;
                case EliminationCheckFrame v:
                    value = v.Creation;
                    break;
                case EliminationEscapeFrame v:
                    value = v.Incident?.Pretext;
                    break;
                case CivilizationCreationState v:
                    value = First(v.Grant, v.Unit);
                    break;
                case EspionagePretext v:
                    return new(v.Victim.Civilization, new([0, 1]));
                case ScenarioUnitCreationState v:
                    value = v.Creation;
                    break;
                case UnitCreationState v:
                    value = v.Revelation;
                    break;
                case UnitRevelationState v:
                    value = v.Contact;
                    break;
                case DiplomaticContactState v:
                    value = First(v.Permission, v.Audience, v.Exchange, v.Help);
                    break;
                case ScenarioPermissionState v:
                    value = v.Dispatch;
                    break;
                case ScenarioDispatchState v:
                    value = First(v.Creation, v.Technology, v.Text);
                    break;
                case ScenarioGrantState v:
                    value = v.Grant;
                    break;
                case ResearchGrantState v:
                    value = First(v.Library, v.Government?.Pending, v.Emissary?.Pending);
                    break;
                case EmissaryReceptionState v:
                    value = v.Pending;
                    break;
                case DiplomaticAudienceState v:
                    value = First(v.Permission, v.Emissary, v.Grant, v.Exchange, v.Opening, v.Conversation, v.Offer);
                    break;
                case DiplomaticTechnologyState v:
                    value = First(v.Sale, v.Captured, v.Grant, v.Emissary, v.Offer);
                    break;
                case CapturedTechnologyState v:
                    value = First(v.Grant, v.Goal?.Pending, v.Choice);
                    break;
                case OpeningTreatyState v:
                    value = First(v.Emissary, v.Grant, v.Offer);
                    break;
                case DiplomaticConversationState v:
                    value = First(v.Emissary, v.Gift, v.Favor, v.Proposal, v.Menu,
                        v.Phase == ConversationPhase.Intelligence ? new EmissaryIntelligence(v.Actor, v.Other) : null);
                    break;
                case DiplomaticGiftState v:
                    value = First(v.Grant, v.Choice);
                    break;
                case DiplomaticFavorState v:
                    value = First(v.Grant, v.Exchange, v.Choice);
                    break;
                case DiplomaticProposalState v:
                    value = First(v.Treaty, v.Demand);
                    break;
                case TreatyNegotiationState v:
                    value = First(v.Grant, v.Offer);
                    break;
                case DiplomaticDemandState v:
                    value = First(v.Grant, v.Exchange);
                    break;
                case AiAdvanceExchangeState v:
                    value = v.Grant;
                    break;
                case AllyHelpState v:
                    value = First(v.Emissary, v.Offer);
                    break;
                case ScenarioText v:
                    return new(v.Recipient, new([0]));
                case EmissaryDecision.Receive v:
                    return new(v.Offer.Actor.Civilization, new(v.Offer.AllowIntelligence ? [0, 1, 2] : [0, 1]));
                case EmissaryDecision.Intelligence v:
                    value = v.Visit;
                    break;
                case EmissaryIntelligence v:
                    return new(v.Observer, new([0]), null);
                case ResearchGovernmentChoice v:
                    return new(v.Civilization, new([0, 1]));
                case AudienceOffer v:
                    return new(v.Recipient, new([0, 1]));
                case TechnologyNegotiationDecision.Exchange v:
                    return new(v.Offer.Recipient, new(v.Offer.Alternative is null ? [0, 1] : [0, 1, 2]));
                case TechnologyNegotiationDecision.Sale v:
                    return new(v.Offer.Recipient, new([0, 1]));
                case CapturedTechnologyChoice v:
                    return new(v.Civilization, new((v.Options.Count == 0 ? [v.Recommendation] : v.Options.Select(option => option.Identity)).Append(100)), false);
                case ResearchGoalNotice v:
                    return new(v.Civilization, new(v.Options.Select(o => o.Identity)
                        .Concat(v.Icons ? v.Options.Select(o => ResearchGoalInteraction.HelpBase + o.Identity) : [])
                        .Concat(Enumerable.Range(ResearchGoalInteraction.CategoryBase, v.OtherCategories.Count))));
                case ResearchGoalHelp v:
                    return new(v.Civilization, new([0, 1]));
                case ResearchEncyclopediaNotice v:
                    return new(v.Civilization, new([0]), Target: ResearchReference.Target(v));
                case ResearchPathNotice v:
                    return new(v.Civilization, new([0]));
                case OpeningTreatyOffer v:
                    return new(v.Recipient, OpeningTreatyInteraction.Choices(v.Kind));
                case DiplomaticConversationDecision.Menu v:
                    return new(v.Recipient, v.Options);
                case DiplomaticGiftDecision.Menu v:
                    return new(v.Recipient, new([0, 1, 2, 3]));
                case DiplomaticGiftDecision.Technology v:
                    return new(v.Recipient, new(v.Second is null ? [0, 1] : [0, 1, 2]));
                case DiplomaticGiftDecision.Gold v:
                    return new(v.Recipient, new(new[] { 0 }.Concat(v.Amounts)));
                case DiplomaticGiftDecision.City v:
                    return new(v.Recipient, new(new[] { -1 }.Concat(v.Options.Select(o => (int)o.City.Value))));
                case DiplomaticGiftDecision.Unit v:
                    return new(v.Recipient, new(new[] { -1 }.Concat(v.Options.Select(o => (int)o.Unit.Value))));
                case DiplomaticFavorDecision.Menu v:
                    return new(v.Recipient, new([0, 1, 2, 3]));
                case DiplomaticFavorDecision.Target v:
                    return new(v.Recipient, new(new[] { 0 }.Concat(v.Options.Select(o => o.Civilization))));
                case DiplomaticFavorDecision.War v:
                    return new(v.Offer.Recipient, new([0, 1]));
                case TreatyNegotiationDecision.Technology v:
                    return new(v.Recipient, new([0, 1]));
                case TreatyNegotiationDecision.Gold v:
                    return new(v.Recipient, new([0, 1]));
                case TreatyNegotiationDecision.Solidarity v:
                    return new(v.Recipient, new([0, 1]));
                case AllyHelpDecision.Demand v:
                    return new(v.Request.Recipient, new([0, 1]));
                case AllyHelpDecision.Bonus v:
                    return new(v.Request.Recipient, new([0, 1]));
                default:
                    throw new ArgumentException("Unsupported saved contact choice");
            }
        }
        return null;
    }
    internal static Choice Validate(ScenarioUnitCreationState saved, InteractionSpec spec)
    {
        ScenarioUnitActions.ValidateState(saved);
        return Validate(Describe(saved), spec);
    }
    internal static Choice Validate(UnitCreationState saved, InteractionSpec spec)
    {
        UnitCreation.ValidateState(saved);
        return Validate(Describe(saved), spec);
    }
    internal static Choice Validate(CivilizationEliminationState saved, InteractionSpec spec)
    {
        CivilizationElimination.ValidateState(saved);
        return Validate(Describe(saved), spec);
    }
    internal static Choice Validate(Choice? described, InteractionSpec spec)
    {
        var choice = described ?? throw new ArgumentException("No saved contact decision");
        if (spec.Prompt is null || spec.Recipient is not { Value: > 0 } || spec.Choices is null || !spec.Choices.Equals(choice.Values)
            || choice.Cancellable is { } cancel && spec.Cancellable != cancel || spec.Deadline is not null || spec.DefaultChoice is not null
            || spec.Target is not null && spec.Target != choice.Target
            || spec.TextInput is not null || spec.CityReport is not null || spec.PowerHistory is not null
            || spec.Options is null || spec.Options.Any(option => option is null || option.Label is null || option.Detail is null)
            || spec.Options.Count != 0 && !spec.Options.Select(option => option.Value).SequenceEqual(choice.Values))
        { throw new ArgumentException("Invalid saved contact prompt"); }
        return choice;
    }
}
