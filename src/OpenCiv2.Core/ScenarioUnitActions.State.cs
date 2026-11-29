using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum ScenarioUnitCreationPhase { Initial, Creation, Completed }
/// <summary>Native operands are owned; classic event operands remain live through the matching
/// event identity. The resolved owner survives the creation/contact child.</summary>
public sealed record ScenarioUnitCreationState(ScenarioUnitCreation? Resolved, ulong? EventIdentity, string Call,
    ScenarioUnitCreationPhase Phase, int Owner, int? Result, UnitCreationState? Creation);

public sealed partial class ScenarioUnitActions
{
    public CreateOperation Restore(ScenarioUnitCreationState saved)
    {
        ValidateState(saved);
        ICreateInput input = saved.Resolved is { } resolved ? new ResolvedInput(resolved)
            : new EventInput(world.Events.Collection.Find(saved.EventIdentity!.Value)
                ?? throw new ArgumentException("Scenario creation event is absent"));
        return new(this, input, saved.Call, saved);
    }
    public static void ValidateState(ScenarioUnitCreationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if ((saved.Resolved is null) == (saved.EventIdentity is null) || saved.EventIdentity == 0
            || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || (saved.Phase == ScenarioUnitCreationPhase.Completed) != saved.Result.HasValue || saved.Result is < 0 or > 1
            || saved.Phase == ScenarioUnitCreationPhase.Initial && (saved.Owner != 0 || saved.Creation is not null)
            || saved.Phase == ScenarioUnitCreationPhase.Creation && saved.Creation is null
            || saved.Result == 1 && saved.Creation is null)
        { throw new ArgumentException("Invalid scenario creation checkpoint"); }
        saved.Resolved?.Validate();
        if (saved.Creation is { } child)
        {
            UnitCreation.ValidateState(child);
            if (child.Owner.Value != saved.Owner || child.Call != saved.Call + "/unit" || child.Phase == UnitCreationPhase.Initial
                || (saved.Phase == ScenarioUnitCreationPhase.Completed) != (child.Phase == UnitCreationPhase.Completed)
                || saved.Phase == ScenarioUnitCreationPhase.Completed && (saved.Result == 1) != child.Result.HasValue
                || saved.Resolved is { } input && (child.Type.Value != input.Type || child.Owner.Value != input.Civilization || !input.Locations.Contains(child.Position)))
            { throw new ArgumentException("Invalid scenario unit creation child"); }
        }
    }
    public sealed partial class CreateOperation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && (child?.CanCapture ?? true)
            && (input is ResolvedInput || input is EventInput entry && entry.Entry.Identity != 0
                && ReferenceEquals(parent.World.Events.Collection.Find(entry.Entry.Identity), entry.Entry));
        public ScenarioUnitCreationState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            { throw new InvalidOperationException("Scenario creation has no checkpoint boundary"); }
            var saved = new ScenarioUnitCreationState((input as ResolvedInput)?.Input, (input as EventInput)?.Entry.Identity, call,
                Completed ? ScenarioUnitCreationPhase.Completed : started ? ScenarioUnitCreationPhase.Creation : ScenarioUnitCreationPhase.Initial,
                owner, Result, child?.Capture());
            ValidateState(saved);
            return saved;
        }
        private void RestoreSaved(ScenarioUnitCreationState saved)
        {
            started = saved.Phase != ScenarioUnitCreationPhase.Initial;
            Result = saved.Result;
            owner = saved.Owner;
            Invoked = saved.Creation is not null;
            if (saved.Creation is { } retained)
            { child = parent.Creation.Restore(retained); }
            Created = Result == 1 ? child?.Created : null;
        }
    }
}
