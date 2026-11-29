using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;

namespace OpenCiv2.Core;

public sealed record ResearchGoalState(int Civilization, int ExcludeCurrent, int OtherCivilization,
    ResearchTopic Category, bool Completed, ResearchGoalDecision? Pending);

public sealed partial class ResearchGoals
{
    public Operation Restore(ResearchGoalState saved)
    {
        ValidateState(saved);
        return new(this, saved.Civilization, saved.ExcludeCurrent, saved.OtherCivilization, saved);
    }
    public static void ValidateState(ResearchGoalState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Civilization is < 0 or >= EntityLimits.Civilizations || saved.OtherCivilization is < 0 or >= EntityLimits.Civilizations
            || !Enum.IsDefined(saved.Category) || saved.Completed && saved.Pending is not null
            || !saved.Completed && saved.Pending is null && saved.Category != ResearchTopic.Advance)
        {
            throw new ArgumentException("Invalid research goal state");
        }

        switch (saved.Pending)
        {
            case null:
                break;
            case ResearchGoalNotice list when list.Civilization == saved.Civilization && list.Category == saved.Category:
                if (list.Options is null || list.Options.Count == 0 || !ValidOptions(list.Options, list.Category)
                    || list.OtherCategories is null || !list.OtherCategories.SequenceEqual(Enum.GetValues<ResearchTopic>().Where(t => t != saved.Category)))
                {
                    throw new ArgumentException("Invalid retained research goal list");
                }

                break;
            case ResearchGoalHelp help when help.Civilization == saved.Civilization && help.Category == saved.Category:
                if (help.Category == ResearchTopic.Advance || !ValidIdentity(help.Identity, help.Category)
                    || !ValidIdentity(help.Prerequisite, ResearchTopic.Advance) || help.Name is null || help.PrerequisiteName is null)
                {
                    throw new ArgumentException("Invalid retained research goal help");
                }

                break;
            case ResearchEncyclopediaNotice page when page.Civilization == saved.Civilization && Enum.IsDefined(page.Topic):
                // The accepted encyclopedia identity is forwarded, without a new eligibility check.
                break;
            case ResearchPathNotice path when path.Civilization == saved.Civilization:
                if (!ValidIdentity(path.Goal, ResearchTopic.Advance) || path.Name is null || path.Stealing != (saved.OtherCivilization != 0)
                    || path.Path is null || path.Path.Count > 99 || !ValidOptions(path.Path, ResearchTopic.Advance))
                {
                    throw new ArgumentException("Invalid retained research goal path");
                }

                break;
            default:
                throw new ArgumentException("Invalid research goal decision");
        }
    }
    private static bool ValidIdentity(int id, ResearchTopic topic) => id >= 0 && id < (topic switch
    { ResearchTopic.Advance => RuleLimits.Advances, ResearchTopic.Unit => RuleLimits.UnitTypes, _ => RuleLimits.Improvements });
    private static bool ValidOptions(IEnumerable<ResearchOption> options, ResearchTopic topic) => options.All(option => option is not null
        && ValidIdentity(option.Identity, topic) && option.Name is not null
        && (topic == ResearchTopic.Advance ? option.Prerequisite is null && option.PrerequisiteName is null
            : option.Prerequisite is { } prerequisite && ValidIdentity(prerequisite, ResearchTopic.Advance)
                && option.PrerequisiteName is not null && option.FutureNumber is null));
    public sealed partial class Operation
    {
        public bool CanCapture => !disposed && !faulted && !advancing
            && civilization is >= 0 and < EntityLimits.Civilizations && otherCiv is >= 0 and < EntityLimits.Civilizations;
        internal Operation(ResearchGoals parent, int civilization, int excludeCurrent, int otherCiv, ResearchGoalState saved)
            : this(parent, civilization, excludeCurrent, otherCiv)
        { category = saved.Category; Completed = saved.Completed; Pending = saved.Pending; }
        public ResearchGoalState Capture()
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (!CanCapture)
            {
                throw new InvalidOperationException("Research goal has no checkpoint boundary");
            }

            var saved = new ResearchGoalState(civilization, excludeCurrent, otherCiv, category, Completed, Pending);
            ValidateState(saved);
            return saved;
        }
    }
}
