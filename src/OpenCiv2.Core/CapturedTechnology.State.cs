using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Core;

public enum CapturedTechnologyPhase { Initial, Choice, Goal, Grant, Completed }
public sealed record CapturedTechnologyState(int Civilization, int Victim, string Call, CapturedTechnologyPhase Phase,
    bool Interactive, int Best, int BestValue, int? Selected, int? Result, OwnedList<string> PresentationFailures)
{
    public CapturedTechnologyChoice? Choice { get; init; }
    public ResearchGoalState? Goal { get; init; }
    public ResearchGrantState? Grant { get; init; }
}

public sealed partial class CapturedTechnology
{
    public Operation Restore(CapturedTechnologyState saved)
    {
        ValidateState(saved);
        return new(this, saved.Civilization, saved.Victim, saved.Call, saved);
    }
    public static void ValidateState(CapturedTechnologyState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Civilization is < 0 or >= EntityLimits.Civilizations || saved.Victim is < 0 or >= EntityLimits.Civilizations
            || string.IsNullOrEmpty(saved.Call) || !Enum.IsDefined(saved.Phase) || saved.Best is < -1 or >= RuleLimits.Advances
            || (saved.Phase == CapturedTechnologyPhase.Choice) != (saved.Choice is not null)
            || (saved.Phase == CapturedTechnologyPhase.Goal) != (saved.Goal is not null)
            || (saved.Phase == CapturedTechnologyPhase.Grant) != (saved.Grant is not null)
            || saved.Selected is < 0 or >= RuleLimits.Advances || saved.Result is < 0 or >= RuleLimits.Advances
            || (saved.Phase == CapturedTechnologyPhase.Grant || saved.Result is not null) != (saved.Selected is not null)
            || saved.Phase != CapturedTechnologyPhase.Completed && saved.Result is not null
            || saved.Phase == CapturedTechnologyPhase.Completed && saved.Result != saved.Selected
            || saved.Phase is CapturedTechnologyPhase.Choice or CapturedTechnologyPhase.Goal or CapturedTechnologyPhase.Grant
                && (saved.Civilization == 0 || saved.Victim == 0 || saved.Best < 0)
            || saved.PresentationFailures is null || saved.PresentationFailures.Any(error => error is null)
            || saved.Phase == CapturedTechnologyPhase.Initial && (saved.Interactive || saved.Best != -1 || saved.BestValue != -999 || saved.PresentationFailures.Count != 0))
        {
            throw new ArgumentException("Invalid captured technology state");
        }

        if (saved.Choice is { } choice && (choice.Civilization != saved.Civilization || choice.Victim != saved.Victim
            || choice.Interactive != saved.Interactive || choice.Recommendation != saved.Best || choice.Options is null
            || !choice.Interactive && choice.Options.Count != 0
            || choice.Options.Any(option => option is null || option.Identity is < 0 or >= RuleLimits.Advances || option.Name is null
                || option.FutureNumber is not null || option.Prerequisite is not null || option.PrerequisiteName is not null)))
        {
            throw new ArgumentException("Invalid captured technology choice");
        }

        if (saved.Goal is { } goal)
        {
            ResearchGoals.ValidateState(goal);
            if (goal.Civilization != saved.Civilization || goal.ExcludeCurrent != 0 || goal.OtherCivilization != saved.Victim
                || goal.Completed || goal.Pending is null)
            {
                throw new ArgumentException("Invalid captured technology goal child");
            }
        }
        if (saved.Grant is { } grant)
        {
            ResearchGrants.ValidateState(grant);
            if (grant.Civilization != saved.Civilization || grant.Source != saved.Victim || grant.Advance != saved.Selected
                || grant.SkipPedia || grant.Call != saved.Call + "/grant" || grant.Phase == ResearchGrantPhase.Completed)
            {
                throw new ArgumentException("Invalid captured technology grant child");
            }
        }
    }
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing && !string.IsNullOrEmpty(call)
            && civilization is >= 0 and < EntityLimits.Civilizations && victim is >= 0 and < EntityLimits.Civilizations
            && (grant?.CanCapture ?? true) && (goal?.CanCapture ?? true);
        internal Operation(CapturedTechnology parent, int civilization, int victim, string call, CapturedTechnologyState saved)
            : this(parent, civilization, victim, call)
        {
            started = saved.Phase != CapturedTechnologyPhase.Initial;
            interactive = saved.Interactive;
            best = saved.Best;
            bestValue = saved.BestValue;
            selected = saved.Selected ?? 0;
            Result = saved.Result;
            Finished = saved.Phase == CapturedTechnologyPhase.Completed;
            Pending = saved.Choice;
            presentationFailures.AddRange(saved.PresentationFailures.Select(error => new InvalidOperationException(error)));
            if (saved.Goal is { } browsing)
            { goal = parent.Goals.Restore(browsing); Pending = new CapturedTechnologyDecision.Goal(goal.Pending!); }
            if (saved.Grant is { } giving)
            { grant = parent.Grants.Restore(giving); Pending = grant.Pending is { } pending ? new CapturedTechnologyDecision.Grant(pending) : null; }
        }
        public CapturedTechnologyState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            {
                throw new InvalidOperationException("Captured technology has no checkpoint boundary");
            }

            var phase = Finished ? CapturedTechnologyPhase.Completed : !started ? CapturedTechnologyPhase.Initial
                : grant is not null ? CapturedTechnologyPhase.Grant : goal is not null ? CapturedTechnologyPhase.Goal : CapturedTechnologyPhase.Choice;
            var saved = new CapturedTechnologyState(civilization, victim, call, phase, interactive, best, bestValue,
                grant is not null || Result is not null ? selected : null, Result, new(presentationFailures.Select(error => error.Message)))
            { Choice = Pending as CapturedTechnologyChoice, Goal = goal?.Capture(), Grant = grant?.Capture() };
            ValidateState(saved);
            return saved;
        }
    }
}
