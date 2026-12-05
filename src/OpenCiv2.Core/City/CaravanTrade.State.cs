using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core.City;

public enum CaravanPhase { Initial, Menu, DonationDeletion, DeliveryDeletion, Completed }
/// <summary>C07 entry/delivery with captured menu, paid delivery operands and actual U01/V01 child.</summary>
public sealed record CaravanState(UnitSlot Unit, CitySlot City, string Call, bool Entry, CaravanPhase Phase,
    int? Result, CaravanMenu? Menu, CaravanPayment? Payment, UnitType? Type, int? ReturnCargo,
    CivilizationEliminationState? Deletion, OwnedList<string> PresentationFailures);

public sealed partial class CaravanTrade
{
    public Operation Restore(CaravanState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        return Operation.Restore(this, saved, restoreCreation);
    }
    public static void ValidateState(CaravanState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        bool deleting = saved.Phase is CaravanPhase.DonationDeletion or CaravanPhase.DeliveryDeletion;
        if (saved.Unit.Value >= EntityLimits.Units || saved.City.Value >= EntityLimits.Cities || string.IsNullOrEmpty(saved.Call)
            || !Enum.IsDefined(saved.Phase) || saved.Result is not (null or 0 or 1)
            || (saved.Phase == CaravanPhase.Completed) != (saved.Result is not null)
            || (saved.Phase == CaravanPhase.Menu) != (saved.Menu is not null) || deleting != (saved.Deletion is not null)
            || !saved.Entry && (saved.Phase is CaravanPhase.Menu or CaravanPhase.DonationDeletion || saved.Result == 0)
            || saved.Phase is CaravanPhase.Initial or CaravanPhase.Menu or CaravanPhase.DonationDeletion && saved.Payment is not null
            || saved.Phase == CaravanPhase.DeliveryDeletion && saved.Payment is null
            || saved.Phase == CaravanPhase.Completed && !saved.Entry && saved.Payment is null
            || saved.Result == 0 && saved.Payment is not null || (saved.Payment is not null) != (saved.Type is not null)
            || saved.Type is { Value: >= RuleLimits.UnitTypes }
            || (saved.Phase == CaravanPhase.Completed && saved.Payment is { Cargo: >= 0 }) != (saved.ReturnCargo is not null)
            || saved.ReturnCargo is < -1 or > 128 || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || saved.Phase is CaravanPhase.Initial or CaravanPhase.Menu && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid caravan checkpoint"); }
        if (saved.Menu is { } menu && (menu.Actor is < 0 or >= EntityLimits.Civilizations || menu.Unit.Slot != saved.Unit
            || menu.City.Slot != saved.City || menu.CargoName is null || menu.CityName is null || menu.Actions is null
            || menu.Actions.Count is < 2 or > 3 || menu.Actions[0] != CaravanAction.Continue
            || menu.Actions.Any(action => !Enum.IsDefined(action)) || menu.Actions.Distinct().Count() != menu.Actions.Count))
        { throw new ArgumentException("Caravan menu disagrees"); }
        if (saved.Payment is { } payment && (payment.Home.Value >= EntityLimits.Cities
            || payment.Actor is < 0 or >= EntityLimits.Civilizations || payment.Victim is < 0 or >= EntityLimits.Civilizations
            || payment.Cargo is < sbyte.MinValue or > sbyte.MaxValue || payment.Payment is < 0 or > 30000))
        { throw new ArgumentException("Invalid caravan payment"); }
        if (saved.Deletion is { } deletion)
        {
            CivilizationElimination.ValidateState(deletion);
            string call = saved.Phase == CaravanPhase.DonationDeletion ? saved.Call + "/donation-delete"
                : (saved.Entry ? saved.Call + "/delivery" : saved.Call) + "/delete";
            if (deletion.Result is not null || deletion.Frames[0] is not EliminationDeletionFrame root
                || root.Call != call || root.Deletion.Slot != saved.Unit.Value || !root.Deletion.Notify)
            { throw new ArgumentException("Caravan deletion child disagrees"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && unit.Value < EntityLimits.Units
            && city.Value < EntityLimits.Cities && (deletion?.CanCapture ?? true);
        public CaravanState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("Caravan operation has no checkpoint boundary");
            }

            var saved = new CaravanState(unit, city, call, entry, phase, Result, menu, Payment, type, ReturnCargo,
                deletion?.Capture(), new(failures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(CaravanTrade parent, CaravanState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var op = new Operation(parent, saved.Unit, saved.City, saved.Call, saved.Entry)
            { phase = saved.Phase, Result = saved.Result, menu = saved.Menu, Payment = saved.Payment, type = saved.Type, ReturnCargo = saved.ReturnCargo };
            try
            {
                if (saved.Menu is { } menu)
                {
                    op.Pending = new CaravanDecision.Menu(menu);
                }

                if (saved.Deletion is { } deletion)
                { op.deletion = parent.RestoreDeletion(deletion, restoreCreation); op.Pending = ChildDecision(op.deletion.Pending); }
                op.failures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
                return op;
            }
            catch { op.Dispose(); throw; }
        }
    }
}
