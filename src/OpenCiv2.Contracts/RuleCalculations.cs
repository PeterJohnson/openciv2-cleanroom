using OpenCiv2.Base;

namespace OpenCiv2.Contracts;

public enum RuleCalculationSite { BuildingUpkeep, CityBuildingContent, CityHappiness }

public sealed record RuleCalculationSignature(string Id, RuleCalculationSite Site, string Export,
    OwnedList<RuleHookField> Fields);

/// <summary>Finite calculation capability. Inputs are read lazily; builtin bypasses this
/// replacement and may retain the owning calculation's effects. No world references cross the adapter.</summary>
public interface IRuleCalculationProgram
{
    RuleCalculationSignature Signature { get; }
    OwnedList<int> Invoke(Func<int, RuleHookValue> read, Func<OwnedList<int>> builtin,
        CancellationToken cancellationToken = default);
}

public interface IRuleCalculationCompiler
{
    string CalculationProfile { get; }
    string Identity { get; }
    IRuleCalculationProgram CompileCalculation(RuleCalculationSignature signature, string source);
}

public static class RuleCalculationApi
{
    public const string Version = "openciv2-rule-calculations/1";
    public const string Profile = "openciv2-calculation-lua/1";
    public static string Name(RuleCalculationSite site) => site switch
    {
        RuleCalculationSite.BuildingUpkeep => "building.upkeep",
        RuleCalculationSite.CityBuildingContent => "city.building-content",
        RuleCalculationSite.CityHappiness => "city.happiness",
        _ => throw new ArgumentOutOfRangeException(nameof(site))
    };
    public static int ResultCount(RuleCalculationSite site) => site switch
    {
        RuleCalculationSite.BuildingUpkeep => 1,
        RuleCalculationSite.CityBuildingContent => 2, // Facility-stage and final wonder-stage content.
        RuleCalculationSite.CityHappiness => 19, // Happy, unhappy, excess, martial law; three five-stage histories.
        _ => throw new ArgumentOutOfRangeException(nameof(site))
    };
}
