using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Session;

/// <summary>Private nested interactions for the actual local U02 dispatcher. The player command
/// owns admission, selected-unit updates and its public command result.</summary>
public sealed class MovementOperation(MovementDispatcher.Operation operation, Func<int, ParticipantId> recipient,
    Func<CityEspionageVisit, InteractionSpec> visit, Func<EmissaryIntelligence, InteractionSpec> intelligence,
    Func<CaptureCityVisit, InteractionSpec> capture, Func<HutCityVisit, InteractionSpec> hut) : IContinuation
{
    private MovementDecision? pending;
    private readonly MovementInteraction interaction = new(recipient, visit, intelligence, capture, hut);
    private OperationStep? completed;
    private InteractionSpec? prepared;
    private bool faulted;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (faulted)
        { throw new InvalidOperationException("A failed movement presentation cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            var answer = interaction.Reply(pending, input);
            var previous = pending;
            pending = operation.Resume(answer);
            if (!ReferenceEquals(previous, pending))
            {
                prepared = null;
            }

            if (pending is not null)
            {
                context.Publish();
                var prompt = prepared ??= interaction.Prompt(context, pending);
                return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
            }
            if (!operation.Completed)
            { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
            var values = new OwnedList<NamedValue>([new("result", new CommandValue.Integer(operation.Result!.Value))]);
            context.Effect("movement.completed", values);
            return completed = operation.PresentationFailures.Count == 0 ? new(Result: values)
                : new(CommandStatus.Failed, Result: values, Code: "movement_presentation_failed");
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
    }
    public void Dispose() => operation.Dispose();
    internal bool CanCaptureHutGrant => !faulted && completed is null && prepared is not null && operation.CanCaptureHutGrant;
    internal InteractionSpec CapturePrompt() => CanCaptureHutGrant ? prepared!
        : throw new InvalidOperationException("Movement prompt is not at a supported hut boundary");
    internal static MovementOperation RestoreHutGrant(MovementDispatcher.Operation operation, InteractionSpec prompt, PlayerMovementBinding binding) =>
        new(operation, binding.Recipient, binding.Visit, binding.Intelligence, binding.Capture, binding.Hut)
        { pending = operation.Pending, prepared = prompt };
}
