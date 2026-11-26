using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

/// <summary>V03 §6 standalone informational goals; no research target or knowledge is assigned.</summary>
public sealed class PlayerResearchGoalOperation(ResearchGoals.Operation goal, Func<int, ParticipantId> recipient) : IContinuation
{
    private ResearchGoalDecision? pending;
    private OperationStep? completed;
    private bool disposed, faulted;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted)
        { throw new InvalidOperationException("A failed research goal cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            pending = goal.Resume(pending is null ? null : ResearchGoalInteraction.Reply(pending, input));
            if (pending is null)
            { return completed = new(); }
            return new(CommandStatus.AwaitingInteraction, Interaction: ResearchGoalInteraction.Prompt(context, pending, recipient));
        }
        catch { faulted = true; goal.Dispose(); context.Publish(); throw; }
    }
    public void Dispose() { disposed = true; goal.Dispose(); }
}
