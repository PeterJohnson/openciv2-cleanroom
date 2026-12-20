using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    void INetworkDecisions.Delivery(CaravanDeliveryNotice notice) =>
        SendText(notice.Recipient, notice.Delivery.Cargo < 0 ? 16 : 15, notice.Unit.Slot.Value, notice.Delivery.Freight ? 1 : 0,
            [notice.CargoName, notice.HomeName, notice.DestinationName], notice.Delivery.Payment);

    void INetworkDecisions.Reciprocal(CaravanReciprocalNotice notice) =>
        SendText(notice.Recipient, 17, notice.Type.Value, 0,
            [notice.Adjective, notice.CargoName, notice.HomeName, notice.DestinationName, notice.ReturnName]);

    public event Action<bool>? TradeSound;

    void INetworkDecisions.TradeSound(CaravanSound sound)
    {
        if (sound is CaravanSound.Delivery or CaravanSound.Freight)
        { TradeSound?.Invoke(sound == CaravanSound.Freight); }
    }

    private void ReceiveDelivery(ArgumentMessage message)
    {
        // The unit may already have been deleted by the time the popup runs.
        int kind = message.Arguments[0];
        if (!ReadText(message, kind == 17 ? 5 : 3, kind != 17, out var names, out int payment))
        { return; }

        QueuePopup(() =>
        {
            if (kind != 17)
            { TradeSound?.Invoke(message.Arguments[4] != 0); }
            return new EventText(new(Local, new([kind == 17
            ? SinglePlayerMovementPresentation.ReciprocalText(Current(), names[0], names[1], names[2], names[3], names[4])
            : SinglePlayerMovementPresentation.DeliveryText(Current(), kind == 16, names[0], names[1], names[2], payment)])), recipient);
        });
    }
}
