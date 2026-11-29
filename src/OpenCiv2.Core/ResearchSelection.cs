using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.Core;

public enum ResearchTopic { Advance, Unit, Improvement }
public enum ResearchAdviceKind { None, Unlocks, SubsequentAdvances }
public sealed record ResearchOption(int Identity, string Name, int? FutureNumber = null, int? Prerequisite = null, string? PrerequisiteName = null);
public sealed record ResearchAdvice(int Recommendation, string Name, int? FutureNumber, ResearchAdviceKind Kind, OwnedList<ResearchOption> Items);
public sealed record ResearchChoiceNotice(int Civilization, int Recommendation, bool HasInvention, bool AlternatePosition, OwnedList<ResearchOption> Options) : ResearchDecision;
public readonly record struct ResearchReply(int Selected, int Extra = 0);
public abstract record ResearchGoalDecision;
public sealed record ResearchEncyclopediaNotice(int Civilization, ResearchTopic Topic, int Identity) : ResearchGoalDecision;
public sealed record ResearchGoalHelp(int Civilization, ResearchTopic Category, int Identity, string Name, int Prerequisite, string PrerequisiteName) : ResearchGoalDecision;
public sealed record ResearchGoalNotice(int Civilization, ResearchTopic Category, bool Icons, OwnedList<ResearchOption> Options, OwnedList<ResearchTopic> OtherCategories) : ResearchGoalDecision;
public sealed record ResearchPathNotice(int Civilization, int Goal, string Name, bool Stealing, OwnedList<ResearchOption> Path) : ResearchGoalDecision;

/// <summary>V03 semantic presentation and compatibility replies for synchronous owners.
/// Retained selection/goal entries return their own list, Help, reference and path decisions.</summary>
public interface IResearchChoiceEffects
{
    bool DiplomacyActive { get; }
    void Advice(ResearchAdvice advice);
    void CloseAdvice();
    void Selected(int civilization, int advance);
    void Encyclopedia(ResearchTopic topic, int identity);
    ResearchReply GoalChoice(ResearchGoalNotice notice);
    int GoalHelp(ResearchTopic topic, int identity, int prerequisite);
    void GoalPath(ResearchPathNotice notice);
}

/// <summary>V03 §§5–6 advice and informational goal operations. Goals never select research or grant knowledge.</summary>
public sealed partial class ResearchGoals(GameState world, RuleTables rules, IResearchChoiceEffects effects)
{
    private readonly GameState world = world;
    private readonly RuleTables rules = rules;
    private readonly IResearchChoiceEffects effects = effects;
    private bool Knows(int c, int a) => CivilizationKnowledge.KnowsAdvance(world.Civilizations, c, a);
    public ResearchOption AdvanceOption(int c, int a) => new(a, rules.Advances[a].Identity.Name,
        a == CivilizationKnowledge.FutureTechnology ? world.Civilizations[c].FutureTechs + 1 : null);

    public ResearchAdvice Advice(int c, int recommendation)
    {
        var advance = AdvanceOption(c, recommendation);
        var items = new List<ResearchOption>();
        for (int u = 0; u < RuleLimits.UnitTypes; ++u)
        {
            if ((int)rules.Units[u].Prerequisite == recommendation && items.Count < 5)
            {
                items.Add(new(u, rules.Units[u].Identity.Name));
            }
        }
        for (int i = 1; i < RuleLimits.Improvements; ++i)
        {
            if ((int)rules.Improvements[i].Prerequisite == recommendation && items.Count < 5)
            {
                items.Add(new(i, rules.Improvements[i].Identity.Name));
            }
        }
        var kind = ResearchAdviceKind.Unlocks;
        if (items.Count == 0)
        {
            for (int a = 0; a < RuleLimits.Advances; ++a)
            {
                var rule = rules.Advances[a];
                if (rule.Enabled && ((int)rule.Prerequisites[0] == recommendation || (int)rule.Prerequisites[1] == recommendation) && items.Count < 5)
                {
                    items.Add(AdvanceOption(c, a));
                }
            }
            kind = items.Count == 0 ? ResearchAdviceKind.None : ResearchAdviceKind.SubsequentAdvances;
        }
        return new(recommendation, advance.Name, advance.FutureNumber, kind, new(items));
    }

    public ResearchOption[] Options(int c, ResearchTopic category, int excludeCurrent)
    {
        var options = new List<ResearchOption>();
        int count = category switch { ResearchTopic.Advance => RuleLimits.Advances, ResearchTopic.Unit => RuleLimits.UnitTypes, _ => RuleLimits.Improvements };
        for (int i = 0; i < count; ++i)
        {
            if (category == ResearchTopic.Advance)
            {
                var rule = rules.Advances[i];
                if (rule.Enabled && !Knows(c, i) && (excludeCurrent == 0 || i != world.Civilizations[c].Researching
                    && (rule.Prerequisites[0] != AdvanceReference.Never || rule.Prerequisites[1] != AdvanceReference.Never)))
                {
                    options.Add(AdvanceOption(c, i));
                }
            }
            else
            {
                int prerequisite = category == ResearchTopic.Unit ? (int)rules.Units[i].Prerequisite : (int)rules.Improvements[i].Prerequisite;
                if (prerequisite >= 0 && !Knows(c, prerequisite) && (excludeCurrent == 0 || prerequisite != world.Civilizations[c].Researching))
                {
                    options.Add(new(i, category == ResearchTopic.Unit ? rules.Units[i].Identity.Name : rules.Improvements[i].Identity.Name,
                        Prerequisite: prerequisite, PrerequisiteName: rules.Advances[prerequisite].Identity.Name));
                }
            }
        }
        return options.ToArray();
    }

    public int[] Path(int c, int goal, int excludeCurrent, int otherCiv)
    {
        var path = new List<int>();
        int admitted = 0;
        for (int a = 0; a < RuleLimits.Advances; ++a)
        {
            var rule = rules.Advances[a];
            if (!rule.Enabled || Knows(c, a))
            {
                continue;
            }

            if (otherCiv == 0)
            {
                if (!Knows(c, (int)rule.Prerequisites[0]) || !Knows(c, (int)rule.Prerequisites[1])
                    || excludeCurrent != 0 && a == world.Civilizations[c].Researching)
                {
                    continue;
                }

                if (admitted != 0 && unchecked((byte)world.Globals.Difficulty) != (byte)Difficulty.Chieftain && !world.Globals.Status.HasScenario
                    && unchecked(a - (world.Civilizations[c].NumAdvances + excludeCurrent)) % 3 == 0)
                {
                    continue;
                }
            }
            else if (!Knows(otherCiv, a))
            {
                continue;
            }

            if (rule.Prerequisites[0] == AdvanceReference.Never && rule.Prerequisites[1] == AdvanceReference.Never)
            {
                continue;
            }

            ++admitted;
            if (Research.DescendsFrom(rules, goal, a))
            {
                if (path.Count == 99)
                {
                    throw new InvalidOperationException("Research goal path exceeds the supported 99 advances.");
                }

                path.Add(a);
            }
        }
        return path.ToArray();
    }

    public Operation Begin(int c, int excludeCurrent = 0, int otherCiv = 0) => new(this, c, excludeCurrent, otherCiv);

    // Compatibility entry for owners that already supply synchronous dialogs.
    public void Run(int c, int excludeCurrent = 0, int otherCiv = 0)
    {
        using var operation = Begin(c, excludeCurrent, otherCiv);
        for (var pending = operation.Resume(); pending is not null; pending = operation.Resume(Answer(pending)))
        { }
    }
    internal ResearchReply Answer(ResearchGoalDecision decision)
    {
        switch (decision)
        {
            case ResearchGoalNotice list:
                return effects.GoalChoice(list);
            case ResearchGoalHelp help:
                return new(effects.GoalHelp(help.Category, help.Identity, help.Prerequisite));
            case ResearchPathNotice path:
                effects.GoalPath(path);
                return new(0);
            case ResearchEncyclopediaNotice page:
                effects.Encyclopedia(page.Topic, page.Identity);
                return new(0);
            default:
                throw new InvalidOperationException("Unknown research goal decision");
        }
    }

    /// <summary>V03 §6 informational list, captured Help operands and path acknowledgment.
    /// No knowledge or research target is changed. Rebuilds read live state after actual replies.</summary>
    public sealed partial class Operation(ResearchGoals parent, int civilization, int excludeCurrent, int otherCiv) : IDisposable
    {
        private ResearchTopic category;
        private bool disposed, faulted, advancing;
        public ResearchGoalDecision? Pending { get; private set; }
        public bool Completed { get; private set; }
        public ResearchGoalDecision? Resume(ResearchReply? reply = null)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            if (faulted || advancing)
            {
                throw new InvalidOperationException("A failed or advancing research goal cannot resume");
            }

            if (Completed)
            {
                return null;
            }

            try
            { advancing = true; return Advance(reply); }
            catch { faulted = true; throw; }
            finally { advancing = false; }
        }
        private ResearchGoalDecision? Advance(ResearchReply? reply)
        {
            if (Pending is not null)
            {
                if (reply is not { } answer)
                {
                    return Pending;
                }

                var previous = Pending;
                Pending = null;
                if (previous is ResearchPathNotice)
                { Completed = true; return null; }
                if (previous is ResearchGoalHelp help)
                {
                    if (answer.Selected == 0)
                    {
                        return Pending = new ResearchEncyclopediaNotice(civilization, help.Category, help.Identity);
                    }

                    if (answer.Selected == 1)
                    {
                        return Pending = new ResearchEncyclopediaNotice(civilization, ResearchTopic.Advance, help.Prerequisite);
                    }
                }
                else if (previous is ResearchGoalNotice list)
                {
                    if (answer.Selected < 0)
                    { Completed = true; return null; }
                    if (answer.Extra == 1)
                    {
                        if (!parent.effects.DiplomacyActive)
                        {
                            if (category == ResearchTopic.Advance)
                            {
                                return Pending = new ResearchEncyclopediaNotice(civilization, category, answer.Selected);
                            }
                            else
                            {
                                int prerequisite = Prerequisite(answer.Selected);
                                string name = category == ResearchTopic.Unit ? parent.rules.Units[answer.Selected].Identity.Name
                                    : parent.rules.Improvements[answer.Selected].Identity.Name;
                                return Pending = new ResearchGoalHelp(civilization, category, answer.Selected, name,
                                    prerequisite, parent.rules.Advances[prerequisite].Identity.Name);
                            }
                        }
                    }
                    else if (answer.Extra is 2 or 3)
                    {
                        category = list.OtherCategories[answer.Extra - 2];
                    }
                    else
                    {
                        int goal = category == ResearchTopic.Advance ? answer.Selected : Prerequisite(answer.Selected);
                        return Pending = new ResearchPathNotice(civilization, goal, parent.rules.Advances[goal].Identity.Name, otherCiv != 0,
                            new(parent.Path(civilization, goal, excludeCurrent, otherCiv).Select(a => parent.AdvanceOption(civilization, a))));
                    }
                }
            }
            var options = parent.Options(civilization, category, excludeCurrent);
            if (options.Length == 0)
            { Completed = true; return null; }
            return Pending = new ResearchGoalNotice(civilization, category, !parent.effects.DiplomacyActive, new(options),
                new(Enum.GetValues<ResearchTopic>().Where(t => t != category)));
        }
        private int Prerequisite(int identity) => category == ResearchTopic.Unit ? (int)parent.rules.Units[identity].Prerequisite
            : (int)parent.rules.Improvements[identity].Prerequisite;
        public void Dispose() { disposed = true; }
    }

}

/// <summary>V03 §5 retained recommendation and resumable player choice. Call Resume without a reply
/// to inspect a pending request; accepting a reply stores it without rerunning availability.</summary>
public sealed partial class ResearchSelection(GameState world, RuleState rules, GameplayRandom random, IResearchChoiceEffects effects,
    int civilization, int forced, string call) : IDisposable
{
    private readonly ResearchGoals goals = new(world, rules.Definitions, effects);
    private bool started, faulted, disposed, advancing;
    private ResearchGoals.Operation? goal;
    private ResearchEncyclopediaNotice? encyclopedia;
    private int recommendation;
    public bool Finished { get; private set; }
    public int Result { get; private set; } = -1;
    public ResearchChoiceNotice? Pending { get; private set; }

    public ResearchChoiceNotice? Resume(ResearchReply? reply = null)
    {
        try
        {
            var pending = ResumeDecision(reply);
            while (pending is ResearchDecision.Goal browsing)
            {
                pending = ResumeDecision(goals.Answer(browsing.Decision));
            }
            return (ResearchChoiceNotice?)pending;
        }
        catch { faulted = true; goal?.Dispose(); throw; }
    }

    public ResearchDecision? ResumeDecision(ResearchReply? reply = null)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted || advancing)
        {
            throw new InvalidOperationException("A failed or advancing research selection cannot resume.");
        }

        try
        { advancing = true; return ResumeCore(reply); }
        catch { faulted = true; goal?.Dispose(); throw; }
        finally { advancing = false; }
    }

    private ResearchDecision? ResumeCore(ResearchReply? reply)
    {
        MapKnowledge.RequireLocal(world);
        if (Finished)
        {
            return null;
        }

        if (encyclopedia is not null)
        {
            if (reply is null)
            {
                return new ResearchDecision.Goal(encyclopedia);
            }

            encyclopedia = null;
            reply = null;
        }
        if (goal is not null)
        {
            if (goal.Resume(reply) is { } pending)
            {
                return new ResearchDecision.Goal(pending);
            }

            goal.Dispose();
            goal = null;
            reply = null;
        }
        if (!started)
        {
            recommendation = Research.Recommend(world, rules, civilization, random, call);
            started = true;
            if (forced == 0 && (world.Globals.Turn == 0 || !world.Globals.HumanPlayers.Contains(civilization & 31) || world.Multiplayer.Saved.AutoplayActive))
            {
                return Finish(recommendation);
            }
        }
        else if (Pending is not null)
        {
            if (reply is not { } answer)
            {
                return Pending;
            }

            Pending = null;
            if (world.Globals.GameOptions.Advice)
            {
                effects.CloseAdvice();
            }

            if (answer.Extra == 2)
            {
                goal = goals.Begin(civilization);
                return ResumeCore(null);
            }
            else if (answer.Extra == 0)
            {
                return Finish(answer.Selected);
            }
            else
            {
                encyclopedia = new(civilization, ResearchTopic.Advance, answer.Selected);
                return ResumeCore(null);
            }
        }
        if (world.Globals.GameOptions.Advice && forced == 0)
        {
            effects.Advice(goals.Advice(civilization, recommendation));
        }

        bool invention = CivilizationKnowledge.KnowsAdvance(world.Civilizations, civilization, AdvanceIds.Invention);
        var options = Research.Options(world, rules.Definitions, civilization, forced).Select(a => goals.AdvanceOption(civilization, a)).ToArray();
        if (options.Length == 0)
        {
            return Finish(recommendation);
        }

        return Pending = new(civilization, recommendation, invention, world.Globals.GameOptions.Advice, new(options));
    }

    private ResearchChoiceNotice? Finish(int selected)
    {
        world.Civilizations[civilization].Researching = unchecked((short)selected);
        Result = selected;
        Finished = true;
        Pending = null;
        effects.Selected(civilization, selected);
        return null;
    }
    public void Dispose() { disposed = true; goal?.Dispose(); }

}
