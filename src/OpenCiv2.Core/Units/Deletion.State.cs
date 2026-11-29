using OpenCiv2.Contracts;

namespace OpenCiv2.Core.Units;

public enum UnitDeletionPhase { Initial, AfterCheck, Completed }
/// <summary>U01 §6: the accepted removal precedes the V01 check; only the synchronization tail remains.</summary>
public sealed record UnitDeletionCheckpoint(int Slot, bool Notify, UnitDeletionPhase Phase = UnitDeletionPhase.Initial,
    MapPoint Position = default, CitySlot? Home = null, CivilizationCheck? Check = null);

public sealed partial class UnitDeletion
{
    public Operation BeginErase(int slot, bool notify) => new(this, new(slot, notify));
    public Operation Restore(UnitDeletionCheckpoint saved)
    { ValidateState(saved); return new(this, saved); }
    public static void ValidateState(UnitDeletionCheckpoint saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Slot >= EntityLimits.Units || !Enum.IsDefined(saved.Phase)
            || saved.Phase == UnitDeletionPhase.AfterCheck && (saved.Slot < 0 || saved.Check is not { } check
                || check.Unit != saved.Slot || check.Owner is < 0 or >= EntityLimits.Civilizations || check.Killer != -1)
            || saved.Phase != UnitDeletionPhase.AfterCheck && (saved.Position != default || saved.Home is not null || saved.Check is not null))
        { throw new ArgumentException("Invalid unit deletion checkpoint"); }
    }
    public sealed class Operation : IDisposable
    {
        private readonly UnitDeletion parent;
        private UnitDeletionCheckpoint state;
        private bool disposed, faulted, advancing;
        internal Operation(UnitDeletion parent, UnitDeletionCheckpoint state) { this.parent = parent; this.state = state; }
        public bool Completed => state.Phase == UnitDeletionPhase.Completed;
        public CivilizationCheck? Pending => state.Check;
        public bool CanCapture => !disposed && !faulted && !advancing && state.Slot < EntityLimits.Units;
        public UnitDeletionCheckpoint Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Unit deletion has no checkpoint boundary"); }
            ValidateState(state);
            return state;
        }
        /// <summary>Advance only after the previously returned civilization check has finished.</summary>
        public CivilizationCheck? Advance()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("Failed or executing unit deletion cannot advance"); }
            if (Completed)
            { return null; }
            advancing = true;
            try
            {
                if (state.Phase == UnitDeletionPhase.Initial)
                { state = parent.Start(state.Slot, state.Notify); }
                else
                {
                    parent.Finish(state.Notify, state.Position, state.Home);
                    state = new(state.Slot, state.Notify, UnitDeletionPhase.Completed);
                }
                return Pending;
            }
            catch { faulted = true; throw; }
            finally { advancing = false; }
        }
        public void Dispose() => disposed = true;
    }
}
