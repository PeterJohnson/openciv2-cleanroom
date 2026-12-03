using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum CouncilAdvisor { Military, Science, Economic, Foreign, Domestic }
public enum CouncilEra { Early, Middle, Late }

/// <summary>P09 chapter identities, not numerical ratings. Native content names these
/// same results; preparation retains the real C03/C08 effects in category order.</summary>
public sealed record CouncilAdvice(int Civilization, CouncilEra Era, int Military, int Science, int Economic, int Foreign, int Domestic)
{
    public int this[CouncilAdvisor advisor] => advisor switch
    {
        CouncilAdvisor.Military => Military,
        CouncilAdvisor.Science => Science,
        CouncilAdvisor.Economic => Economic,
        CouncilAdvisor.Foreign => Foreign,
        CouncilAdvisor.Domestic => Domestic,
        _ => throw new ArgumentOutOfRangeException(nameof(advisor))
    };
}

/// <summary>P09 §2 opinion predicates for authored council content. Call explicitly
/// at an admitted preparation/selection boundary, never from painting.</summary>
public sealed partial class CouncilOpinions(GameState world, RuleTables rules, CityEconomy economy)
{
    public CouncilEra Era(int actor)
    {
        RequireActor(actor);
        return Knows(actor, AdvanceIds.Automobile) && Knows(actor, AdvanceIds.Electronics) ? CouncilEra.Late
            : Knows(actor, AdvanceIds.Philosophy) && Knows(actor, AdvanceIds.Invention) ? CouncilEra.Middle : CouncilEra.Early;
    }
    public CouncilAdvice Prepare(int actor)
    {
        var era = Era(actor);
        int military = Evaluate(actor, CouncilAdvisor.Military, era);
        int science = Evaluate(actor, CouncilAdvisor.Science, era);
        int economic = Evaluate(actor, CouncilAdvisor.Economic, era);
        int foreign = Evaluate(actor, CouncilAdvisor.Foreign, era);
        int domestic = Evaluate(actor, CouncilAdvisor.Domestic, era);
        return new(actor, era, military, science, economic, foreign, domestic);
    }
    public int Evaluate(int actor, CouncilAdvisor advisor, CouncilEra era)
    {
        RequireActor(actor);
        if (!Enum.IsDefined(era))
        {
            throw new ArgumentOutOfRangeException(nameof(era));
        }

        return advisor switch
        {
            CouncilAdvisor.Military => Military(actor),
            CouncilAdvisor.Science => Science(actor, era),
            CouncilAdvisor.Economic => Economic(actor, era),
            CouncilAdvisor.Foreign => Foreign(actor, era),
            CouncilAdvisor.Domestic => Domestic(actor),
            _ => throw new ArgumentOutOfRangeException(nameof(advisor))
        };
    }
    private void RequireActor(int actor)
    {
        MapKnowledge.RequireLocal(world);
        if (actor is < 0 or >= EntityLimits.Civilizations)
        {
            throw new ArgumentOutOfRangeException(nameof(actor));
        }
    }
    private bool Knows(int actor, int advance) => CivilizationKnowledge.KnowsAdvance(world.Civilizations, actor, advance);
    private bool Has(CitySlot city, int building) => BuildingQueries.HasBuilding(world, city, building);
    private bool Wonder(int actor, int wonder) => BuildingQueries.HasWonder(world, rules, actor, wonder);
    private IEnumerable<CitySlot> Cities(int actor)
    {
        for (int i = 0; i < world.Entities.Cities.End; ++i)
        {
            var slot = new CitySlot((ushort)i);
            if (world.Entities.Cities.Live(slot) && world.Entities.Cities.At(slot).Owner.Value == actor)
            {
                yield return slot;
            }
        }
    }
    private int Military(int actor)
    {
        int cities = 0, barracks = 0, units = 0;
        CitySlot? capital = null;
        foreach (var city in Cities(actor))
        {
            if (Has(city, BuildingIds.Barracks))
            {
                ++barracks;
            }

            if (Has(city, BuildingIds.Palace))
            {
                capital = city;
            }

            ++cities;
        }
        cities = Math.Max(1, cities);
        foreach (ref readonly var unit in world.Entities.Units.Scanned)
        {
            if (unit.Token.Occupied && unit.Owner.Value == actor)
            {
                ++units;
            }
        }

        if ((cities - 1 + units) / cities < 2 + ((int)world.Civilizations[actor].Government < 5 ? 1 : 0))
        {
            return 1;
        }

        var land = new int[EntityLimits.Civilizations];
        var naval = new int[EntityLimits.Civilizations];
        for (int c = 1; c < EntityLimits.Civilizations; ++c)
        {
            if (Knows(c, AdvanceIds.Seafaring))
            {
                ++naval[c];
            }

            if (Knows(c, AdvanceIds.NuclearPower))
            {
                ++naval[c];
            }

            foreach (var unit in rules.Units)
            {
                if (!Knows(c, (int)unit.Prerequisite))
                {
                    continue;
                }

                if (unit.Domain == RuleDomain.Sea)
                {
                    ++naval[c];
                }
                else if (unit.Role is RuleRole.Attack or RuleRole.Defend)
                {
                    ++land[c];
                }
            }
        }
        int strongerLand = 0, strongerNaval = 0, wars = 0;
        for (int other = 1; other < EntityLimits.Civilizations; ++other)
        {
            if (other == actor)
            {
                continue;
            }

            if (world.Civilizations[actor].Treaties[other].War)
            {
                ++wars;
            }

            if (land[other] > land[actor])
            {
                ++strongerLand;
            }

            if (naval[other] > naval[actor])
            {
                ++strongerNaval;
            }
        }
        if (strongerLand > (world.Globals.CivsAlive.Count - 1) / 2)
        {
            return 2;
        }

        if (strongerNaval > (world.Globals.CivsAlive.Count - 1) / 2)
        {
            return 3;
        }

        if (Knows(actor, AdvanceIds.Masonry) && capital is { } palace && !Has(palace, BuildingIds.CityWalls)
            && !Wonder(actor, WonderIds.GreatWall))
        {
            return 5;
        }

        if (barracks == 0)
        {
            return 4;
        }

        if (wars == 0 && world.Globals.PowerRank[actor] >= 5)
        {
            return 7;
        }

        return 6;
    }
    private int Science(int actor, CouncilEra era)
    {
        int peers = 0;
        for (int other = 1; other < EntityLimits.Civilizations; ++other)
        {
            if (other != actor && world.Civilizations[other].NumAdvances >= world.Civilizations[actor].NumAdvances)
            {
                ++peers;
            }
        }

        if (peers == 0)
        {
            return 7;
        }

        int government = (int)world.Civilizations[actor].Government;
        if (government >= 5 ? world.Civilizations[actor].ScienceRate < 4 : government != 4 && world.Civilizations[actor].ScienceRate < 6)
        {
            return 2;
        }

        int building = era switch { CouncilEra.Early => BuildingIds.Library, CouncilEra.Middle => BuildingIds.University, _ => BuildingIds.ResearchLab };
        int cities = 0, buildings = 0, capacity = TradeCapacity(actor);
        foreach (var city in Cities(actor))
        {
            ++cities;
            if (Has(city, building))
            {
                ++buildings;
            }

            capacity = unchecked(capacity + (sbyte)world.Entities.Cities.At(city).RouteCount);
        }
        if (Knows(actor, (int)rules.Improvements[building].Prerequisite) && cities / 2 > buildings)
        {
            return 3;
        }

        if (Knows(actor, AdvanceIds.Trade) && cities / 4 > capacity)
        {
            return 4;
        }

        return peers < world.Globals.CivsAlive.Count / 2 ? 5 : 1;
    }
    private int TradeCapacity(int actor) => world.Civilizations[actor].UnitsActive[48] + world.Civilizations[actor].UnitsActive[49];
    private int Foreign(int actor, CouncilEra era)
    {
        int contacts = 0, alliances = 0, wars = 0, intelligence = 0;
        for (int other = 1; other < EntityLimits.Civilizations; ++other)
        {
            if (other == actor)
            {
                continue;
            }

            if (world.Civilizations[actor].Treaties[other].Contact)
            {
                ++contacts;
            }

            if (world.Civilizations[actor].Treaties[other].Alliance)
            {
                ++alliances;
            }

            if (world.Civilizations[actor].Treaties[other].War)
            {
                ++wars;
            }

            if (world.Civilizations[world.Multiplayer.LocalHuman].Treaties[other].Embassy
                || Wonder(world.Multiplayer.LocalHuman, WonderIds.UnitedNations)
                || Wonder(world.Multiplayer.LocalHuman, WonderIds.MarcoPolo))
            {
                ++intelligence;
            }
        }
        ref readonly var civ = ref world.Civilizations[actor];
        if (contacts == 0)
        {
            return 1;
        }

        if (!Knows(actor, era == CouncilEra.Late ? 27 : AdvanceIds.Writing))
        {
            return 3;
        }

        if (contacts >= 2 && civ.Reputation <= 1 && alliances == 0 && !civ.Flags.HasAllied && world.Globals.PowerRank[actor] <= 6)
        {
            return 2;
        }

        if (civ.Reputation >= 3 || wars == contacts && civ.Reputation > 1)
        {
            return 4;
        }

        if (!civ.Flags.TradedTechnology)
        {
            return 6;
        }

        if (intelligence == 0 || wars == contacts && intelligence < contacts)
        {
            return 5;
        }

        return wars == contacts ? 6 : 7;
    }
}
