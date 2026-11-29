using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public sealed record TechnologyEditorOperationState(TechnologyEditState Edit, InteractionSpec? Prepared);

/// <summary>S03 technology editing over actual V03 decisions. This adapter issues no editor
/// authority; a trusted host must admit the draft before constructing it.</summary>
public sealed class TechnologyEditorOperation(TechnologyEditor.Operation operation, Func<int, ParticipantId> recipient,
    Func<EmissaryIntelligence, InteractionSpec> intelligence) : IContinuation
{
    private InteractionSpec? window;
    private OperationStep? completed;
    private bool faulted, disposed, advancing;
    public bool CanCapture => !faulted && !disposed && !advancing && completed is null && operation.CanCapture;
    public TechnologyEditorOperationState Capture()
    {
        if (!CanCapture)
        { throw new InvalidOperationException("Technology editor has no retained session boundary"); }
        var saved = new TechnologyEditorOperationState(operation.Capture(), window);
        ValidateState(saved);
        return saved;
    }
    public static void ValidateState(TechnologyEditorOperationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        TechnologyEditor.ValidateState(saved.Edit);
        if (saved.Edit.Result is not null || (saved.Edit.Grant is null) != (saved.Prepared is null))
        { throw new ArgumentException("Invalid retained technology editor presentation"); }
        if (saved.Prepared is { } prepared)
        {
            ScenarioGrantCheckpointInteraction.Validate(saved.Edit.Grant!, prepared);
            if (string.IsNullOrWhiteSpace(prepared.Prompt) || prepared.Deadline is not null || prepared.DefaultChoice is not null
                || prepared.Target is not null || prepared.TextInput is not null || prepared.CityReport is not null || prepared.PowerHistory is not null)
            { throw new ArgumentException("Unsupported technology editor prompt"); }
        }
    }
    public static TechnologyEditorOperation Restore(TechnologyEditor editor, TechnologyEditorOperationState saved,
        Func<int, ParticipantId> recipient, Func<EmissaryIntelligence, InteractionSpec> intelligence)
    {
        ValidateState(saved);
        return new(editor.Restore(saved.Edit), recipient, intelligence) { window = saved.Prepared };
    }
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted || advancing)
        { throw new InvalidOperationException("A failed technology editor presentation cannot resume"); }
        if (completed is not null)
        { return completed; }
        advancing = true;
        try
        {
            var previous = operation.Pending;
            var pending = operation.Resume(ResearchGrantInteraction.Reply(previous, input));
            if (!ReferenceEquals(previous, pending))
            { window = null; }
            if (pending is not null)
            {
                window ??= ResearchGrantInteraction.Prompt(context, pending, recipient, intelligence, ref window);
                context.Publish();
                return new(CommandStatus.AwaitingInteraction, Interaction: window);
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
        finally { advancing = false; }
    }
    public void Dispose() { if (disposed) { return; } disposed = true; operation.Dispose(); }
}
