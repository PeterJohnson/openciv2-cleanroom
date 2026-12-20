using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

public sealed partial class SinglePlayerMovementPresentation
{
    public void Delivery(CaravanDeliveryNotice notice) => Tell(notice.Recipient,
        DeliveryText(Current, notice.Delivery.Cargo < 0, notice.CargoName, notice.HomeName, notice.DestinationName, notice.Delivery.Payment));
    internal static string DeliveryText(OperationContext context, bool food, string cargo, string home, string destination, int payment) =>
        food ? MovementText.Read(context, MovementTextKind.FoodDelivery, $"{cargo} delivery from {home} to {destination}. Food shipment.", new(Cargo: cargo, Home: home, City: destination)) : MovementText.Read(context, MovementTextKind.TradeDelivery, $"{cargo} delivery from {home} to {destination}. Payment: {payment} gold and {payment} research.", new(Cargo: cargo, Home: home, City: destination, Number: MovementText.Number(payment)));
    public void Reciprocal(CaravanReciprocalNotice notice) => Tell(notice.Recipient,
        ReciprocalText(Current, notice.Adjective, notice.CargoName, notice.HomeName, notice.DestinationName, notice.ReturnName));
    internal static string ReciprocalText(OperationContext context, string adjective, string cargo, string home, string destination, string returnName) =>
        MovementText.Read(context, MovementTextKind.Reciprocal, $"{adjective} trade from {home} delivered {cargo} to {destination}. Return cargo from {destination} to {home}: {returnName}.", new(Adjective: adjective, Home: home, Cargo: cargo, City: destination, Return: returnName));
    public void Donation(CaravanDonationNotice notice) => Tell(notice.Recipient,
        MovementText.Read(Current, MovementTextKind.Donation, $"{notice.CityName} received {notice.Shields} shields toward its wonder. {notice.Remaining} shields remain to be produced.", new(City: notice.CityName, Number: MovementText.Number(notice.Shields), Remaining: MovementText.Number(notice.Remaining))));
    public void Notice(HutNotice notice)
    {
        string text = notice.Kind switch
        {
            HutNoticeKind.Tribe => MovementText.Read(Current, MovementTextKind.HutTribe, "This village offers to join your civilization."),
            HutNoticeKind.Mercenaries => MovementText.Read(Current, MovementTextKind.HutMercenaries, "Mercenaries offer to join your civilization."),
            HutNoticeKind.Metals => MovementText.Read(Current, MovementTextKind.HutMetals, $"You found treasure worth {notice.Amount} gold.", new(Number: notice.Amount is { } amount ? MovementText.Number(amount) : null)),
            HutNoticeKind.Nothing => MovementText.Read(Current, MovementTextKind.HutNothing, "The village is deserted."),
            HutNoticeKind.Barbarians => MovementText.Read(Current, MovementTextKind.HutBarbarians, "You disturbed a hostile village."),
            HutNoticeKind.Scrolls => MovementText.Read(Current, MovementTextKind.HutScrolls, "Ancient scrolls describe " + RuleText.Display(Current.Process.Rules.Definitions.Advances[
                notice.Advance ?? throw new InvalidOperationException("Scrolls require their captured advance")].Identity.Name) + ".", new(Advance: RuleText.Display(Current.Process.Rules.Definitions.Advances[notice.Advance ?? throw new InvalidOperationException("Scrolls require their captured advance")].Identity.Name))),
            HutNoticeKind.Nomads => MovementText.Read(Current, MovementTextKind.HutNomads, "A band of nomads offers to join your civilization."),
            _ => throw new ArgumentOutOfRangeException(nameof(notice))
        };
        SiteNoticeLink.Publish(Current, notice.Actor, notice.Position, MovementText.Read(Current, MovementTextKind.Village, $"Village at ({notice.Position.X}, {notice.Position.Y}): {text}", new(X: MovementText.Number(notice.Position.X), Y: MovementText.Number(notice.Position.Y), Text: text)));
    }
}
