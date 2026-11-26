using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

/// <summary>F06 post-load events/cleanup through the normal private decision lane.</summary>
internal sealed class ClassicLoadCompletionOperation(ClassicLoadDialog.Operation operation,
    Func<int, ParticipantId> recipient, Func<EmissaryIntelligence, InteractionSpec> intelligence) : IContinuation
{
    private InteractionSpec? window;
    private OperationStep? completed;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (completed is not null)
        { return completed; }
        var previous = operation.Pending;
        var pending = operation.Resume(LifecycleInteraction.ResearchReply(previous, input));
        if (!ReferenceEquals(previous, pending))
        { window = null; }
        if (pending is not null)
        {
            context.Publish();
            return new(CommandStatus.AwaitingInteraction,
                Interaction: LifecycleInteraction.Prompt(context, pending, recipient, ref window, intelligence));
        }
        if (!operation.Completed)
        { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
        context.Effect("game.load.completed", new([]));
        return completed = operation.Result != CoreLoadStatus.Success
            ? new(CommandStatus.Failed, Code: "load_incomplete")
            : operation.PresentationFailures.Count != 0 ? new(CommandStatus.Failed, Code: "load_presentation_failed") : new();
    }
    public void Dispose() => operation.Dispose();
}
