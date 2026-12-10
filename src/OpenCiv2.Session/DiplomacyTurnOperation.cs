using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Ai;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>V04 maintenance with private retained research, emissary and war-ally decisions.</summary>
public sealed class DiplomacyTurnOperation(DiplomacyTurn.Operation operation, Func<int, ParticipantId> recipient,
    Func<EmissaryIntelligence, InteractionSpec> intelligence) : IContinuation
{
    private DiplomacyTurnDecision? pending;
    private InteractionSpec? window;
    private OperationStep? completed;
    private bool faulted;

    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (faulted)
        { throw new InvalidOperationException("A failed diplomacy turn presentation cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            ResearchReply? answer = pending switch
            {
                DiplomacyTurnDecision.Research research => ResearchGrantInteraction.ResearchReply(research.Decision, input),
                DiplomacyTurnDecision.WarAlly ally => Wrap(WarAllyInteraction.Reply(ally.Decision, input)),
                DiplomacyTurnDecision.Review review => Wrap(RelationReviewInteraction.Reply(review.Decision, input)),
                DiplomacyTurnDecision.Contact contact => DiplomaticContactInteraction.Reply(contact.Decision, input),
                _ => null
            };
            var previous = pending;
            pending = operation.ResumeDecision(answer);
            if (!ReferenceEquals(previous, pending))
            { window = null; }
            if (pending is not null)
            {
                context.Publish();
                var prompt = pending switch
                {
                    DiplomacyTurnDecision.Research research => ResearchGrantInteraction.Prompt(context, research.Decision, recipient, intelligence, ref window),
                    DiplomacyTurnDecision.WarAlly ally => WarAllyInteraction.Prompt(context, ally.Decision, recipient, intelligence, ref window),
                    DiplomacyTurnDecision.Review review => RelationReviewInteraction.Prompt(context, review.Decision, recipient, intelligence, ref window),
                    DiplomacyTurnDecision.Contact contact => DiplomaticContactInteraction.Prompt(context, contact.Decision, recipient, intelligence, ref window),
                    _ => throw new InvalidOperationException("Unknown diplomacy decision")
                };
                return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
            }
            if (!operation.Completed)
            { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
            var result = new OwnedList<NamedValue>([new("completed", new CommandValue.Boolean(true))]);
            context.Effect("diplomacy.turn.completed", result);
            return completed = operation.PresentationFailures.Count == 0 ? new(Result: result)
                : new(CommandStatus.Failed, result, "diplomacy_presentation_failed");
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
    }
    private static ResearchReply? Wrap(int? value) => value is { } answer ? new(answer) : null;
    public void Dispose() => operation.Dispose();
}

internal static class RelationReviewInteraction
{
    internal static int? Reply(RelationReviewDecision pending, OperationInput input) => pending is RelationReviewDecision.Emissary emissary
        ? EmissaryInteraction.Reply(emissary.Decision, input)
        : input.Kind == OperationInputKind.Choice ? input.Choice
        : input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout ? 0 : null;

    internal static InteractionSpec Prompt(OperationContext context, RelationReviewDecision pending, Func<int, ParticipantId> recipient,
        Func<EmissaryIntelligence, InteractionSpec> intelligence, ref InteractionSpec? window)
    {
        if (pending is RelationReviewDecision.Emissary emissary)
        { return EmissaryInteraction.Prompt(context, emissary.Decision, recipient, intelligence, ref window); }
        var request = ((RelationReviewDecision.Border)pending).Request;
        string location = request.Cities < 2 ? request.City : DiplomacyText.Read(context, DiplomacyTextKind.OtherCities, $"{request.City} and other cities", new(City: request.City));
        return request.Repeated
            ? new(DiplomacyText.Read(context, DiplomacyTextKind.WithdrawDemand, $"The {request.Owner.Plural} demand that your forces withdraw from near {location}.", new(Name: request.Owner.Plural, City: location)),
                recipient(request.Recipient), null, new([0, 1]))
            { Options = new([new(0, DiplomacyText.Read(context, DiplomacyTextKind.Withdraw, "Withdraw")), new(1, DiplomacyText.Read(context, DiplomacyTextKind.Fight, "Refuse and fight"))]) }
            : new(DiplomacyText.Read(context, DiplomacyTextKind.BorderWarning, $"The {request.Owner.Plural} warn that your forces are intruding near {location}.", new(Name: request.Owner.Plural, City: location)),
                recipient(request.Recipient), null, new([0]))
            { Options = new([new(0, DiplomacyText.Read(context, DiplomacyTextKind.Continue, "Continue"))]) };
    }
}

internal static class WarAllyInteraction
{
    internal static int? Reply(WarAllyDecision pending, OperationInput input) => pending switch
    {
        WarAllyDecision.Emissary emissary => EmissaryInteraction.Reply(emissary.Decision, input),
        WarAllyDecision.Grant grant => ResearchGrantInteraction.Reply(grant.Decision, input),
        _ => input.Kind == OperationInputKind.Choice ? input.Choice
            : input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout ? 0 : null
    };

    internal static InteractionSpec Prompt(OperationContext context, WarAllyDecision pending, Func<int, ParticipantId> recipient,
        Func<EmissaryIntelligence, InteractionSpec> intelligence, ref InteractionSpec? window)
    {
        if (pending is WarAllyDecision.Emissary emissary)
        { return EmissaryInteraction.Prompt(context, emissary.Decision, recipient, intelligence, ref window); }
        if (pending is WarAllyDecision.Grant grant)
        { return ResearchGrantInteraction.Prompt(context, grant.Decision, recipient, intelligence, ref window); }
        var offer = ((WarAllyDecision.Offer)pending).Request;
        string payment = offer.Paid ? (offer.AdvanceName is { } advance ? DiplomacyText.Read(context, DiplomacyTextKind.WarPaymentTechnology, $" They offer you {offer.Payment} gold and {advance}.", new(Number: DiplomacyText.Number(offer.Payment), Advance: advance)) : DiplomacyText.Read(context, DiplomacyTextKind.WarPaymentGold, $" They offer you {offer.Payment} gold.", new(Number: DiplomacyText.Number(offer.Payment)))) : "";
        string alliance = offer.AgainstAlly ? DiplomacyText.Read(context, DiplomacyTextKind.EndsAlliance, $" This ends your alliance with the {offer.Enemy.Plural}.", new(Target: offer.Enemy.Plural)) : "";
        return new(DiplomacyText.Read(context, DiplomacyTextKind.WarAlliance, $"The {offer.Sender.Plural} request an alliance and war against the {offer.Enemy.Plural}.{payment}{alliance}", new(Name: offer.Sender.Plural, Target: offer.Enemy.Plural, Payment: payment, Alliance: alliance)),
            recipient(offer.Recipient), null, new([0, 1]))
        { Options = new([new(0, DiplomacyText.Read(context, DiplomacyTextKind.Decline, "Decline")), new(1, DiplomacyText.Read(context, DiplomacyTextKind.AllyDeclareWar, "Ally and declare war"))]) };
    }
}
