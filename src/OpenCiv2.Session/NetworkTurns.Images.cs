using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    // Simultaneous players can still be editing their own records. Publish at
    // the next N03 human completion barrier after every movement diff arrives.
    public bool ResynchronizationPending { get; private set; }
    public string? ResynchronizationFailure { get; private set; }
    public bool CanResynchronize => Host && !ResynchronizationPending && CanSave && lobby.Count > 1;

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
        if (!image.SendFull(inbox, 255))
        { return false; }
        if (World.Events.Loaded)
        { SendEvents(255); }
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
