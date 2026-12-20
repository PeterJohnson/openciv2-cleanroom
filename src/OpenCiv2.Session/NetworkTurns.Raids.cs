using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Units;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    void INetworkMovement.DrawSquare(MapPoint point) =>
        inbox.Send(255, Messages.EncodeArguments(114, [point.X, point.Y, 0, 0, 0, 0], [], 0));

    void INetworkDecisions.Uprising(BarbarianUprisingNotice notice) =>
        SendText(notice.Owner, 2, notice.Unit.Slot.Value, 0,
            [SinglePlayerTurnPresentation.UprisingDescription(notice.Kind), notice.CityName]);

    void INetworkDecisions.RaiderLanding(BarbarianLandingNotice notice) =>
        SendText(notice.Observer, 78, notice.Actor.Slot.Value, 0, [notice.CityName]);

    private void ReceiveRaid(ArgumentMessage message)
    {
        bool uprising = message.Arguments[0] == 2;
        if (!ReadText(message, uprising ? 2 : 1, false, out var names, out _))
        { return; }
        // The unit may be unpublished or have moved by the time the popup opens.
        string text = uprising ? $"{names[0]} has occurred near {names[1]}." :
            $"Barbarians are landing near {names[0]}.";
        QueuePopup(() => new EventText(new(Local, new([text])), recipient));
    }
}
