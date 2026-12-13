using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public enum UnitHintKind { BuildCity, Expansion, Mining, Irrigation, Road, Damage }
public sealed record UnitHint(UnitHintKind Kind, int Owner, UnitType Type, MapPoint Point, string City = "");

/// <summary>U04 activation and P05 worker advice. The worker gate belongs to the current
/// local player turn. Presentation never chooses a job or submits an order.</summary>
internal sealed class ActiveUnitAdvice(GameState world, RuleTables rules)
{
    private (int Owner, int Turn)? worker;

    internal void Check(Action<UnitHint> show)
    {
        if (!world.Globals.GameOptions.Tutorial || world.Globals.ActiveUnit is not { } slot ||
            slot.Value >= world.Entities.Units.End)
        { return; }
        var unit = world.Entities.Units.At(slot);
        if (!unit.Token.Occupied || unit.Flags.Automated || unit.Orders != UnitOrder.None ||
            unit.Owner.Value != world.Multiplayer.LocalHuman)
        { return; }

        int owner = unit.Owner.Value;
        var rule = rules.Units[unit.Type.Value];
        if (rule.Role == RuleRole.Settle && UnitActivation.Selectable(world, rules, slot.Value))
        {
            if (worker == (owner, world.Globals.Turn))
            { return; }
            Worker(unit, owner, show);
        }
        else if (rule.Attack != 0 && unit.Damage > 4)
        {
            bool light = unit.Damage < UnitMovement.MaximumHitPoints(rules, unit) / 3;
            var flags = world.Globals.ShownEventFlags;
            if (light ? flags.SecondaryDamage : flags.Damage)
            { return; }
            if (!light)
            { world.Globals.ShownEventFlags.Damage = true; }
            world.Globals.ShownEventFlags.SecondaryDamage = true;
            if (!world.Multiplayer.Saved.AutoplayActive)
            { show(new(UnitHintKind.Damage, owner, unit.Type, unit.Position)); }
        }
    }

    private void Worker(Unit unit, int owner, Action<UnitHint> show)
    {
        void Offer(UnitHintKind kind, string city = "")
        {
            show(new(kind, owner, unit.Type, unit.Position, city));
            worker = (owner, world.Globals.Turn);
        }

        var point = unit.Position;
        var tile = world.Map.TileAt(point);
        var land = rules.Terrain[(int)tile.Terrain];
        int score = world.Map.ClaimantOrFertility(point);
        if (unchecked((sbyte)land.Food + (sbyte)land.Shields) >= 2 && score >= 10)
        {
            bool best = true;
            for (int i = 0; i < 8; i++)
            {
                var other = MapNeighborhoods.Offset(world.Map.Geometry, point, MapNeighborhoods.Radius[i], world.Globals.Rules.FlatWorld);
                if (world.Map.Geometry.InBounds(other) && world.Map.ClaimantOrFertility(other) > score)
                { best = false; }
            }
            if (best)
            { Offer(UnitHintKind.BuildCity); return; }
        }

        ref var civ = ref world.Civilizations[owner];
        if (world.Globals.Turn - civ.LastCityTurn >= 25 && civ.CityCount < 6)
        {
            Offer(UnitHintKind.Expansion);
            world.Civilizations[owner].LastCityTurn = world.Globals.Turn;
            return;
        }

        var (nearest, distance) = CityQueries.Nearest(world, point, owner);
        if (nearest is not { } city || !(distance == 1 || distance == 2 && world.Map.SpecialResource(point) != 0))
        { return; }
        string name = world.Entities.Cities.At(city).Name;
        bool bare = (tile.Features & (MapFeatures.Irrigation | MapFeatures.Mine)) == 0;
        if (tile.Terrain == Terrain.Hills && bare)
        { Offer(UnitHintKind.Mining, name); }
        if ((tile.Terrain == Terrain.Plains || tile.Terrain == Terrain.Grassland && civ.Government == Government.Monarchy)
            && bare && TerrainSources.Irrigation(world, point))
        { Offer(UnitHintKind.Irrigation, name); }
        else if (civ.UnitsActive[UnitTypeIds.Settlers] + civ.UnitsActive[UnitTypeIds.Engineers] < 2 &&
            !tile.Features.HasFlag(MapFeatures.Road) && land.MovementCost == 1 && !world.Map.TileAt(point).River)
        { Offer(UnitHintKind.Road, name); }
    }
}
