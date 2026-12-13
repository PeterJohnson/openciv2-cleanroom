using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>Private V03 goal lists, captured Help operands and informational path pages.
/// Encoded choices are presentation inputs only; the core receives the distinct extra result.</summary>
internal static class ResearchGoalInteraction
{
    internal const int HelpBase = 1000, CategoryBase = 200;
    internal static IEnumerable<int> Choices(ResearchGoalDecision decision) => decision switch
    {
        ResearchGoalNotice list => list.Options.Select(o => o.Identity)
            .Concat(list.Icons ? list.Options.Select(o => HelpBase + o.Identity) : [])
            .Concat(list.OtherCategories.Select((_, i) => CategoryBase + i)),
        ResearchGoalHelp => [0, 1],
        ResearchPathNotice or ResearchEncyclopediaNotice => [0],
        _ => throw new ArgumentException("Invalid research goal decision")
    };
    internal static string Label(ResearchOption option) => option.FutureNumber is { } future ? $"{option.Name} {future}"
        : option.PrerequisiteName is { } prerequisite ? $"{option.Name} ({prerequisite})" : option.Name;
    internal static ResearchReply? Reply(ResearchGoalDecision decision, OperationInput input)
    {
        if (input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout)
        {
            return new(-1);
        }

        if (input.Kind != OperationInputKind.Choice || input.Choice is not { } value)
        {
            return null;
        }

        if (decision is ResearchGoalNotice list)
        {
            if (value >= CategoryBase && value < CategoryBase + list.OtherCategories.Count)
            {
                return new(list.Options[0].Identity, value - CategoryBase + 2);
            }

            if (list.Icons && value >= HelpBase && list.Options.Any(o => o.Identity == value - HelpBase))
            {
                return new(value - HelpBase, 1);
            }

            return list.Options.Any(o => o.Identity == value) ? new(value) : null;
        }
        return decision is ResearchGoalHelp && value is 0 or 1 || decision is ResearchPathNotice or ResearchEncyclopediaNotice && value == 0 ? new(value) : null;
    }
    internal static InteractionSpec Prompt(OperationContext context, ResearchGoalDecision decision, Func<int, ParticipantId> recipient)
    {
        switch (decision)
        {
            case ResearchGoalNotice list:
                var options = list.Options.Select(o => new InteractionOption(o.Identity, ResearchText.Label(context, o)) { Illustration = ResearchIllustrations.For(context.Process.Rules.Definitions, list.Category, o.Identity) }).ToList();
                if (list.Icons)
                {
                    options.AddRange(list.Options.Select(o => new InteractionOption(HelpBase + o.Identity, ResearchText.Help(context, o)) { Illustration = ResearchIllustrations.For(context.Process.Rules.Definitions, list.Category, o.Identity) }));
                }

                options.AddRange(list.OtherCategories.Select((category, i) => new InteractionOption(CategoryBase + i, category switch
                {
                    ResearchTopic.Advance => ResearchText.Read(context, ResearchTextKind.BrowseAdvances, "Browse advances"),
                    ResearchTopic.Unit => ResearchText.Read(context, ResearchTextKind.BrowseUnits, "Browse units"),
                    _ => ResearchText.Read(context, ResearchTextKind.BrowseImprovements, "Browse improvements")
                })));
                return ResearchDisplay.Attach(new(ResearchText.Read(context, ResearchTextKind.Goal, "Choose a research goal to see the advances leading to it."), recipient(list.Civilization), null, new(options.Select(o => o.Value)))
                { Options = new(options) }, list.Category switch { ResearchTopic.Advance => "Advance goals", ResearchTopic.Unit => "Unit goals", _ => "Improvement goals" });
            case ResearchGoalHelp help:
                return ResearchDisplay.Attach(new(ResearchText.Read(context, ResearchTextKind.Help, "Which subject would you like help with?"), recipient(help.Civilization), null, new([0, 1]))
                { Options = new([new(0, help.Name) { Illustration = ResearchIllustrations.For(context.Process.Rules.Definitions, help.Category, help.Identity) }, new(1, help.PrerequisiteName) { Illustration = ResearchIllustrations.For(context.Process.Rules.Definitions, ResearchTopic.Advance, help.Prerequisite) }]) }, "Prerequisite help", chooser: false);
            case ResearchEncyclopediaNotice page:
                return ResearchDisplay.Attach(new(ResearchReference.Text(context, page.Topic, page.Identity), recipient(page.Civilization), ResearchReference.Target(page), new([0]))
                { Options = new([new(0, ResearchText.Read(context, ResearchTextKind.Back, "Back"))]) }, "Research reference", chooser: false);
            case ResearchPathNotice path:
                string action = path.Stealing ? "steal" : "research";
                string names = string.Join(", ", path.Path.Select(option => ResearchText.Label(context, option)));
                string stock = path.Path.Count == 0 ? $"No available advances to {action} toward {path.Name}."
                    : $"Advances to {action} toward {path.Name}: {names}.";
                var kind = path.Stealing ? path.Path.Count == 0 ? ResearchTextKind.NoStealPath : ResearchTextKind.StealPath
                    : path.Path.Count == 0 ? ResearchTextKind.NoResearchPath : ResearchTextKind.ResearchPath;
                string message = ResearchText.Read(context, kind, stock, new(Name: path.Name, Path: names));
                return ResearchDisplay.Attach(new(message, recipient(path.Civilization), null, new([0])) { Options = new([new(0, ResearchText.Read(context, ResearchTextKind.Continue, "Continue"))]) },
                    path.Stealing ? "Advances to steal" : "Research path", chooser: false,
                    subjects: new(path.Path.Select(option => new InteractionOption(option.Identity, ResearchText.Label(context, option))
                    { Illustration = ResearchIllustrations.For(context.Process.Rules.Definitions, ResearchTopic.Advance, option.Identity) })));
            default:
                throw new InvalidOperationException("Unknown research goal decision");
        }
    }
}
