using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

/// <summary>Local adapter state; command/interaction identity and accepted queued input remain
/// owned by SessionRuntime. Only the core operation's supported boundaries are admitted.</summary>
public sealed record ScenarioEventOperationState(ScenarioDispatchState Dispatch, bool CompletionPublished)
{ public InteractionSpec? PreparedInteraction { get; init; } }

/// <summary>S02 event dispatch with actual retained actions and private child choices.</summary>
public sealed class ScenarioEventOperation(ScenarioDispatcher.Operation operation, Func<int, ParticipantId> recipient,
    Func<EmissaryIntelligence, InteractionSpec>? intelligence = null) : IContinuation
{
    private InteractionSpec? window, prepared;
    private OperationStep? completed;
    private bool faulted, disposed, advancing;
    // Creation needs retained contact presentation and native graph codecs before Session admission.
    public bool CanCapture => !disposed && !faulted && !advancing && operation.CanCapture
        && operation.Capture().Phase != ScenarioDispatchPhase.Creation;
    public ScenarioEventOperationState Capture()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!CanCapture)
        { throw new InvalidOperationException("Scenario event presentation has no supported checkpoint boundary"); }
        return new(operation.Capture(), completed is not null) { PreparedInteraction = prepared };
    }
    public static void ValidateState(ScenarioEventOperationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ScenarioDispatcher.ValidateState(saved.Dispatch);
        if (saved.Dispatch.Phase == ScenarioDispatchPhase.Creation)
        { throw new ArgumentException("Scenario creation presentation checkpoints are not yet supported"); }
        ScenarioGrantCheckpointInteraction.Validate(saved.Dispatch, saved.PreparedInteraction);
        if (saved.CompletionPublished && saved.Dispatch.Phase is not (ScenarioDispatchPhase.Completed or ScenarioDispatchPhase.PreviouslyConsumed))
        { throw new ArgumentException("Scenario completion was published before execution finished"); }
    }
    public static ScenarioEventOperation Restore(ScenarioDispatcher executor, ScenarioEventOperationState saved,
        Func<int, ParticipantId> recipient, Func<EmissaryIntelligence, InteractionSpec>? intelligence = null)
    {
        ValidateState(saved);
        var restored = new ScenarioEventOperation(executor.Restore(saved.Dispatch), recipient, intelligence) { prepared = saved.PreparedInteraction };
        if (saved.CompletionPublished)
        { restored.completed = restored.Completion(); }
        return restored;
    }
    private OperationStep Completion()
    {
        var result = new OwnedList<NamedValue>([new("result", new CommandValue.Integer(operation.Result!.Value))]);
        return operation.PresentationFailures.Count == 0 ? new(Result: result)
            : new(CommandStatus.Failed, result, "scenario_event_presentation_failed");
    }
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted)
        { throw new InvalidOperationException("A failed scenario event presentation cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            advancing = true;
            var previous = operation.Pending;
            var pending = operation.Resume(LifecycleInteraction.ResearchReply(previous, input));
            if (!ReferenceEquals(previous, pending))
            { window = prepared = null; }
            if (pending is not null)
            {
                context.Publish();
                var prompt = prepared ?? LifecycleInteraction.Prompt(context, pending, recipient, ref window, intelligence);
                if (pending is ResearchGrantDecision)
                { prepared = prompt; }
                return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
            }
            if (operation.Result is null)
            { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
            var result = Completion();
            context.Effect("scenario.event.completed", result.Result!);
            return completed = result;
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
        finally { advancing = false; }
    }
    public void Dispose() { disposed = true; operation.Dispose(); }
}
