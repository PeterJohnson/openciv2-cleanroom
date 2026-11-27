namespace OpenCiv2.Contracts;

/// <summary>Configured rule identity and semantic reason, never hidden observed values.
/// Presentation resolves identities through the caller's admitted rule catalog.</summary>
public sealed record RuleRejection(string Code, string? RuleIdentity = null)
{
    public RuleReference? Reference { get; init; }
}
public enum RuleReferenceKind { Advance, Building, BuildingPrerequisite, Wonder, UnitType, UnitRole, Government, Location }
public readonly record struct RuleReference(RuleReferenceKind Kind, int Index);
