using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public sealed record WorldDestructionEditorOperationState(WorldDestructionEditState Edit, InteractionSpec? Prepared);
/// <summary>S03 destruction with private U01/C01/V01 children. Cancellation before execution
/// is pure; cancellation after publication follows the active child's ordinary semantics.</summary>
public sealed class WorldDestructionEditorOperation(WorldDestructionEditor.Operation operation,
    Func<int, ParticipantId> recipient, Func<EmissaryIntelligence, InteractionSpec>? intelligence = null) : IContinuation
{
    private InteractionSpec? intelligenceWindow;
    private OperationStep? completed;
    private bool disposed, faulted, advancing;
    public bool CanCapture => !disposed && !faulted && !advancing && completed is null && operation.CanCapture;
    public WorldDestructionEditorOperationState Capture()
    {
        if (!CanCapture)
        {
            throw new InvalidOperationException("Destruction editor presentation has no checkpoint boundary");
        }

        var saved = new WorldDestructionEditorOperationState(operation.Capture(), intelligenceWindow);
        ValidateState(saved);
        return saved;
    }
    public static void ValidateState(WorldDestructionEditorOperationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        WorldDestructionEditor.ValidateState(saved.Edit);
        if (saved.Edit.Phase == WorldDestructionPhase.Completed)
        {
            throw new ArgumentException("Terminal destruction uses its command receipt");
        }

        var decision = saved.Edit.Child is { } child ? ContactCheckpointInteraction.Describe(child) : null;
        if ((decision is not null) != (saved.Prepared is not null))
        {
            throw new ArgumentException("Destruction prompt and decision disagree");
        }

        if (saved.Prepared is { } prepared)
        {
            ContactCheckpointInteraction.Validate(saved.Edit.Child!, prepared);
        }
    }
    public static WorldDestructionEditorOperation Restore(WorldDestructionEditor editor, WorldDestructionEditorOperationState saved,
        Func<int, ParticipantId> recipient, Func<EmissaryIntelligence, InteractionSpec>? intelligence = null,
        Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        if (saved.Prepared is { } prepared && recipient(ContactCheckpointInteraction.Describe(saved.Edit.Child!)!.Observer) != prepared.Recipient)
        {
            throw new ArgumentException("Destruction recipient changed");
        }

        return new(editor.Restore(saved.Edit, restoreCreation), recipient, intelligence) { intelligenceWindow = saved.Prepared };
    }
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted || advancing)
        { throw new InvalidOperationException("A failed destruction edit cannot resume"); }
        if (completed is not null)
        { return completed; }
        if (operation.Phase == WorldDestructionPhase.Initial && input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout)
        { return completed = new(CommandStatus.Cancelled, Code: "cancelled"); }
        advancing = true;
        try
        {
            var pending = operation.Pending;
            var next = operation.Resume(LifecycleInteraction.ResearchReply(pending, input));
            if (!ReferenceEquals(pending, next))
            { intelligenceWindow = null; }
            pending = next;
            if (pending is not null)
            {
                intelligenceWindow ??= LifecycleInteraction.Prompt(context, pending, recipient, ref intelligenceWindow, intelligence);
                context.Publish();
                return new(CommandStatus.AwaitingInteraction, Interaction: intelligenceWindow);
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
        finally { advancing = false; }
    }
    public void Dispose() { if (disposed) { return; } disposed = true; operation.Dispose(); }
}
