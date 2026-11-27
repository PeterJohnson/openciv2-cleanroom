using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core.City;

public sealed record ImprovementLostNotice(CitySlot City, int Owner, int Building, string Name, int Credit);

/// <summary>C08 maintenance quote and city payment/forced-loss pass. Uses retained shield rows;
/// forced losses do not invoke manual-sale policy, recalculate the city or repair capital hints.</summary>
public sealed class BuildingMaintenance(GameState world, RuleTables rules, Action<ImprovementLostNotice> inHock)
{
    public int Quote(int owner, int building)
    {
        int cost = rules.Improvements[building].Upkeep;
        if (building == BuildingIds.Barracks)
        {
            if (unchecked((byte)world.Globals.Difficulty) < (byte)Difficulty.Prince && cost != 0)
            {
                --cost;
            }

            cost = unchecked(cost + RuleBehaviorEvaluation.Modifier(RuleModifierSite.BarracksGunpowderUpkeep, new(world, rules, owner)));
            cost = unchecked(cost + RuleBehaviorEvaluation.Modifier(RuleModifierSite.BarracksMobileWarfareUpkeep, new(world, rules, owner)));
        }
        if (cost == 1 && BuildingQueries.HasWonder(world, rules, owner, WonderIds.AdamSmith))
        {
            cost = 0;
        }

        if (cost != 0 && world.Civilizations[owner].Government == Government.Fundamentalism
            && building is BuildingIds.Temple or BuildingIds.Colosseum or BuildingIds.Cathedral)
        {
            cost = 0;
        }

        return cost;
    }

    public IReadOnlyList<Exception> Run(CitySlot slot)
    {
        MapKnowledge.RequireLocal(world);
        List<Exception> failures = [];
        int owner = unchecked((sbyte)world.Entities.Cities.At(slot).Owner.Value);
        if (world.Civilizations[owner].Government == Government.Anarchy)
        {
            return failures.AsReadOnly();
        }

        for (int building = BuildingIds.Palace; building <= BuildingIds.Capitalization; ++building)
        {
            if (!BuildingQueries.HasBuilding(world, slot, building))
            {
                continue;
            }

            world.Civilizations[owner].Gold = unchecked(world.Civilizations[owner].Gold - Quote(owner, building));
            if (world.Civilizations[owner].Gold >= 0)
            {
                continue;
            }

            world.Civilizations[owner].Gold = 0;
            BuildingQueries.SetBuilding(world, slot, building, false);
            if (!world.Multiplayer.Saved.AutoplayActive)
            {
                try
                {
                    inHock(new(slot, owner, building, rules.Improvements[building].Identity.Name,
                        unchecked(rules.Improvements[building].CostRows * world.Calculation.ShieldRows)));
                }
                catch (Exception error) { failures.Add(error); }
            }

            world.Civilizations[owner].Gold = unchecked(world.Civilizations[owner].Gold
                + rules.Improvements[building].CostRows * world.Calculation.ShieldRows);
        }
        return failures.AsReadOnly();
    }
}
