using System.Runtime.CompilerServices;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Session;

/// <summary>Private W04 improvement selection and actual nested attack warnings.</summary>
public sealed class PillageCommandOperation(PillageCommand.Operation operation, Func<int, ParticipantId> recipient) : IContinuation
{
    private PillageDecision? pending;
    private OperationStep? completed;
    private bool faulted;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (faulted)
        { throw new InvalidOperationException("Failed pillage command presentation cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            int? answer = pending switch
            {
                PillageDecision.Attack => AttackConfirmationInteraction.Reply(input),
                PillageDecision.Menu => input.Kind switch
                { OperationInputKind.Choice => input.Choice, OperationInputKind.Cancel or OperationInputKind.Timeout => -1, _ => null },
                _ => null
            };
            pending = operation.Resume(answer);
            if (pending is not null)
            {
                context.Publish();
                var prompt = pending switch
                {
                    PillageDecision.Attack attack => AttackConfirmationInteraction.Prompt(context, attack.Warning, recipient(attack.Warning.Actor.Civilization)),
                    PillageDecision.Menu menu => Menu(menu),
                    _ => throw new InvalidOperationException("Unknown pillage decision")
                };
                return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
            }
            if (!operation.Completed)
            { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
            var result = new OwnedList<NamedValue>([new("outcome", new CommandValue.Text(operation.Result!.Value.ToString()))]);
            context.Effect("unit.pillage-command-completed", result);
            return completed = operation.PresentationFailures.Count == 0 ? new(Result: result)
                : new(CommandStatus.Failed, result, "pillage_presentation_failed");
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
    }
    private InteractionSpec Menu(PillageDecision.Menu menu)
    {
        var options = menu.Choices.Select((choice, i) => new InteractionOption(i, choice.Feature.ToString())).ToList();
        options.Add(new(-1, "Cancel"));
        var spec = new InteractionSpec("Choose an improvement to pillage", recipient(menu.Owner), null, new(options.Select(option => option.Value)))
        { Options = new(options) };
        PillageDisplay.Attach(spec, menu);
        return spec;
    }
    public void Dispose() => operation.Dispose();
}

/// <summary>Private W04 context without changing choice values or replay prompts.</summary>
public sealed record PillageDisplay(string Location, OwnedList<string> Details)
{
    private static readonly ConditionalWeakTable<InteractionSpec, PillageDisplay> displays = new();
    public static PillageDisplay? Read(InteractionSpec spec) => displays.TryGetValue(spec, out var display) ? display : null;
    internal static void Attach(InteractionSpec spec, PillageDecision.Menu menu) =>
        displays.Add(spec, new($"Tile {menu.Position.X}, {menu.Position.Y} · Uses all remaining movement",
            new(menu.Choices.Select(choice => choice.Feature switch
            {
                PillageFeature.Railroad => "Leave a road in place.",
                PillageFeature.Farmland => "Remove both farmland and irrigation.",
                _ => "Remove this improvement."
            }))));
}
