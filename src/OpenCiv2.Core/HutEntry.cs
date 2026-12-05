using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum HutNoticeKind { Tribe, Mercenaries, Metals, Nothing, Barbarians, Scrolls, Nomads }
public sealed record HutNotice(HutNoticeKind Kind, int Actor, MapPoint Position, int? Amount = null, int? Advance = null);
public abstract record HutDecision
{
    public sealed record Grant(ResearchGrantDecision Decision) : HutDecision;
    public sealed record Contact(DiplomaticContactDecision Decision) : HutDecision;
}
public sealed record HutCityVisit(int Actor, CityTarget City, string Name) : HutDecision;
public interface IHutEffects
{
    void Notice(HutNotice notice);
    void RedrawNeighbors(MapPoint point);
    void Redraw(MapPoint point);
    void RefreshStatus();
}

/// <summary>W06 local hut entry with actual creation and research children. U02 owns the retained hut
/// predicate before relocation; this helper deliberately does not test or consume it again.</summary>
public sealed partial class HutEntry(GameState world, RuleTables rules, GameplayRandom random, UnitCreation units,
    CityCreation cities, ResearchGrants grants, IHutEffects effects,
    IReadOnlyDictionary<int, CivilizationSet>? extraAdvancePresence = null)
{
    private GameState World => world;
    private bool Known(int advance)
    {
        if (advance >= 0 && advance < RuleLimits.Advances)
        { return world.Globals.AdvanceKnownBy[advance].Count != 0; }
        if (extraAdvancePresence is not null && extraAdvancePresence.TryGetValue(advance, out var presence))
        { return presence.Count != 0; }
        throw new InvalidOperationException("Hut unit selection requires explicit discovery backing for the signed Armor prerequisite");
    }
    private int Roll(string site, string call, int bound, int index = 0) => random.PrimaryModulo(new ChoiceKey("W06.hut-" + site, call, index), bound);
    public Operation Begin(UnitSlot unit, MovementContinuation movement, string call) => new(this, unit, movement, call);
    private int UnsupportedSettlers(int? owner)
    {
        int count = 0;
        for (int i = 0; i < world.Entities.Units.End; ++i)
        {
            ref var unit = ref world.Entities.Units.Storage[i];
            if (unit.Token.Occupied && (owner is null || unit.Owner.Value == owner) && unit.Home is null
                && rules.Units[unit.Type.Value].Role == RuleRole.Settle)
            { ++count; }
        }
        return count;
    }
    private RuleTables Rules => rules;
    private UnitCreation Units => units;
    private CityCreation Cities => cities;
    private ResearchGrants Grants => grants;
    private IHutEffects Effects => effects;
    private int Start(UnitSlot slot, string call, out int actor, out MapPoint point, out int near)
    {
        actor = unchecked((sbyte)world.Entities.Units.At(slot).Owner.Value);
        point = world.Entities.Units.At(slot).Position;
        near = 0;
        if (actor == 0 || rules.Units[world.Entities.Units.At(slot).Type.Value].Domain != RuleDomain.Land)
        {
            return -1;
        }

        near = CityQueries.Nearest(world, point).Distance;
        int outcome = Roll("outcome", call, 5);
        if ((!world.Globals.HumanPlayers.Contains(actor) || Roll("settlement-override", call, 3) == 0)
            && world.Civilizations[actor].CityCount != 0)
        {
            int region = world.Map.TileAt(point).Region;
            if (world.Civilizations[actor].ContinentCities[region] == 0
                && (!world.Civilizations[actor].ContinentFlags[region].HasSettlementRestrictions || near > 12)
                && world.Civilizations[actor].ContinentCities[region] == 0)
            { outcome = 0; }
        }
        return outcome;
    }
    private int MercenaryType(string call)
    {
        int mounted = UnitTypeIds.Knights;
        if (!Known(AdvanceIds.Chivalry))
        {
            mounted = Roll("mounted", call, 3) == 0 ? UnitTypeIds.Chariot : UnitTypeIds.Horsemen;
            if (Known(AdvanceIds.Polytheism) && Roll("elephant", call, 2) != 0)
            { mounted = UnitTypeIds.Elephant; }
        }
        if (Known(AdvanceIds.Monotheism))
        {
            mounted = UnitTypeIds.Crusaders;
        }

        if (Known(AdvanceIds.Leadership))
        {
            mounted = UnitTypeIds.Dragoons;
        }

        if (Known(AdvanceIds.Conscription))
        {
            mounted = UnitTypeIds.Riflemen;
        }

        int foot = UnitTypeIds.Fanatics;
        if (!Known(AdvanceIds.GuerrillaWarfare))
        {
            foot = UnitTypeIds.Musketeers;
        }

        if (!Known(AdvanceIds.Gunpowder))
        {
            foot = UnitTypeIds.Legion;
        }

        if (!Known(AdvanceIds.IronWorking))
        {
            foot = UnitTypeIds.Archers;
        }

        int type = Roll("mercenary-type", call, 2) == 0 ? mounted : foot;
        return type;
    }
    private void CityAwards(CitySlot? city, string call)
    {
        if (world.Globals.Year >= 1000)
        {
            int size = Roll("city-size", call, 4) + 1;
            if (city is not { } created)
            { throw new InvalidOperationException("Hut city creation failed before late-city awards; invalid city writes are excluded"); }
            world.Entities.Cities.At(created).Size = (sbyte)size;
            BuildingQueries.SetBuilding(world, created, BuildingIds.Temple, true);
            foreach (var (building, name, bound) in new[] { (BuildingIds.Marketplace, "marketplace", 2), (BuildingIds.Granary, "granary", 3), (BuildingIds.Library, "library", 4) })
            {
                if (Roll("city-" + name, call, bound) == 0)
                {
                    BuildingQueries.SetBuilding(world, created, building, true);
                }
            }
        }
    }
    private int BarbarianType(MapPoint target)
    {
        int rough = UnitTypeIds.Legion, flat = UnitTypeIds.Horsemen;
        if (Known(AdvanceIds.Metallurgy))
        { rough = UnitTypeIds.Musketeers; flat = UnitTypeIds.Knights; }
        if (Known(unchecked((sbyte)(int)rules.Units[UnitTypeIds.Armor].Prerequisite)))
        { rough = UnitTypeIds.Riflemen; flat = UnitTypeIds.Cavalry; }
        if (Known(AdvanceIds.GuerrillaWarfare))
        { rough = UnitTypeIds.Fanatics; flat = UnitTypeIds.Partisans; }
        int selected = unchecked((sbyte)rules.Terrain[(int)world.Map.TileAt(target).Terrain].MovementCost) < 3 ? flat : rough;
        return selected;
    }
}
