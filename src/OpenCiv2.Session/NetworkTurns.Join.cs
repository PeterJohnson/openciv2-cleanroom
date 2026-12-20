using OpenCiv2.Core;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    private enum JoinStage { Roster, Changes, Image, Rules, Ready }
    private readonly Queue<(ushort Sender, NetworkPlayerInfo Info)> admissions = new();
    private JoinStage joinStage;
    private ushort joiningPlayer;
    private int joinStart;
    private PeerTransport.Flush? joinFlush;
    public bool Joining { get; private set; }

    private GameAdvertisement DescribeGame(GameAdvertisement basic)
    {
        static byte Mask(CivilizationSet set)
        {
            int mask = 0;
            for (int i = 1; i <= 7; i++)
            {
                if (set.Contains(i))
                { mask |= 1 << i; }
            }
            return (byte)mask;
        }
        var settings = World.Multiplayer.Saved;
        return basic with
        {
            Phase = 3,
            Turn = World.Globals.Turn,
            Open = (short)(settings.OpenGame && !Transferring ? 1 : 0),
            Width = (short)World.Map.Geometry.Width,
            Height = (short)World.Map.Geometry.Height,
            Alive = Mask(World.Globals.CivsAlive),
            Players = Mask(World.Globals.HumanPlayers),
            Timer = settings.TurnTimeLimit,
            Simultaneous = (short)(simultaneous ? 1 : 0),
            DoubleProduction = (short)(settings.DoubleProduction ? 1 : 0),
            DoubleMovement = (short)(settings.DoubleMovement ? 1 : 0)
        };
    }

    private void SendRunningProfile(ushort sender)
    {
        if (!Host || Transferring)
        { return; }
        inbox.Send(sender, Messages.EncodeArguments(40, [3, 0, 0, 0, 0, 0], [], 0));
        lobby.PublishList();
        NetworkStart.SendProfile(runtime, inbox, image, events, sender);
    }

    private void QueueJoin(ushort sender, NetworkPlayerInfo info)
    {
        if (Transferring || scheduled)
        {
            inbox.Header(sender, 11);
            return;
        }
        admissions.Enqueue((sender, info));
    }

    private void Hold()
    {
        Joining = true;
        timer.Stop();
        watching = null;
        inbox.ResetCount(102);
        runtime.Publish();
    }

    private void Continue()
    {
        Joining = false;
        timer.Resume();
        runtime.Publish();
    }

    // N01 §10. Defer changing control until a running operation has yielded.
    private void BeginJoin()
    {
        var (sender, info) = admissions.Dequeue();
        int civ = info.Civilization;
        if (!World.Globals.CivsAlive.Contains(civ) || World.Globals.HumanPlayers.Contains(civ) ||
            !lobby.Players.Any(p => p.Active == 1 && p.Connection == sender && p.Civilization == -1) ||
            !lobby.Assign(sender, civ))
        {
            inbox.Header(sender, 12);
            return;
        }
        LostPlayer = null;
        NetworkStart.Apply(runtime, info);
        World.Multiplayer.PlayerCount = lobby.Count;
        inbox.Increment(48);
        joiningPlayer = sender;
        inbox.Header(255, 101);
        Hold();
        var settings = World.Multiplayer.Saved;
        inbox.Send(sender, Messages.EncodeArguments(51,
            [settings.DoubleProduction ? 1 : 0, settings.DoubleMovement ? 1 : 0, simultaneous ? 1 : 0, 0, 0, 0], [], 0));
        lobby.PublishList();
        joinStage = JoinStage.Roster;
        joinFlush = inbox.BeginFlush(milliseconds(), 5000);
    }

    private void AdvanceJoin()
    {
        uint now = milliseconds();
        if (joinFlush!.Poll(now) is not int remaining)
        { return; }
        switch (joinStage)
        {
            case JoinStage.Roster:
                Synchronize();
                joinStage = JoinStage.Changes;
                break;
            case JoinStage.Changes:
                image.Capture(runtime, events);
                inbox.Send(joiningPlayer, image.Packet(ImageKind.MapHeader));
                inbox.Send(joiningPlayer, image.Packet(ImageKind.Full));
                joinStage = JoinStage.Image;
                break;
            case JoinStage.Image:
                inbox.Send(joiningPlayer, Messages.EncodeArguments(37, [0, 0, 0, 0, 0, 0], [], 0));
                joinStage = JoinStage.Rules;
                break;
            case JoinStage.Rules:
                inbox.Send(joiningPlayer, Messages.EncodeArguments(40, [3, 0, 0, 0, 0, 0], [], 0));
                inbox.Header(joiningPlayer, 22);
                inbox.Header(255, 156);
                joinStart = GameTicks;
                joinStage = JoinStage.Ready;
                break;
            case JoinStage.Ready:
                // Preserve the inverted repeat condition on a failed final flush.
                if (remaining != 0)
                {
                    lobby.PollMessages?.Invoke(100);
                    if (unchecked(GameTicks - joinStart) > 17999)
                    { break; }
                }
                joinFlush = null;
                inbox.Header(255, 102);
                // The AI has already moved this round. Admit at the next production barrier.
                var player = lobby.Players.FirstOrDefault(p => p.Active == 1 && p.Connection == joiningPlayer);
                if (simultaneous && player?.Civilization is >= 1 and <= 7)
                {
                    phaseDone[player.Civilization] = 1;
                }
                Continue();
                return;
        }
        joinFlush = inbox.BeginFlush(now, 5000);
    }
}
