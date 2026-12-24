using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    // Simultaneous players can still be editing their own records. Publish at
    // the next N03 human completion barrier after every movement diff arrives.
    public bool ResynchronizationPending { get; private set; }
    public string? ResynchronizationFailure { get; private set; }
    public bool CanResynchronize => Host && !ResynchronizationPending && CanSave &&
        lobby.Players.Any(p => p.Active == 1 && p.Connection != 0 && p.Civilization > 0);

    public bool Resynchronize()
    {
        if (!CanResynchronize)
        {
            return false;
        }
        ResynchronizationFailure = null;
        if (!simultaneous)
        { return SendWorld(); }
        ResynchronizationPending = true;
        return true;
    }

    private bool SendWorld()
    {
        NetworkEvents.Capture(World.Events, events);
        image.Capture(runtime, events);
        return PublishImage();
    }

    // A running join receives its first full image in AdvanceJoin, after
    // the roster and options. Keep other publications off the connection
    // until its map exists. Guests retain normal routing through the host.
    private bool PublishImage(bool poolOnly = false)
    {
        bool Send(ushort destination)
        {
            bool sent = poolOnly ? image.SendEventPool(inbox, events, destination) : image.SendFull(inbox, destination);
            return sent && (!World.Events.Loaded || SendEvents(destination));
        }
        if (!Host || !HasChooser)
        { return Send(255); }
        foreach (var player in lobby.Players)
        {
            if (player.Active != 1 || player.Civilization <= 0 || player.Connection == 0)
            { continue; }
            if (!Send(checked((ushort)player.Connection)))
            { return false; }
        }
        return true;
    }

    // Local commands can synchronize between the host image and relink.
    // Retain the exact incoming pool until kind 37 consumes it.
    private byte[]? incomingEvents;
    private bool standalonePool;

    private void ReceiveImage(Message message)
    {
        var result = image.ReceiveShared(Messages.DecodeArguments(Messages.Encode(message)),
            (uint)inbox.Received(7), runtime, out bool single);
        if (result.Stop != ImageApplyStop.Complete)
        {
            RequestStop();
            return;
        }
        standalonePool = single && incomingEvents == null;
        incomingEvents = image.Data[23].Backing.AsSpan(0, events.Length).ToArray();
        incomingEvents.CopyTo(events, 0);
    }
}
