using OpenCiv2.Core.Units;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    private enum Transfer { None, Acks, Drain, Quit, Start, List, Rejoin, Greeting, Rebind, Publish }
    private Transfer transfer;
    private NetworkLobby.Roster? savedRoster;
    private PeerTransport.Flush? transferFlush;
    private int awaited, transferStart;
    private bool scheduled;
    public bool CanTransfer => Host && !ChoosingTimer && !Voting && !PendingDecision && !ExecutingCallback && !Parley.Active &&
        !Joining && lobby.Count > 1 && !HasChooser && !scheduled && transfer == Transfer.None && stage == Stage.Human;
    public bool Transferring => transfer != Transfer.None;
    public string? TransferMessage { get; private set; }

    public bool ScheduleTransfer()
    {
        if (!CanTransfer)
        {
            return false;
        }
        // Registration would increase the acknowledgement count with a
        // peer that cannot answer ServerQuitRequest from the lobby.
        lobby.Handoff = true;
        scheduled = true;
        TransferMessage = "Transferring after this turn…";
        return true;
    }

    private void Depart()
    {
        scheduled = false;
        lobby.Handoff = World.Multiplayer.Handoff = true;
        DropFlagged();
        ActivatePlayers(false);
        if (lobby.Count <= 1)
        {
            FailTransfer("All guests disconnected before host transfer.");
            return;
        }
        // CityTaken, UnitKilled and other reactive events can change after
        // the round's four passes. Publish their one-shot state before any
        // guest can acknowledge the handoff and assume execution authority.
        if (World.Events.Loaded)
        {
            NetworkEvents.Capture(World.Events, events);
            if (!PublishImage(poolOnly: true))
            {
                FailTransfer("Could not transfer scenario event state.");
                return;
            }
        }
        lobby.StopListening?.Invoke();
        World.Globals.HumanPlayers = World.Globals.HumanPlayers.With(Local, false);
        awaited = lobby.Count - 1;
        transfer = Transfer.Acks;
        TransferMessage = "Waiting for host transfer acknowledgements…";
        if (!inbox.Header(255, 14))
        { FailTransfer("Host transfer failed while requesting acknowledgements."); }
    }

    private void AcceptTransfer()
    {
        transfer = Transfer.Quit;
        TransferMessage = "Waiting for the new host…";
        lobby.Handoff = World.Multiplayer.Handoff = true;
        inbox.ResetCount(15);
        inbox.ResetCount(22);
        inbox.ResetCount(4);
        Parley.Poll();
        if (!inbox.Header(0, 16))
        { FailTransfer("Host transfer failed while acknowledging the request."); }
    }

    private void FailTransfer(string message = "Host transfer failed.")
    {
        ConnectionFailure = TransferMessage = message;
        transfer = Transfer.None;
        World.PlayerPhaseActive = false;
        RequestStop();
        runtime.Publish();
    }

    private void FinishTransfer()
    {
        transfer = Transfer.None;
        savedRoster = null;
        lobby.Handoff = World.Multiplayer.Handoff = false;
        World.Multiplayer.PlayerCount = lobby.Count;
        Array.Clear(lost);
        lostTotal = 0;
        locks.Reset();
        inbox.ResetCount(15);
        inbox.ResetCount(22);
        inbox.ResetCount(4);
        watching = null;
        TransferMessage = Host ? "You are now hosting." : $"New host · {lobby.Players[0].Name}";
        if (Host)
        {
            if (lobby.Awaited > 0)
            {
                TransferMessage += lobby.Awaited == 1 ? " 1 player did not reconnect." :
                    $" {lobby.Awaited} players did not reconnect.";
            }
            // An old-host reply can be in results while the player command
            // is suspended. Let that command consume it before switching to
            // local execution, or it can allocate the same city twice.
            if (requested == 0)
            { World.RemoteEntities = null; }
            UnitTurnReset.RebuildPresence(World);
            image.Capture(runtime, events);
            Sections.AllocateMirror(image.Mirror, image.Data, true);
            if (!simultaneous && stage == Stage.Human && actor == Local && human != null)
            {
                // The original can transfer while we still own movement.
                // Finish that same segment before scanning the next seat
                // (N01 §12). Starting a new round with the old input pinned
                // carries its End Turn into the following local phase.
                next = actor + 1;
            }
            else
            {
                takeover = !simultaneous;
                SelectHostResume();
                stage = Stage.Round;
            }
        }
        else
        {
            stage = simultaneous ? Stage.ProductionBegin : Stage.Wait;
        }
        runtime.Publish();
    }

    // N01 §12. Retain the application waits across native callbacks. Never block the dispatcher.
    private void TransferStep()
    {
        bool expired = unchecked(GameTicks - transferStart) > lobby.TimeoutSeconds * 60;
        uint now = milliseconds();
        switch (transfer)
        {
            case Transfer.Acks:
                DropFlagged();
                if (awaited != 0 && World.Globals.HumanPlayers.Count != 0 && lobby.Count > 1)
                {
                    // N01 has no deadline here. A closed provider with no queued
                    // input can no longer supply an acknowledgment.
                    if (inbox.DisconnectedAndDrained)
                    { FailTransfer("All guests disconnected before acknowledging host transfer."); }
                    return;
                }
                // N01 §12. The last human can leave while ServerQuitRequest
                // is outstanding. No successor or resume state is published.
                if (World.Globals.HumanPlayers.Count == 0)
                {
                    FailTransfer("No human players remain. Host transfer cancelled.");
                    return;
                }
                if (!inbox.Header(255, 15))
                {
                    FailTransfer("Host transfer failed while confirming departure.");
                    return;
                }
                World.Multiplayer.Saved.ResumeCiv = (byte)((World.Multiplayer.NetworkTurnCiv + 1) % 8);
                if (!lobby.PromoteFirstRemote())
                {
                    FailTransfer();
                    return;
                }
                image.Capture(runtime, events);
                // N02 advances the mirror even on failure. Complete the scan
                // but do not authorize promotion after a missing state update.
                bool sent = true;
                image.Changes.Send(lobby.Count, true, false, 2, 0, () => 0,
                    bytes => sent &= inbox.Send(255, bytes), _ => { });
                if (!sent || !inbox.Header(255, 22) || !lobby.PublishList())
                {
                    FailTransfer("Host transfer failed while sending the new game state.");
                    return;
                }
                transferFlush = inbox.BeginFlush(now, 60000);
                transfer = Transfer.Drain;
                return;
            case Transfer.Drain:
                if (transferFlush!.Poll(now) is int pending)
                {
                    if (pending != 0)
                    {
                        FailTransfer("Host transfer failed while waiting for outgoing data.");
                        return;
                    }
                    TransferMessage = "Host transfer sent.";
                    transfer = Transfer.None;
                    RequestStop();
                    runtime.Publish();
                }
                return;
            case Transfer.Quit:
                if (inbox.Received(15) != 0)
                {
                    transferStart = GameTicks;
                    transfer = Transfer.Start;
                }
                else if (inbox.DisconnectedAndDrained)
                { FailTransfer("The host disconnected before confirming host transfer."); }
                return;
            case Transfer.Start:
                if (inbox.Received(22) == 0)
                {
                    if (expired)
                    {
                        FailTransfer();
                    }
                    return;
                }
                resume = World.Multiplayer.ResumeCiv = World.Multiplayer.Saved.ResumeCiv;
                transferStart = GameTicks;
                transfer = Transfer.List;
                goto case Transfer.List;
            case Transfer.List:
                if (inbox.Received(4) == 0)
                {
                    if (unchecked(GameTicks - transferStart) > lobby.TimeoutSeconds * 60)
                    {
                        FailTransfer();
                    }
                    return;
                }
                savedRoster = lobby.Snapshot();
                transferStart = GameTicks;
                if (savedRoster.Players[0].Address != lobby.LocalAddress)
                {
                    transfer = Transfer.Rejoin;
                    return;
                }
                if (!lobby.BecomeHost(now, savedRoster))
                {
                    FailTransfer();
                    return;
                }
                World.Multiplayer.NetworkHost = true;
                transfer = Transfer.Rebind;
                return;
            case Transfer.Rejoin:
                if (unchecked(GameTicks - transferStart) < 60)
                {
                    return;
                }
                if (!lobby.Rejoin(savedRoster!.Players[0].Address, now))
                {
                    FailTransfer();
                    return;
                }
                transfer = Transfer.Greeting;
                goto case Transfer.Greeting;
            case Transfer.Greeting:
                // The departing host may close during handoff, so ordinary loss
                // callbacks are suppressed. Here the socket belongs to the new
                // host. EOF removes the provider's ID timer along with the link.
                if (inbox.DisconnectedAndDrained)
                { FailTransfer("Lost connection to the new host during host transfer."); }
                else if (lobby.Connection >= 0)
                {
                    // The retained PlayerList count from the old host suffices
                    // under N01 §12. Do not require an extra list or query.
                    FinishTransfer();
                }
                return;
            case Transfer.Rebind:
                lobby.RefreshArrivals(savedRoster!);
                if (lobby.Awaited > 0 && !expired)
                {
                    return;
                }
                if (expired && lobby.Awaited > 0 && lobby.Awaited == savedRoster!.Count - 1)
                {
                    FailTransfer("No players reconnected. Host transfer failed.");
                    return;
                }
                if (!lobby.MatchAddresses(savedRoster!))
                {
                    FailTransfer();
                    return;
                }
                if (savedRoster!.Count == 1)
                {
                    FinishTransfer();
                    return;
                }
                // The addresses are now bound. Close registration until
                // the last roster has drained to the surviving guests.
                lobby.Handoff = true;
                if (!NetworkWorldImage.SendOptions(runtime, inbox, 255) || !lobby.PublishList())
                {
                    FailTransfer("Host transfer failed while publishing the new roster.");
                    return;
                }
                transferFlush = inbox.BeginFlush(now, 60000);
                transfer = Transfer.Publish;
                return;
            case Transfer.Publish:
                if (transferFlush!.Poll(now) is int remaining)
                {
                    if (remaining != 0)
                    { FailTransfer("Host transfer failed while waiting for the new roster to send."); }
                    // N05 counts only live queues. Closing a socket can empty
                    // its queue without delivering the roster.
                    else if (!lobby.RefreshArrivals(savedRoster!))
                    { FinishTransfer(); }
                    else if (lobby.Count <= 1)
                    { FailTransfer("Host transfer failed. All reconnecting players disconnected."); }
                    else
                    {
                        if (!lobby.PublishClaims() || !lobby.PublishList())
                        { FailTransfer("Host transfer failed while updating the new roster."); }
                        else
                        { transferFlush = inbox.BeginFlush(now, 60000); }
                    }
                }
                return;
        }
    }
}
