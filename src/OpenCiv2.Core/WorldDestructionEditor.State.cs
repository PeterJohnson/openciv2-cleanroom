using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum WorldDestructionPhase { Initial, Stack, City, Civilization, Completed }
public sealed record WorldDestructionEditState(CivilizationSlot? Civilization, MapPoint Cursor, string Call, int CandidateBudget,
    WorldDestructionPhase Phase = WorldDestructionPhase.Initial, int NextCity = -1,
    CivilizationEliminationState? Child = null, ObjectEditResult? Result = null)
{
    public OwnedList<string> PresentationFailures { get; init; } = new([]);
}

public sealed partial class WorldDestructionEditor
{
    public Operation Restore(WorldDestructionEditState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        return Operation.Restore(this, saved, restoreCreation);
    }
    public static void ValidateState(WorldDestructionEditState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        bool active = saved.Phase is WorldDestructionPhase.Stack or WorldDestructionPhase.City or WorldDestructionPhase.Civilization;
        if (string.IsNullOrEmpty(saved.Call) || saved.CandidateBudget <= 0 || !Enum.IsDefined(saved.Phase)
            || saved.Result is not (null or ObjectEditResult.Applied or ObjectEditResult.Unavailable)
            || (saved.Phase == WorldDestructionPhase.Completed) != (saved.Result is not null) || active != (saved.Child is not null)
            || saved.Civilization is not null && saved.Cursor != default
            || saved.Phase == WorldDestructionPhase.Stack && saved.Civilization is not null
            || saved.Phase is WorldDestructionPhase.City or WorldDestructionPhase.Civilization && saved.Civilization?.Value is not (> 0 and < EntityLimits.Civilizations)
            || saved.Phase == WorldDestructionPhase.City && (saved.NextCity < -1 || saved.NextCity >= EntityLimits.Cities - 1)
            || saved.Phase != WorldDestructionPhase.City && saved.NextCity != -1
            || saved.Result == ObjectEditResult.Unavailable && saved.Civilization is null
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(message => message is null)
            || saved.Phase == WorldDestructionPhase.Initial && saved.PresentationFailures.Count != 0)
        {
            throw new ArgumentException("Invalid destruction editor checkpoint");
        }

        if (saved.Child is { } child)
        {
            CivilizationElimination.ValidateState(child);
            if (child.Result is not null || child.CandidateBudget != saved.CandidateBudget)
            {
                throw new ArgumentException("Destruction child is not pending");
            }

            bool matches = (saved.Phase, child.Frames[0]) switch
            {
                (WorldDestructionPhase.Stack, EliminationLossFrame frame) => frame.Call == saved.Call + "/stack" && frame.Loss.Kind == UnitLossKind.Stack
                    && frame.Loss.Sync && frame.Loss.Phase == UnitLossPhase.StackDeletion,
                (WorldDestructionPhase.City, EliminationCityFrame frame) => frame.Call == saved.Call + "/city/" + (saved.NextCity + 1)
                    && frame.City.Slot == saved.NextCity + 1 && frame.City.Delete && frame.City.Phase == City.CityRemovalPhase.SupportedUnits,
                (WorldDestructionPhase.Civilization, EliminationCheckFrame frame) => frame.Call == saved.Call + "/civilization"
                    && frame.Civilization == saved.Civilization!.Value.Value && frame.Phase is EliminationCheckPhase.OwnUnit or EliminationCheckPhase.ForeignSpy or EliminationCheckPhase.Creation,
                _ => false
            };
            if (!matches)
            {
                throw new ArgumentException("Destruction editor child disagrees with its parent");
            }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && (child?.CanCapture ?? true);
        public WorldDestructionEditState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("Destruction editor has no checkpoint boundary");
            }

            var saved = state with { Child = child?.Capture(), PresentationFailures = new(failures.Select(error => error.Message)) };
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(WorldDestructionEditor parent, WorldDestructionEditState saved,
            Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var op = new Operation(parent, saved);
            if (saved.Child is { } child)
            {
                op.child = parent.RestoreChild(child, restoreCreation);
            }

            op.failures.AddRange(saved.PresentationFailures.Select(message => new InvalidOperationException(message)));
            return op;
        }
    }
}
