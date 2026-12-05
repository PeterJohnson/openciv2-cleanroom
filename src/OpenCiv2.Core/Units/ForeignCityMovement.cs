using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public sealed record OccupationDenied(int Recipient, UnitTarget Unit, string UnitName);
public abstract record ForeignCityDecision
{
    public sealed record Attack(AttackWarning Warning) : ForeignCityDecision;
    public sealed record Lifecycle(LifecycleDecision Decision) : ForeignCityDecision;
}
public sealed record ForeignCityResult(bool Proceed, int Value);
public interface IForeignCityEffects
{
    void CannotOccupy(OccupationDenied notice);
    void Redraw(MapPoint point);
}

/// <summary>U02 foreign-city admission after landfall. Actual U07 delivery and cargo-aware
/// intercepted loss are distinct from U06 combat delivery. The outer dispatcher owns cleanup.</summary>
public sealed partial class ForeignCityMovement(GameState world, RuleTables rules, AttackConfirmation confirmation,
    NuclearEffects nuclear, CivilizationElimination lifecycle, UnitLoss loss, EspionageIncidents incidents, IForeignCityEffects effects)
{
    private GameState World => world;
    private ref Unit Unit(UnitSlot slot) => ref world.Entities.Units.At(slot);
    private UnitRule Rule(UnitSlot slot) => rules.Units[Unit(slot).Type.Value];
    public Operation Begin(UnitSlot original, MovementContinuation movement, MovementStep step, string call) => new(this, original, movement, step, call);

    private AttackConfirmation Confirmation => confirmation;
    private NuclearEffects Nuclear => nuclear;
    private IForeignCityEffects Effects => effects;
    private CivilizationElimination.Operation BeginLoss(int unit, string call) => lifecycle.BeginDestroy(loss, unit, call, incidents);
    private CivilizationElimination.Operation RestoreLoss(CivilizationEliminationState saved,
        Func<CivilizationCreationState, CivilizationCreation>? restoreCreation) =>
        lifecycle.Restore(saved, incidents, loss, restoreCreation: restoreCreation);
}
