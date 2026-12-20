using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    // Keep manual replacement at a host input boundary. A simultaneous player
    // may still be editing its own records and the classic packet has no merge ID.
    public bool CanResynchronize => Host && !Joining && !simultaneous && !Stopped && !Transferring &&
        stage == Stage.Human && !runtime.HasPendingCommands && lobby.Count > 1;

    public bool Resynchronize()
    {
        if (!CanResynchronize)
        {
            return false;
        }
        NetworkEvents.Capture(World.Events, events);
        image.Capture(runtime, events);
        if (!inbox.Send(255, image.Packet(ImageKind.Full)))
        { return false; }
        if (World.Events.Loaded)
        { SendEvents(255); }
        return true;
    }

    private void ReceiveImage(Message message)
    {
        var result = image.ReceiveShared(Messages.DecodeArguments(Messages.Encode(message)),
            (uint)inbox.Received(7), runtime);
        if (result.Stop != ImageApplyStop.Complete)
        {
            RequestStop();
            return;
        }
        image.Data[23].Backing.AsSpan(0, events.Length).CopyTo(events);
    }
}
