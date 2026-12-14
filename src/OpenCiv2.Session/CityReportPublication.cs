using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    internal void PublishCityReport(CityManagementReport report)
    {
        state.RequireActive();
        if (!state.Advancing)
        { throw new InvalidOperationException("City preparation requires the command lane"); }
        // Copy C04 history and C05 support flags while they still belong to this city. No client
        // reads the mutable calculation workspace, selects a city or asks the economy to run again.
        var world = state.World;
        var rules = state.Process.Rules.Definitions;
        var work = world.Calculation;
        int owner = report.Owner.Value;
        bool Facility(int id) => BuildingQueries.HasBuilding(world, report.City.Slot, id);
        bool buildings = Facility(BuildingIds.Temple) || Facility(BuildingIds.Colosseum) || Facility(BuildingIds.Cathedral)
            || BuildingQueries.HasWonder(world, rules, owner, WonderIds.Michelangelo)
            || world.Civilizations[owner].Government == Government.Democracy && (Facility(BuildingIds.Courthouse) || Facility(BuildingIds.Palace));
        int Balance(int index) => work.HistoryHappy[index] - work.HistoryUnhappy[index];
        int previous = 0;
        var stages = new CityMoodStage[5];
        for (int index = 0; index < stages.Length; index++)
        {
            bool show = index switch
            {
                0 => true,
                2 => buildings,
                4 => Balance(3) != Balance(4),
                _ => Balance(previous) != Balance(index)
            };
            if (show && index is 1 or 2)
            {
                previous = index;
            }

            stages[index] = new(index, work.HistoryHappy[index], work.HistoryUnhappy[index], work.HistoryExcess[index], show);
        }
        var support = new List<CityUnitSupport>();
        var government = world.Civilizations[owner].Government;
        int penalty = BuildingQueries.HasWonder(world, rules, owner, WonderIds.WomensSuffrage)
            || Facility(BuildingIds.PoliceStation) ? 0 : 1;
        if (government == Government.Democracy)
        {
            penalty++;
        }

        int away = 0;
        foreach (var unit in report.SupportedUnits)
        {
            if (unit.Owned is null)
            {
                continue;
            }

            ref var record = ref world.Entities.Units.At(unit.Target.Slot);
            int unhappy = 0;
            if (record.Flags.Aggressive && government is Government.Republic or Government.Democracy)
            {
                if (government == Government.Democracy || away > 0)
                {
                    unhappy = penalty;
                }

                away++;
            }
            support.Add(new(unit.Target, record.Flags.CostsShield ? 1 : 0,
                rules.Units[unit.Type.Value].Role == RuleRole.Settle ? work.SettlerFood : 0, unhappy));
        }
        var prepared = new PreparedCityReport(new(state.Identity, state.Session, state.Revision, report.Owner), report);
        // P06 uses different era tests for portraits and the illustrated city.
        bool Knows(int id) => CivilizationKnowledge.KnowsAdvance(world.Civilizations, owner, id);
        bool modern = Knows(AdvanceIds.Electronics) && Knows(AdvanceIds.Automobile);
        bool middle = Knows(AdvanceIds.Invention) && Knows(AdvanceIds.Philosophy);
        bool river = report.Tiles.Any(t => (t.Index < 8 || t.Index == 20)
            && t.Food is not null && world.Map.Geometry.InBounds(t.Position) && world.Map.TileAt(t.Position).River);
        state.CityDetails.Add(prepared, new(new(stages), new(support))
        {
            UnrestrictedSales = PlayerProduction.UnrestrictedSales(world),
            CitizenStyle = modern ? 3 : Knows(AdvanceIds.Industrialization) ? 2 : middle ? 1 : 0,
            PanoramaVariant = Facility(BuildingIds.Superhighways) ? 3 : modern ? 2 : middle ? 1 : 0,
            Site = world.Entities.Cities.At(report.City.Slot).Flags.Coastal ? CitySite.Coast : river ? CitySite.River : CitySite.Inland
        });
        state.CityReports[report.City] = prepared;
    }

    private sealed partial class PlayerClient
    {
        public CityDisplayDetails? ObserveCityDetails(CityTarget city)
        {
            var report = ObserveCity(city);
            return report is not null && Checked().Item1.CityDetails.TryGetValue(report, out var details) ? details : null;
        }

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
