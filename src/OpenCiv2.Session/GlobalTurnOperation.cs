using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.Session;

public sealed record GlobalTurnOperationState(GlobalTurnThroneState Global, ThroneUpgradeText? Text, InteractionSpec Prompt);

/// <summary>F04 private decisions and report acknowledgements around a retained real
/// global advance. Game-over presentation belongs to the subsequent turn-loop phase.</summary>
public sealed class GlobalTurnOperation(GlobalTurn.Operation operation, Func<int, ParticipantId> recipient,
    Func<EmissaryIntelligence, InteractionSpec>? intelligence = null, Func<ThroneUpgradeText?>? throneContent = null, Func<int, HistorianTopic, (string Author, string Subject)>? historianText = null) : IContinuation
{
    private GlobalTurnDecision? pending;
    private InteractionSpec? window;
    private ThroneUpgradeText? throneText;
    private bool throneTextPrepared;
    private OperationStep? completed;
    private bool faulted, disposed, advancing, progressPublished, arrivalPublished;
    public bool CanCapture => !faulted && !disposed && !advancing && completed is null && throneTextPrepared
        && window is not null && pending is GlobalTurnDecision.Throne && operation.CanCaptureThrone;
    public GlobalTurnOperationState Capture()
    {
        if (!CanCapture)
        { throw new InvalidOperationException("Global presentation has no pending throne checkpoint"); }
        return new(operation.CaptureThrone(), throneText, window!);
    }
    public static void ValidateState(GlobalTurnOperationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        GlobalTurn.ValidateThroneState(saved.Global);
        if (saved.Prompt?.Recipient is not { } seat || saved.Prompt != ThroneInteraction.Prompt(saved.Global.Upgrade, _ => seat, saved.Text))
        { throw new ArgumentException("Retained throne prompt does not match its selection"); }
    }
    public static GlobalTurnOperation Restore(GlobalTurn global, Func<int, ParticipantId> recipient, GlobalTurnOperationState saved,
        Func<EmissaryIntelligence, InteractionSpec>? intelligence = null, Func<ThroneUpgradeText?>? throneContent = null, Func<int, HistorianTopic, (string Author, string Subject)>? historianText = null)
    {
        ValidateState(saved);
        if (recipient(saved.Global.Upgrade.Civilization) != saved.Prompt.Recipient)
        { throw new InvalidDataException("Retained throne belongs to a different recipient"); }
        var operation = global.RestoreThrone(saved.Global);
        return new(operation, recipient, intelligence, throneContent, historianText)
        { pending = operation.Pending, window = saved.Prompt, throneText = saved.Text, throneTextPrepared = true, progressPublished = true };
    }
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (advancing)
        { throw new InvalidOperationException("Global presentation is already advancing"); }
        if (faulted)
        {
            throw new InvalidOperationException("Failed global turn presentation cannot resume");
        }

        if (completed is not null)
        {
            return completed;
        }

        try
        {
            advancing = true;
            GlobalTurnReply? reply = pending switch
            {
                GlobalTurnDecision.Lifecycle choice when LifecycleInteraction.ResearchReply(choice.Choice, input) is { } value => new GlobalTurnReply.Lifecycle(value),
                GlobalTurnDecision.Throne choice when !choice.Upgrade.ActorCurrent || input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout => new GlobalTurnReply.Throne(null),
                GlobalTurnDecision.Throne when input.Kind == OperationInputKind.Choice && input.Choice is { } value => new GlobalTurnReply.Throne(ThroneInteraction.Selection(value)),
                GlobalTurnDecision.History or GlobalTurnDecision.Landing when OutcomeText.Acknowledged(input) => new GlobalTurnReply.Acknowledge(),
                _ => null
            };
            var next = operation.Resume(reply);
            if (pending is GlobalTurnDecision.Throne previous && previous.Upgrade.Accepted is { } accepted)
            {
                ThroneInteraction.Accepted(context, previous.Upgrade, accepted);
            }

            if (!ReferenceEquals(next, pending))
            {
                window = null;
                throneText = null;
                throneTextPrepared = false;
            }

            pending = next;
            if (!progressPublished && operation.Progress is { Awarded: true } progress)
            {
                progressPublished = true;
                context.Effect("throne.progress", new([new("civilization", new CommandValue.Integer(progress.Civilization)), new("progress", new CommandValue.Integer(progress.Progress))]));
            }
            if (!arrivalPublished && operation.Arrival is { } arrival)
            {
                arrivalPublished = true;
                context.Effect("spaceship.arrived", new([new("civilization", new CommandValue.Integer(arrival.Civilization))]));
            }
            if (pending is not null)
            {
                if (pending is GlobalTurnDecision.Throne && !throneTextPrepared)
                { throneText = throneContent?.Invoke(); throneTextPrepared = true; }
                var prompt = pending switch
                {
                    GlobalTurnDecision.Lifecycle choice => LifecycleInteraction.Prompt(context, choice.Choice, recipient, ref window, intelligence),
                    GlobalTurnDecision.Throne choice => window = ThroneInteraction.Prompt(context, choice.Upgrade, recipient, throneText),
                    GlobalTurnDecision.History history => window ??= Chronicle(context, history.Report, recipient, historianText),
                    GlobalTurnDecision.Landing landing => window ??= OutcomeText.Notice($"Spaceship landing\nThe {OutcomeText.Plural(context, landing.Arrival.Civilization)} spaceship has arrived.\n{OutcomeText.Date(context.World, context.World.Globals.Year)}"),
                    _ => throw new InvalidOperationException("Unknown global turn decision")
                };
                context.Publish();
                return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
            }
            context.Publish();
            if (!operation.Completed)
            {
                return new(CommandStatus.Pending) { ReadyToContinue = true };
            }

            context.Effect("turn.global.advanced", new([new("turn", new CommandValue.Integer(context.World.Globals.Turn))]));
            return completed = new(operation.PresentationFailures.Count == 0 ? CommandStatus.Completed : CommandStatus.Failed,
                Code: operation.PresentationFailures.Count == 0 ? "" : "global_turn_presentation_failed");
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
        finally { advancing = false; }
    }
    internal static InteractionSpec Chronicle(OperationContext context, HistorianReport report, Func<int, ParticipantId> recipient,
        Func<int, HistorianTopic, (string Author, string Subject)>? historianText)
    {
        int turn = context.World.Globals.Turn;
        var (author, subject) = historianText?.Invoke(turn, report.Topic) ?? ("", "");
        if (string.IsNullOrWhiteSpace(author))
        {
            author = new[] { "Mira", "Lin", "Aster", "Samira", "Felix" }[Math.Abs(turn) % 5];
        }

        if (string.IsNullOrWhiteSpace(subject))
        {
            subject = report.Topic switch
            {
                HistorianTopic.Wealth => "Wealth",
                HistorianTopic.Units => "Army size",
                HistorianTopic.Knowledge => "Knowledge",
                HistorianTopic.Happiness => "Happiness",
                _ => "Population"
            };
        }

        var rows = new OwnedList<ScoreDisplay.Entry>(report.Ranks.Select(rank =>
            new ScoreDisplay.Entry(rank.Rank, OutcomeText.Plural(context, rank.Civilization), rank.Civilization == context.World.Multiplayer.LocalHuman)));
        var prompt = new InteractionSpec($"Historian report — {subject}\n{author}\n" + string.Join("\n", rows.Select(r => $"{r.Rank}. {r.Name}")),
            recipient(context.World.Multiplayer.LocalHuman), null, new([0]), Cancellable: false)
        { Options = new([new(0, "Continue")]) };
        new ScoreDisplay.Chronicle(author, subject, rows).Attach(prompt);
        return prompt;
    }

    public void Dispose() { disposed = true; operation.Dispose(); }
}
