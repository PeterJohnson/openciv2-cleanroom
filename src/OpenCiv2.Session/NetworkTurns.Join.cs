using OpenCiv2.Core;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    private enum JoinStage { Roster, Changes, Image, Rules, Ready }
    private readonly Queue<(LobbyPlayer Registration, NetworkPlayerInfo Info)> admissions = new();
    private JoinStage joinStage;
    private ushort joiningPlayer;
    private LobbyPlayer? joiningSeat;
    private readonly bool[] newPlayer = new bool[8];
    private CivilizationSet pendingHumans;
    private int joinStart;
    private PeerTransport.Flush? joinFlush;
    private bool HasChooser => lobby.Players.Any(p => p.Active == 1 && p.Civilization < 0);
    public bool Joining { get; private set; }

    private GameAdvertisement DescribeGame(GameAdvertisement basic)
    {
        var geometry = World.Map.Geometry;
        return NetworkGameDetails.Describe(basic, World, lobby.Count, geometry.Width, geometry.Height) with
        {
            Game = lobby.Answer?.Game ?? basic.Game,
            Phase = 3,
            Open = (short)(World.Multiplayer.Saved.OpenGame && !Transferring ? 1 : 0)
        };
    }

    private bool SendRunningProfile(ushort sender)
    {
        if (!Host || Transferring)
        { return true; }
        if (!inbox.Send(sender, Messages.EncodeArguments(40, [3, 0, 0, 0, 0, 0], [], 0)) || !lobby.PublishList())
        { return false; }
        NetworkEvents.Capture(World.Events, events);
        return NetworkStart.SendProfile(runtime, inbox, image, events, lobby.GamePath, sender);
    }

    // N01 §8 and N03 §§3,5. A new seat can receive the world before
    // acquiring a turn. Do not count it at a barrier already in progress.
    private void ActivatePlayers(bool intersectClaims)
    {
        World.Globals.HumanPlayers = World.Globals.HumanPlayers.Union(pendingHumans);
        pendingHumans = default;
        if (intersectClaims)
        { lobby.Humans = (byte)(lobby.Humans & lobby.Claimed); }
    }

    private void QueueJoin(ushort sender, NetworkPlayerInfo info)
    {
        if (Transferring || scheduled)
        {
            inbox.Header(sender, 11);
            return;
        }
        var registration = lobby.Players.FirstOrDefault(p => p.Active == 1 && p.Connection == sender && p.Civilization == -1);
        if (registration == null)
        { inbox.Header(sender, 12); return; }
        admissions.Enqueue((registration, info));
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
        var (registration, info) = admissions.Dequeue();
        // A later registration can reuse the same connection and player name.
        if (!lobby.Players.Any(p => ReferenceEquals(p, registration)))
        { return; }
        ushort sender = checked((ushort)registration.Connection);
        int civ = info.Civilization;
        if (!World.Globals.CivsAlive.Contains(civ) || World.Globals.HumanPlayers.Contains(civ) || pendingHumans.Contains(civ) ||
            !lobby.Assign(sender, civ))
        {
            inbox.Header(sender, 12);
            return;
        }
        LostPlayer = null;
        pendingHumans = pendingHumans.With(civ);
        NetworkStart.Apply(runtime, info, existing: true);
        World.Multiplayer.PlayerCount = lobby.Count;
        inbox.Increment(48);
        joiningPlayer = sender;
        joiningSeat = lobby.Players.First(p => p.Connection == sender && p.Civilization == civ);
        bool held = inbox.Header(255, 101);
        Hold();
        if (!held || !NetworkWorldImage.SendOptions(runtime, inbox, sender) || !lobby.PublishList())
        {
            AbortJoin();
            return;
        }
        joinStage = JoinStage.Roster;
        joinFlush = inbox.BeginFlush(milliseconds(), 5000);
    }

    private bool SeatPresent => lobby.Players.Any(p => ReferenceEquals(p, joiningSeat));

    private void AbortJoin()
    {
        joinFlush?.Dispose();
        joinFlush = null;
        if (SeatPresent && lost[joiningPlayer] == 0)
        {
            inbox.Header(joiningPlayer, 11);
            lobby.Remove(joiningPlayer);
        }
        if (!SeatPresent && joiningSeat is { } departed)
        {
            RemoveHuman(departed.Civilization, true);
            World.Multiplayer.PlayerCount = lobby.Count;
            lobby.PublishList();
            Synchronize();
        }
        joiningSeat = null;
        CheckPlayers();
        inbox.ControlHeader(255, 102);
        Continue();
    }

    private void AnnounceNewPlayer()
    {
        if (!newPlayer[actor])
        { return; }
        newPlayer[actor] = false;
        var player = lobby.Players[lobby.Mappings[actor]];
        SendText(255, 63, player.Connection, 0, [player.Name]);
        JoinedNotice(player.Name);
    }

    private void JoinedNotice(string name) =>
        QueuePopup(() => new EventText(new(Local, new([$"{name} has joined the game."])), recipient));

    private void ReceiveNewPlayer(ArgumentMessage popup)
    {
        int slot = lobby.Mappings[Local];
        if (slot >= 0 && slot < lobby.Players.Count && lobby.Players[slot].Connection != popup.Arguments[3] &&
            ReadText(popup, 1, false, out var text, out _))
        { JoinedNotice(text[0]); }
    }

    private void AdvanceJoin()
    {
        if (!SeatPresent || lost[joiningPlayer] != 0)
        {
            AbortJoin();
            return;
        }
        uint now = milliseconds();
        if (joinFlush!.Poll(now) is not int remaining)
        { return; }
        // The provider may have queued ClientCanceledStart while N05's
        // flush guard suppressed N02 dispatch. Yield to the ordered poller
        // before committing another stage or announcing readiness.
        if (inbox.PendingCancellation(joiningPlayer))
        { return; }
        switch (joinStage)
        {
            case JoinStage.Roster:
                Synchronize();
                joinStage = JoinStage.Changes;
                break;
            case JoinStage.Changes:
                NetworkEvents.Capture(World.Events, events);
                image.Capture(runtime, events);
                if (!inbox.Send(joiningPlayer, image.Packet(ImageKind.MapHeader)) || !image.SendFull(inbox, joiningPlayer))
                {
                    AbortJoin();
                    return;
                }
                joinStage = JoinStage.Image;
                break;
            case JoinStage.Image:
                if (!SendEvents(joiningPlayer) || !image.SendRules(runtime, inbox, joiningPlayer))
                {
                    AbortJoin();
                    return;
                }
                joinStage = JoinStage.Rules;
                break;
            case JoinStage.Rules:
                if (!inbox.Send(joiningPlayer, Messages.EncodeArguments(40, [3, 0, 0, 0, 0, 0], [], 0)) ||
                    !inbox.Header(joiningPlayer, 22) || !inbox.BroadcastReady(joiningPlayer))
                {
                    AbortJoin();
                    return;
                }
                joinStart = GameTicks;
                joinStage = JoinStage.Ready;
                break;
            case JoinStage.Ready:
                // Preserve the inverted repeat condition on a failed final flush.
                if (remaining != 0)
                {
                    lobby.PollMessages?.Invoke(100);
                    if (!SeatPresent || lost[joiningPlayer] != 0)
                    {
                        AbortJoin();
                        return;
                    }
                    if (unchecked(GameTicks - joinStart) > 17999)
                    { break; }
                }
                joinFlush = null;
                inbox.ControlHeader(255, 102);
                var player = joiningSeat;
                joiningSeat = null;
                if (player?.Civilization is >= 1 and <= 7)
                {
                    newPlayer[player.Civilization] = true;
                }
                Continue();
                return;
        }
        joinFlush = inbox.BeginFlush(now, 5000);
    }
}
