using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    internal void PublishAdvisorReport(AdvisorReport report)
    {
        state.RequireActive();
        if (!state.Advancing)
        { throw new InvalidOperationException("Advisor preparation requires the command lane"); }
        var actor = report.Heading.Actor;
        if (report is CityStatusReport status)
        {
            // P07 reads cached output. Pair it with the corresponding C05 upkeep
            // flags without recalculating the economy or changing the active city.
            Dictionary<CitySlot, int> support = [];
            foreach (ref readonly var unit in state.World.Entities.Units.Scanned)
            {
                if (unit.Token.Occupied && unit.Owner == actor && unit.Home is { } home && unit.Flags.CostsShield)
                { support[home] = support.GetValueOrDefault(home) + 1; }
            }
            foreach (var city in status.Cities)
            { ProductionDisplay.AttachTurns(city, support.GetValueOrDefault(city.City.Slot)); }
        }
        state.AdvisorReports[(actor, report.Kind)] = new(new(state.Identity, state.Session, state.Revision, actor), report);
    }
    private sealed partial class PlayerClient
    {
        public PreparedAdvisorReport? ObserveAdvisor(AdvisorKind kind)
        {
            var (current, grant) = Checked();
            return current.AdvisorReports.GetValueOrDefault((grant.Identity.Observer, kind));
        }
    }
}
