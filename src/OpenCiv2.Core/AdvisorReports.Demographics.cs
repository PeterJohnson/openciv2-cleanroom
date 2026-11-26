using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Core;

public sealed partial class AdvisorReports
{
    private sealed class DemographicTotals
    {
        public int Citizens = 1;
        public int Happiness, Income, FoodSurplus, Productivity, Production, Pollution, Health, Sanitation, Land;
    }

    /// <summary>P07 §12 all-city preparation followed by ordered metric/ranking passes.
    /// No totals or undisclosed leader values escape through the returned model.</summary>
    private DemographicsReport Demographics(AdvisorHeading heading)
    {
        unchecked
        {
            var totals = Enumerable.Range(0, EntityLimits.Civilizations).Select(_ => new DemographicTotals()).ToArray();
            foreach (ref readonly var tile in world.Map.Tiles)
            { if (tile.Owner is byte owner && owner < totals.Length) { ++totals[owner].Land; } }
            foreach (var slot in Cities())
            {
                int owner = (sbyte)world.Entities.Cities.At(slot).Owner.Value;
                economy.Calculate(slot);
                if (owner < 0 || owner >= totals.Length)
                { throw new InvalidOperationException("Demographic city owner has no totals backing"); }
                ref var city = ref world.Entities.Cities.At(slot);
                var t = totals[owner];
                var work = world.Calculation;
                t.Citizens += city.Size;
                t.Happiness += city.Size + world.Mood.Happy - world.Mood.Unhappy;
                t.Income += 2 * work.Luxury + work.Tax;
                t.FoodSurplus += work.Food - 2 * city.Size;
                t.Productivity += work.Shields + work.Trade + work.Food;
                t.Production += work.Shields;
                if (work.PollutionDivisor < 2)
                { work.PollutionDivisor = 1; }
                int pollution = Divide(work.Shields, work.PollutionDivisor) - 20 + Divide(city.Size * work.PopulationFactor, 4);
                if (pollution > 0)
                { t.Pollution += pollution; }
                if (BuildingQueries.HasBuilding(world, slot, BuildingIds.Granary) || Wonder(owner, WonderIds.Pyramids))
                { t.Health += city.Size; }
                if (BuildingQueries.HasBuilding(world, slot, BuildingIds.Aqueduct))
                { t.Health += city.Size; }
                if (BuildingQueries.HasBuilding(world, slot, BuildingIds.SewerSystem))
                { t.Health += city.Size; }
                if (BuildingQueries.HasBuilding(world, slot, BuildingIds.Library))
                { t.Sanitation += city.Size; }
                if (BuildingQueries.HasBuilding(world, slot, BuildingIds.University))
                { t.Sanitation += city.Size; }
            }
            int actor = heading.Actor.Value;
            List<DemographicRow> rows = [];
            for (var metric = DemographicMetric.Approval; metric <= DemographicMetric.Productivity; ++metric)
            {
                var values = new int[EntityLimits.Civilizations];
                for (int c = 1; c < values.Length; ++c)
                { values[c] = Value(metric, c, totals[c]); }
                int own = values[actor];
                if (metric == DemographicMetric.FamilySize)
                { for (int c = 1; c < values.Length; ++c) { values[c] = Divide(values[c], 10); } }
                bool smaller = metric is DemographicMetric.Disease or DemographicMetric.Pollution;
                if (smaller)
                { values[actor] = -values[actor]; }
                int rank = 1, maximum = -9999, leader = actor;
                for (int c = 1; c < values.Length; ++c)
                {
                    if (!world.Globals.CivsAlive.Contains(c))
                    { continue; }
                    if (smaller && c != actor)
                    { values[c] = -values[c]; }
                    if (values[c] > values[actor])
                    { ++rank; }
                    if (values[c] > maximum)
                    { maximum = values[c]; leader = c; }
                }
                DemographicLeader? disclosed = null;
                if (leader != actor && DemographicIntelligence(actor, leader))
                { disclosed = new(new((byte)leader), CivilizationText.Plural(world, names, leader), maximum < 1 ? -maximum : maximum); }
                rows.Add(new(metric, own, rank, disclosed));
            }
            return new(heading, new(rows));
        }
    }
    private int Value(DemographicMetric metric, int owner, DemographicTotals t)
    {
        unchecked
        {
            int citizens = t.Citizens;
            switch (metric)
            {
                case DemographicMetric.Approval:
                    return Divide(50 * t.Happiness, citizens < 2 ? 1 : citizens);
                case DemographicMetric.Population:
                    return CivilizationFinances.Population(world, owner);
                case DemographicMetric.GrossNationalProduct:
                    return t.Income;
                case DemographicMetric.Manufacturing:
                    return t.Production;
                case DemographicMetric.Land:
                    return t.Land;
                case DemographicMetric.Literacy:
                    int literacy = Divide((2 * citizens + t.Sanitation) * 2, citizens);
                    foreach (int advance in new[] { AdvanceIds.Alphabet, AdvanceIds.Writing, AdvanceIds.Literacy, AdvanceIds.University })
                    { if (Knows(owner, advance)) { literacy *= 2; } }
                    return Arithmetic.ClampAB(literacy, 0, 100);
                case DemographicMetric.Disease:
                    int disease = Divide(50 * citizens, t.Health + citizens);
                    if (Knows(owner, AdvanceIds.Medicine))
                    { disease = Divide(disease, 2); }
                    if (Wonder(owner, WonderIds.CureForCancer))
                    { disease = Divide(disease, 2); }
                    t.Health = Divide(1800, disease + 20);
                    return disease;
                case DemographicMetric.Pollution:
                    t.Health -= Divide(10 * t.Pollution, citizens);
                    return t.Pollution;
                case DemographicMetric.LifeExpectancy:
                    return Arithmetic.ClampAB(t.Health, 20, 99);
                case DemographicMetric.FamilySize:
                    return Divide(40 * t.FoodSurplus, citizens) + 20;
                case DemographicMetric.MilitaryService:
                    return Divide(10 * world.Civilizations[owner].MilitaryCount, citizens);
                case DemographicMetric.AnnualIncome:
                    int advances = world.Civilizations[owner].NumAdvances;
                    return t.Income < Divide(30000, advances + 1)
                        ? Divide(advances * t.Income, citizens) : Divide(t.Income, citizens) * advances;
                case DemographicMetric.Productivity:
                    return Divide(10 * t.Productivity, citizens);
                default:
                    throw new ArgumentOutOfRangeException(nameof(metric));
            }
        }
    }
    private bool Knows(int owner, int advance) => CivilizationKnowledge.KnowsAdvance(world.Civilizations, owner, advance);
    private static int Divide(int numerator, int denominator) => Arithmetic.Divide32(numerator, denominator);
    private bool DemographicIntelligence(int actor, int leader) => world.Civilizations[world.Multiplayer.LocalHuman].Treaties[leader].Embassy
        || Wonder(world.Multiplayer.LocalHuman, WonderIds.UnitedNations) || Wonder(world.Multiplayer.LocalHuman, WonderIds.MarcoPolo)
        || unrestricted?.Invoke() == true || Wonder(actor, WonderIds.MarcoPolo) || Wonder(actor, WonderIds.UnitedNations);
}
