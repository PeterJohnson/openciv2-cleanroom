using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public sealed record ResearchCompletionOperationState(ResearchCompletionState Completion, ParticipantId Recipient, InteractionSpec? Prepared);

/// <summary>S03 §3 normal V03 completion, with retained private selection, grant and government
/// prompts. The trusted parent supplies the editor recipient and owns admission.</summary>
public sealed class ResearchCompletionOperation : IContinuation
{
    private readonly ResearchFlow.Completion operation;
    private readonly ParticipantId recipient;
    private readonly Func<EmissaryIntelligence, InteractionSpec> intelligence;
    private InteractionSpec? prepared;
    private OperationStep? completed;
    private bool started, disposed, faulted, advancing;

    public ResearchCompletionOperation(ResearchFlow.Completion operation, ParticipantId recipient,
        Func<EmissaryIntelligence, InteractionSpec> intelligence)
    {
        var state = operation.Capture();
        if (state.Source != 0 || state.Finished || recipient.Value == 0)
        { throw new ArgumentException("Editor completion requires a live source-zero operation and recipient"); }
        ArgumentNullException.ThrowIfNull(intelligence);
        this.operation = operation;
        this.recipient = recipient;
        this.intelligence = intelligence;
        started = state.Phase != ResearchCompletionPhase.Begin;
    }
    public bool CanCapture => !disposed && !faulted && !advancing && completed is null && operation.CanCapture
        && (!started || operation.Decision is not null && prepared is not null);
    public ResearchCompletionOperationState Capture()
    {
        if (!CanCapture)
        { throw new InvalidOperationException("Research completion has no session checkpoint boundary"); }
        var saved = new ResearchCompletionOperationState(operation.Capture(), recipient, prepared);
        ValidateState(saved);
        return saved;
    }
    public static ResearchCompletionOperation Restore(ResearchFlow flow, ResearchCompletionOperationState saved,
        Func<EmissaryIntelligence, InteractionSpec> intelligence)
    {
        ValidateState(saved);
        return new(flow.RestoreCompletion(saved.Completion), saved.Recipient, intelligence) { prepared = saved.Prepared };
    }
    public static void ValidateState(ResearchCompletionOperationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ResearchFlow.ValidateCompletionState(saved.Completion);
        var state = saved.Completion;
        if (state.Source != 0 || state.Finished || saved.Recipient.Value == 0
            || (state.Phase == ResearchCompletionPhase.Begin) != (saved.Prepared is null))
        { throw new ArgumentException("Invalid editor completion state"); }
        if (saved.Prepared is not { } prompt)
        { return; }
        if (state.Selection is { } selection)
        {
            var choices = selection.Choice is { } choice ? ResearchFlowInteraction.ChoiceValues(choice)
                : ResearchGoalInteraction.Choices(selection.Goal?.Pending ?? selection.Encyclopedia!);
            ResearchFlowInteraction.ValidatePrepared(prompt, saved.Recipient, choices, selection.Choice is null,
                reference: selection.Choice is null ? selection.Goal?.Pending ?? selection.Encyclopedia : null);
        }
        else
        {
            if (state.Grant is { } grant)
            { ScenarioGrantCheckpointInteraction.Validate(grant, prompt); }
            else if (state.Government is null)
            { throw new ArgumentException("Missing completion decision"); }
            ResearchFlowInteraction.ValidatePrepared(prompt, saved.Recipient,
                state.Grant is null ? [0, 1] : prompt.Choices, true, allowEmptyOptions: true);
        }
    }
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted || advancing)
        { throw new InvalidOperationException("A failed or advancing research completion cannot resume"); }
        if (completed is not null)
        { return completed; }
        advancing = true;
        try
        {
            if (!started && input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout)
            { return completed = new(CommandStatus.Cancelled, Code: "cancelled"); }
            started = true;
            var previous = operation.Decision;
            var pending = operation.Resume(ResearchFlowInteraction.Reply(previous, input));
            if (pending != previous)
            { prepared = null; }
            if (pending is not null)
            {
                prepared ??= ResearchFlowInteraction.Prompt(context, pending, _ => recipient, ref prepared, intelligence);
                context.Publish();
                return new(CommandStatus.AwaitingInteraction, Interaction: prepared);
            }
            if (!operation.Finished)
            { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
            var values = new OwnedList<NamedValue>([new("advance", new CommandValue.Integer(operation.Result ?? -1))]);
            context.Effect("editor.research.completed", values);
            return completed = operation.PresentationFailures.Count == 0 ? new(Result: values)
                : new(CommandStatus.Failed, values, "research_completion_presentation_failed");
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
        finally { advancing = false; }
    }
    public void Dispose() { if (disposed) { return; } disposed = true; operation.Dispose(); }
}
