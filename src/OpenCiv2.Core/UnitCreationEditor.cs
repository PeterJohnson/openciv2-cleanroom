using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
namespace OpenCiv2.Core;

public sealed record EditorUnitCreation(CivilizationSlot Owner, int Type, MapPoint Position, bool Veteran,
    bool ShowObsolete = false, bool IgnorePrerequisites = false);
public sealed record EditorUnitType(int Type, string Name);
public enum UnitCreationEditPhase { Initial, Creation, Complete }
public sealed record UnitCreationEditState(EditorUnitCreation Edit, string Call, UnitCreationEditPhase Phase,
    ObjectEditResult? Result, UnitCreationState? Creation);

/// <summary>S03 §4 unit creation. Selection preferences and trusted authority belong to the caller.
/// Actual U01 creation retains its revelation/contact decisions; Veteran is applied only afterward.</summary>
public sealed class UnitCreationEditor(GameState world, RuleTables rules, UnitCreation creation)
{
    private GameState World => world;
    private UnitCreation Creation => creation;
    public OwnedList<CivilizationSlot> Owners() => new(Enumerable.Range(0, EntityLimits.Civilizations)
        .Where(c => c == 0 || world.Globals.CivsAlive.Contains(c)).Select(c => new CivilizationSlot((byte)c)));
    public OwnedList<EditorUnitType> Options(CivilizationSlot owner, bool showObsolete = false, bool ignorePrerequisites = false)
    {
        if (owner.Value >= EntityLimits.Civilizations)
        {
            return new([]);
        }

        return new(Enumerable.Range(0, RuleLimits.UnitTypes).Where(t => Offered(owner, t, showObsolete, ignorePrerequisites))
            .Select(t => new EditorUnitType(t, RuleText.Display(rules.Units[t].Identity.Name))));
    }
    private bool Offered(CivilizationSlot owner, int type, bool showObsolete, bool ignorePrerequisites)
    {
        if (owner.Value >= EntityLimits.Civilizations || type is < 0 or >= RuleLimits.UnitTypes)
        {
            return false;
        }

        var unit = rules.Units[type];
        return ((int)unit.ObsoleteBy < 0 || !CivilizationKnowledge.KnowsAdvance(world.Civilizations, owner.Value, (int)unit.ObsoleteBy) || showObsolete)
            && (ignorePrerequisites || CivilizationKnowledge.KnowsAdvance(world.Civilizations, owner.Value, (int)unit.Prerequisite));
    }
    public Operation Begin(EditorUnitCreation edit, string call)
    {
        ArgumentNullException.ThrowIfNull(edit);
        ArgumentException.ThrowIfNullOrEmpty(call);
        MapKnowledge.RequireLocal(world);
        return new(this, edit, call);
    }
    public Operation Restore(UnitCreationEditState saved)
    { ValidateState(saved); MapKnowledge.RequireLocal(world); return new(this, saved.Edit, saved.Call, saved); }
    public static void ValidateState(UnitCreationEditState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Edit is null || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || saved.Result is not (null or ObjectEditResult.Applied or ObjectEditResult.StaleTarget or ObjectEditResult.InvalidChoice)
            || (saved.Phase == UnitCreationEditPhase.Complete) != (saved.Result is not null)
            || saved.Phase == UnitCreationEditPhase.Initial && saved.Creation is not null
            || saved.Phase == UnitCreationEditPhase.Creation && saved.Creation is null
            || saved.Phase == UnitCreationEditPhase.Complete && (saved.Result == ObjectEditResult.InvalidChoice) != (saved.Creation is null))
        {
            throw new ArgumentException("Invalid unit editor continuation");
        }

        if (saved.Creation is { } child)
        {
            UnitCreation.ValidateState(child);
            if (saved.Edit.Owner.Value >= EntityLimits.Civilizations || saved.Edit.Type is < 0 or >= RuleLimits.UnitTypes
                || child.Owner != saved.Edit.Owner || child.Type.Value != saved.Edit.Type || child.Position != saved.Edit.Position
                || child.Call != saved.Call + "/unit" || child.Phase == UnitCreationPhase.Initial
                || (saved.Phase == UnitCreationEditPhase.Complete) != (child.Phase == UnitCreationPhase.Completed)
                || saved.Result == ObjectEditResult.StaleTarget && child.Created is null)
            {
                throw new ArgumentException("Unit editor child does not match its accepted input");
            }
        }
    }
    public sealed class Operation : IDisposable
    {
        private readonly UnitCreationEditor parent;
        private readonly EditorUnitCreation edit;
        private readonly string call;
        private UnitCreation.Operation? child;
        private UnitCreationEditPhase phase;
        private bool advancing, disposed, faulted;
        public UnitCreationEditPhase Phase => phase;
        public ObjectEditResult? Result { get; private set; }
        public bool Completed => Result is not null;
        public UnitTarget? Created => child?.Created;
        public DiplomaticContactDecision? Pending => child?.Pending;
        public IReadOnlyList<Exception> PresentationFailures => child?.PresentationFailures ?? Array.Empty<Exception>();
        public bool CanCapture => !disposed && !faulted && !advancing && (child?.CanCapture ?? true);
        internal Operation(UnitCreationEditor parent, EditorUnitCreation edit, string call, UnitCreationEditState? saved = null)
        {
            this.parent = parent;
            this.edit = edit;
            this.call = call;
            if (saved is null)
            {
                return;
            }

            phase = saved.Phase;
            Result = saved.Result;
            if (saved.Creation is { } creation)
            {
                child = parent.Creation.Restore(creation);
            }
        }
        public UnitCreationEditState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("Unit editor has no checkpoint boundary");
            }

            var saved = new UnitCreationEditState(edit, call, phase, Result, child?.Capture());
            ValidateState(saved);
            return saved;
        }
        public DiplomaticContactDecision? Resume(ResearchReply? reply = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (advancing || faulted)
            {
                throw new InvalidOperationException("Failed unit editor cannot resume");
            }

            if (Completed)
            {
                return null;
            }

            advancing = true;
            try
            {
                if (phase == UnitCreationEditPhase.Initial)
                {
                    if (!parent.Offered(edit.Owner, edit.Type, edit.ShowObsolete, edit.IgnorePrerequisites))
                    { Result = ObjectEditResult.InvalidChoice; phase = UnitCreationEditPhase.Complete; return null; }
                    child = parent.Creation.Begin(new((byte)edit.Type), edit.Owner, edit.Position, call + "/unit");
                    phase = UnitCreationEditPhase.Creation;
                }
                var decision = child!.Resume(reply);
                if (!child.Completed)
                {
                    return decision;
                }

                Result = ObjectEditResult.Applied;
                if (child.Created is { } target)
                {
                    if (!parent.World.Entities.Units.Live(target.Slot) || parent.World.Entities.Units.At(target.Slot).Token != target.Token)
                    {
                        Result = ObjectEditResult.StaleTarget;
                    }
                    else if (edit.Veteran)
                    {
                        parent.World.Entities.Units.At(target.Slot).Flags.Veteran = true;
                    }
                }
                phase = UnitCreationEditPhase.Complete;
                return null;
            }
            catch { faulted = true; child?.Dispose(); throw; }
            finally { advancing = false; }
        }
        public void Dispose() { if (disposed) { return; } disposed = true; child?.Dispose(); }
    }
}
