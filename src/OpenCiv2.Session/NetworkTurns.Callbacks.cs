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
    private bool ExecutingCallback => callbackSteps != null || callbacks.Count != 0;

    private void ExecuteOffer(ParleyOffer offer) => DispatchOperations(OfferSteps(offer));

    private void DispatchOperations(IEnumerable<IContinuation?> steps)
    {
        callbacks.Enqueue(steps);
        PollCallbacks();
    }

    private void PollCallbacks()
    {
        if (!ExecutingCallback || callbackPrompt != null || callbackFlush != null && callbackFlush.Poll(milliseconds()) == null)
        { return; }
        callbackFlush?.Dispose();
        callbackFlush = null;
        var previous = current;
        current = runtime.NetworkContext();
        try
        { ResumeCallback(current, new()); }
        finally { current = previous; }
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
            { input = new(OperationInputKind.Proceed); continue; }
            callbackChild.Dispose();
            callbackChild = null;
            if (step.Status != CommandStatus.Completed)
            { RequestStop(); return step; }
            input = new();
        }
        return null;
    }

}
