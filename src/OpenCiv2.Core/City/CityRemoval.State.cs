using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core.City;

public enum CityRemovalPhase { Initial, SupportedUnits, Completed }
/// <summary>C01/C09: retained city prefix and actual U01 child; restart the unit scan from its live bound after the child.</summary>
public sealed record CityRemovalState(int Slot, bool Delete, int? OldOwner = null,
    CityRemovalPhase Phase = CityRemovalPhase.Initial, CityTarget? Target = null, MapPoint Position = default,
    int Owner = 0, int Unit = -1, UnitLossState? Loss = null);

public sealed partial class CityRemoval
{
    private GameState World => world;
    private RuleTables Rules => rules;
    private StackOperations Stacks => stacks;
    private UnitLoss Loss => loss;
    public Operation BeginDelete(int slot) => new(this, new(slot, true));
    public Operation BeginSupportedUnits(int slot, int? oldOwner = null) => new(this, new(slot, false, oldOwner));
    public Operation Restore(CityRemovalState saved) { ValidateState(saved); return new(this, saved); }
    public static void ValidateState(CityRemovalState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        bool pending = saved.Phase == CityRemovalPhase.SupportedUnits;
        if (saved.Slot >= EntityLimits.Cities || !Enum.IsDefined(saved.Phase)
            || saved.OldOwner is < 0 or >= EntityLimits.Civilizations || saved.Delete && saved.OldOwner is not null
            || pending != (saved.Loss is not null) || pending && (saved.Slot < 0 || saved.Unit is < 0 or >= EntityLimits.Units)
            || !pending && saved.Unit != -1
            || (pending && saved.Delete) != (saved.Target is not null)
            || !(pending && saved.Delete) && (saved.Position != default || saved.Owner != 0))
        { throw new ArgumentException("Invalid city removal checkpoint"); }
        if (saved.Target is { } target && (target.Slot.Value != saved.Slot || !target.Token.Occupied
            || saved.Owner is < 0 or >= EntityLimits.Civilizations))
        { throw new ArgumentException("City removal retained target disagrees"); }
        if (saved.Loss is { } child)
        {
            UnitLoss.ValidateState(child);
            if (child.Kind != UnitLossKind.Destroy || child.Slot != saved.Unit || !child.Sync || child.Phase != UnitLossPhase.DestroyCargo)
            { throw new ArgumentException("City removal unit child disagrees"); }
        }
    }
    public sealed class Operation : IDisposable
    {
        private readonly CityRemoval parent;
        private CityRemovalState state;
        private UnitLoss.Operation? child;
        private bool disposed, faulted, advancing;
        internal Operation(CityRemoval parent, CityRemovalState saved)
        {
            this.parent = parent;
            state = saved with { Loss = null };
            if (saved.Loss is { } loss)
            { child = parent.Loss.Restore(loss); }
        }
        public bool Completed => state.Phase == CityRemovalPhase.Completed;
        public CivilizationCheck? Pending => child?.Pending;
        public bool CanCapture => !disposed && !faulted && !advancing && state.Slot < EntityLimits.Cities
            && state.OldOwner is not (< 0 or >= EntityLimits.Civilizations) && (child?.CanCapture ?? true);
        public CityRemovalState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("City removal has no checkpoint boundary"); }
            var saved = state with { Loss = child?.Capture() };
            ValidateState(saved);
            return saved;
        }
        /// <summary>Advance only after the previously returned civilization check has finished.</summary>
        public CivilizationCheck? Advance()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("Failed or executing city removal cannot advance"); }
            if (Completed)
            { return null; }
            advancing = true;
            try
            {
                if (state.Phase == CityRemovalPhase.Initial)
                {
                    if (state.Delete && (state.Slot < 0 || !parent.World.Entities.Cities.Storage[state.Slot].Token.Occupied))
                    { Finish(); return null; }
                    MapKnowledge.RequireLocal(parent.World);
                    if (state.Delete)
                    {
                        parent.World.CityDeletionActive = true;
                        ref var city = ref parent.World.Entities.Cities.Storage[state.Slot];
                        int owner = unchecked((sbyte)city.Owner.Value);
                        state = state with { Target = new(new((ushort)state.Slot), city.Token), Position = city.Position, Owner = owner };
                        parent.World.Civilizations[owner].CityCount = unchecked((short)(parent.World.Civilizations[owner].CityCount - 1));
                    }
                    state = state with { Phase = CityRemovalPhase.SupportedUnits, Unit = parent.World.Entities.Units.End - 1 };
                }
                while (true)
                {
                    if (child is not null)
                    {
                        if (child.Advance() is { } check)
                        { return check; }
                        child.Dispose();
                        child = null;
                        state = state with { Unit = parent.World.Entities.Units.End - 1 };
                    }
                    if (!FindSupportedUnit())
                    { break; }
                    child = parent.Loss.BeginDestroyAndRedraw(state.Unit, true);
                }
                if (state.Delete)
                { parent.FinishDeletion(state.Slot, state.Target!.Value, state.Position, state.Owner); }
                Finish();
                return null;
            }
            catch { faulted = true; child?.Dispose(); throw; }
            finally { advancing = false; }
        }
        private bool FindSupportedUnit()
        {
            for (int i = state.Unit; i >= 0; --i)
            {
                ref var unit = ref parent.World.Entities.Units.Storage[i];
                if (!unit.Token.Occupied || state.OldOwner is { } owner && unchecked((sbyte)unit.Owner.Value) != owner
                    || (unit.Home?.Value ?? 255) != state.Slot)
                { continue; }
                if (unit.Type.Value == UnitTypeIds.Partisans)
                { unit.Home = null; continue; }
                if (!parent.World.Globals.HumanPlayers.Contains(unchecked((sbyte)unit.Owner.Value) & 31)
                    && CityQueries.At(parent.World, unit.Position) is { } other && other.Value != state.Slot)
                {
                    if (parent.Rules.Units[unit.Type.Value].Role == RuleRole.Defend
                        && parent.Stacks.CountRole(i, (int)RuleRole.Defend, parent.Rules) == 1)
                    {
                        byte home = unchecked((byte)other.Value);
                        unit.Home = home == 255 ? null : new(home);
                        continue;
                    }
                    parent.World.Entities.Cities.At(other).Flags.DefenderLost = true;
                }
                state = state with { Unit = i };
                return true;
            }
            return false;
        }
        private void Finish() => state = new(state.Slot, state.Delete, state.OldOwner, CityRemovalPhase.Completed);
        public void Dispose() { if (disposed) { return; } disposed = true; child?.Dispose(); }
    }
}
