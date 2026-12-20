using OpenCiv2.Base;
using OpenCiv2.Contracts;

namespace OpenCiv2.Core;

public enum UnitEspionagePhase { Initial, Menu, Bribe, Escape, Completed }
/// <summary>V06 §9: displayed subjects, retained bribe price/owner and actual sabotage escape.</summary>
public sealed record UnitEspionageState(int? ActorUnit, int Target, int Actor, string Call, UnitEspionagePhase Phase,
    int Victim, int Price, int? Result, UnitMissionDecision.Menu? Menu, UnitBribeOffer? Offer,
    CivilizationEliminationState? Escape, OwnedList<string> PresentationFailures);

public sealed partial class UnitEspionage
{
    public Operation Restore(UnitEspionageState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        return Operation.Restore(this, saved, restoreCreation);
    }
    public static void ValidateState(UnitEspionageState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.ActorUnit is < 0 or >= EntityLimits.Units || saved.Target is < 0 or >= EntityLimits.Units
            || saved.Actor is < 0 or >= EntityLimits.Civilizations || saved.Victim is < 0 or >= EntityLimits.Civilizations
            || saved.Price < 0 || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase) || saved.Result is not (null or 0 or 1)
            || (saved.Phase == UnitEspionagePhase.Completed) != (saved.Result is not null)
            || (saved.Phase == UnitEspionagePhase.Menu) != (saved.Menu is not null)
            || (saved.Phase == UnitEspionagePhase.Bribe) != (saved.Offer is not null)
            || (saved.Phase == UnitEspionagePhase.Escape) != (saved.Escape is not null)
            || saved.ActorUnit is null && (saved.Phase is UnitEspionagePhase.Menu or UnitEspionagePhase.Escape || saved.Result == 1)
            || (saved.Phase is UnitEspionagePhase.Initial or UnitEspionagePhase.Menu or UnitEspionagePhase.Escape || saved.Result == 1)
                && (saved.Victim != 0 || saved.Price != 0)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || saved.Phase != UnitEspionagePhase.Completed && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid unit espionage checkpoint"); }
        if (saved.Menu is { } menu)
        {
            ValidateSubject(menu.Actor);
            ValidateSubject(menu.Target);
            if (menu.Actor.Unit.Slot.Value != saved.ActorUnit || menu.Actor.Owner != saved.Actor || menu.Target.Unit.Slot.Value != saved.Target)
            { throw new ArgumentException("Unit mission menu disagrees"); }
        }
        if (saved.Offer is { } offer)
        {
            ValidateSubject(offer.Target);
            if (offer.Actor != saved.Actor || offer.Price != saved.Price || offer.Target.Owner != saved.Victim || offer.Target.Unit.Slot.Value != saved.Target)
            { throw new ArgumentException("Unit bribe offer disagrees"); }
        }
        if (saved.Escape is { } escape)
        {
            CivilizationElimination.ValidateState(escape);
            if (escape.Result is not null || escape.Frames[0] is not EliminationEscapeFrame root || root.Call != saved.Call + "/escape"
                || root.Escape.Slot != saved.ActorUnit || root.Escape.Mode != 0 || root.Escape.Victim != -1 || root.Escape.Caught)
            { throw new ArgumentException("Unit sabotage escape child disagrees"); }
        }
    }
    private static void ValidateSubject(UnitMissionSubject subject)
    {
        ArgumentNullException.ThrowIfNull(subject);
        if (subject.Unit.Slot.Value >= EntityLimits.Units || subject.Type.Value >= RuleLimits.UnitTypes
            || subject.Owner is < 0 or >= EntityLimits.Civilizations || subject.Adjective is null || subject.Name is null)
        { throw new ArgumentException("Invalid unit mission subject"); }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && phase is not (Phase.BribeStart or Phase.RemoteReply or Phase.Transfer)
            && actorUnit is not (< 0 or >= EntityLimits.Units) && target is >= 0 and < EntityLimits.Units
            && actor is >= 0 and < EntityLimits.Civilizations && !string.IsNullOrEmpty(call) && (escape?.CanCapture ?? true);
        public UnitEspionageState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("Unit espionage has no checkpoint boundary");
            }

            var stage = phase switch
            {
                Phase.Start => UnitEspionagePhase.Initial,
                Phase.Menu => UnitEspionagePhase.Menu,
                Phase.BribeReply => UnitEspionagePhase.Bribe,
                Phase.Escape => UnitEspionagePhase.Escape,
                Phase.Done => UnitEspionagePhase.Completed,
                _ => throw new InvalidOperationException("Unknown unit espionage phase")
            };
            var saved = new UnitEspionageState(actorUnit, target, actor, call, stage, victim, price, Result,
                pending as UnitMissionDecision.Menu, (pending as UnitMissionDecision.Bribe)?.Offer, escape?.Capture(), new(presentationFailures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(UnitEspionage parent, UnitEspionageState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var op = new Operation(parent, saved.ActorUnit, saved.Target, saved.Actor, saved.Call)
            {
                phase = saved.Phase switch
                {
                    UnitEspionagePhase.Initial => Phase.Start,
                    UnitEspionagePhase.Menu => Phase.Menu,
                    UnitEspionagePhase.Bribe => Phase.BribeReply,
                    UnitEspionagePhase.Escape => Phase.Escape,
                    UnitEspionagePhase.Completed => Phase.Done,
                    _ => throw new ArgumentException("Unknown unit espionage phase")
                },
                victim = saved.Victim,
                price = saved.Price,
                Result = saved.Result,
                pending = saved.Menu
            };
            try
            {
                if (saved.Offer is { } offer)
                {
                    op.pending = new UnitMissionDecision.Bribe(offer);
                }

                if (saved.Escape is { } escape)
                {
                    op.escape = parent.Lifecycle.Restore(escape, parent.Incidents, restoreCreation: restoreCreation);
                    op.pending = op.escape.Pending is { } decision ? new UnitMissionDecision.Lifecycle(decision) : null;
                }
                op.presentationFailures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
                return op;
            }
            catch { op.Dispose(); throw; }
        }
    }
}
