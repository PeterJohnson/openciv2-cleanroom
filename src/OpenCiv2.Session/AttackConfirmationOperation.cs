using System.Runtime.CompilerServices;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>V04 attack permission only. The owning movement/combat operation executes an allowed attack.</summary>
public sealed class AttackConfirmationOperation(AttackConfirmation.Operation operation, Func<int, ParticipantId> recipient) : IContinuation
{
    private AttackWarning? pending;
    private OperationStep? completed;
    private bool faulted;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (faulted)
        { throw new InvalidOperationException("A failed attack confirmation presentation cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            pending = operation.Resume(pending is null ? null : AttackConfirmationInteraction.Reply(input));
            if (pending is not null)
            {
                context.Publish();
                return new(CommandStatus.AwaitingInteraction, Interaction: AttackConfirmationInteraction.Prompt(context, pending, recipient(pending.Actor.Civilization)));
            }
            var result = new OwnedList<NamedValue>([new("blocked", new CommandValue.Boolean(operation.Blocked))]);
            context.Effect("diplomacy.attack-confirmed", result);
            return completed = new(Result: result);
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
    }
    public void Dispose() => operation.Dispose();
}
internal static class AttackConfirmationInteraction
{
    internal static int? Reply(OperationInput input) => input.Kind switch
    {
        OperationInputKind.Choice => input.Choice,
        OperationInputKind.Cancel or OperationInputKind.Timeout => 0,
        _ => null
    };
    internal static InteractionSpec Prompt(OperationContext context, AttackWarning request, ParticipantId recipient, MapPoint? special = null)
    {
        string consequence = request.Kind switch
        {
            AttackWarningKind.Peace => DiplomacyText.Read(context, DiplomacyTextKind.BreakPeace, "This will violate your peace treaty."),
            AttackWarningKind.TributeCeasefire => DiplomacyText.Read(context, DiplomacyTextKind.BreakTribute, "This will violate your ceasefire and tribute agreement."),
            AttackWarningKind.Ceasefire => DiplomacyText.Read(context, DiplomacyTextKind.BreakCeasefire, "This will violate your ceasefire."),
            _ => DiplomacyText.Read(context, DiplomacyTextKind.Anger, "This will anger their civilization.")
        };
        var spec = new InteractionSpec(DiplomacyText.Read(context, DiplomacyTextKind.Attack, $"Attack the {request.Victim.Plural}? {consequence}", new(Name: request.Victim.Plural, Consequence: consequence)), recipient, null, new([0, 1]))
        { Options = new([new(0, DiplomacyText.Read(context, DiplomacyTextKind.Cancel, "Cancel")), new(1, DiplomacyText.Read(context, DiplomacyTextKind.Proceed, "Proceed"))]) };
        return AttackDisplay.Attach(spec, request, special);
    }
}

public sealed record AttackDisplay(string Counterpart, string Treaty, MapPoint? SpecialTarget)
{
    private static readonly ConditionalWeakTable<InteractionSpec, AttackDisplay> entries = new();
    public static AttackDisplay? Read(InteractionSpec spec) => entries.TryGetValue(spec, out var display) ? display : null;

    internal static InteractionSpec Attach(InteractionSpec spec, AttackWarning request, MapPoint? special)
    {
        entries.Add(spec, new(request.Victim.Plural, request.Kind switch
        {
            AttackWarningKind.Peace => "Peace",
            AttackWarningKind.TributeCeasefire => "Cease-fire and tribute",
            AttackWarningKind.Ceasefire => "Cease-fire",
            _ => "Contact"
        }, special));
        return spec;
    }
}
