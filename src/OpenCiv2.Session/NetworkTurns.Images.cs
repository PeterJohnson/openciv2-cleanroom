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
