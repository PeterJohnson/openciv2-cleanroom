using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkParley
{
    private bool localUnits, localCities, remoteUnits, remoteCities;
    private readonly Queue<OfferKind> questions = new();
    public OfferKind? DisclosureQuestion => questions.TryPeek(out var kind) ? kind : null;
    public int DisclosureRevision { get; private set; }
    public bool InDialogue => Stage is Meeting.Compose or Meeting.AwaitOffer or Meeting.AwaitResponse or Meeting.Review;

    public bool Disclosed(OfferKind kind, bool receiving) => kind switch
    {
        OfferKind.Units => receiving ? remoteUnits : localUnits,
        OfferKind.Cities => receiving ? remoteCities : localCities,
        _ => false
    };

    public void Share(OfferKind kind, bool reveal)
    {
        if (!InDialogue || Connection(Other) is not { } destination)
        { return; }
        uint message;
        if (kind == OfferKind.Cities)
        {
            localCities = reveal;
            message = reveal ? 165u : 166u;
        }
        else if (kind == OfferKind.Units)
        {
            localUnits = reveal;
            message = reveal ? 167u : 168u;
        }
        else
        { return; }
        DisclosureRevision++;
        inbox.Send(destination, Messages.EncodeArguments(message, [Local, reveal ? 1 : 0, 0, 0, 0, 0], [], 0));
    }

    public void ShareAll(bool reveal)
    {
        Share(OfferKind.Cities, reveal);
        Share(OfferKind.Units, reveal);
    }

    public void Ask(OfferKind kind)
    {
        if (!InDialogue || kind is not (OfferKind.Units or OfferKind.Cities) ||
            Disclosed(kind, true) || Connection(Other) is not { } destination)
        { return; }
        inbox.Send(destination, Messages.EncodeArguments(106, [kind == OfferKind.Units ? 100 : 101, 0, 0, Local, 0, 0], [], 0));
    }

    internal void Disclosure(ushort sender, ArgumentMessage message)
    {
        if (!InDialogue || Connection(Other) != sender)
        { return; }
        var args = message.Arguments;
        if (message.Header.Kind == 106)
        {
            var kind = args[0] == 100 ? OfferKind.Units : OfferKind.Cities;
            if (args[3] != Other || questions.Contains(kind))
            { return; }
            questions.Enqueue(kind);
        }
        else
        {
            if (args[0] != Other)
            { return; }
            if (message.Header.Kind is 165 or 166)
            { remoteCities = unchecked((byte)args[1]) != 0; }
            else
            { remoteUnits = unchecked((byte)args[1]) != 0; }
        }
        DisclosureRevision++;
    }

    public void AnswerDisclosure(bool reveal)
    {
        if (!questions.TryDequeue(out var kind))
        { return; }
        if (reveal)
        { Share(kind, true); }
        DisclosureRevision++;
    }

    private void Conceal()
    {
        localUnits = localCities = remoteUnits = remoteCities = false;
        questions.Clear();
        DisclosureRevision++;
    }
}
