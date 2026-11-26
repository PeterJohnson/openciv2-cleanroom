using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    internal void PublishCityReport(CityManagementReport report)
    {
        state.RequireActive();
        if (!state.Advancing)
        { throw new InvalidOperationException("City preparation requires the command lane"); }
        state.CityReports[report.City] = new(new(state.Identity, state.Session, state.Revision, report.Owner), report);
    }

    private sealed partial class PlayerClient
    {
        public PreparedCityReport? ObserveCity(CityTarget city)
        {
            var (current, grant) = Checked();
            var cities = current.World.Entities.Cities;
            return cities.Live(city.Slot) && cities.At(city.Slot).Token == city.Token
                && cities.At(city.Slot).Owner == grant.Identity.Observer
                && current.CityReports.TryGetValue(city, out var report)
                && report.City.Owner == grant.Identity.Observer ? report : null;
        }
    }
}
