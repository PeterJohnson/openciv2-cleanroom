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

    public EmbassyReport PrepareEmbassy(int actor, int target, string call)
    {
        var contact = PrepareContact(actor, target, call);
        var leader = rules.Leaders[world.Civilizations[target].Tribe];
        var government = world.Civilizations[target].Government;
        string governmentName = RuleText.Display(rules.Definitions.Governments[(int)government].Identity.Name);
        List<IntelligenceCity> cities = [];
        string? capital = null;
        for (int i = 0; i < world.Entities.Cities.End; ++i)
        {
            var slot = new CitySlot((ushort)i);
            ref var city = ref world.Entities.Cities.At(slot);
            if (!city.Token.Occupied || city.Owner.Value != target)
            { continue; }
            bool palace = BuildingQueries.HasBuilding(world, slot, BuildingIds.Palace);
            if (palace && capital is null)
            { capital = city.Name; }
            cities.Add(new(new(slot, city.Token), city.Name, palace, city.Production <= -39
                ? RuleText.Display(rules.Definitions.Improvements[-city.Production].Identity.Name) : null));
        }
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
            capital, gold, military, research < 0 ? null : research, researchName, new(relations), new(advances), new(cities));
    }

    private static ReportTreaty Treaty(Relationship relation) => relation.War ? ReportTreaty.War
        : relation.Alliance ? ReportTreaty.Alliance : relation.Peace ? ReportTreaty.Peace
        : relation.Ceasefire ? ReportTreaty.Ceasefire : ReportTreaty.None;
}
