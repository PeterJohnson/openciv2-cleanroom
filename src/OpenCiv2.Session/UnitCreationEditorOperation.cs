using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
namespace OpenCiv2.Session;

public sealed record UnitCreationEditorOperationState(UnitCreationEditState Edit, InteractionSpec? Prepared);
/// <summary>S03 §4 retained U01 contact presentation. Does not issue editor authority.</summary>
public sealed class UnitCreationEditorOperation(UnitCreationEditor.Operation operation,
    Func<int, ParticipantId> recipient, Func<EmissaryIntelligence, InteractionSpec> intelligence) : IContinuation
{
    private InteractionSpec? window;
    private OperationStep? completed;
    private bool disposed, faulted, advancing;
    public bool CanCapture => !disposed && !faulted && !advancing && completed is null && operation.CanCapture;
    public UnitCreationEditorOperationState Capture()
    {
        if (!CanCapture)
        {
            throw new InvalidOperationException("Unit editor presentation has no checkpoint boundary");
        }

        var saved = new UnitCreationEditorOperationState(operation.Capture(), window);
        ValidateState(saved);
        return saved;
    }
    public static void ValidateState(UnitCreationEditorOperationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        UnitCreationEditor.ValidateState(saved.Edit);
        if (saved.Edit.Phase == UnitCreationEditPhase.Complete || (saved.Edit.Creation is null) != (saved.Prepared is null))
        {
            throw new ArgumentException("Invalid retained unit editor presentation");
        }

        if (saved.Prepared is { } prepared)
        {
            ContactCheckpointInteraction.Validate(saved.Edit.Creation!, prepared);
        }
    }
    public static UnitCreationEditorOperation Restore(UnitCreationEditor editor, UnitCreationEditorOperationState saved,
        Func<int, ParticipantId> recipient, Func<EmissaryIntelligence, InteractionSpec> intelligence)
    {
        ValidateState(saved);
        if (saved.Prepared is { } prepared && recipient(ContactCheckpointInteraction.Describe(saved.Edit.Creation!)!.Observer) != prepared.Recipient)
        {
            throw new ArgumentException("Unit editor contact recipient changed");
        }

        return new(editor.Restore(saved.Edit), recipient, intelligence) { window = saved.Prepared };
    }
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted || advancing)
        {
            throw new InvalidOperationException("Failed unit editor presentation cannot resume");
        }

        if (completed is not null)
        {
            return completed;
        }

        advancing = true;
        try
        {
            if (operation.Phase == UnitCreationEditPhase.Initial && input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout)
            {
                return completed = new(CommandStatus.Cancelled, Code: "cancelled");
            }

            var previous = operation.Pending;
            var pending = operation.Resume(DiplomaticContactInteraction.Reply(previous, input));
            if (!ReferenceEquals(previous, pending))
            {
                window = null;
            }

            if (pending is not null)
            {
                window ??= DiplomaticContactInteraction.Prompt(context, pending, recipient, intelligence, ref window);
                context.Publish();
                return new(CommandStatus.AwaitingInteraction, Interaction: window);
            }
            if (!operation.Completed)
            { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
            var result = new List<NamedValue> { new("created", new CommandValue.Boolean(operation.Created is not null)) };
            if (operation.Created is { } target)
            {
                result.Add(new("unit", new CommandValue.Unit(target)));
            }

            var values = new OwnedList<NamedValue>(result);
            if (operation.Result == ObjectEditResult.InvalidChoice)
            {
                return completed = new(CommandStatus.Rejected, values, "invalid_choice");
            }

            context.Effect("editor.unit_creation.completed", values);
            return completed = operation.Result == ObjectEditResult.StaleTarget ? new(CommandStatus.Failed, values, "created_unit_unavailable")
                : operation.PresentationFailures.Count != 0 ? new(CommandStatus.Failed, values, "unit_editor_presentation_failed")
                : new(Result: values, Code: operation.Created is null ? "unit_capacity" : "");
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
        finally { advancing = false; }
    }
    public void Dispose() { if (disposed) { return; } disposed = true; operation.Dispose(); }
}
