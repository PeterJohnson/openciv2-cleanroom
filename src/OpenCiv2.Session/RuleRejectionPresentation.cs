using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>Resolves only configured references in admitted own-player queries/results.
/// No world observation or hidden fact is attached to a failed condition.</summary>
public static class RuleRejectionPresentation
{
    public static string Describe(RuleRejection rejection, RuleTables rules, Func<UnitActionTextKind, UnitActionTextValues, string>? reader = null)
    {
        string Name(RuleReference reference) => reference.Kind switch
        {
            RuleReferenceKind.Advance => RuleText.Display(rules.Advances[reference.Index].Identity.Name),
            RuleReferenceKind.Building or RuleReferenceKind.BuildingPrerequisite => RuleText.Display(rules.Improvements[reference.Index].Identity.Name),
            RuleReferenceKind.Wonder => RuleText.Display(rules.Improvements[39 + reference.Index].Identity.Name),
            RuleReferenceKind.UnitType => RuleText.Display(rules.Units[reference.Index].Identity.Name),
            RuleReferenceKind.Government => RuleText.Display(rules.Governments[reference.Index].Identity.Name),
            RuleReferenceKind.UnitRole => ((RuleRole)reference.Index).ToString(),
            _ => rejection.RuleIdentity ?? UnitActionText.Read(reader, UnitActionTextKind.ConfiguredLocation, "the configured location")
        };
        if (rejection.Reference is { } reference)
        {
            string name = Name(reference);
            return rejection.Code switch
            {
                "requires_advance" => UnitActionText.Read(reader, UnitActionTextKind.RejectionRequiresAdvance, $"Requires {name}.", new(Name: name)),
                "already_building" => UnitActionText.Read(reader, UnitActionTextKind.RejectionAlreadyBuilding, $"{name} is already present in this city.", new(Name: name)),
                "excludes_building" => UnitActionText.Read(reader, UnitActionTextKind.RejectionExcludesBuilding, $"Cannot build while {name} is present in this city.", new(Name: name)),
                "excludes_wonder" => UnitActionText.Read(reader, UnitActionTextKind.RejectionExcludesWonder, $"Cannot build while {name} has an active effect.", new(Name: name)),
                "excludes_wonder_exists" => UnitActionText.Read(reader, UnitActionTextKind.RejectionExcludesWonderExists, $"Cannot build after {name} has been built.", new(Name: name)),
                "requires_building" => UnitActionText.Read(reader, UnitActionTextKind.RejectionRequiresBuilding, $"Requires {name} in this city.", new(Name: name)),
                "requires_building_advance" => (int)rules.Improvements[reference.Index].Prerequisite is >= 0 and var advance
                    ? UnitActionText.Read(reader, UnitActionTextKind.RequiresBuildingAdvance, $"Requires {RuleText.Display(rules.Advances[advance].Identity.Name)}, the prerequisite for {name}.", new(Advance: RuleText.Display(rules.Advances[advance].Identity.Name), Name: name))
                    : UnitActionText.Read(reader, UnitActionTextKind.BuildingAdvanceUnavailable, $"The prerequisite for {name} is unavailable.", new(Name: name)),
                "requires_unit_type" => UnitActionText.Read(reader, UnitActionTextKind.RejectionRequiresUnitType, $"Requires {name}.", new(Name: name)),
                "requires_unit_role" => UnitActionText.Read(reader, UnitActionTextKind.RequiresUnitRole, $"Requires a unit with the {name} role.", new(Name: UnitActionText.Role(reader, (RuleRole)reference.Index))),
                "requires_government" => UnitActionText.Read(reader, UnitActionTextKind.RejectionRequiresGovernment, $"Requires {name} government.", new(Name: name)),
                "requires_location" => UnitActionText.Read(reader, UnitActionTextKind.RejectionRequiresLocation, $"Requires {name}.", new(Name: name)),
                "requires_wonder" => UnitActionText.Read(reader, UnitActionTextKind.RejectionRequiresWonder, $"Requires the active effect of {name}.", new(Name: name)),
                "requires_wonder_exists" => UnitActionText.Read(reader, UnitActionTextKind.RejectionRequiresWonderExists, $"Requires {name} to have been built.", new(Name: name)),
                _ => UnitActionText.Read(reader, UnitActionTextKind.RuleUnavailable, "The configured rule does not permit this action.")
            };
        }
        return rejection.Code switch
        {
            "rule_hook" => UnitActionText.Read(reader, UnitActionTextKind.RejectionRuleHook, $"The configured requirement '{rejection.RuleIdentity}' is not met.", new(Name: rejection.RuleIdentity ?? "")),
            "cannot_improve" => UnitActionText.Read(reader, UnitActionTextKind.RejectionCannotImprove, "This terrain cannot receive that improvement."),
            "already_airbase" => UnitActionText.Read(reader, UnitActionTextKind.RejectionAlreadyAirbase, "An airbase is already present."),
            "already_fortress" => UnitActionText.Read(reader, UnitActionTextKind.RejectionAlreadyFortress, "A fortress is already present."),
            "already_railroad" => UnitActionText.Read(reader, UnitActionTextKind.RejectionAlreadyRailroad, "A railroad is already present."),
            "already_mining" => UnitActionText.Read(reader, UnitActionTextKind.RejectionAlreadyMining, "A mine is already present."),
            "no_water" => UnitActionText.Read(reader, UnitActionTextKind.RejectionNoWater, "No irrigation water is available."),
            "already_farmland" => UnitActionText.Read(reader, UnitActionTextKind.RejectionAlreadyFarmland, "Farmland is already present."),
            "no_pollution" => UnitActionText.Read(reader, UnitActionTextKind.RejectionNoPollution, "There is no pollution to clean."),
            _ => UnitActionText.Read(reader, UnitActionTextKind.RuleUnavailable, "The configured rule does not permit this action.")
        };
    }

    public static OwnedList<ValueSchema> Fields { get; } = new([
        new("reason", ValueKind.Text, false), new("rule", ValueKind.Text, false),
        new("reference_kind", ValueKind.Text, false), new("reference", Required: false), new("message", ValueKind.Text, false)]);

    public static OwnedList<NamedValue> Values(RuleRejection rejection, RuleTables rules, Func<UnitActionTextKind, UnitActionTextValues, string>? reader = null) => new([
        new("reason", new CommandValue.Text(rejection.Code)),
        new("rule", new CommandValue.Text(rejection.RuleIdentity ?? "")),
        new("reference_kind", new CommandValue.Text(rejection.Reference?.Kind.ToString() ?? "")),
        new("reference", new CommandValue.Integer(rejection.Reference?.Index ?? -1)),
        new("message", new CommandValue.Text(Describe(rejection, rules, reader)))]);
}
