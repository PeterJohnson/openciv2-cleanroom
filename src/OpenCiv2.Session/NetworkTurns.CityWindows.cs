using OpenCiv2.Contracts;
using OpenCiv2.Core.Units;
using OpenCiv2.Network;

namespace OpenCiv2.Session;

public sealed partial class NetworkTurns
{
    // P07 selection IDs are independent of AdvisorKind ordinals. Both Defense
    // modes share one selection. The casualty timeline has its own window.
    private void RefreshReport(int selection)
    {
        int? open = presentation.DisplayedAdvisor() switch
        {
            AdvisorKind.CityStatus => 1,
            AdvisorKind.Military or AdvisorKind.MilitaryLosses => 2,
            AdvisorKind.Attitudes => 4,
            AdvisorKind.Trade => 5,
            AdvisorKind.Science => 6,
            AdvisorKind.Wonders => 7,
            AdvisorKind.TopCities => 8,
            AdvisorKind.Demographics => 9,
            AdvisorKind.Casualties => 12,
            _ => null
        };
        if (open == selection)
        { presentation.RefreshAdvisor(); }
    }

    // P06. Only invalidate the current window here. The desktop prepares
    // a new report on the player command lane once input can resume.
    private void RefreshCityWindow(Message? packet = null)
    {
        if (!presentation.CityWindowOpen() || presentation.Units.DisplayedCity is not { } selected ||
            !World.Entities.Cities.Live(selected))
        { return; }
        if (packet != null && packet.Header.Kind != 138)
        {
            var args = Messages.DecodeArguments(Messages.Encode(packet)).Arguments;
            if (packet.Header.Kind == 136)
            {
                if (args[0] != selected.Value)
                { return; }
            }
            else
            {
                var center = World.Entities.Cities.At(selected).Position;
                if (center.X != args[1] || center.Y != args[2])
                {
                    var units = World.Entities.Units;
                    if (args[0] < 0 || args[0] >= units.End)
                    { return; }
                    ref var unit = ref units.Scanned[args[0]];
                    if (!unit.Token.Occupied || unit.Position != center && unit.Home != selected)
                    { return; }
                }
            }
        }
        presentation.InvalidateCity(selected);
    }

    void INetworkMovement.SynchronizeDeletion(MapPoint position, CitySlot? home)
    {
        Synchronize();
        inbox.Send(255, Messages.EncodeArguments(135, [-1, position.X, position.Y, 0, 0, 0], [], 0));
        if (home is { Value: > 0 } city)
        { inbox.Send(255, Messages.EncodeArguments(136, [city.Value, 0, 0, 0, 0, 0], [], 0)); }
        // Request handlers already retain their own flush before the reply.
        if (!ExecutingCallback && !inbox.WaitingForFlush)
        { inbox.FlushThen(milliseconds, 5000); }
    }
}
