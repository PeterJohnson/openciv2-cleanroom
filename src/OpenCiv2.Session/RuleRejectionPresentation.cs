using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Session;

/// <summary>Resolves only configured references in admitted own-player queries/results.
/// No world observation or hidden fact is attached to a failed condition.</summary>
public static class RuleRejectionPresentation
{
    public static string Describe(RuleRejection rejection, RuleTables rules)
    {
        string Name(RuleReference reference) => reference.Kind switch
        {
            RuleReferenceKind.Advance => RuleText.Display(rules.Advances[reference.Index].Identity.Name),
            RuleReferenceKind.Building or RuleReferenceKind.BuildingPrerequisite => RuleText.Display(rules.Improvements[reference.Index].Identity.Name),
            RuleReferenceKind.Wonder => RuleText.Display(rules.Improvements[39 + reference.Index].Identity.Name),
            RuleReferenceKind.UnitType => RuleText.Display(rules.Units[reference.Index].Identity.Name),
            RuleReferenceKind.Government => RuleText.Display(rules.Governments[reference.Index].Identity.Name),
            RuleReferenceKind.UnitRole => ((RuleRole)reference.Index).ToString(),
            _ => rejection.RuleIdentity ?? "the configured location"
        };
        if (rejection.Reference is { } reference)
        {
            string name = Name(reference);
            return rejection.Code switch
            {
                "requires_advance" => $"Requires {name}.",
                "already_building" => $"{name} is already present in this city.",
                "excludes_building" => $"Cannot build while {name} is present in this city.",
                "excludes_wonder" => $"Cannot build while {name} has an active effect.",
                "excludes_wonder_exists" => $"Cannot build after {name} has been built.",
                "requires_building" => $"Requires {name} in this city.",
                "requires_building_advance" => (int)rules.Improvements[reference.Index].Prerequisite is >= 0 and var advance
                    ? $"Requires {RuleText.Display(rules.Advances[advance].Identity.Name)}, the prerequisite for {name}."
                    : $"The prerequisite for {name} is unavailable.",
                "requires_unit_type" => $"Requires {name}.",
                "requires_unit_role" => $"Requires a unit with the {name} role.",
                "requires_government" => $"Requires {name} government.",
                "requires_location" => $"Requires {name}.",
                "requires_wonder" => $"Requires the active effect of {name}.",
                "requires_wonder_exists" => $"Requires {name} to have been built.",
                _ => "The configured rule does not permit this action."
            };
        }
        return rejection.Code switch
        {
            "rule_hook" => $"The configured requirement '{rejection.RuleIdentity}' is not met.",
            "cannot_improve" => "This terrain cannot receive that improvement.",
            "already_airbase" => "An airbase is already present.",
            "already_fortress" => "A fortress is already present.",
            "already_railroad" => "A railroad is already present.",
            "already_mining" => "A mine is already present.",
            "no_water" => "No irrigation water is available.",
            "already_farmland" => "Farmland is already present.",
            "no_pollution" => "There is no pollution to clean.",
            _ => "The configured rule does not permit this action."
        };
    }

    public static OwnedList<ValueSchema> Fields { get; } = new([
        new("reason", ValueKind.Text, false), new("rule", ValueKind.Text, false),
        new("reference_kind", ValueKind.Text, false), new("reference", Required: false), new("message", ValueKind.Text, false)]);

    public static OwnedList<NamedValue> Values(RuleRejection rejection, RuleTables rules) => new([
        new("reason", new CommandValue.Text(rejection.Code)),
        new("rule", new CommandValue.Text(rejection.RuleIdentity ?? "")),
        new("reference_kind", new CommandValue.Text(rejection.Reference?.Kind.ToString() ?? "")),
        new("reference", new CommandValue.Integer(rejection.Reference?.Index ?? -1)),
        new("message", new CommandValue.Text(Describe(rejection, rules)))]);
}
