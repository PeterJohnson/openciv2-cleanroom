using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

/// <summary>P07 §§3–4,6–8,11 report preparation, independent of presentation layout.
/// Uses actual C03/C08/V03 services and retains their effects and failure prefixes.</summary>
public sealed partial class AdvisorReports(GameState world, RuleState names, CityEconomy economy, CityWorking working,
    Func<bool>? unrestricted = null, Func<int, bool, string>? formatCalendar = null)
{
    private RuleTables rules => names.Definitions;
    public AdvisorReport Prepare(int actor, AdvisorKind kind)
    {
        MapKnowledge.RequireLocal(world);
        ArgumentOutOfRangeException.ThrowIfNegative(actor);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(actor, EntityLimits.Civilizations);
        if (kind == AdvisorKind.Demographics && actor == 0)
        { throw new ArgumentOutOfRangeException(nameof(actor), "Demographics requires a normal civilization"); }
        bool mood = false;
        if (kind == AdvisorKind.Attitudes)
        {
            mood = world.Globals.TransientFlags.AttitudeDirty;
            world.Globals.TransientFlags.AttitudeDirty = false;
        }
        int government = (int)world.Civilizations[actor].Government;
        var heading = new AdvisorHeading(new((byte)actor), CivilizationText.Plural(world, names, actor), CivilizationText.Title(world, names, actor), CivilizationText.Leader(world, names, actor),
            RuleText.Display(rules.Governments[government].Identity.Name), world.Globals.Year)
        {
            DateText = formatCalendar is null
            ? CalendarText.Format(world.Globals.Year, world.Globals.Status.Scenario && world.Scenario.YearIncrement < 0, names.Labels)
            : formatCalendar(world.Globals.Year, world.Globals.Status.Scenario && world.Scenario.YearIncrement < 0)
        };
        return kind switch
        {
            AdvisorKind.CityStatus => Status(heading),
            AdvisorKind.Attitudes => Attitudes(heading, mood),
            AdvisorKind.TopCities => Top(heading),
            AdvisorKind.Military => Military(heading),
            AdvisorKind.MilitaryLosses => Losses(heading),
            AdvisorKind.Trade => Trade(heading),
            AdvisorKind.Science => Science(heading),
            AdvisorKind.Wonders => Wonders(heading),
            AdvisorKind.Demographics => Demographics(heading),
            AdvisorKind.Casualties => Casualties(heading),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
    }
    private IEnumerable<CitySlot> Cities(int? owner = null)
    {
        for (int i = 0; i < world.Entities.Cities.End; ++i)
        {
            var slot = new CitySlot((ushort)i);
            if (world.Entities.Cities.Live(slot) && (owner is null || world.Entities.Cities.At(slot).Owner.Value == owner))
            { yield return slot; }
        }
    }
    private CityStatusReport Status(AdvisorHeading heading)
    {
        List<CityStatusRow> rows = [];
        foreach (var slot in Cities(heading.Actor.Value))
        {
            var city = world.Entities.Cities.At(slot);
            int production = city.Production;
            string name = production < 0 ? rules.Improvements[-production].Identity.Name : rules.Units[production].Identity.Name;
            int cost = production < 0 ? rules.Improvements[-production].CostRows : unchecked((sbyte)rules.Units[production].CostRows);
            rows.Add(new(new(slot, city.Token), city.Name, unchecked((sbyte)city.TotalFood), unchecked((sbyte)city.TotalShields),
                city.Trade, production, RuleText.Display(name), city.ShieldBox, unchecked(cost * rules.Cosmic.ShieldBoxRows)));
        }
        return new(heading, new(rows));
    }
    private CityAttitudesReport Attitudes(AdvisorHeading heading, bool refresh)
    {
        List<CityAttitudeRow> rows = [];
        foreach (var slot in Cities(heading.Actor.Value))
        {
            if (refresh && world.Civilizations[heading.Actor.Value].Government is Government.Republic or Government.Democracy)
            { economy.Calculate(slot); }
            rows.Add(Mood(slot));
        }
        return new(heading, new(rows));
    }
    private CityAttitudeRow Mood(CitySlot slot)
    {
        var city = world.Entities.Cities.At(slot);
        int happy = unchecked((sbyte)city.Happy), unhappy = unchecked((sbyte)city.Unhappy);
        var attitude = city.Unhappy == 0 && city.Size - happy <= city.Size >> 1 ? CityAttitude.Content : CityAttitude.Ordinary;
        if (happy < unhappy)
        { attitude = CityAttitude.Unhappy; }
        world.Calculation.SpecialistCount = city.SpecialistCount;
        return new(new(slot, city.Token), city.Owner, city.Name, city.Size, attitude, happy,
            city.Size - unhappy - world.Calculation.SpecialistCount - happy, unhappy,
            new(Enumerable.Range(0, world.Calculation.SpecialistCount).Select(i => (int)working.Specialist(slot, i))));
    }
    private TopCitiesReport Top(AdvisorHeading heading)
    {
        List<(CitySlot City, int Score)> top = [];
        foreach (var slot in Cities())
        {
            var city = world.Entities.Cities.At(slot);
            int score = city.Size + unchecked((sbyte)city.Happy) - unchecked((sbyte)city.Unhappy);
            for (int w = 0; w < RuleLimits.Wonders; ++w)
            { if (world.Globals.WonderCity[w] == slot.Value) { score += 10; } }
            if (score <= -1)
            { continue; }
            int insert = top.FindIndex(row => row.Score < score);
            if (insert < 0)
            { insert = top.Count; }
            top.Insert(insert, (slot, score));
            if (top.Count > 5)
            { top.RemoveAt(5); }
        }
        return new(heading, new(top.Select(row =>
        {
            var wonders = new OwnedList<int>(Enumerable.Range(0, RuleLimits.Wonders).Where(w => world.Globals.WonderCity[w] == row.City.Value));
            return new TopCityRow(Mood(row.City), row.Score, wonders)
            {
                Names = new(CivilizationText.Plural(world, names, world.Entities.Cities.At(row.City).Owner.Value),
                    new(wonders.Select(w => RuleText.Display(rules.Improvements[w + 39].Identity.Name))))
            };
        })));
    }
    private TradeAdvisorReport Trade(AdvisorHeading heading)
    {
        int actor = heading.Actor.Value, tax = 0, science = 0, upkeep = 0;
        var maintenance = new BuildingMaintenance(world, rules, _ => throw new InvalidOperationException("Reports cannot pay maintenance"));
        var counts = new int[39];
        var costs = maintenance.HasCustomQuote ? new int[39] : null;
        List<TradeCityRow> cities = [];
        foreach (var slot in Cities(actor))
        {
            for (int b = 0; b < counts.Length; ++b)
            {
                if (maintenance.HasCustomQuote)
                {
                    if (!BuildingQueries.HasBuilding(world, slot, b))
                    {
                        continue;
                    }

                    int quote = maintenance.Quote(slot, b);
                    if (quote != 0)
                    {
                        ++counts[b];
                    }

                    costs![b] = unchecked(costs[b] + quote);
                }
                else if (maintenance.Quote(actor, b) != 0 && BuildingQueries.HasBuilding(world, slot, b))
                {
                    ++counts[b];
                }
            }
            var city = world.Entities.Cities.At(slot);
            if (!city.Flags.Disorder)
            { tax = unchecked(tax + city.Tax); science = unchecked(science + city.Science); }
            cities.Add(new(new(slot, city.Token), city.Name, city.Flags.Disorder,
                city.Flags.Disorder ? null : city.Tax, city.Flags.Disorder ? null : city.Science));
        }
        List<TradeBuildingRow> buildings = [];
        for (int b = 0; b < counts.Length; ++b)
        {
            if (counts[b] == 0)
            { continue; }
            if (maintenance.HasCustomQuote)
            {
                upkeep = unchecked(upkeep + costs![b]);
                buildings.Add(new(b, RuleText.Display(rules.Improvements[b].Identity.Name), counts[b], costs[b]));
            }
            else
            {
                upkeep = unchecked(upkeep + counts[b] * maintenance.Quote(actor, b));
                buildings.Add(new(b, RuleText.Display(rules.Improvements[b].Identity.Name), counts[b], unchecked(counts[b] * maintenance.Quote(actor, b))));
            }
        }
        int cost = Research.Cost(world, rules, actor);
        int estimateScience = science < 2 ? 1 : science;
        if (cost < 2)
        { cost = 1; }
        return new(heading, new(cities), new(buildings), tax, science, upkeep,
            Arithmetic.Divide32(unchecked(estimateScience - 1 + cost), estimateScience));
    }
    private ScienceAdvisorReport Science(AdvisorHeading heading)
    {
        int actor = heading.Actor.Value, research = world.Civilizations[actor].Researching;
        string? name = research < 0 ? null : RuleText.Display(rules.Advances[research].Identity.Name);
        int cost = Research.Cost(world, rules, actor), progress = world.Civilizations[actor].ResearchProgress;
        int estimateCost = Research.Cost(world, rules, actor), total = 0;
        foreach (var slot in Cities(actor))
        { total = unchecked(total + world.Entities.Cities.At(slot).Science); }
        int? turns = total == 0 ? null : Arithmetic.Divide32(unchecked(total - 1 + estimateCost), total);
        List<ScienceAdvanceRow> advances = [];
        for (int a = 0; a < RuleLimits.Advances; ++a)
        {
            if (!CivilizationKnowledge.KnowsAdvance(world.Civilizations, actor, a))
            { continue; }
            var rule = rules.Advances[a];
            advances.Add(new(a, RuleText.Display(rule.Identity.Name), (int)rule.Category, (int)rule.Epoch,
                world.Globals.FirstDiscoverer[a] == actor));
        }
        return new(heading, research < 0 ? null : research, name, cost, progress, total, turns, new(advances));
    }
    private WondersReport Wonders(AdvisorHeading heading)
    {
        List<WonderReportRow> rows = [];
        for (int w = 0; w < RuleLimits.Wonders; ++w)
        {
            int location = world.Globals.WonderCity[w];
            if (location == BuildingQueries.Unbuilt)
            { continue; }
            CitySlot? slot = location < 0 ? null : new((ushort)location);
            var city = slot is { } value ? world.Entities.Cities.At(value) : default;
            rows.Add(new(w, w / 7, RuleText.Display(rules.Improvements[w + 39].Identity.Name), location < 0,
                slot, slot is null ? null : city.Name, city.Owner,
                slot is null ? "" : CivilizationText.Adjective(world, names, city.Owner.Value)));
        }
        return new(heading, new(rows));
    }
    private bool Intelligence(int actor, int other) => world.Civilizations[world.Multiplayer.LocalHuman].Treaties[other].Embassy
        || Wonder(world.Multiplayer.LocalHuman, WonderIds.UnitedNations) || Wonder(world.Multiplayer.LocalHuman, WonderIds.MarcoPolo)
        || Wonder(actor, WonderIds.MarcoPolo) || Wonder(actor, WonderIds.UnitedNations);
    private bool Wonder(int actor, int wonder) => BuildingQueries.HasWonder(world, rules, actor, wonder);
    private MilitaryLossReport Losses(AdvisorHeading heading)
    {
        int actor = heading.Actor.Value;
        List<MilitaryLossRow> rows = [];
        for (int type = 0; type < RuleLimits.UnitTypes; ++type)
        {
            bool admitted = false;
            for (int c = 1; c < EntityLimits.Civilizations; ++c)
            { if (world.Civilizations[c].UnitsLost[type] != 0 && (c == actor || Intelligence(actor, c))) { admitted = true; break; } }
            if (!admitted)
            { continue; }
            List<CivilizationLoss> losses = [new(new((byte)actor), CivilizationText.Plural(world, names, actor), world.Civilizations[actor].UnitsLost[type])];
            for (int c = 1; c < EntityLimits.Civilizations; ++c)
            { if (c != actor && Intelligence(actor, c)) { losses.Add(new(new((byte)c), CivilizationText.Plural(world, names, c), world.Civilizations[c].UnitsLost[type])); } }
            rows.Add(new(type, RuleText.Display(rules.Units[type].Identity.Name), new(losses)));
        }
        return new(heading, new(rows));
    }
    private MilitaryReport Military(AdvisorHeading heading)
    {
        int actor = heading.Actor.Value;
        List<MilitaryUnitRow> rows = [];
        for (int type = 0; type < RuleLimits.UnitTypes; ++type)
        {
            int owned = world.Civilizations[actor].UnitsActive[type], production = world.Civilizations[actor].UnitsInProduction[type];
            if (owned == 0 && production == 0)
            { continue; }
            var r = rules.Units[type];
            var a = r.Abilities;
            List<MilitaryAbility> abilities = [];
            if (a.AttackAir)
            { abilities.Add(MilitaryAbility.AirToAir); }
            else if (r.Domain == RuleDomain.Air)
            { abilities.Add(MilitaryAbility.Air); }
            Add(a.SeeTwo, MilitaryAbility.SeeTwo);
            Add(a.IgnoreZonesOfControl, MilitaryAbility.IgnoreZonesOfControl);
            Add(a.IgnoreWalls, MilitaryAbility.IgnoreWalls);
            Add(a.Amphibious, MilitaryAbility.Amphibious);
            Add(a.Submarine, MilitaryAbility.CarryMissiles);
            Add(a.CarryAircraft, MilitaryAbility.CarryAircraft);
            Add(a.Paradrop, MilitaryAbility.Paradrop);
            Add(a.Alpine, MilitaryAbility.Alpine);
            Add(a.AntiHorseDefense, MilitaryAbility.AntiHorseDefense);
            Add(a.AntiAirDefense, MilitaryAbility.AntiAirDefense);
            Add(a.CoastBound, MilitaryAbility.CoastBound);
            Add(a.FundamentalismFreeSupport, MilitaryAbility.FundamentalismFreeSupport);
            Add(a.DetectSubmarines, MilitaryAbility.SubmarineCharacteristics);
            rows.Add(new(type, RuleText.Display(r.Identity.Name), unchecked((sbyte)r.Attack), unchecked((sbyte)r.Defense),
                Arithmetic.Divide32(unchecked((sbyte)r.Movement), rules.Cosmic.RoadMovementMultiplier), unchecked((sbyte)r.HitPoints) / 10,
                unchecked((sbyte)r.Firepower), unchecked((sbyte)r.Capacity), new(abilities), owned, production));
            void Add(bool present, MilitaryAbility ability)
            { if (present) { abilities.Add(ability); } }
        }
        return new(heading, new(rows));
    }
}
