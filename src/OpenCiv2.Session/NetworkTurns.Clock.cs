using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    // The desktop owns windows. A headless driver can subscribe to the same close sequence.
    public event Action? CloseTimerWindows;
    public event Action? TurnAnnounced;
    public bool ShowTurnPrompts { get; set; } = true;
    public bool ReviewCasualties { get; private set; }
    public void ReviewedCasualties() => ReviewCasualties = false;
    private InteractionSpec? turnWindow;
    private int openedAt;
    private IContinuation? TurnPrompt() => ShowTurnPrompts && !World.Multiplayer.Saved.AutoplayActive ? new TurnNotice(this) : null;

    private sealed class TurnNotice(NetworkTurns session) : IContinuation
    {
        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            if (session.turnWindow != null)
            {
                session.ReviewCasualties = input.Kind == OperationInputKind.Choice && input.Choice == 1;
                session.turnWindow = null;
                return new();
            }
            var log = session.World.Casualties[session.Local];
            int delta = unchecked(log.Count - log.Reported);
            bool losses = session.Host ? log.Reported < log.Count : delta > 0;
            if (losses)
            { log.Reported = log.Count; }
            var player = session.Player!.ObserveSinglePlayer()!;
            string message = $"{player.RulerTitle} {player.Ruler}, it is your turn.";
            if (session.simultaneous)
            { message += " Other players may move at the same time."; }
            if (losses)
            { message += delta == 1 ? " You lost one unit." : $" You lost {delta} units."; }
            if (session.World.Globals.GameOptions.Sound)
            { session.TurnAnnounced?.Invoke(); }
            session.openedAt = session.GameTicks;
            session.turnWindow = new(message, session.recipient(session.Local), null, new(losses ? [0, 1] : [0]))
            { Options = new(losses ? [new(0, "Continue"), new(1, "Review casualties")] : [new(0, "Continue")]) };
            return new(CommandStatus.AwaitingInteraction, Interaction: session.turnWindow);
        }
        public void Dispose() => session.turnWindow = null;
    }
    private readonly Func<uint> milliseconds;
    private int GameTicks => (int)Arithmetic.GameTicksFromMilliseconds(milliseconds());
    private readonly Heartbeat heartbeat;
    private readonly TurnTimer timer;
    private Callback? pending;
    private Stage? watching;
    public int LostHeartbeats { get; private set; }
    public string TimerText => timer.Shown && World.Multiplayer.Saved.TurnTimeLimit != 0
        ? $"Time remaining  {timer.Seconds / 60}:{timer.Seconds % 60:00}" : "";

    private sealed class Callback(uint due, Action fire) : IDisposable
    {
        private bool active = true;
        public void Dispose() => active = false;
        public void Run(uint now)
        {
            if (active && unchecked((int)(now - due)) >= 0)
            {
                active = false;
                fire();
            }
        }
    }

    private TurnTimer CreateTimer()
    {
        static void Ignore()
        { }
        return new(World, new(() => (uint)GameTicks,
            (delay, fire) => pending = new(unchecked(milliseconds() + (uint)delay), fire),
            () => CloseTimerWindows?.Invoke(), Ignore, Ignore, Ignore, Ignore, runtime.Publish, runtime.Publish, _ => runtime.Publish(),
            signal => inbox.Header(255, 109u + (uint)signal)));
    }

    private void StartTimer()
    {
        if (World.Multiplayer.Saved.TurnTimeLimit != 0)
        {
            timer.Shown = true;
            timer.Start(true);
        }
    }

    private void ReceiveTimer(Message packet)
    {
        switch (packet.Header.Kind)
        {
            case 108:
                int limit = Messages.DecodeArguments(Messages.Encode(packet)).Arguments[0];
                World.Multiplayer.Saved.TurnTimeLimit = limit;
                timer.Shown = limit != 0;
                if (timer.Shown)
                {
                    timer.Start(true);
                }
                break;
            case 109:
                if (World.Multiplayer.Saved.TurnTimeLimit != 0)
                {
                    timer.Shown = true;
                }
                timer.Start();
                break;
            case 110:
                timer.Stop();
                break;
            case 111:
                timer.Resume();
                break;
        }
    }

    /// <summary>N03 §§8–10. Called on the desktop lane even when an interaction owns input.</summary>
    public void PumpClock()
    {
        if (Stopped)
        {
            return;
        }
        // Unexpected server loss also ends the guest's running-join wait.
        // A planned handoff replaces the connection, and final reports can finish offline.
        if (!Host && lostTotal != 0 && !Transferring && !Finishing)
        {
            CheckPlayers();
            return;
        }
        Drag.Poll();
        if (turnWindow != null && unchecked(GameTicks - openedAt) > 1200)
        { runtime.ExpireTurnPrompt(turnWindow); }
        Parley.Poll();
        PollCallbacks();
        if (Transferring)
        {
            TransferStep();
            return;
        }
        if (Joining)
        {
            if (Host)
            { AdvanceJoin(); }
            return;
        }
        if (ChoosingTimer)
        { return; }
        if (Voting)
        {
            PollVote();
            return;
        }
        // A guest can complete its final reports after the host closes its socket.
        if (Finishing)
        { return; }
        CheckPlayers();
        if (!inbox.WaitingForFlush && !PendingDecision && !ExecutingCallback && !Parley.Active && Host && !scheduled && admissions.Count != 0 && !runtime.HasPendingCommands &&
            stage is Stage.Human or Stage.Wait or Stage.WaitHuman or Stage.Round)
        {
            BeginJoin();
            return;
        }
        if (Stopped || Host && stage == Stage.Wait && Finished)
        {
            return;
        }
        bool moving = World.PlayerPhaseActive;
        pending?.Run(milliseconds());
        if (moving && !World.PlayerPhaseActive)
        {
            inputHandled = true;
            runtime.CloseExpiredCouncil();
            runtime.Publish();
        }
        if (stage != Stage.Wait && (Host || stage is not (Stage.ProductionBegin or Stage.WaitAI or Stage.WaitMovement)))
        {
            watching = null;
            return;
        }
        ushort destination = Host ? Destination : (ushort)0;
        if (watching != stage)
        {
            watching = stage;
            heartbeat.Begin(destination);
        }
        else if (heartbeat.Missed(destination))
        {
            int watched = Host ? actor : lobby.Players[0].Civilization;
            if (watched is >= 1 and <= 7)
            { EndRemoteTurn(watched); }
            if (!Host)
            {
                LostHeartbeats = unchecked(LostHeartbeats + 1);
                RecordLoss(0);
                CheckPlayers();
                return;
            }
            runtime.Publish();
        }
    }
}

public sealed partial class SessionRuntime
{
    internal void ExpireTurnPrompt(InteractionSpec prompt)
    {
        foreach (var record in state.Commands.Values)
        {
            if (record.Update.Interaction is { } interaction && ReferenceEquals(interaction.Spec, prompt))
            {
                QueueTimeout(record, interaction);
                return;
            }
        }
    }
}
