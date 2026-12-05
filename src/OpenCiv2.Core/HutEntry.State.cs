using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum HutPhase { Initial, Outcome, City, Window, Mercenary, Barbarian, Scroll, Nomad, Completed }
/// <summary>W06 retained outcome/redirect work and exactly one pending reward child or city visit.</summary>
public sealed record HutState(UnitSlot Unit, MovementContinuationState Movement, string Call, HutPhase Phase,
    int Actor, MapPoint Point, int Near, int Outcome, int Redirect, bool Single, int Step, MapPoint Target,
    CityCreationState? City, UnitCreationState? Creation, ResearchGrantState? Grant, HutCityVisit? Window,
    OwnedList<string> PresentationFailures);

public sealed partial class HutEntry
{
    public Operation Restore(HutState saved, MovementContinuation movement)
    {
        ValidateState(saved);
        ArgumentNullException.ThrowIfNull(movement);
        if (movement.Capture() != saved.Movement)
        {
            throw new ArgumentException("Hut movement operands changed");
        }

        return Operation.Restore(this, saved, movement);
    }
    public static void ValidateState(HutState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        MovementContinuation.ValidateState(saved.Movement);
        bool creation = saved.Phase is HutPhase.Mercenary or HutPhase.Nomad or HutPhase.Barbarian;
        bool initial = saved.Phase == HutPhase.Initial;
        bool barbarian = saved.Phase == HutPhase.Barbarian || saved.Phase == HutPhase.Completed && saved.Outcome == 3;
        int expected = saved.Phase switch
        {
            HutPhase.City or HutPhase.Window => 0,
            HutPhase.Mercenary => 1,
            HutPhase.Barbarian => 3,
            HutPhase.Scroll => 4,
            HutPhase.Nomad => 5,
            _ => saved.Outcome
        };
        if (saved.Unit.Value >= EntityLimits.Units || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || saved.Actor is < 0 or >= EntityLimits.Civilizations || saved.Phase is not (HutPhase.Initial or HutPhase.Completed) && saved.Actor == 0
            || saved.Outcome is < -1 or > 5 || expected != saved.Outcome
            || saved.Outcome == -1 && saved.Phase is not (HutPhase.Initial or HutPhase.Completed)
            || (saved.Phase == HutPhase.City) != (saved.City is not null) || creation != (saved.Creation is not null)
            || (saved.Phase == HutPhase.Scroll) != (saved.Grant is not null) || (saved.Phase == HutPhase.Window) != (saved.Window is not null)
            || saved.Step is < 0 or > 11 || saved.Phase == HutPhase.Barbarian && saved.Step >= 8
            || !barbarian && (saved.Single || saved.Step != 0 || saved.Target != default)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || initial && (saved.Actor != 0 || saved.Point != default || saved.Near != 0 || saved.Outcome != -1
                || saved.Redirect != 0 || saved.PresentationFailures.Count != 0))
        { throw new ArgumentException("Invalid hut checkpoint"); }
        if (saved.City is { } city)
        {
            CityCreation.ValidateState(city);
            if (city.Phase != CityCreationPhase.Defender || !city.Retained || city.Owner.Value != saved.Actor
                || city.Position != saved.Point || city.Call != saved.Call + "/city")
            { throw new ArgumentException("Hut city child disagrees"); }
        }
        if (saved.Creation is { } unit)
        {
            UnitCreation.ValidateState(unit);
            string suffix = saved.Phase switch { HutPhase.Mercenary => "/mercenary", HutPhase.Nomad => "/nomad", _ => "/barbarian/" + saved.Step };
            if (unit.Phase != UnitCreationPhase.Revelation || unit.Owner.Value != (saved.Phase == HutPhase.Barbarian ? 0 : saved.Actor)
                || unit.Position != (saved.Phase == HutPhase.Barbarian ? saved.Target : saved.Point) || unit.Call != saved.Call + suffix
                || saved.Phase == HutPhase.Nomad && unit.Type.Value != UnitTypeIds.Settlers)
            { throw new ArgumentException("Hut unit child disagrees"); }
        }
        if (saved.Grant is { } grant)
        {
            ResearchGrants.ValidateState(grant);
            if (grant.Phase is ResearchGrantPhase.Initial or ResearchGrantPhase.Completed || grant.Civilization != saved.Actor
                || grant.Source != saved.Actor || grant.SkipPedia || grant.Call != saved.Call + "/scroll")
            { throw new ArgumentException("Hut research child disagrees"); }
        }
        if (saved.Window is { } window && (window.Actor != saved.Actor || window.City.Slot.Value >= EntityLimits.Cities || window.Name is null))
        { throw new ArgumentException("Hut city visit disagrees"); }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && slot.Value < EntityLimits.Units
            && movement.Unit.Value < EntityLimits.Units && movement.UnitBound is >= 0 and <= EntityLimits.Units
            && actor is >= 0 and < EntityLimits.Civilizations && (city?.CanCapture ?? true) && (unit?.CanCapture ?? true) && (grant?.CanCapture ?? true);
        public HutState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("Hut entry has no checkpoint boundary");
            }

            var saved = new HutState(slot, movement.Capture(), call, phase, actor, point, near, outcome, redirect, single, step, target,
                city?.Capture(), unit?.Capture(), grant?.Capture(), window, new(presentationFailures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(HutEntry parent, HutState saved, MovementContinuation movement)
        {
            var op = new Operation(parent, saved.Unit, movement, saved.Call)
            {
                phase = saved.Phase,
                actor = saved.Actor,
                point = saved.Point,
                near = saved.Near,
                outcome = saved.Outcome,
                redirect = saved.Redirect,
                single = saved.Single,
                step = saved.Step,
                target = saved.Target,
                window = saved.Window
            };
            try
            {
                if (saved.City is { } city)
                { op.city = parent.Cities.Restore(city); op.Pending = Contact(op.city.Pending); }
                if (saved.Creation is { } creation)
                { op.unit = parent.Units.Restore(creation); op.Pending = Contact(op.unit.Pending); }
                if (saved.Grant is { } grant)
                { op.grant = parent.Grants.Restore(grant); op.Pending = op.grant.Pending is { } choice ? new HutDecision.Grant(choice) : null; }
                if (saved.Window is { } window)
                {
                    op.Pending = window;
                }

                op.presentationFailures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
                return op;
            }
            catch { op.Dispose(); throw; }
        }
    }
}
