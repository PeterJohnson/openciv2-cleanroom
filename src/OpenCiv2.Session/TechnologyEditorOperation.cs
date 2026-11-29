using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

/// <summary>S03 technology editing over actual V03 decisions. This adapter issues no editor
/// authority; a trusted host must admit the draft before constructing it.</summary>
public sealed class TechnologyEditorOperation(TechnologyEditor.Operation operation, Func<int, ParticipantId> recipient,
    Func<EmissaryIntelligence, InteractionSpec> intelligence) : IContinuation
{
    private InteractionSpec? window;
    private OperationStep? completed;
    private bool faulted;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (faulted)
        { throw new InvalidOperationException("A failed technology editor presentation cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            var previous = operation.Pending;
            var pending = operation.Resume(ResearchGrantInteraction.Reply(previous, input));
            if (!ReferenceEquals(previous, pending))
            { window = null; }
            if (pending is not null)
            {
                context.Publish();
                return new(CommandStatus.AwaitingInteraction, Interaction:
                    ResearchGrantInteraction.Prompt(context, pending, recipient, intelligence, ref window));
            }
            if (operation.Result is null)
            { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
            if (operation.Result != ObjectEditResult.Applied)
            { return completed = new(CommandStatus.Rejected, Code: operation.Result == ObjectEditResult.Unavailable ? "edit_unavailable" : "invalid_choice"); }
            var values = new OwnedList<NamedValue>([new("edited", new CommandValue.Boolean(true))]);
            context.Effect("editor.technology.completed", values);
            return completed = operation.PresentationFailures.Count == 0 ? new(Result: values)
                : new(CommandStatus.Failed, values, "technology_editor_presentation_failed");
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
    }
    public void Dispose() => operation.Dispose();
}
