using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public enum MovementLossSound { EngineSputter, JetSputter, Sinking }
public sealed record MovementLossNotice(UnitType Type, string Name, bool Sinking, int Viewer);
public interface ISpecialMovementEffects
{
    void Sound(MovementLossSound sound);
    void Redraw(MapPoint point);
    void Lost(MovementLossNotice notice);
}

/// <summary>U05 local finish-time basing/fuel and Coast-bound loss. Movement owns sequencing these
/// around hut/exploration/boarding; real basic versus cargo-aware lifecycle children remain distinct.</summary>
public sealed partial class SpecialMovementFinish(GameState world, RuleTables rules, StackOperations stacks,
    GameplayRandom random, CivilizationElimination lifecycle, UnitLoss loss, EspionageIncidents incidents, ISpecialMovementEffects effects)
{
    private GameState World => world;
    private ref Unit Unit(int slot) => ref world.Entities.Units.Storage[slot];
    public Operation BeginAircraft(MovementContinuation movement, MapPoint destination, string call) => new(this, movement, destination, 0, false, call);
    public Operation BeginCoastBound(MovementContinuation movement, int owner, MapPoint destination, string call) => new(this, movement, destination, owner, true, call);
    private bool Aircraft(MovementContinuation movement, MapPoint destination)
    {
        int slot = movement.Unit.Value;
        movement.WorkFlag = world.Map.CityOwner(destination) is not null || world.Map.AirbaseOwner(destination) is not null;
        if (!movement.WorkFlag)
        {
            for (int current = stacks.First(slot); current >= 0; current = stacks.Next(current))
            {
                var abilities = rules.Units[Unit(current).Type.Value].Abilities;
                if (abilities.CarryAircraft || abilities.Submarine && rules.Units[Unit(slot).Type.Value].Abilities.DestroyedAfterAttack)
                { movement.WorkFlag = true; break; }
            }
        }
        if (movement.WorkFlag && rules.Units[Unit(slot).Type.Value].Range == 1
            && UnitMovement.Left(world, rules, Unit(slot)) != 0 && movement.AttackDone)
        { movement.WorkFlag = false; }
        if (movement.WorkFlag)
        {
            Unit(slot).Counter = 0;
            UnitMovement.Exhaust(world, rules, ref Unit(slot));
            if (world.RemoteEntities == null)
            { stacks.MoveToBottom(slot, true); }
            return false;
        }
        if (rules.Units[Unit(slot).Type.Value].Range == 0 || UnitMovement.Left(world, rules, Unit(slot)) != 0)
        { return false; }
        Unit(slot).Counter = unchecked((byte)(Unit(slot).Counter + 1));
        return unchecked((sbyte)Unit(slot).Counter) >= unchecked((sbyte)rules.Units[Unit(slot).Type.Value].Range);
    }
    private void RedrawBase(Operation operation, MapPoint destination)
    {
        operation.Present(() => effects.Redraw(destination));
        world.NetworkMovement?.DrawSquare(destination);
    }

    private bool Coast(MovementContinuation movement, int owner, MapPoint destination, string call)
    {
        int slot = movement.Unit.Value;
        if (!rules.Units[Unit(slot).Type.Value].Abilities.CoastBound || !movement.LocalHuman
            || UnitMovement.Left(world, rules, Unit(slot)) != 0 || BuildingQueries.HasWonder(world, rules, owner, WonderIds.Lighthouse))
        { return false; }
        int odds = rules.Cosmic.TriremeLossDenominator;
        if (CivilizationKnowledge.KnowsAdvance(world.Civilizations, owner, AdvanceIds.Seafaring))
        { odds = Math.Max(2, odds * 2); }
        if (CivilizationKnowledge.KnowsAdvance(world.Civilizations, owner, AdvanceIds.Navigation))
        { odds *= 2; }
        int roll = unchecked(odds - 1) < 1 ? 0 : random.PrimaryModulo(new ChoiceKey("U05.coast-loss", call), odds);
        if (roll != 0)
        { return false; }
        movement.WorkFlag = false;
        for (int i = 0; i <= MapLimits.Directions; ++i)
        {
            var point = i == MapLimits.Directions ? destination
                : MapNeighborhoods.Offset(world.Map.Geometry, destination, MapNeighborhoods.Directions[i], world.Globals.Rules.FlatWorld);
            if (world.Map.Geometry.InBounds(point) && !world.Map.TileAt(point).Ocean)
            { movement.WorkFlag = true; return false; }
        }
        return true;
    }
    private CivilizationElimination.Operation BeginLoss(int slot, bool coast, string call) => coast
        ? lifecycle.BeginEraseCargo(loss, slot, call + "/loss", incidents)
        : lifecycle.BeginDelete(slot, true, call + "/loss", incidents);
    private void LossSound(Operation operation, int slot, bool coast) => operation.Present(() =>
        effects.Sound(coast ? MovementLossSound.Sinking : Unit(slot).Type.Value < 30 ? MovementLossSound.EngineSputter : MovementLossSound.JetSputter));
    private void CompleteLoss(Operation operation, MovementContinuation movement, UnitType type, bool coast)
    {
        operation.Present(() => effects.Redraw(movement.Origin));
        world.NetworkMovement?.DrawArea(movement.Origin);
        if (movement.LocalHuman)
        { effects.Lost(new(type, rules.Units[type.Value].Identity.Name, coast, world.Multiplayer.LocalHuman)); }
    }
}
