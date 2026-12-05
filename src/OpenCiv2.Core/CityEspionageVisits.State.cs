using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum CityEspionageVisitPhase { Initial, Visit, Loss, Completed }
/// <summary>V06 §4 captured mission, human branch, required visit and actual loss continuation.</summary>
public sealed record CityEspionageVisitState(CityMissionContext Mission, string Call, bool Embassy,
    CityEspionageVisitPhase Phase, bool Human, CityMission? Fallback, CityEspionageVisit? Visit,
    CivilizationEliminationState? Loss, OwnedList<string> PresentationFailures);

public sealed partial class CityEspionageVisits
{
    public Operation Restore(CityEspionageVisitState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        return Operation.Restore(this, saved, restoreCreation);
    }
    public static void ValidateState(CityEspionageVisitState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(saved.Mission);
        var m = saved.Mission;
        if (m.Unit is < 0 or >= EntityLimits.Units || m.City.Value >= EntityLimits.Cities || m.InitialType.Value >= RuleLimits.UnitTypes
            || m.Actor is < 0 or >= EntityLimits.Civilizations || m.Victim is < 0 or >= EntityLimits.Civilizations
            || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase)
            || (saved.Phase == CityEspionageVisitPhase.Visit) != (saved.Visit is not null)
            || (saved.Phase == CityEspionageVisitPhase.Loss) != (saved.Loss is not null)
            || saved.Phase == CityEspionageVisitPhase.Initial && saved.Human
            || saved.Phase == CityEspionageVisitPhase.Visit && !saved.Human
            || saved.Phase == CityEspionageVisitPhase.Loss && saved.Human && m.IsSpy
            || saved.Fallback is not (null or CityMission.Investigate)
            || saved.Fallback is not null && (saved.Phase != CityEspionageVisitPhase.Completed || !saved.Embassy || saved.Human)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || (saved.Phase != CityEspionageVisitPhase.Completed || saved.Fallback is not null) && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid city visit checkpoint"); }
        if (saved.Visit is { } visit && (visit.Kind != (saved.Embassy ? CityEspionageVisitKind.Intelligence : CityEspionageVisitKind.City)
            || visit.Actor != m.Actor || visit.Victim != m.Victim || visit.City.Slot != m.City || visit.CityName is null))
        { throw new ArgumentException("City visit request disagrees"); }
        if (saved.Loss is { } loss)
        {
            CivilizationElimination.ValidateState(loss);
            bool matches = !saved.Human
                ? loss.Frames[0] is EliminationLossFrame destroyed && destroyed.Call == saved.Call + "/destroy"
                    && destroyed.Loss.Kind == UnitLossKind.Destroy && destroyed.Loss.Slot == m.Unit && destroyed.Loss.Sync
                : saved.Embassy
                    ? loss.Frames[0] is EliminationDeletionFrame deleted && deleted.Call == saved.Call + "/delete"
                        && deleted.Deletion.Slot == m.Unit && deleted.Deletion.Notify
                    : loss.Frames[0] is EliminationEscapeFrame escaped && escaped.Call == saved.Call + "/escape"
                        && escaped.Escape.Slot == m.Unit && escaped.Escape.Mode == 0 && escaped.Escape.Victim == -1 && !escaped.Escape.Caught;
            if (loss.Result is not null || !matches)
            {
                throw new ArgumentException("City visit loss child disagrees");
            }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && phase != Phase.Tail && mission is not null
            && mission.Unit is >= 0 and < EntityLimits.Units && mission.City.Value < EntityLimits.Cities
            && mission.Actor is >= 0 and < EntityLimits.Civilizations && mission.Victim is >= 0 and < EntityLimits.Civilizations
            && mission.InitialType.Value < RuleLimits.UnitTypes && !string.IsNullOrEmpty(call) && (child?.CanCapture ?? true);
        public CityEspionageVisitState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("City visit has no checkpoint boundary");
            }

            var stage = phase switch
            {
                Phase.Begin => CityEspionageVisitPhase.Initial,
                Phase.Visit => CityEspionageVisitPhase.Visit,
                Phase.Loss => CityEspionageVisitPhase.Loss,
                Phase.Done => CityEspionageVisitPhase.Completed,
                _ => throw new InvalidOperationException("Unknown city visit phase")
            };
            var saved = new CityEspionageVisitState(mission, call, embassy, stage, human, Fallback,
                (pending as CityEspionageDecision.Visit)?.Request, child?.Capture(), new(presentationFailures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(CityEspionageVisits parent, CityEspionageVisitState saved,
            Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var op = new Operation(parent, saved.Mission, saved.Call, saved.Embassy)
            {
                phase = saved.Phase switch
                {
                    CityEspionageVisitPhase.Initial => Phase.Begin,
                    CityEspionageVisitPhase.Visit => Phase.Visit,
                    CityEspionageVisitPhase.Loss => Phase.Loss,
                    CityEspionageVisitPhase.Completed => Phase.Done,
                    _ => throw new ArgumentException("Unknown city visit phase")
                },
                human = saved.Human,
                Fallback = saved.Fallback
            };
            try
            {
                if (saved.Visit is { } visit)
                {
                    op.pending = new CityEspionageDecision.Visit(visit);
                }

                if (saved.Loss is { } loss)
                {
                    op.child = parent.Lifecycle.Restore(loss, parent.Incidents, parent.Loss, restoreCreation: restoreCreation);
                    op.pending = op.child.Pending is { } decision ? new CityEspionageDecision.Lifecycle(decision) : null;
                }
                op.presentationFailures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
                return op;
            }
            catch { op.Dispose(); throw; }
        }
    }
}
