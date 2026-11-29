using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

/// <summary>S03 destruction with private U01/C01/V01 children. Cancellation before execution
/// is pure; cancellation after publication follows the active child's ordinary semantics.</summary>
public sealed class WorldDestructionEditorOperation(WorldDestructionEditor.Operation operation,
    Func<int, ParticipantId> recipient, Func<EmissaryIntelligence, InteractionSpec>? intelligence = null) : IContinuation
{
    private LifecycleDecision? pending;
    private InteractionSpec? intelligenceWindow;
    private OperationStep? completed;
    private bool started, disposed, faulted;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted)
        { throw new InvalidOperationException("A failed destruction edit cannot resume"); }
        if (completed is not null)
        { return completed; }
        if (!started && input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout)
        { return completed = new(CommandStatus.Cancelled, Code: "cancelled"); }
        started = true;
        try
        {
            var next = operation.Resume(LifecycleInteraction.ResearchReply(pending, input));
            if (!ReferenceEquals(pending, next))
            { intelligenceWindow = null; }
            pending = next;
            if (pending is not null)
            {
                context.Publish();
                return new(CommandStatus.AwaitingInteraction,
                    Interaction: LifecycleInteraction.Prompt(context, pending, recipient, ref intelligenceWindow, intelligence));
            }
            if (operation.Result is null)
            { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
            if (operation.Result != ObjectEditResult.Applied)
            { return completed = new(CommandStatus.Failed, Code: "edit_unavailable"); }
            context.Effect("editor.destruction.completed", OwnedList<NamedValue>.Empty);
            return completed = operation.PresentationFailures.Count == 0 ? new()
                : new(CommandStatus.Failed, Code: "destruction_editor_presentation_failed");
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
    }
    public void Dispose() { if (disposed) { return; } disposed = true; operation.Dispose(); }
}
