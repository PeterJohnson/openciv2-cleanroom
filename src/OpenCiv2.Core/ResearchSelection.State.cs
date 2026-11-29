using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Core;

public sealed record ResearchSelectionState(int Civilization, int Forced, string Call, bool Started,
    int Recommendation, bool Finished, int Result, ResearchChoiceNotice? Choice,
    ResearchGoalState? Goal, ResearchEncyclopediaNotice? Encyclopedia);

public sealed partial class ResearchSelection
{
    public bool CanCapture => !disposed && !faulted && !advancing && civilization is >= 0 and < EntityLimits.Civilizations
        && !string.IsNullOrWhiteSpace(call) && (goal?.CanCapture ?? true);
    public ResearchDecision? Decision => Pending is not null ? Pending
        : encyclopedia is not null ? new ResearchDecision.Goal(encyclopedia)
        : goal?.Pending is { } child ? new ResearchDecision.Goal(child) : null;

    public ResearchSelectionState Capture()
    {
        if (!CanCapture)
        { throw new InvalidOperationException("Research selection has no checkpoint boundary"); }
        var saved = new ResearchSelectionState(civilization, forced, call, started, recommendation, Finished, Result,
            Pending, goal?.Capture(), encyclopedia);
        ValidateState(saved);
        return saved;
    }
    public static ResearchSelection Restore(GameState world, RuleState rules, GameplayRandom random,
        IResearchChoiceEffects effects, ResearchSelectionState saved)
    {
        ValidateState(saved);
        var operation = new ResearchSelection(world, rules, random, effects, saved.Civilization, saved.Forced, saved.Call)
        {
            started = saved.Started,
            recommendation = saved.Recommendation,
            Finished = saved.Finished,
            Result = saved.Result,
            Pending = saved.Choice,
            encyclopedia = saved.Encyclopedia
        };
        operation.goal = saved.Goal is null ? null : operation.goals.Restore(saved.Goal);
        return operation;
    }
    public static void ValidateState(ResearchSelectionState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        int decisions = (saved.Choice is null ? 0 : 1) + (saved.Goal is null ? 0 : 1) + (saved.Encyclopedia is null ? 0 : 1);
        if (saved.Civilization is < 0 or >= EntityLimits.Civilizations || string.IsNullOrWhiteSpace(saved.Call)
            || saved.Recommendation is < -1 or >= RuleLimits.Advances
            || !saved.Started && (saved.Finished || saved.Recommendation != 0 || decisions != 0)
            || saved.Started && decisions != (saved.Finished ? 0 : 1)
            || !saved.Finished && saved.Result != -1)
        { throw new ArgumentException("Invalid research selection state"); }
        if (saved.Choice is { } choice)
        {
            if (choice.Civilization != saved.Civilization || choice.Recommendation != saved.Recommendation
                || choice.Options is null || choice.Options.Count is < 1 or > RuleLimits.Advances)
            { throw new ArgumentException("Invalid retained research choices"); }
            int previous = -1;
            foreach (var option in choice.Options)
            {
                if (option is null || option.Identity <= previous || option.Identity >= RuleLimits.Advances || option.Name is null
                    || option.Prerequisite is not null || option.PrerequisiteName is not null
                    || (option.Identity == CivilizationKnowledge.FutureTechnology ? option.FutureNumber is not (>= 1 and <= 256) : option.FutureNumber is not null))
                { throw new ArgumentException("Invalid retained research option"); }
                previous = option.Identity;
            }
        }
        if (saved.Goal is { } child)
        {
            ResearchGoals.ValidateState(child);
            if (child.Civilization != saved.Civilization || child.ExcludeCurrent != 0 || child.OtherCivilization != 0
                || child.Completed || child.Pending is null)
            { throw new ArgumentException("Invalid research selection goal child"); }
        }
        if (saved.Encyclopedia is { } page && (page.Civilization != saved.Civilization || page.Topic != ResearchTopic.Advance))
        { throw new ArgumentException("Invalid research selection encyclopedia"); }
    }
}
