using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    private readonly HallOfFame networkHall;
    private bool EndSequence => !Host && inbox.Received(107) != 0;
    public bool Finishing => stage is Stage.EndSent or Stage.Reports or Stage.Close ||
        EndSequence && World.PendingEndReason != EndReason.None;

    private int[] Outcome(EndReason reason) =>
        [StateConversion.EncodeGameStatus(World.Globals.Status), (int)reason, World.SpaceshipWinner, 0, 0, 0];

    void INetworkDecisions.Historian()
    {
        Synchronize();
        SendText(255, 5, 0, 0, []);
    }

    // P07 chooses a local report topic. Only the host schedules the next report.
    private sealed class RemoteHistory(NetworkTurns owner) : IContinuation
    {
        private InteractionSpec? prompt;

        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            if (OutcomeText.Acknowledged(input))
            { return new(); }
            if (prompt == null)
            {
                var topic = (HistorianTopic)owner.runtime.PresentationRandom.SecondaryRange("P07.history", 0, 4);
                prompt = GlobalTurnOperation.Chronicle(context, HistorianReport.Prepare(context.World, topic),
                    owner.recipient, owner.Reports.HistorianText);
            }
            return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
        }

        public void Dispose() { }
    }

    void INetworkDecisions.UnlockNation(int owner) => lobby.RequestNation(owner, 0, unlock: true);

    void INetworkDecisions.PublishMap()
    {
        Synchronize();
        inbox.Header(255, 116);
    }

    IEnumerator<bool> INetworkDecisions.FlushPending()
    {
        using var flush = inbox.BeginFlush(milliseconds(), 5000);
        while (flush.Poll(milliseconds()) == null)
        { yield return false; }
    }

    void INetworkDecisions.Schism(CivilWarNotice notice) =>
        SendText(255, 22, 0, 0, [notice.ParentAdjective, notice.RebelAdjective]);

    void INetworkDecisions.Destroyed(CivilizationDestroyedNotice notice) =>
        SendText(255, 14, notice.Civilization, 0, [notice.Adjective, notice.KillerName]);

    private void ReceiveDestruction(ArgumentMessage message)
    {
        if (ReadText(message, 2, false, out var names, out _))
        {
            QueuePopup(() => new EventText(new(Local,
                new([SinglePlayerLifecyclePresentation.DestructionText(Current(), names[0], names[1])])), recipient));
        }
    }

    void INetworkDecisions.Defeat(int civilization) =>
        SendDecision(civilization, 107, Outcome(EndReason.Defeat));

    private void ReceiveOutcome(ArgumentMessage message)
    {
        var args = message.Arguments;
        World.Globals.Status = StateConversion.DecodeGameStatus(unchecked((ushort)args[0]));
        World.PendingEndReason = (EndReason)args[1];
        World.SpaceshipWinner = args[2];
        if (World.PendingEndReason != EndReason.None && stage == Stage.Human)
        {
            World.PlayerPhaseActive = false;
            inputHandled = true;
        }
    }

    private void ReceiveRetirement(int kind)
    {
        QueuePopup(() => new RetirementNotice(kind, Reports.Calendar));
    }

    private sealed class RetirementNotice(int kind, CalendarValues calendar) : IContinuation
    {
        public OperationStep Resume(OperationContext context, OperationInput input) =>
            OutcomeText.Acknowledged(input) ? new() : new(CommandStatus.AwaitingInteraction,
                Interaction: ScheduledRetirementOperation.Notice(context, kind is 7 or 8, kind is 8 or 10, calendar));
        public void Dispose() { }
    }

    private IContinuation CheckRetirement()
    {
        stage = Stage.CheckOutcome;
        return new ScheduledRetirementOperation(Reports.Calendar, kind => BroadcastVote(kind));
    }

    private IContinuation PublishOutcome()
    {
        timer.Stop(false);
        Synchronize();
        inbox.BroadcastControl(Messages.EncodeArguments(107, Outcome(World.PendingEndReason), [], 0));
        return Barrier(Stage.Reports);
    }

    private void SendQuitRequest() =>
        inbox.SendControl(0, Messages.EncodeArguments(45, [Local, 0, 0, 0, 0, 0], [], 0));

    private void SendCompletion() =>
        inbox.SendControl(0, Messages.EncodeArguments(simultaneous ? 143u : 162u, [Local, 0, 0, 0, 0, 0], [], 0));

    // N03 §§4,6. Even an end sequence received during a wait has the normal
    // completion tail. Only a pending outcome takes the quit/report path.
    private IContinuation? OutcomeStep()
    {
        switch (stage)
        {
            case Stage.EndSent:
                ClearResume();
                if (World.PendingEndReason == EndReason.None)
                {
                    stage = simultaneous ? Stage.ProductionBegin : Stage.Wait;
                    return null;
                }
                SendQuitRequest();
                return Barrier(Stage.Reports);
            case Stage.Reports:
                stage = Stage.Close;
                return new PendingOutcomeOperation(networkHall, Reports);
            case Stage.Close:
                reportsClosed = true;
                RequestStop();
                return null;
            default:
                // Only the second continuation gate in the simultaneous
                // human helper clears the receipt before the common tail.
                if (stage == Stage.WaitMovement)
                { inbox.ResetCount(107); }
                timer.Stop(true);
                Synchronize();
                SendCompletion();
                return Barrier(Stage.EndSent);
        }
    }
}
