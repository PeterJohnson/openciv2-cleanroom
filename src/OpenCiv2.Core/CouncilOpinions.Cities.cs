using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

public sealed partial class CouncilOpinions
{
    private int Economic(int actor, CouncilEra era)
    {
        var (advance, selected, divisor) = era switch
        {
            CouncilEra.Early => (AdvanceIds.Currency, BuildingIds.Marketplace, 2),
            CouncilEra.Middle => (AdvanceIds.Banking, BuildingIds.Bank, 3),
            _ => (AdvanceIds.Economics, BuildingIds.StockExchange, 4)
        };
        var maintenance = new BuildingMaintenance(world, rules, _ => throw new InvalidOperationException("Council advice cannot pay maintenance"));
        int taxes = 0, upkeep = 0, cities = 0, buildings = 0, capacity = TradeCapacity(actor);
        var counts = new int[39];
        var customCities = maintenance.HasCustomQuote ? new List<CitySlot>[counts.Length] : null;
        foreach (var slot in Cities(actor))
        {
            ++cities;
            capacity = unchecked(capacity + (sbyte)world.Entities.Cities.At(slot).RouteCount);
            economy.Distribute(slot, world.Entities.Cities.At(slot).Trade, 1, 0);
            for (int building = 0; building < counts.Length; ++building)
            {
                if (!Has(slot, building))
                {
                    continue;
                }

                ++counts[building];
                if (customCities is not null)
                {
                    (customCities[building] ??= []).Add(slot);
                }
            }
            if (Has(slot, selected))
            {
                ++buildings;
            }

            ref readonly var city = ref world.Entities.Cities.At(slot);
            if (!city.Flags.Disorder)
            {
                taxes = unchecked(taxes + city.Tax);
            }
        }
        for (int building = 0; building < counts.Length; ++building)
        {
            if (counts[building] == 0)
            {
                continue;
            }

            if (customCities is not null)
            {
                // A selected city-aware replacement retains its actual city context.
                foreach (var city in customCities[building])
                {
                    upkeep = unchecked(upkeep + maintenance.Quote(city, building));
                }
            }
            else
            {
                upkeep = unchecked(upkeep + counts[building] * maintenance.Quote(actor, building));
            }
        }
        if (taxes < upkeep && world.Civilizations[actor].Gold < 100)
        {
            return 1;
        }

        if (!Knows(actor, advance))
        {
            return 2;
        }

        if (buildings < cities / divisor)
        {
            return 3;
        }

        if (!Knows(actor, AdvanceIds.Trade))
        {
            return 4;
        }

        if (capacity < cities / 4)
        {
            return 5;
        }

        return unchecked(taxes - upkeep) < 6 ? 6 : 7;
    }
    private int Domestic(int actor)
    {
        bool refresh = world.Globals.TransientFlags.AttitudeDirty;
        world.Globals.TransientFlags.AttitudeDirty = false;
        int unhappy = 0, disorder = 0, balanced = 0, celebrating = 0;
        foreach (var slot in Cities(actor))
        {
            if (refresh && (int)world.Civilizations[actor].Government > 4)
            {
                economy.Calculate(slot);
            }

            ref readonly var city = ref world.Entities.Cities.At(slot);
            if (unchecked((sbyte)city.Happy) < unchecked((sbyte)city.Unhappy))
            {
                ++unhappy;
                if (city.Flags.Disorder)
                {
                    ++disorder;
                }
            }
            else if (city.Happy == city.Unhappy)
            {
                ++balanced;
            }

            if (city.Flags.Celebrating)
            {
                ++celebrating;
            }
        }
        ref readonly var civ = ref world.Civilizations[actor];
        bool spendLuxury = true;
        if ((int)civ.Government >= 5)
        {
            spendLuxury = civ.ScienceRate + civ.TaxRate < 9;
        }
        else if (unhappy == 0 && balanced != 0 && celebrating == 0 && civ.ScienceRate + civ.TaxRate == 10)
        {
            spendLuxury = false;
        }

        if (unhappy == 0)
        {
            return !spendLuxury ? 4 : celebrating != 0 ? 6 : 5;
        }

        if (!spendLuxury)
        {
            return 2;
        }

        return disorder != 0 && civ.Government == Government.Democracy ? 1 : 3;
    }
}
