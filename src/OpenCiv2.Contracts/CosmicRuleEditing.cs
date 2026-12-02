namespace OpenCiv2.Contracts;

/// <summary>Named S04 cosmic choices. Classic field order belongs to Formats.</summary>
public enum CosmicRuleParameter
{
    RoadMovementMultiplier,
    TriremeLossDenominator,
    FoodPerCitizen,
    FoodBoxRows,
    ShieldBoxRows,
    SettlerFoodLowGovernment,
    SettlerFoodHighGovernment,
    UnhappinessCitySize,
    UnhappinessEmpireSize,
    AqueductSize,
    SewerSize,
    TechnologyCostParadigm,
    TransformationWork,
    MonarchyFreeSupport,
    CommunismFreeSupport,
    FundamentalismFreeSupport,
    CommunismPalaceDistance,
    FundamentalismScienceLossPercent,
    ProductionSwitchLossPercent,
    ParadropRange,
    SpaceshipMassThrustParadigm,
    FundamentalismScienceCapTenths,
}

public enum CosmicRuleEditKind { Begin, Value, Cancel, Finish }
public sealed record CosmicRuleEdit(CosmicRuleEditKind Kind, ulong Revision, ulong Session = 0,
    CosmicRuleParameter? Parameter = null, int? Value = null, string? Language = null);
public sealed record CosmicRuleRow(CosmicRuleParameter Parameter, string? Description, int Saved, int Value, int Minimum, int Maximum);
public sealed record CosmicRuleInspection(ulong Revision, ulong Session, bool Open,
    OpenCiv2.Base.OwnedList<CosmicRuleRow> Rows, RuleFileContext? Files);
public sealed record CosmicRuleResult(InputReceipt Receipt, ulong Session, bool Open, bool? Exported, bool HomeBackup);

/// <summary>Trusted S04 host port. Exporting this draft does not change live parameters.</summary>
public interface ICosmicRuleEditor
{
    CosmicRuleInspection? Inspect();
    CosmicRuleResult Apply(CosmicRuleEdit edit);
}
