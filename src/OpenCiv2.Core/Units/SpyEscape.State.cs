using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core.Units;

public enum SpyEscapePhase { Initial, Loss, Completed }
public sealed record SpyEscapeIdentity(UnitTarget Unit, UnitType Type, int Owner);
/// <summary>V06 §2 accepted escape prefix, actual U01 child and captured identity for the caught notice.</summary>
public sealed record SpyEscapeState(int Slot, int Mode, int Victim, string Call, bool Caught = false,
    SpyEscapePhase Phase = SpyEscapePhase.Initial, SpyEscapeIdentity? Identity = null,
    UnitLossState? Loss = null, SpyEscapeResult? Result = null);

public sealed partial class SpyEscape
{
    private GameState World => world;
    private UnitLoss Loss => loss;
    private ISpyEscapeEffects Effects => effects;
    public Operation BeginResolve(int slot, int mode, int victim, string call) => new(this, new(slot, mode, victim, call));
    public Operation BeginCaught(int slot, int victim, string call) => new(this, new(slot, -1, victim, call, true));
    public Operation Restore(SpyEscapeState saved) { ValidateState(saved); return new(this, saved); }
    public static void ValidateState(SpyEscapeState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Slot is < 0 or >= EntityLimits.Units || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || saved.Caught && saved.Mode != -1 || (saved.Phase != SpyEscapePhase.Initial) != (saved.Identity is not null)
            || (saved.Phase == SpyEscapePhase.Loss) != (saved.Loss is not null)
            || (saved.Phase == SpyEscapePhase.Completed) != (saved.Result is not null))
        { throw new ArgumentException("Invalid spy escape checkpoint"); }
        if (saved.Identity is { } identity && (identity.Unit.Slot.Value != saved.Slot || identity.Owner is < 0 or >= EntityLimits.Civilizations))
        { throw new ArgumentException("Spy escape retained identity disagrees"); }
        if (saved.Loss is { } child)
        {
            UnitLoss.ValidateState(child);
            if (child.Kind != UnitLossKind.Destroy || child.Slot != saved.Slot || !child.Sync || child.Phase != UnitLossPhase.DestroyCargo)
            { throw new ArgumentException("Spy escape loss child disagrees"); }
        }
        if (saved.Result is { } result)
        {
            // Positive unsupported victim counters remain retained here. The incident
            // owner rejects them before a relation read; escape itself never masks them.
            var expected = result.Lost && saved.Mode >= 0 && saved.Victim > 0 ? new SpyIncidentRequest(saved.Identity!.Owner, saved.Victim) : null;
            if (result.Incident != expected || !result.Lost && saved.Identity!.Type.Value != UnitTypeIds.Spy)
            { throw new ArgumentException("Spy escape incident disagrees with its result"); }
        }
    }
    public sealed class Operation : IDisposable
    {
        private readonly SpyEscape parent;
        private SpyEscapeState state;
        private UnitLoss.Operation? child;
        private Relocation? relocation;
        private bool disposed, faulted, advancing;
        internal Operation(SpyEscape parent, SpyEscapeState saved)
        {
            this.parent = parent;
            state = saved with { Loss = null };
            if (saved.Loss is { } loss)
            { child = parent.Loss.Restore(loss); }
        }
        public SpyEscapeResult? Result => state.Result;
        public bool Completed => state.Phase == SpyEscapePhase.Completed;
        public CivilizationCheck? Pending => child?.Pending;
        public bool CanCapture => relocation == null && (state.Phase != SpyEscapePhase.Loss || child != null) && !disposed && !faulted && !advancing && state.Slot is >= 0 and < EntityLimits.Units
            && !string.IsNullOrEmpty(state.Call) && state.Identity?.Owner is not (< 0 or >= EntityLimits.Civilizations)
            && (child?.CanCapture ?? true);
        public SpyEscapeState Capture()
        {
            if (!CanCapture)
            { throw new InvalidOperationException("Spy escape has no checkpoint boundary"); }
            var saved = state with { Loss = child?.Capture() };
            ValidateState(saved);
            return saved;
        }
        /// <summary>Advance after completing the previously returned V01 check. Incident replies belong to the enclosing lifecycle.</summary>
        public CivilizationCheck? Advance()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            { throw new InvalidOperationException("Failed or executing spy escape cannot advance"); }
            if (Completed)
            { return null; }
            advancing = true;
            try
            {
                if (state.Phase == SpyEscapePhase.Initial)
                {
                    if (relocation == null)
                    { state = parent.Start(state, out relocation); }
                    if (Completed)
                    { return null; }
                    if (relocation != null)
                    {
                        if (!parent.Relocate(state, relocation))
                        { return null; }
                        state = parent.Survive(state, relocation);
                        relocation = null;
                        return null;
                    }
                }
                if (parent.World.RemoteEntities is { } client && child == null)
                {
                    if (!client.Destroy(state.Identity!.Unit.Slot))
                    { return null; }
                }
                else
                {
                    child ??= parent.Loss.BeginDestroyAndRedraw(state.Slot, true);
                    if (child.Advance() is { } check)
                    { return check; }
                    child.Dispose();
                    child = null;
                }
                var identity = state.Identity!;
                if (state.Caught && parent.Human(identity.Owner) && !parent.World.Multiplayer.Saved.AutoplayActive)
                { parent.Effects.Notice(new(identity.Unit, identity.Type, identity.Owner, SpyFate.Caught)); }
                state = state with
                {
                    Phase = SpyEscapePhase.Completed,
                    Result = new(true, state.Victim > 0 && state.Mode >= 0 ? new(identity.Owner, state.Victim) : null)
                };
                return null;
            }
            catch { faulted = true; child?.Dispose(); throw; }
            finally { advancing = false; }
        }
        internal IEnumerable<CivilizationCheck> Steps()
        {
            using (this)
            {
                while (!Completed)
                {
                    if (Advance() is { } check)
                    { yield return check; }
                    else if (!Completed)
                    { throw new InvalidOperationException("Network escape requires the retained lifecycle operation."); }
                }
            }
        }
        public void Dispose() { if (disposed) { return; } disposed = true; child?.Dispose(); }
    }
}
