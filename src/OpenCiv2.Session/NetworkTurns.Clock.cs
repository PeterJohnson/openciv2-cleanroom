using OpenCiv2.Base;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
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
            Ignore, Ignore, Ignore, Ignore, Ignore, runtime.Publish, runtime.Publish, _ => runtime.Publish(),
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
        if (Voting)
        {
            PollVote();
            return;
        }
        CheckPlayers();
        if (!PendingDecision && !ExecutingCallback && !Parley.Active && Host && !scheduled && admissions.Count != 0 && !runtime.HasPendingCommands &&
            stage is Stage.Human or Stage.Wait or Stage.WaitHuman or Stage.Round)
        {
            BeginJoin();
            return;
        }
        if (Stopped || Host && stage == Stage.Wait && finished)
        {
            return;
        }
        bool moving = World.PlayerPhaseActive;
        pending?.Run(milliseconds());
        if (moving && !World.PlayerPhaseActive)
        {
            inputHandled = true;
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
            if (Host)
            {
                finished = true;
            }
            else
            {
                LostHeartbeats++;
                RequestStop();
            }
            runtime.Publish();
        }
    }
}
