using OpenCiv2.Contracts;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    private readonly Queue<IEnumerable<IContinuation?>> callbacks = new();
    private IEnumerator<IContinuation?>? callbackSteps;
    private IContinuation? callbackChild;
    private OperationStep? callbackPrompt;
    private PeerTransport.Flush? callbackFlush;
    private bool callbackProceed;
    private bool ExecutingCallback => callbackSteps != null || callbacks.Count != 0;

    private void ExecuteOffer(ParleyOffer offer) => DispatchOperations(OfferSteps(offer));

    private void DispatchOperations(IEnumerable<IContinuation?> steps)
    {
        callbacks.Enqueue(steps);
        if (!callbackProceed)
        { PollCallbacks(); }
    }

    private void PollCallbacks()
    {
        // A political reply may have started placement before the transfer.
        // Keep its outstanding result until the new connection and role are live.
        if ((Transferring || Joining) && callbackChild is DiplomacyTurnOperation)
        { return; }
        if (!ExecutingCallback || callbackPrompt != null || callbackFlush != null && callbackFlush.Poll(milliseconds()) == null)
        { return; }
        callbackFlush?.Dispose();
        callbackFlush = null;
        var previous = current;
        current = runtime.NetworkContext();
        try
        {
            var input = callbackProceed ? new OperationInput(OperationInputKind.Proceed) : new();
            ReleaseCallbackBudget();
            ResumeCallback(current, input);
        }
        finally { current = previous; }
    }

    private void ReleaseCallbackBudget()
    {
        if (callbackProceed && inbox.DispatchPaused)
        { inbox.DispatchPaused = false; }
        callbackProceed = false;
    }

    private OperationStep? ResumeCallback(OperationContext context, OperationInput input)
    {
        // A network callback can run before a player command exists. Present its retained
        // decision on the next session segment, without re-entering the child.
        if (callbackPrompt != null && input.Kind == OperationInputKind.Begin)
        { return callbackPrompt; }
        callbackPrompt = null;
        while (ExecutingCallback)
        {
            callbackSteps ??= callbacks.Dequeue().GetEnumerator();
            if (callbackChild == null)
            {
                if (!callbackSteps.MoveNext())
                {
                    callbackSteps.Dispose();
                    callbackSteps = null;
                    continue;
                }
                callbackChild = callbackSteps.Current;
                if (callbackChild == null)
                {
                    uint now = milliseconds();
                    callbackFlush = inbox.BeginFlush(now, 5000);
                    if (callbackFlush.Poll(now) == null)
                    { return null; }
                    callbackFlush.Dispose();
                    callbackFlush = null;
                    continue;
                }
            }
            var step = callbackChild.Resume(context, input);
            if (step.Status == CommandStatus.AwaitingInteraction)
            { return callbackPrompt = step; }
            if (step.Status == CommandStatus.Pending && step.ReadyToContinue)
            {
                // F05 placement can exhaust its candidate budget indefinitely. Keep
                // later mutations queued across frames while V01 owns the world.
                callbackProceed = true;
                if (Host && callbackChild is CivilizationCreationOperation or CivilizationEliminationOperation)
                { inbox.DispatchPaused = true; }
                return null;
            }
            callbackChild.Dispose();
            callbackChild = null;
            if (step.Status != CommandStatus.Completed)
            { RequestStop(); return step; }
            input = new();
        }
        return null;
    }

}
