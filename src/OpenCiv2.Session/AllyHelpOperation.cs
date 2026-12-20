using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>V05 ally request with private emissary, intelligence and retained payment choices.</summary>
public sealed class AllyHelpOperation(AllyHelp.Operation operation, Func<int, ParticipantId> recipient,
    Func<EmissaryIntelligence, InteractionSpec> intelligence) : IContinuation
{
    private AllyHelpDecision? pending;
    private InteractionSpec? window;
    private OperationStep? completed;
    private bool faulted;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (faulted)
        { throw new InvalidOperationException("A failed ally-help presentation cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            pending = operation.Resume(pending is null ? null : AllyHelpInteraction.Reply(pending, input));
            if (pending is not null)
            {
                context.Publish();
                var prompt = AllyHelpInteraction.Prompt(context, pending, recipient, intelligence, ref window);
                return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
            }
            if (!operation.Completed)
            { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
            var result = new OwnedList<NamedValue>([new("admitted", new CommandValue.Boolean(operation.Admitted)), new("helped", new CommandValue.Boolean(operation.Helped))]);
            context.Effect("diplomacy.ally-help.completed", result);
            return completed = new(Result: result);
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
    }
    public void Dispose() => operation.Dispose();
}

internal static class AllyHelpInteraction
{
    internal static int? Reply(AllyHelpDecision pending, OperationInput input) =>
        pending is AllyHelpDecision.Emissary emissary ? EmissaryInteraction.Reply(emissary.Decision, input)
        : input.Kind == OperationInputKind.Choice ? input.Choice
        : input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout ? 0 : null;
    internal static InteractionSpec Prompt(OperationContext context, AllyHelpDecision pending, Func<int, ParticipantId> recipient,
        Func<EmissaryIntelligence, InteractionSpec> intelligence, ref InteractionSpec? window)
    {
        if (pending is AllyHelpDecision.Emissary receive)
        { return EmissaryInteraction.Prompt(context, receive.Decision, recipient, intelligence, ref window); }
        var request = pending is AllyHelpDecision.Demand demand ? demand.Request : ((AllyHelpDecision.Bonus)pending).Request;
        string payment = pending is AllyHelpDecision.Bonus ? DiplomacyText.Read(context, DiplomacyTextKind.AllyBonus, $" They offer {request.Payment} gold.", new(Number: DiplomacyText.Number(request.Payment))) : string.Empty;
        InteractionSpec appeal = new(DiplomacyText.Read(context, DiplomacyTextKind.AllyRequest, $"The {request.Ally.Plural} request help against the {request.Enemy.Plural}.{payment}", new(Name: request.Ally.Plural, Target: request.Enemy.Plural, Payment: payment)),
            recipient(request.Recipient), null, new([0, 1]))
        { Options = new([new(0, DiplomacyText.Read(context, DiplomacyTextKind.Decline, "Decline")), new(1, DiplomacyText.Read(context, DiplomacyTextKind.DeclareWar, "Declare war"))]) };
        AudienceDisplay.Bind(appeal, context.World, context.Process.Rules, request.Recipient, request.Ally.Civilization,
            pending is AllyHelpDecision.Bonus ? "Offer of payment" : "Call to arms", false, context.Statements);
        return appeal;
    }
}
