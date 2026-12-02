using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Core;

public sealed record CosmicRuleDraftRow(CosmicRuleParameter Parameter, int Saved, int Value, int Minimum, int Maximum);

/// <summary>S04 §7. Resource-loaded defaults are separate from saved live values.
/// Finish returns the export draft; neither Finish nor Cancel publishes live rules.</summary>
public sealed class CosmicRuleEditor
{
    public CosmicRules Saved { get; }
    public CosmicRules Draft { get; private set; }
    public bool IsOpen { get; private set; } = true;

    public CosmicRuleEditor(CosmicRules live, CosmicRules defaults)
    {
        ArgumentNullException.ThrowIfNull(live);
        ArgumentNullException.ThrowIfNull(defaults);
        Saved = live;
        Draft = defaults;
    }
    public CosmicRuleDraftRow Read(CosmicRuleParameter parameter)
    {
        var (minimum, maximum) = Bounds(parameter);
        return new(parameter, Value(Saved, parameter), Value(Draft, parameter), minimum, maximum);
    }
    public int SetValue(CosmicRuleParameter parameter, int value)
    {
        RequireOpen();
        var (minimum, maximum) = Bounds(parameter);
        byte clamped = (byte)Math.Clamp(value, minimum, maximum);
        Draft = parameter switch
        {
            CosmicRuleParameter.RoadMovementMultiplier => Draft with { RoadMovementMultiplier = clamped },
            CosmicRuleParameter.TriremeLossDenominator => Draft with { TriremeLossDenominator = clamped },
            CosmicRuleParameter.FoodPerCitizen => Draft with { FoodPerCitizen = clamped },
            CosmicRuleParameter.FoodBoxRows => Draft with { FoodBoxRows = clamped },
            CosmicRuleParameter.ShieldBoxRows => Draft with { ShieldBoxRows = clamped },
            CosmicRuleParameter.SettlerFoodLowGovernment => Draft with { SettlerFoodLowGovernment = clamped },
            CosmicRuleParameter.SettlerFoodHighGovernment => Draft with { SettlerFoodHighGovernment = clamped },
            CosmicRuleParameter.UnhappinessCitySize => Draft with { UnhappinessCitySize = clamped },
            CosmicRuleParameter.UnhappinessEmpireSize => Draft with { UnhappinessEmpireSize = clamped },
            CosmicRuleParameter.AqueductSize => Draft with { AqueductSize = clamped },
            CosmicRuleParameter.SewerSize => Draft with { SewerSize = clamped },
            CosmicRuleParameter.TechnologyCostParadigm => Draft with { TechnologyCostParadigm = clamped },
            CosmicRuleParameter.TransformationWork => Draft with { TransformationWork = clamped },
            CosmicRuleParameter.MonarchyFreeSupport => Draft with { MonarchyFreeSupport = clamped },
            CosmicRuleParameter.CommunismFreeSupport => Draft with { CommunismFreeSupport = clamped },
            CosmicRuleParameter.FundamentalismFreeSupport => Draft with { FundamentalismFreeSupport = clamped },
            CosmicRuleParameter.CommunismPalaceDistance => Draft with { CommunismPalaceDistance = clamped },
            CosmicRuleParameter.FundamentalismScienceLossPercent => Draft with { FundamentalismScienceLossPercent = clamped },
            CosmicRuleParameter.ProductionSwitchLossPercent => Draft with { ProductionSwitchLossPercent = clamped },
            CosmicRuleParameter.ParadropRange => Draft with { ParadropRange = clamped },
            CosmicRuleParameter.SpaceshipMassThrustParadigm => Draft with { SpaceshipMassThrustParadigm = clamped },
            CosmicRuleParameter.FundamentalismScienceCapTenths => Draft with { FundamentalismScienceCapTenths = clamped },
            _ => throw new ArgumentOutOfRangeException(nameof(parameter))
        };
        return clamped;
    }
    public CosmicRules Finish()
    { RequireOpen(); IsOpen = false; return Draft; }
    public void Cancel()
    { RequireOpen(); IsOpen = false; }
    private void RequireOpen()
    { if (!IsOpen) { throw new InvalidOperationException("Cosmic rule draft is closed"); } }
    private static (int Minimum, int Maximum) Bounds(CosmicRuleParameter parameter) => parameter switch
    {
        CosmicRuleParameter.RoadMovementMultiplier => (1, 10),
        CosmicRuleParameter.TriremeLossDenominator => (1, 100),
        CosmicRuleParameter.FoodPerCitizen => (0, 10),
        CosmicRuleParameter.FoodBoxRows => (4, 20),
        CosmicRuleParameter.ShieldBoxRows => (4, 20),
        CosmicRuleParameter.SettlerFoodLowGovernment => (0, 10),
        CosmicRuleParameter.SettlerFoodHighGovernment => (0, 10),
        CosmicRuleParameter.UnhappinessCitySize => (4, 12),
        CosmicRuleParameter.UnhappinessEmpireSize => (10, 100),
        CosmicRuleParameter.AqueductSize => (4, 50),
        CosmicRuleParameter.SewerSize => (4, 50),
        CosmicRuleParameter.TechnologyCostParadigm => (3, 10),
        CosmicRuleParameter.TransformationWork => (5, 100),
        CosmicRuleParameter.MonarchyFreeSupport => (0, 8),
        CosmicRuleParameter.CommunismFreeSupport => (0, 8),
        CosmicRuleParameter.FundamentalismFreeSupport => (0, 8),
        CosmicRuleParameter.CommunismPalaceDistance => (1, 20),
        CosmicRuleParameter.FundamentalismScienceLossPercent => (0, 100),
        CosmicRuleParameter.ProductionSwitchLossPercent => (0, 100),
        CosmicRuleParameter.ParadropRange => (4, 100),
        CosmicRuleParameter.SpaceshipMassThrustParadigm => (25, 200),
        CosmicRuleParameter.FundamentalismScienceCapTenths => (0, 10),
        _ => throw new ArgumentOutOfRangeException(nameof(parameter))
    };
    private static byte Value(CosmicRules rules, CosmicRuleParameter parameter) => parameter switch
    {
        CosmicRuleParameter.RoadMovementMultiplier => rules.RoadMovementMultiplier,
        CosmicRuleParameter.TriremeLossDenominator => rules.TriremeLossDenominator,
        CosmicRuleParameter.FoodPerCitizen => rules.FoodPerCitizen,
        CosmicRuleParameter.FoodBoxRows => rules.FoodBoxRows,
        CosmicRuleParameter.ShieldBoxRows => rules.ShieldBoxRows,
        CosmicRuleParameter.SettlerFoodLowGovernment => rules.SettlerFoodLowGovernment,
        CosmicRuleParameter.SettlerFoodHighGovernment => rules.SettlerFoodHighGovernment,
        CosmicRuleParameter.UnhappinessCitySize => rules.UnhappinessCitySize,
        CosmicRuleParameter.UnhappinessEmpireSize => rules.UnhappinessEmpireSize,
        CosmicRuleParameter.AqueductSize => rules.AqueductSize,
        CosmicRuleParameter.SewerSize => rules.SewerSize,
        CosmicRuleParameter.TechnologyCostParadigm => rules.TechnologyCostParadigm,
        CosmicRuleParameter.TransformationWork => rules.TransformationWork,
        CosmicRuleParameter.MonarchyFreeSupport => rules.MonarchyFreeSupport,
        CosmicRuleParameter.CommunismFreeSupport => rules.CommunismFreeSupport,
        CosmicRuleParameter.FundamentalismFreeSupport => rules.FundamentalismFreeSupport,
        CosmicRuleParameter.CommunismPalaceDistance => rules.CommunismPalaceDistance,
        CosmicRuleParameter.FundamentalismScienceLossPercent => rules.FundamentalismScienceLossPercent,
        CosmicRuleParameter.ProductionSwitchLossPercent => rules.ProductionSwitchLossPercent,
        CosmicRuleParameter.ParadropRange => rules.ParadropRange,
        CosmicRuleParameter.SpaceshipMassThrustParadigm => rules.SpaceshipMassThrustParadigm,
        CosmicRuleParameter.FundamentalismScienceCapTenths => rules.FundamentalismScienceCapTenths,
        _ => throw new ArgumentOutOfRangeException(nameof(parameter))
    };
}
