using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    void INetworkDecisions.Landing(int viewer, int civilization) =>
        SendText(viewer, 6, 0, 0, [CivilizationText.Plural(World, runtime.Process.Rules, civilization)]);

    void INetworkDecisions.Launch(SpaceshipLaunchNotice notice) =>
        SendText(255, 11, notice.Civilization, 0, [notice.Plural], notice.ArrivalYear);

    void INetworkDecisions.ShipLost(SpaceshipLossNotice notice) =>
        SendText(255, notice.Returning ? 12 : 13, 0, 0, [notice.Adjective]);

    private void ReceiveShip(ArgumentMessage message)
    {
        int kind = message.Arguments[0], civilization = message.Arguments[3];
        if (!ReadText(message, 1, kind == 11, out var name, out int arrival))
        { return; }
        if (kind == 6)
        {
            QueuePopup(() => new EventText(new(Local, new(["Spaceship landing",
                $"The {name[0]} spaceship has arrived.", OutcomeText.Date(World, World.Globals.Year)])), recipient));
            return;
        }
        if (kind != 11)
        {
            QueuePopup(() => new EventText(new(Local,
                new([SinglePlayerLifecyclePresentation.ShipLossText(Current(), kind == 12, name[0])])), recipient));
            return;
        }
        if ((uint)civilization >= EntityLimits.Civilizations)
        { return; }
        QueuePopup(() =>
        {
            bool monthly = World.Globals.Status.Scenario && World.Scenario.YearIncrement < 0;
            string text = Current().CityNoticeText?.Invoke(CityNoticeTextKind.Launched,
                new(Plural: name[0], ArrivalYear: arrival, Monthly: monthly))
                ?? $"The {name[0]} have launched their spaceship. Expected arrival in {OutcomeText.Date(World, arrival)}.";
            return new LaunchPresentation(this, civilization, new EventText(new(Local, new([text])), recipient));
        });
    }

    // N02 popup 11 opens the automatic presentation after the message.
    // V07 Launch and all diplomatic consequences stay on the executing peer.
    private sealed class LaunchPresentation(NetworkTurns owner, int civilization, EventText text) : IContinuation
    {
        private bool announced;
        private ISpaceshipWindowOperation? ship;

        public OperationStep Resume(OperationContext context, OperationInput input)
        {
            if (!announced)
            {
                var result = text.Resume(context, input);
                if (!result.Status.Terminal())
                { return result; }
                announced = true;
                ship = owner.presentation.Civilization.ShipWindow(-civilization,
                    SpaceshipUpkeep.Capture(context.World, civilization));
                input = new();
            }
            return ship?.Resume(context, input) ?? new();
        }

        public void Dispose()
        {
            text.Dispose();
            ship?.Dispose();
        }
    }
}
