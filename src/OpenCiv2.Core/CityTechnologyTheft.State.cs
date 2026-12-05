using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum CityTechnologyTheftPhase { Initial, Treaty, Scan, Specific, Hard, Capture, Selection, Detection, Grant, Escape, Completed }
/// <summary>V06 §5 retained candidate, accepted route and actual research/escape children.</summary>
public sealed record CityTechnologyTheftState(CityMissionContext Mission, string Call, CityTechnologyTheftPhase Phase,
    int Candidate, int EscapeMode, bool Targeted, CityMission? Fallback, CityEspionageDecision.Question? Question,
    CivilizationEliminationState? Loss, CapturedTechnologyState? Selection, ResearchGrantState? Grant,
    OwnedList<string> PresentationFailures);

public sealed partial class CityTechnologyTheft
{
    private static bool CheckpointPhase(CityTechnologyTheftPhase phase) => Enum.IsDefined(phase)
        && phase is not (CityTechnologyTheftPhase.Scan or CityTechnologyTheftPhase.Detection);
    public Operation Restore(CityTechnologyTheftState saved, Func<CivilizationCreationState, CivilizationCreation>? restoreCreation = null)
    {
        ValidateState(saved);
        return Operation.Restore(this, saved, restoreCreation);
    }
    public static void ValidateState(CityTechnologyTheftState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ArgumentNullException.ThrowIfNull(saved.Mission);
        var m = saved.Mission;
        var phase = saved.Phase;
        bool question = phase is CityTechnologyTheftPhase.Treaty or CityTechnologyTheftPhase.Specific or CityTechnologyTheftPhase.Hard;
        if (m.Unit is < 0 or >= EntityLimits.Units || m.City.Value >= EntityLimits.Cities || m.InitialType.Value >= RuleLimits.UnitTypes
            || m.Actor is < 0 or >= EntityLimits.Civilizations || m.Victim is < 0 or >= EntityLimits.Civilizations
            || string.IsNullOrEmpty(saved.Call) || !CheckpointPhase(phase) || saved.Candidate is < -1 or >= 100
            || saved.EscapeMode is not (0 or 1) || question != (saved.Question is not null)
            || (phase is CityTechnologyTheftPhase.Capture or CityTechnologyTheftPhase.Escape) != (saved.Loss is not null)
            || (phase == CityTechnologyTheftPhase.Selection) != (saved.Selection is not null)
            || (phase == CityTechnologyTheftPhase.Grant) != (saved.Grant is not null)
            || phase is CityTechnologyTheftPhase.Initial or CityTechnologyTheftPhase.Treaty && saved.Candidate != -1
            || phase is not (CityTechnologyTheftPhase.Initial or CityTechnologyTheftPhase.Treaty or CityTechnologyTheftPhase.Completed) && saved.Candidate < 0
            || phase is CityTechnologyTheftPhase.Initial or CityTechnologyTheftPhase.Treaty or CityTechnologyTheftPhase.Specific or CityTechnologyTheftPhase.Hard or CityTechnologyTheftPhase.Capture or CityTechnologyTheftPhase.Selection && saved.EscapeMode != 0
            || saved.Targeted && (!m.IsSpy || phase is not (CityTechnologyTheftPhase.Capture or CityTechnologyTheftPhase.Selection or CityTechnologyTheftPhase.Escape or CityTechnologyTheftPhase.Completed))
            || phase == CityTechnologyTheftPhase.Specific && !m.IsSpy
            || phase == CityTechnologyTheftPhase.Selection && !saved.Targeted
            || phase == CityTechnologyTheftPhase.Escape && saved.Targeted && saved.EscapeMode != 1
            || saved.Candidate < 0 && (saved.Targeted || saved.EscapeMode != 0)
            || saved.Fallback is not (null or CityMission.Embassy or CityMission.Sabotage)
            || saved.Fallback is not null && (phase != CityTechnologyTheftPhase.Completed || saved.Candidate != -1)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || (phase is CityTechnologyTheftPhase.Initial or CityTechnologyTheftPhase.Treaty or CityTechnologyTheftPhase.Specific or CityTechnologyTheftPhase.Hard or CityTechnologyTheftPhase.Capture || saved.Candidate < 0) && saved.PresentationFailures.Count != 0)
        { throw new ArgumentException("Invalid technology theft checkpoint"); }
        if (saved.Question is { } ask)
        {
            var kind = phase switch
            {
                CityTechnologyTheftPhase.Treaty => CityEspionageQuestion.TreatyBreach,
                CityTechnologyTheftPhase.Specific => CityEspionageQuestion.SpecificTheft,
                _ => CityEspionageQuestion.HardTheft
            };
            if (ask.Kind != kind || ask.Actor != m.Actor || ask.City.Slot != m.City || ask.Name is null || ask.Targets is not null)
            { throw new ArgumentException("Technology theft question disagrees"); }
        }
        if (saved.Loss is { } loss)
        {
            CivilizationElimination.ValidateState(loss);
            bool caught = phase == CityTechnologyTheftPhase.Capture;
            if (loss.Result is not null || loss.Frames[0] is not EliminationEscapeFrame root
                || root.Call != saved.Call + (caught ? "/capture" : "/escape")
                || root.Escape.Slot != m.Unit || root.Escape.Victim != m.Victim || root.Escape.Caught != caught
                || root.Escape.Mode != (caught ? -1 : saved.EscapeMode))
            { throw new ArgumentException("Technology theft loss child disagrees"); }
        }
        if (saved.Selection is { } selection)
        {
            CapturedTechnology.ValidateState(selection);
            if (selection.Phase == CapturedTechnologyPhase.Completed || selection.Civilization != m.Actor || selection.Victim != m.Victim
                || selection.Call != saved.Call + "/take")
            { throw new ArgumentException("Technology theft selection child disagrees"); }
        }
        if (saved.Grant is { } grant)
        {
            ResearchGrants.ValidateState(grant);
            if (grant.Phase == ResearchGrantPhase.Completed || grant.Civilization != m.Actor || grant.Source != m.Victim
                || grant.Advance != saved.Candidate || grant.SkipPedia || grant.Call != saved.Call + "/grant")
            { throw new ArgumentException("Technology theft grant child disagrees"); }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && CheckpointPhase(phase) && mission is not null
            && mission.Unit is >= 0 and < EntityLimits.Units && mission.City.Value < EntityLimits.Cities
            && mission.Actor is >= 0 and < EntityLimits.Civilizations && mission.Victim is >= 0 and < EntityLimits.Civilizations
            && mission.InitialType.Value < RuleLimits.UnitTypes && !string.IsNullOrEmpty(call)
            && (loss?.CanCapture ?? true) && (selection?.CanCapture ?? true) && (grant?.CanCapture ?? true);
        public CityTechnologyTheftState Capture()
        {
            if (!CanCapture)
            {
                throw new InvalidOperationException("Technology theft has no checkpoint boundary");
            }

            var saved = new CityTechnologyTheftState(mission, call, phase, candidate, escapeMode, targeted, Fallback,
                Pending as CityEspionageDecision.Question, loss?.Capture(), selection?.Capture(), grant?.Capture(),
                new(presentationFailures.Select(error => error.Message)));
            ValidateState(saved);
            return saved;
        }
        internal static Operation Restore(CityTechnologyTheft parent, CityTechnologyTheftState saved,
            Func<CivilizationCreationState, CivilizationCreation>? restoreCreation)
        {
            var op = new Operation(parent, saved.Mission, saved.Call)
            {
                phase = saved.Phase,
                candidate = saved.Candidate,
                escapeMode = saved.EscapeMode,
                targeted = saved.Targeted,
                Fallback = saved.Fallback,
                Pending = saved.Question
            };
            try
            {
                if (saved.Loss is { } loss)
                {
                    op.loss = parent.Lifecycle.Restore(loss, parent.Incidents, restoreCreation: restoreCreation);
                    op.Pending = op.loss.Pending is { } pending ? new CityEspionageDecision.Lifecycle(pending) : null;
                }
                if (saved.Selection is { } selection)
                { op.selection = parent.Captured.Restore(selection); op.Pending = SelectionDecision(op.selection.Pending); }
                if (saved.Grant is { } grant)
                { op.grant = parent.Grants.Restore(grant); op.Pending = op.grant.Pending is { } pending ? new CityEspionageDecision.Grant(pending) : null; }
                op.presentationFailures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
                return op;
            }
            catch { op.Dispose(); throw; }
        }
    }
}
