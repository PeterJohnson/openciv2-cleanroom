using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public sealed record MovementFinishInputs(bool OrdinaryArrival, bool OriginOcean, bool HasHut, bool Boarding,
    int PriorResult, bool LocalSeen, bool Unanimated, int CaptureNumber);
public abstract record MovementCompletionDecision
{
    public sealed record Contact(DiplomaticContactDecision Decision) : MovementCompletionDecision;
    public sealed record Capture(CityCaptureDecision Decision) : MovementCompletionDecision;
    public sealed record Lifecycle(LifecycleDecision Decision) : MovementCompletionDecision;
    public sealed record Hut(HutCityVisit Visit) : MovementCompletionDecision;
    public sealed record Grant(ResearchGrantDecision Decision) : MovementCompletionDecision;
    public sealed record LongMove(LongMoveQuestion Question) : MovementCompletionDecision;
}
public sealed record MovementCompletionServices(CityCapture Capture, UnitRevelation Revelation,
    SpecialMovementFinish Special, HutEntry Huts, TransportMovement Transport, LongMove LongMove);
public interface IMovementCompletionEffects
{
    void CityUnitsChanged(UnitTarget unit, MapPoint oldPosition);
    /// <summary>Optional cosmetic delay; skip when Shift is pressed. Does not admit a gameplay interleaving.</summary>
    void PauseEnemyMovement(int ticks);
}

/// <summary>U02 local ordinary arrival, common finish and cleanup with actual gameplay children.
/// The dispatcher admits/relocates or supplies the combat/negative-direction finish route.</summary>
public sealed partial class MovementCompletion(GameState world, RuleTables rules, StackOperations stacks,
    MovementCompletionServices services, IMovementCompletionEffects effects)
{
    private GameState World => world;
    private ref Unit Unit(UnitSlot slot) => ref world.Entities.Units.At(slot);
    private UnitRule Rule(UnitSlot slot) => rules.Units[Unit(slot).Type.Value];
    public Operation Begin(MovementContinuation movement, MovementStep step, MovementFinishInputs inputs, string call) => new(this, movement, step, inputs, call);
    private RuleTables Rules => rules;
    private StackOperations Stacks => stacks;
    private MovementCompletionServices Services => services;
    private IMovementCompletionEffects Effects => effects;
}
