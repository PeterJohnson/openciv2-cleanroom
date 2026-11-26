using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core.City;

/// <summary>F04 §6 stage-5 government contributions and stage-7 weighted shield summary.
/// The city-turn owner supplies its captured civilization; both stages consume current full calculations.</summary>
public sealed class CityAnalysis(GameState world, RuleState rules)
{
    public void AddGovernmentScores(CitySlot city, int owner)
    {
        MapKnowledge.RequireLocal(world);
        var work = world.Calculation;
        var cosmic = rules.Definitions.Cosmic;
        int size = world.Entities.Cities.At(city).Size;
        void Add(Government government, int amount)
        {
            ref var score = ref world.Civilizations[owner].GovernmentScore[(int)government];
            score = unchecked((short)(score + amount));
        }
        bool Has(int building) => BuildingQueries.HasBuilding(world, city, building);
        bool Wonder(int wonder) => BuildingQueries.HasWonder(world, rules.Definitions, owner, wonder);
        unchecked
        {
            if (work.Shields < work.ShieldSupport)
            { Add(Government.Anarchy, 5 * (work.ShieldSupport - work.Shields)); }
            Add(Government.Anarchy, Arithmetic.ClampAB(work.SupportedUnits - cosmic.MonarchyFreeSupport, 0, size));
            for (int g = (int)Government.Despotism; g <= (int)Government.Democracy; ++g)
            {
                int allowance = (Government)g switch
                {
                    Government.Despotism => size,
                    Government.Monarchy => cosmic.MonarchyFreeSupport,
                    Government.Communism => cosmic.CommunismFreeSupport,
                    Government.Fundamentalism => cosmic.FundamentalismFreeSupport,
                    _ => 0
                };
                if (allowance < work.SupportedUnits)
                { Add((Government)g, -(work.SupportedUnits - allowance)); }
            }
            var leader = rules.Leaders[world.Civilizations[owner].Tribe];
            int protection = Wonder(WonderIds.WomensSuffrage) || Has(BuildingIds.PoliceStation) ? 1 : 0;
            int factor = 7 - leader.Civilize;
            if (Has(BuildingIds.Marketplace))
            { factor -= 2; }
            if (Has(BuildingIds.Bank))
            { --factor; }
            if (Has(BuildingIds.Temple) && (Has(BuildingIds.Cathedral) || Wonder(WonderIds.Michelangelo)))
            { --factor; }
            if (BuildingQueries.ActiveCity(world, rules.Definitions, WonderIds.Shakespeare) != city.Value)
            {
                int weighted = leader.Attack + work.AggressiveUnits + 1;
                Add(Government.Democracy, -Math.Clamp((2 - protection) * weighted, 0, 99) * factor);
                Add(Government.Republic, -Math.Clamp((weighted - 1) * (1 - protection), 0, 99) * factor);
            }
        }
    }

    public void PublishBestShields(int owner)
    {
        MapKnowledge.RequireLocal(world);
        int candidate = unchecked(2 * world.Calculation.Shields - world.Calculation.ShieldSupport);
        ref short best = ref world.Civilizations[owner].BestShieldSurplus;
        if (best <= candidate)
        { best = unchecked((short)candidate); }
    }
}
