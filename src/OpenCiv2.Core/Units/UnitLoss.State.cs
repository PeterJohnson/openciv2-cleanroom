using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public enum UnitLossKind { Stack, Cargo, Destroy }
public enum UnitLossPhase { Initial, StackDeletion, CargoStack, CargoDeletion, DestroyCargo, Completed }
/// <summary>U01 §6 retained successor, captured location and actual deletion child.</summary>
public sealed record UnitLossState(UnitLossKind Kind, int Slot, bool Sync, UnitLossPhase Phase = UnitLossPhase.Initial,
    MapPoint Position = default, int Next = -1, bool AtSea = false,
    UnitDeletionCheckpoint? Deletion = null, UnitLossState? Child = null);

public sealed partial class UnitLoss
{
    private GameState World => world;
    private RuleTables Rules => rules;
    private StackOperations Stacks => stacks;
    private UnitCargo Cargo => cargo;
    private UnitDeletion Deletion => deletion;
    private IUnitLossEffects Effects => effects;
    public Operation BeginEraseStack(int slot, bool sync) => new(this, new(UnitLossKind.Stack, slot, sync));
    public Operation BeginEraseWithCargo(int slot, bool sync) => new(this, new(UnitLossKind.Cargo, slot, sync));
    public Operation BeginDestroyAndRedraw(int slot, bool sync) => new(this, new(UnitLossKind.Destroy, slot, sync));
    public Operation Restore(UnitLossState saved) { ValidateState(saved); return new(this, saved); }
    public static void ValidateState(UnitLossState saved) => ValidateState(saved, 0);
    private static void ValidateState(UnitLossState saved, int depth)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (depth > 2 || !Enum.IsDefined(saved.Kind) || !Enum.IsDefined(saved.Phase) || saved.Slot >= EntityLimits.Units
            || saved.Kind != UnitLossKind.Stack && saved.Slot < 0)
        { throw new ArgumentException("Invalid unit loss checkpoint"); }
        bool idle = saved.Phase is UnitLossPhase.Initial or UnitLossPhase.Completed;
        bool deletionPhase = saved.Phase is UnitLossPhase.StackDeletion or UnitLossPhase.CargoDeletion;
        bool childPhase = saved.Phase is UnitLossPhase.CargoStack or UnitLossPhase.DestroyCargo;
        if (deletionPhase != (saved.Deletion is not null) || childPhase != (saved.Child is not null) || !idle && saved.Slot < 0
            || idle && (saved.Position != default || saved.Next != -1 || saved.AtSea)
            || saved.Phase != UnitLossPhase.StackDeletion && saved.Next != -1
            || saved.Phase != UnitLossPhase.CargoStack && saved.AtSea
            || saved.Phase == UnitLossPhase.StackDeletion && (saved.Kind != UnitLossKind.Stack || saved.Position != default || saved.Next >= EntityLimits.Units)
            || saved.Phase is UnitLossPhase.CargoDeletion or UnitLossPhase.CargoStack && saved.Kind != UnitLossKind.Cargo
            || saved.Phase == UnitLossPhase.DestroyCargo && saved.Kind != UnitLossKind.Destroy)
        { throw new ArgumentException("Unit loss phase and child disagree"); }
        if (saved.Deletion is { } basic)
        {
            UnitDeletion.ValidateState(basic);
            if (basic.Phase != UnitDeletionPhase.AfterCheck || basic.Notify
                || saved.Phase == UnitLossPhase.CargoDeletion && (basic.Slot != saved.Slot || basic.Position != saved.Position))
            { throw new ArgumentException("Unit loss deletion child disagrees"); }
        }
        if (saved.Child is { } child)
        {
            ValidateState(child, depth + 1);
            if (child.Kind != (saved.Phase == UnitLossPhase.CargoStack ? UnitLossKind.Stack : UnitLossKind.Cargo)
                || child.Sync || child.Slot != saved.Slot || child.Phase is UnitLossPhase.Initial or UnitLossPhase.Completed
                || saved.Phase == UnitLossPhase.DestroyCargo && child.Position != saved.Position)
            { throw new ArgumentException("Unit loss nested child disagrees"); }
        }
    }
    public sealed class Operation : IDisposable
    {
        private readonly UnitLoss parent;
        private UnitLossState state;
        private UnitDeletion.Operation? deletion;
        private Operation? child;
        private bool disposed, faulted, advancing;
        internal Operation(UnitLoss parent, UnitLossState saved)
        {
            this.parent = parent;
            state = saved with { Deletion = null, Child = null };
            if (saved.Deletion is { } basic)
            { deletion = parent.Deletion.Restore(basic); }
            if (saved.Child is { } nested)
            { child = parent.Restore(nested); }
        }
        internal int First => parent.Stacks.First(state.Slot);
        internal int Next(int member) => parent.Stacks.Next(member);
        public bool Completed => state.Phase == UnitLossPhase.Completed;
        public CivilizationCheck? Pending => deletion?.Pending ?? child?.Pending;
        public bool CanCapture => !disposed && !faulted && !advancing && state.Slot < EntityLimits.Units
            && (state.Kind == UnitLossKind.Stack || state.Slot >= 0) && (deletion?.CanCapture ?? true) && (child?.CanCapture ?? true);
        public UnitLossState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Unit loss has no checkpoint boundary"); }
            var saved = state with { Deletion = deletion?.Capture(), Child = child?.Capture() };
            ValidateState(saved);
            return saved;
        }
        /// <summary>Advance only after the previously returned civilization check has finished.</summary>
        public CivilizationCheck? Advance()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("Failed or executing unit loss cannot advance"); }
            if (Completed)
            { return null; }
            advancing = true;
            try
            {
                if (state.Phase == UnitLossPhase.Initial)
                { Start(); }
                while (!Completed)
                {
                    if (deletion is not null)
                    {
                        if (deletion.Advance() is { } check)
                        { return check; }
                        deletion.Dispose();
                        deletion = null;
                    }
                    if (child is not null)
                    {
                        if (child.Advance() is { } check)
                        { return check; }
                        child.Dispose();
                        child = null;
                    }
                    switch (state.Phase)
                    {
                        case UnitLossPhase.StackDeletion:
                            NextStack(state.Next);
                            break;
                        case UnitLossPhase.CargoStack:
                            if (state.AtSea)
                            { parent.Effects.UnitsChangedAt(state.Position); }
                            FinishCargo();
                            break;
                        case UnitLossPhase.CargoDeletion:
                            FinishCargo();
                            break;
                        case UnitLossPhase.DestroyCargo:
                            if (parent.World.Map.Geometry.InBounds(state.Position))
                            { parent.Effects.RedrawTile(state.Position); }
                            parent.Synchronize(state.Sync, state.Position);
                            parent.World.UnitDeletion.DestroyActive = false;
                            Finish();
                            break;
                        default:
                            throw new InvalidOperationException("Invalid unit loss phase");
                    }
                }
                return null;
            }
            catch { faulted = true; deletion?.Dispose(); child?.Dispose(); throw; }
            finally { advancing = false; }
        }
        private void Start()
        {
            parent.Authority();
            if (state.Kind == UnitLossKind.Stack)
            { NextStack(parent.Stacks.First(state.Slot)); return; }
            if (state.Kind == UnitLossKind.Destroy)
            {
                parent.World.UnitDeletion.DestroyActive = true;
                state = state with { Phase = UnitLossPhase.DestroyCargo, Position = parent.World.Entities.Units.Storage[state.Slot].Position };
                child = parent.BeginEraseWithCargo(state.Slot, false);
                return;
            }
            parent.World.UnitDeletion.CargoActive = true;
            ref var unit = ref parent.World.Entities.Units.Storage[state.Slot];
            state = state with { Position = unit.Position };
            bool atSea = false, lifted = false;
            if (parent.Rules.Units[unit.Type.Value].Domain == RuleDomain.Sea)
            {
                if (parent.World.Map.Geometry.InBounds(state.Position))
                { atSea = parent.World.Map.TileAt(state.Position).Ocean; }
                else if (state.Position.X == UnitStaging.Lifted(unchecked((sbyte)unit.Owner.Value)).X)
                { lifted = true; }
                else
                { atSea = true; }
            }
            if (atSea || lifted)
            {
                if (atSea)
                { parent.Cargo.Gather(state.Slot, false, false); }
                state = state with { Phase = UnitLossPhase.CargoStack, AtSea = atSea };
                child = parent.BeginEraseStack(state.Slot, false);
            }
            else
            {
                state = state with { Phase = UnitLossPhase.CargoDeletion };
                deletion = parent.Deletion.BeginErase(state.Slot, false);
            }
        }
        private void NextStack(int current)
        {
            if (current < 0)
            { parent.Synchronize(state.Sync); Finish(); return; }
            state = state with { Phase = UnitLossPhase.StackDeletion, Next = parent.Stacks.Next(current) };
            deletion = parent.Deletion.BeginErase(current, false);
        }
        private void FinishCargo()
        { parent.Synchronize(state.Sync); parent.World.UnitDeletion.CargoActive = false; Finish(); }
        private void Finish() => state = new(state.Kind, state.Slot, state.Sync, UnitLossPhase.Completed);
        public void Dispose() { if (disposed) { return; } disposed = true; deletion?.Dispose(); child?.Dispose(); }
    }
}
