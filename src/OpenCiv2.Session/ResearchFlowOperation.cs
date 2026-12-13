using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>V03 completion/accumulation with private selection, grant and government decisions.</summary>
public sealed class ResearchFlowOperation(ResearchOperation operation, Func<int, ParticipantId> recipient,
    Func<EmissaryIntelligence, InteractionSpec>? intelligence = null) : IContinuation
{
    private ResearchDecision? pending;
    private InteractionSpec? intelligenceWindow;
    private OperationStep? completed;
    private bool faulted;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (faulted)
        { throw new InvalidOperationException("A failed research presentation cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            pending = operation.Resume(ResearchFlowInteraction.Reply(pending, input));
            if (pending is not null)
            {
                context.Publish();
                return new(CommandStatus.AwaitingInteraction, Interaction:
                    ResearchFlowInteraction.Prompt(context, pending, recipient, ref intelligenceWindow, intelligence))
                { DismissWithinRound = pending is ResearchDecision.Goal };
            }
            if (!operation.Finished)
            { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
            var values = new OwnedList<NamedValue>([new("advance", new CommandValue.Integer(operation.Result ?? -1))]);
            context.Effect("research.flow.completed", values);
            return completed = operation.PresentationFailures.Count == 0 ? new(Result: values)
                : new(CommandStatus.Failed, values, "research_presentation_failed");
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
    }
    public void Dispose() => operation.Dispose();
}

/// <summary>Private V03 layout hints on an issued choice, outside the saved interaction schema.</summary>
public sealed record ResearchDisplay(string Title, string? Advice, bool IsChooser, OwnedList<InteractionOption>? Subjects)
{
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<InteractionSpec, ResearchDisplay> layouts = new();
    public static ResearchDisplay? Read(InteractionSpec? spec) => spec is not null && layouts.TryGetValue(spec, out var result) ? result : null;
    internal static InteractionSpec Attach(InteractionSpec prompt, string title, string? advice = null, bool chooser = true, OwnedList<InteractionOption>? subjects = null)
    {
        layouts.GetValue(prompt, _ => new(title, advice, chooser, subjects));
        return prompt;
    }
}

internal static class ResearchFlowInteraction
{
    internal static IEnumerable<int> ChoiceValues(ResearchChoiceNotice choice) => choice.Options.Select(o => o.Identity).Append(100)
        .Concat(choice.Options.Select(o => ResearchGoalInteraction.HelpBase + o.Identity));
    internal static void ValidatePrepared(InteractionSpec prompt, ParticipantId recipient, IEnumerable<int> choices,
        bool cancellable, bool allowEmptyOptions = false, ResearchGoalDecision? reference = null)
    {
        // Older retained pages have no navigation target. Preserve that exact prompt;
        // a supplied target must match the actual saved decision, never its display text.
        RetainedInteraction.Validate(prompt, recipient, choices, cancellable, allowEmptyOptions,
            prompt.Target is null ? null : ResearchReference.Target(reference));
        if (reference is ResearchGoalNotice)
        { ResearchDisplay.Attach(prompt, "Research goals"); }
        else if (reference is ResearchGoalHelp)
        {
            ResearchDisplay.Attach(prompt, "Prerequisite help", chooser: false);
        }
        else if (reference is ResearchEncyclopediaNotice)
        {
            ResearchDisplay.Attach(prompt, "Research reference", chooser: false);
        }
        else if (reference is ResearchPathNotice)
        {
            ResearchDisplay.Attach(prompt, "Available advances", chooser: false);
        }
        else if (!cancellable && prompt.Choices.Contains(100) && prompt.Choices.Any(i => i >= ResearchGoalInteraction.HelpBase))
        { ResearchDisplay.Attach(prompt, "Research"); }
    }

    internal static ResearchReply? Reply(ResearchDecision? pending, OperationInput input) => pending switch
    {
        ResearchDecision.Goal goal => ResearchGoalInteraction.Reply(goal.Decision, input),
        ResearchChoiceNotice when input.Kind == OperationInputKind.Choice && input.Choice == 100 => new(0, 2),
        ResearchChoiceNotice help when input.Kind == OperationInputKind.Choice && input.Choice is { } encoded
            && help.Options.Any(o => o.Identity == encoded - ResearchGoalInteraction.HelpBase) => new(encoded - ResearchGoalInteraction.HelpBase, 1),
        ResearchDecision.Grant grant => ResearchGrantInteraction.ResearchReply(grant.Decision, input),
        ResearchChoiceNotice choice when input.Kind == OperationInputKind.Choice && input.Choice is { } value
            && choice.Options.Any(o => o.Identity == value) => new(value),
        _ => null
    };
    internal static InteractionSpec Prompt(OperationContext context, ResearchDecision pending, Func<int, ParticipantId> recipient,
        ref InteractionSpec? intelligenceWindow, Func<EmissaryIntelligence, InteractionSpec>? intelligence = null)
    {
        if (pending is ResearchDecision.Goal goal)
        {
            return ResearchGoalInteraction.Prompt(context, goal.Decision, recipient);
        }

        if (pending is ResearchDecision.Grant grant)
        {
            return ResearchGrantInteraction.Prompt(context, grant.Decision, recipient,
            intelligence ?? ResearchGrantInteraction.RequiredIntelligence, ref intelligenceWindow);
        }
        var choice = (ResearchChoiceNotice)pending;
        return ChoicePrompt(context, choice, recipient(choice.Civilization));
    }
    internal static InteractionSpec ChoicePrompt(OperationContext context, ResearchChoiceNotice choice, ParticipantId recipient, bool forced = false)
    {
        var options = choice.Options.Select(o => new InteractionOption(o.Identity, ResearchText.Label(context, o)) { Illustration = ResearchIllustrations.For(context.Process.Rules.Definitions, ResearchTopic.Advance, o.Identity) }).ToList();
        options.Add(new(100, ResearchText.Read(context, ResearchTextKind.GoalAction, "Research goal")));
        options.AddRange(choice.Options.Select(o => new InteractionOption(ResearchGoalInteraction.HelpBase + o.Identity, ResearchText.Help(context, o)) { Illustration = ResearchIllustrations.For(context.Process.Rules.Definitions, ResearchTopic.Advance, o.Identity) }));
        if (forced)
        {
            options.Add(new(-1, ResearchText.Read(context, ResearchTextKind.None, "None")));
        }

        string adjective = forced ? CivilizationText.Adjective(context.World, context.Process.Rules, choice.Civilization) : "";
        string prompt = forced ? ResearchText.Read(context, ResearchTextKind.ForcedChoice,
            $"Choose research for the {adjective} civilization.", new(Civilization: adjective))
            : ResearchText.Read(context, ResearchTextKind.Choice, "Choose the next advance.");
        var message = !forced && context.Advice is { } advice && advice.Actor == choice.Civilization && advice.Advance == choice.Recommendation ? advice.Message : null;
        return ResearchDisplay.Attach(new(prompt, recipient, null,
            new(options.Select(o => o.Value)), Cancellable: false)
        { Options = new(options) }, "Research", message);
    }
}
