using System.Globalization;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;
using OpenCiv2.Query;

namespace OpenCiv2.Session;

/// <summary>Rule-derived reference pages for research Help. Full authored Civilopedia prose
/// remains a content-host concern; these pages use the currently installed custom rule names.</summary>
internal static class ResearchReference
{
    internal static CommandValue? Target(ResearchGoalDecision? decision) => decision is ResearchEncyclopediaNotice page
        && !(page.Topic == ResearchTopic.Improvement && page.Identity == 0)
        ? new EncyclopediaSubject(page.Topic switch
        {
            ResearchTopic.Advance => EncyclopediaSubjectKind.Advance,
            ResearchTopic.Unit => EncyclopediaSubjectKind.Unit,
            ResearchTopic.Improvement => EncyclopediaSubjectKind.Improvement,
            _ => throw new ArgumentOutOfRangeException(nameof(decision))
        }, page.Identity).Target() : null;

    internal static string Text(OperationContext context, ResearchTopic topic, int identity)
        => Text(context.Process.Rules, topic, identity, context);
    internal static string Text(RuleState rules, ResearchTopic topic, int identity, OperationContext? context = null)
    {
        var snapshot = rules.Definitions.Snapshot();
        string Text(ResearchInformationKind kind, string stock, ResearchInformationValues? values = null)
            => context is null ? stock : ResearchText.Information(context, kind, stock, values);
        string Prerequisite(int? advance) => advance is { } value ? RuleText.Display(snapshot.Advances[value].Identity.Name) : Text(ResearchInformationKind.None, "None");
        static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);
        string Dependent(EncyclopediaDependent dependent)
        {
            var target = dependent.Target;
            string name = RuleText.Display(target.Kind switch
            {
                EncyclopediaKind.Advance => snapshot.Advances[target.Slot].Identity.Name,
                EncyclopediaKind.Unit => snapshot.Units[target.Slot].Identity.Name,
                _ => snapshot.Improvements[target.Slot].Identity.Name
            });
            return dependent.OtherPrerequisite is { } other
                ? Text(ResearchInformationKind.AlsoRequires, $"{name} (also requires {Prerequisite(other)})", new(Name: name, Prerequisite: Prerequisite(other))) : name;
        }
        string Requires(int? prerequisite)
        {
            string name = Prerequisite(prerequisite);
            return Text(ResearchInformationKind.Requires, $"Requires: {name}.", new(Prerequisite: name));
        }
        string Cost(int? value) => value is { } cost
            ? Text(ResearchInformationKind.Cost, $"Cost: {Number(cost)} shields.", new(Cost: Number(cost)))
            : Text(ResearchInformationKind.NoCost, "Cost: None.");
        string page;
        switch (topic)
        {
            case ResearchTopic.Advance:
                var advance = EncyclopediaRuleFacts.Advance(snapshot, identity);
                string prerequisites = advance.Prerequisites.Count == 0 ? Prerequisite(null) : string.Join(", ", advance.Prerequisites.Select(p => Prerequisite(p)));
                page = RuleText.Display(advance.Name.Name) + "\n"
                    + Text(ResearchInformationKind.Requires, $"Requires: {prerequisites}.", new(Prerequisite: prerequisites));
                if (advance.Allows.Count != 0)
                {
                    string items = string.Join(", ", advance.Allows.Select(Dependent));
                    page += "\n" + Text(ResearchInformationKind.Allows, $"Unlocks: {items}.", new(Items: items));
                }
                break;
            case ResearchTopic.Unit:
                var unit = EncyclopediaRuleFacts.Unit(snapshot, identity);
                var obsolete = snapshot.Units[identity].ObsoleteBy;
                page = RuleText.Display(unit.Name.Name) + "\n" + Requires(unit.Prerequisite) + "\n" + Cost(unit.Cost)
                    + "\n" + Text(ResearchInformationKind.Combat,
                        $"Attack: {Number(unit.Attack)} · Defense: {Number(unit.Defense)} · Hit points: {Number(unit.HitPoints)} · Firepower: {Number(unit.Firepower)}.",
                        new(Attack: Number(unit.Attack), Defense: Number(unit.Defense), Hitpoints: Number(unit.HitPoints), Firepower: Number(unit.Firepower)))
                    + "\n" + Text(ResearchInformationKind.Movement, $"Movement: {Number(unit.Movement)}.", new(Movement: Number(unit.Movement)));
                if (obsolete != AdvanceReference.Never)
                {
                    string name = Prerequisite(obsolete < 0 ? null : (int)obsolete);
                    page += "\n" + Text(ResearchInformationKind.Obsolete, $"Obsolete with: {name}.", new(Prerequisite: name));
                }
                break;
            case ResearchTopic.Improvement:
                // V03 can offer slot zero; P08 explicitly excludes it from the encyclopedia.
                if (identity == 0)
                {
                    page = RuleText.Display(snapshot.Improvements[0].Identity.Name) + "\n"
                        + Text(ResearchInformationKind.NoEntry, "No Civilopedia entry is available for this subject.");
                    break;
                }
                var building = EncyclopediaRuleFacts.Improvement(snapshot, identity);
                page = RuleText.Display(building.Name.Name) + "\n" + Requires(building.Prerequisite) + "\n" + Cost(building.Cost);
                if (identity < 39)
                {
                    page += "\n" + Text(ResearchInformationKind.Maintenance, $"Maintenance: {Number(building.Upkeep)} gold per turn.", new(Upkeep: Number(building.Upkeep)));
                }
                else
                {
                    string name = Prerequisite(building.Expiration);
                    page += "\n" + Text(ResearchInformationKind.Expires, $"Expires: {name}.", new(Prerequisite: name));
                }
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(topic));
        }
        if (context?.ResearchInformationText is not null && page.Length > NativeResearchInformationText.MaximumCharacters)
        { throw new InvalidDataException("Research reference exceeds the supported message bound"); }
        return page;
    }
}
