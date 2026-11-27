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
    public bool HasCustomQuote => rules.Calculations?.Has(RuleCalculationSite.BuildingUpkeep) == true;
    public int Quote(CitySlot city, int building)
    {
        int owner = unchecked((sbyte)world.Entities.Cities.At(city).Owner.Value);
        return HasCustomQuote ? QuoteCustom(city, owner, building) : QuoteBuiltin(owner, building);
    }
    private int QuoteCustom(CitySlot city, int owner, int building) =>
        rules.Calculations!.Invoke(RuleCalculationSite.BuildingUpkeep, new(world, rules, owner, city),
            () => new([QuoteBuiltin(owner, building)]), building)[0];

    // Retained for owner-wide classic callers. A custom city formula must never silently lose its context.
    public int Quote(int owner, int building)
    {
        if (HasCustomQuote)
        {
            throw new InvalidOperationException("Custom upkeep requires a city quote");
        }

        return QuoteBuiltin(owner, building);
    }

    private int QuoteBuiltin(int owner, int building)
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

            // The pass owns a captured payer even if a preceding loss notice changes city ownership.
            int quote = HasCustomQuote ? QuoteCustom(slot, owner, building) : QuoteBuiltin(owner, building);
            world.Civilizations[owner].Gold = unchecked(world.Civilizations[owner].Gold - quote);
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
