using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

/// <summary>P06 explicit city preparation. C03 and C02 yield evaluation can mutate gameplay;
/// the returned report is immutable and its consumers never repeat these operations.</summary>
internal static class CityInformation
{
    public static CityManagementReport Prepare(GameState world, RuleTables rules, SinglePlayerGameplay gameplay, CitySlot slot,
        int? observer = null)
    {
        gameplay.Economy.Calculate(slot);
        gameplay.Production.SaveBuildState(slot);
        var city = world.Entities.Cities.At(slot);
        int viewer = observer ?? city.Owner.Value;
        var work = world.Calculation;
        var working = new CityWorking(world, rules, gameplay.Stacks);
        var resource = new CityResourceInfo(work.Food, working.FoodRequirement(slot),
            unchecked((city.Size + 1) * work.FoodRows), work.FoodIn, work.FoodOut,
            work.Shields, work.ShieldSupport, work.ShieldWaste, work.Trade, work.TradeCorruption,
            work.Luxury, work.Science, work.Tax, work.Pollution);
        var citizens = new CityCitizenInfo(city.Happy, city.Unhappy, work.ExcessUnhappy,
            new(Enumerable.Range(0, work.SpecialistCount).Select(i => (int)working.Specialist(slot, i))));
        int item = city.Production;
        string name = item >= 0 ? rules.Units[item].Identity.Name : rules.Improvements[-item].Identity.Name;
        int rows = item >= 0 ? unchecked((sbyte)rules.Units[item].CostRows) : rules.Improvements[-item].CostRows;
        var production = new CityProductionInfo(item, name, city.ShieldBox, unchecked(rows * work.ShieldRows),
            gameplay.Production.BuildTurns(item, city.ShieldBox), city.Flags.Autobuild,
            city.Flags.UnitsOnlyAutomation, city.Flags.ImprovementsOnlyAutomation);
        List<CityTileInfo> tiles = [];
        for (int i = 0; i <= 20; ++i)
        {
            var point = working.TilePosition(slot, i);
            bool known = world.Map.Geometry.InBounds(point) && world.Map.IsRevealedTo(point, city.Owner.Value);
            tiles.Add(new(i, point, city.WorkedTiles.Contains(i), i == 20 || work.Availability[i] == TileAvailability.None,
                known ? working.Yield(slot, i, CityYield.Food) : null,
                known ? working.Yield(slot, i, CityYield.Shields) : null,
                known ? working.Yield(slot, i, CityYield.Trade) : null));
        }
        List<CityFacilityInfo> facilities = [];
        var maintenance = new BuildingMaintenance(world, rules, _ => throw new InvalidOperationException("Information cannot pay maintenance"));
        for (int i = BuildingIds.First; i <= BuildingIds.Last; ++i)
        {
            if (BuildingQueries.HasBuilding(world, slot, i))
            { facilities.Add(new(i, rules.Improvements[i].Identity.Name, maintenance.Quote(city.Owner.Value, i), false)); }
        }
        for (int i = 0; i < RuleLimits.Wonders; ++i)
        {
            if (world.Globals.WonderCity[i] == slot.Value)
            { facilities.Add(new(39 + i, rules.Improvements[39 + i].Identity.Name, 0, BuildingQueries.Expired(world, rules, i))); }
        }
        List<CityUnitInfo> present = [];
        List<CitySupportedUnitInfo> supported = [];
        var units = world.Entities.Units.Scanned;
        for (ushort i = 0; i < units.Length; ++i)
        {
            var unit = units[i];
            if (!unit.Token.Occupied)
            { continue; }
            OwnUnit? own = unit.Owner.Value == viewer
                ? new(new(i), unit.Token, unit.Position, unit.Type, unit.MovesUsed, unit.Damage, unit.Orders, unit.Home) : null;
            // P06 support membership is the home link, including imported foreign-supported units.
            if (unit.Home == slot)
            { supported.Add(new(new(new(i), unit.Token), unit.Type, unit.Owner, unit.Position, rules.Units[unit.Type.Value].Identity.Name, own)); }
            if (unit.Position == city.Position && (unit.Owner == city.Owner || unit.Visibility.Contains(city.Owner.Value)
                && world.Map.IsRevealedTo(city.Position, city.Owner.Value)))
            { present.Add(new(own is null ? null : new(new(i), unit.Token), unit.Type, unit.Owner, rules.Units[unit.Type.Value].Identity.Name, own)); }
        }
        List<CityRouteInfo> routes = [];
        for (int i = 0; i < city.RouteCount; ++i)
        {
            var partner = city.RoutePartners[i] ?? throw new InvalidOperationException("A city route requires its partner");
            var other = world.Entities.Cities.At(partner);
            routes.Add(new(other.Owner.Value == viewer ? new(partner, other.Token) : null, other.Name, city.RouteGoods[i], work.RouteTrade[i]));
        }
        var civ = world.Civilizations[city.Owner.Value];
        var rates = new PlayRates(civ.TaxRate, civ.ScienceRate, 10 - civ.TaxRate - civ.ScienceRate,
            CivilizationRates.Maximum(world, city.Owner.Value));
        bool trade = CivilizationKnowledge.KnowsAdvance(world.Civilizations, city.Owner.Value, AdvanceIds.Trade);
        return new(new(slot, city.Token), city.Owner, city.Name, city.Position, city.Size, city.FoodBox,
            city.Flags.Disorder, city.Flags.Celebrating, city.Flags.ImprovementSold, resource, rates, citizens, production,
            new(tiles), new(facilities), new(present), new(supported), new(routes),
            new(Enumerable.Range(0, trade ? CityLimits.TradeRoutes : 0).Select(i => (int)city.Supplies[i])),
            new(Enumerable.Range(0, trade ? CityLimits.TradeRoutes : 0).Select(i => (int)city.Demands[i])))
        { CommodityNames = new(rules.Commodities.Select(commodity => commodity.Name)) };
    }
}
