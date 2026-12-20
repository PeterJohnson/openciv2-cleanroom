using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Ai;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum ReportTreaty { None, War, Alliance, Peace, Ceasefire }
public sealed record DiplomaticReportContact(int Civilization, string Title, string Leader, string Name,
    int AttitudeCategory, string Attitude, ReportTreaty Treaty);
public sealed record ForeignMinisterContact(DiplomaticReportContact Contact, int? Gold, int? MilitaryCount);
public sealed record ForeignMinisterReport(int Actor, bool HasIntelligence, OwnedList<ForeignMinisterContact> Contacts);
public sealed record IntelligenceRelation(int Civilization, string Title, string Leader, string Name, ReportTreaty Treaty);
public sealed record IntelligenceCity(CityTarget City, string Name, bool Capital, string? WonderProduction);
public sealed record IntelligenceAdvance(int Advance, string Name, AdvanceCategory Category, AdvanceEpoch Epoch, bool UnknownToLocal);
public sealed record EmbassyReport(int Actor, DiplomaticReportContact Contact, Government Government, string GovernmentName,
    sbyte Aggression, sbyte CivilizationTrait, sbyte Expansion, string? Capital, int Gold, int? MilitaryCount,
    int? Research, string? ResearchName, OwnedList<IntelligenceRelation> Relations,
    OwnedList<IntelligenceAdvance> Advances, OwnedList<IntelligenceCity> Cities);

/// <summary>P07 preparation and V04 contact appraisal. Invoke once for an admitted opening/refresh;
/// render only the returned owned model. Preparation retains all actual A08 evaluation effects.</summary>
public sealed class DiplomaticReports(GameState world, RuleState rules, DiplomaticStance stance)
{
    private bool HasIntelligence(int actor) => BuildingQueries.HasWonder(world, rules.Definitions, actor, WonderIds.UnitedNations)
        || BuildingQueries.HasWonder(world, rules.Definitions, actor, WonderIds.MarcoPolo);
    private bool AllContacts(int actor) => world.Globals.WonderCity[WonderIds.UnitedNations] != BuildingQueries.Unbuilt
        || BuildingQueries.HasWonder(world, rules.Definitions, actor, WonderIds.MarcoPolo) || world.Globals.Status.Scored;
    private bool Admits(int actor, int other, bool allContacts) => other != actor && world.Globals.CivsAlive.Contains(other)
        && (allContacts || world.Civilizations[actor].Treaties[other].Contact
            || world.Globals.HumanPlayers.Contains(actor) && world.Globals.HumanPlayers.Contains(other)
                && (world.Multiplayer.Saved.ShowHumanStarts != 0 || world.Globals.Difficulty == Difficulty.Chieftain));

    /// <summary>P07 pure admission for an otherwise admitted opening. No mode gate,
    /// preference read, contact publication or appraisal is introduced by this query.</summary>
    public OwnedList<int> ForeignContactCandidates(int actor)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(actor);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(actor, EntityLimits.Civilizations);
        bool allContacts = AllContacts(actor);
        return new(Enumerable.Range(1, 7).Where(other => Admits(actor, other, allContacts)));
    }

    /// <summary>P07 local Foreign Minister opening/refresh. Capture intelligence gates
    /// once, appraise only admitted targets in slot order, and return owned report facts.
    /// The host owns opening/window admission and subsequent report actions.</summary>
    public ForeignMinisterReport PrepareForeignMinister(int actor, string call)
    {
        MapKnowledge.RequireLocal(world);
        ArgumentException.ThrowIfNullOrEmpty(call);
        ArgumentOutOfRangeException.ThrowIfNegative(actor);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(actor, EntityLimits.Civilizations);
        bool intelligence = HasIntelligence(actor), allContacts = AllContacts(actor);
        List<ForeignMinisterContact> contacts = [];
        for (int other = 1; other < EntityLimits.Civilizations; ++other)
        {
            if (!Admits(actor, other, allContacts))
            { continue; }
            var contact = PrepareContact(actor, other, call + "/contact/" + other);
            bool details = intelligence || world.Civilizations[actor].Treaties[other].Embassy;
            contacts.Add(new(contact, details ? world.Civilizations[other].Gold : null,
                details && world.Globals.Difficulty < Difficulty.Prince ? world.Civilizations[other].MilitaryCount : null));
        }
        return new(actor, intelligence, new(contacts));
    }

    public DiplomaticReportContact PrepareContact(int actor, int target, string call)
    {
        MapKnowledge.RequireLocal(world);
        ArgumentException.ThrowIfNullOrEmpty(call);
        // Compose identity before evaluation; a reached government choice may change later facts.
        string title = CivilizationText.Title(world, rules, target), leader = CivilizationText.Leader(world, rules, target),
            name = CivilizationText.Plural(world, rules, target);
        stance.Evaluate(actor, target, call);
        int category = DiplomaticAttitudes.Category(world.Diplomacy.Attitude);
        return new(target, title, leader, name, category, RuleText.Display(rules.Definitions.DiplomaticAttitudes[category].Name),
            Treaty(world.Civilizations[actor].Treaties[target]));
    }

    // P07 §9. The Cities choice scans again without a second contact appraisal.
    public OwnedList<IntelligenceCity> IntelligenceCities(int target)
    {
        List<IntelligenceCity> cities = [];
        for (int i = 0; i < world.Entities.Cities.End; ++i)
        {
            var slot = new CitySlot((ushort)i);
            ref var city = ref world.Entities.Cities.At(slot);
            if (!city.Token.Occupied || city.Owner.Value != target)
            { continue; }
            bool palace = BuildingQueries.HasBuilding(world, slot, BuildingIds.Palace);
            cities.Add(new(new(slot, city.Token), city.Name, palace, city.Production <= -39
                ? RuleText.Display(rules.Definitions.Improvements[-city.Production].Identity.Name) : null));
        }
        return new(cities);
    }

    public EmbassyReport PrepareEmbassy(int actor, int target, string call)
    {
        var contact = PrepareContact(actor, target, call);
        var leader = rules.Leaders[world.Civilizations[target].Tribe];
        var government = world.Civilizations[target].Government;
        string governmentName = RuleText.Display(rules.Definitions.Governments[(int)government].Identity.Name);
        var cities = IntelligenceCities(target);
        string? capital = cities.FirstOrDefault(city => city.Capital)?.Name;
        int gold = world.Civilizations[target].Gold;
        int? military = world.Globals.Difficulty < Difficulty.Prince ? world.Civilizations[target].MilitaryCount : null;
        int research = world.Civilizations[target].Researching;
        string? researchName = research < 0 ? null : RuleText.Display(rules.Definitions.Advances[research].Identity.Name);
        List<IntelligenceRelation> relations = [];
        for (int other = 1; other < EntityLimits.Civilizations; ++other)
        {
            if (other == target || !world.Globals.CivsAlive.Contains(other) || !world.Civilizations[target].Treaties[other].Contact)
            { continue; }
            relations.Add(new(other, CivilizationText.Title(world, rules, other), CivilizationText.Leader(world, rules, other),
                CivilizationText.Plural(world, rules, other),
                Treaty(world.Civilizations[target].Treaties[other])));
        }
        List<IntelligenceAdvance> advances = [];
        for (int advance = 0; advance < RuleLimits.Advances; ++advance)
        {
            if (!CivilizationKnowledge.KnowsAdvance(world.Civilizations, target, advance))
            { continue; }
            var rule = rules.Definitions.Advances[advance];
            advances.Add(new(advance, RuleText.Display(rule.Identity.Name), rule.Category, rule.Epoch,
                !CivilizationKnowledge.KnowsAdvance(world.Civilizations, world.Multiplayer.LocalHuman, advance)));
        }
        return new(actor, contact, government, governmentName, leader.Attack, leader.Civilize, leader.Expand,
            capital, gold, military, research < 0 ? null : research, researchName, new(relations), new(advances), cities);
    }

    private static ReportTreaty Treaty(Relationship relation) => relation.War ? ReportTreaty.War
        : relation.Alliance ? ReportTreaty.Alliance : relation.Peace ? ReportTreaty.Peace
        : relation.Ceasefire ? ReportTreaty.Ceasefire : ReportTreaty.None;
}
