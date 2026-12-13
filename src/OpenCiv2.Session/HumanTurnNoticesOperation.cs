using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>Private F04 council invitation/advice and tutorial notices. Closing a tutorial
/// acknowledges it; declining or cancelling the invitation never opens the council.</summary>
public sealed partial class HumanTurnNoticesOperation(HumanTurnNotices.Operation operation, Func<int, ParticipantId> recipient,
    Func<int, IContinuation>? council = null) : IContinuation
{
    private HumanTurnNotice? pending;
    private InteractionSpec? window;
    private OperationStep? completed;
    private bool faulted, disposed, advancing, councilEntered;
    private IContinuation? councilOperation;
    private string councilFailure = "";
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (advancing)
        { throw new InvalidOperationException("Turn notices are already advancing"); }
        if (faulted)
        { throw new InvalidOperationException("Failed turn notices cannot resume"); }
        if (completed is not null)
        { return completed; }
        advancing = true;
        try
        {
            while (true)
            {
                if (councilOperation is not null)
                {
                    var step = councilOperation.Resume(context, input);
                    if (!step.Status.Terminal())
                    { return step; }
                    councilOperation.Dispose();
                    councilOperation = null;
                    if (step.Status == CommandStatus.Failed)
                    { councilFailure = step.Code.Length == 0 ? "council_failed" : step.Code; }
                    input = new(OperationInputKind.Choice, 0);
                }
                int? answer = pending is null ? null : input.Kind switch
                {
                    OperationInputKind.Choice => input.Choice,
                    OperationInputKind.Cancel or OperationInputKind.Timeout => 1,
                    _ => null
                };
                var next = operation.Resume(answer);
                if (!ReferenceEquals(next, pending))
                { window = null; councilEntered = false; }
                pending = next;
                if (pending is HumanTurnNotice.Council advice && council is not null && !councilEntered)
                {
                    councilEntered = true;
                    councilOperation = council(advice.Summary.Civilization);
                    input = new();
                    continue;
                }
                if (pending is not null)
                {
                    window ??= Prompt(context, pending);
                    context.Publish();
                    return new(CommandStatus.AwaitingInteraction, Interaction: window);
                }
                context.Effect("turn.human.notices.completed", new([]));
                return completed = new(operation.PresentationFailures.Count == 0 && councilFailure.Length == 0
                    ? CommandStatus.Completed : CommandStatus.Failed,
                    Code: councilFailure.Length != 0 ? councilFailure : operation.PresentationFailures.Count == 0 ? "" : "human_turn_notices_presentation_failed");
            }
        }
        catch { faulted = true; Dispose(); context.Publish(); throw; }
        finally { advancing = false; }
    }
    private InteractionSpec Prompt(OperationContext context, HumanTurnNotice notice)
    {
        if (notice is HumanTurnNotice.CouncilInvitation invitation)
        {
            return new($"High Council — {OutcomeText.Plural(context, invitation.Civilization)}\n"
                + $"{OutcomeText.Date(context.World, invitation.Year)} — {invitation.CityName}\nConsult your advisors?",
                recipient(invitation.Civilization), null, new([0, 1]))
            { Options = new([new(0, "Consult council"), new(1, "Continue turn")]) };
        }
        int owner;
        string text;
        if (notice is HumanTurnNotice.Council council)
        {
            return StockCouncil(context, council.Summary, recipient(council.Summary.Civilization));
        }
        else if (notice is HumanTurnNotice.Tutorial hint)
        {
            owner = hint.Civilization;
            text = hint.Kind switch
            {
                HumanTurnHint.FirstMove => "First move\nSelect a unit to explore or establish your first city.",
                HumanTurnHint.FirstHelp => "Managing your cities\nReview food, production and worked tiles in the city report.",
                HumanTurnHint.SecondHelp => "Planning your civilization\nReview research, tax rates and relations with other civilizations.",
                HumanTurnHint.OneCity => "Building another city\nYour first city has grown. Consider producing Settlers to establish another city.",
                HumanTurnHint.Expansion => "Expanding your civilization\nConsider producing Settlers and finding a suitable location for another city.",
                _ => throw new InvalidOperationException("Unknown turn hint")
            };
            var kind = hint.Kind switch
            {
                HumanTurnHint.FirstMove => TutorialTextKind.FirstMove,
                HumanTurnHint.FirstHelp => TutorialTextKind.FirstHelp,
                HumanTurnHint.SecondHelp => TutorialTextKind.SecondHelp,
                HumanTurnHint.OneCity => TutorialTextKind.OneCity,
                HumanTurnHint.Expansion => TutorialTextKind.Expansion,
                _ => throw new InvalidOperationException("Unknown turn hint")
            };
            text = TutorialText.Read(context, kind, text);
            var (subject, option) = Guide(hint.Kind);
            return new(text, recipient(owner), subject.Target(), new([0])) { Options = new([option]) };
        }
        throw new InvalidOperationException("Unknown turn notice");
    }

    private static (EncyclopediaSubject Subject, InteractionOption Option) Guide(HumanTurnHint kind)
    {
        var (heading, building) = kind switch
        {
            HumanTurnHint.FirstMove => ("Your first move", 0),
            HumanTurnHint.FirstHelp => ("City growth", BuildingIds.Granary),
            HumanTurnHint.SecondHelp => ("Planning research", BuildingIds.Library),
            HumanTurnHint.OneCity or HumanTurnHint.Expansion => ("Founding another city", 0),
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        int slot = building == 0 ? UnitTypeIds.Settlers : building;
        return (new(building == 0 ? EncyclopediaSubjectKind.Unit : EncyclopediaSubjectKind.Improvement, slot),
            new(0, "Continue", heading)
            { Illustration = new(building == 0 ? RuleIllustrationKind.Unit : RuleIllustrationKind.Building, slot) });
    }
    internal static InteractionSpec StockCouncil(OperationContext context, CouncilSummary s, ParticipantId recipient)
    {
        var advances = context.Process.Rules.Definitions.Advances;
        string research = s.Research >= 0 && s.Research < advances.Length ? advances[s.Research].Identity.Name : "No research selected";
        string text = $"High Council\nMilitary: {s.Units} units. Review city defenses before sending units abroad.\n"
            + $"Science: {research}; {s.ScienceRate * 10}% allocated to science.\n"
            + $"Treasury: {s.Gold} gold; {s.TaxRate * 10}% allocated to taxes.\n"
            + $"Foreign affairs: {s.Wars} wars.\nDomestic affairs: {s.Cities} cities, {s.Population} citizens, {s.Disorder} cities in disorder.\n"
            + (s.Disorder > 0 ? "Review workers and happiness in cities with disorder." : "Review food and production before expanding.");
        return new(text, recipient, null, new([0])) { Options = new([new(0, "Continue")]) };
    }
    public void Dispose() { disposed = true; councilOperation?.Dispose(); councilOperation = null; operation.Dispose(); }
}
