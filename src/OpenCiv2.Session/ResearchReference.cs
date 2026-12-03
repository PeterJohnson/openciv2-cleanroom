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

    internal static string Text(RuleTables rules, ResearchTopic topic, int identity)
    {
        var snapshot = rules.Snapshot();
        string Prerequisite(int? advance) => advance is { } value ? RuleText.Display(snapshot.Advances[value].Identity.Name) : "None";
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
            return name + (dependent.OtherPrerequisite is { } other ? $" (also requires {Prerequisite(other)})" : "");
        }
        switch (topic)
        {
            case ResearchTopic.Advance:
                var advance = EncyclopediaRuleFacts.Advance(snapshot, identity);
                return $"{RuleText.Display(advance.Name.Name)}\nRequires: {(advance.Prerequisites.Count == 0 ? "None" : string.Join(", ", advance.Prerequisites.Select(p => Prerequisite(p))))}."
                    + (advance.Allows.Count == 0 ? "" : $"\nUnlocks: {string.Join(", ", advance.Allows.Select(Dependent))}.");
            case ResearchTopic.Unit:
                var unit = EncyclopediaRuleFacts.Unit(snapshot, identity);
                var obsolete = snapshot.Units[identity].ObsoleteBy;
                return $"{RuleText.Display(unit.Name.Name)}\nRequires: {Prerequisite(unit.Prerequisite)}."
                    + $"\nCost: {(unit.Cost is { } cost ? Number(cost) + " shields" : "None")}."
                    + $"\nAttack: {Number(unit.Attack)} · Defense: {Number(unit.Defense)} · Hit points: {Number(unit.HitPoints)} · Firepower: {Number(unit.Firepower)}."
                    + $"\nMovement: {Number(unit.Movement)}."
                    + (obsolete == AdvanceReference.Never ? "" : $"\nObsolete with: {Prerequisite(obsolete < 0 ? null : (int)obsolete)}.");
            case ResearchTopic.Improvement:
                // V03 can offer slot zero; P08 explicitly excludes it from the encyclopedia.
                if (identity == 0)
                { return $"{RuleText.Display(snapshot.Improvements[0].Identity.Name)}\nNo Civilopedia entry is available for this subject."; }
                var building = EncyclopediaRuleFacts.Improvement(snapshot, identity);
                return $"{RuleText.Display(building.Name.Name)}\nRequires: {Prerequisite(building.Prerequisite)}.\nCost: {Number(building.Cost)} shields."
                    + (identity < 39 ? $"\nMaintenance: {Number(building.Upkeep)} gold per turn."
                        : $"\nExpires: {Prerequisite(building.Expiration)}.");
            default:
                throw new ArgumentOutOfRangeException(nameof(topic));
        }
    }
}
