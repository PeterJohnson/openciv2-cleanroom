using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

public sealed record ResearchSelectionOperationState(ResearchSelectionState Selection, ParticipantId Recipient, InteractionSpec? Prepared);

/// <summary>S03 §6 forced V03 research choice, with real Help/goal children and an explicit
/// None choice. The trusted parent supplies the editor recipient and owns admission.</summary>
public sealed class ResearchSelectionOperation : IContinuation
{
    private readonly ResearchSelection operation;
    private readonly ParticipantId recipient;
    private InteractionSpec? prepared;
    private OperationStep? completed;
    private bool disposed, faulted, advancing;

    public ResearchSelectionOperation(ResearchSelection operation, ParticipantId recipient)
    {
        if (operation.Capture() is { Forced: 0 } or { Finished: true } || recipient.Value == 0)
        { throw new ArgumentException("Editor research selection requires a live forced choice and a recipient"); }
        this.operation = operation;
        this.recipient = recipient;
    }
    public bool CanCapture => !disposed && !faulted && !advancing && completed is null && operation.CanCapture
        && (operation.Decision is null || prepared is not null);
    public ResearchSelectionOperationState Capture()
    {
        if (!CanCapture)
        { throw new InvalidOperationException("Research editor has no session checkpoint boundary"); }
        var saved = new ResearchSelectionOperationState(operation.Capture(), recipient, prepared);
        ValidateState(saved);
        return saved;
    }
    public static ResearchSelectionOperation Restore(GameState world, RuleState rules, GameplayRandom random,
        IResearchChoiceEffects effects, ResearchSelectionOperationState saved)
    {
        ValidateState(saved);
        return new(ResearchSelection.Restore(world, rules, random, effects, saved.Selection), saved.Recipient) { prepared = saved.Prepared };
    }
    public static void ValidateState(ResearchSelectionOperationState saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        ResearchSelection.ValidateState(saved.Selection);
        if (saved.Selection.Forced == 0 || saved.Selection.Finished || saved.Recipient.Value == 0
            || saved.Selection.Started != (saved.Prepared is not null))
        { throw new ArgumentException("Invalid editor research selection state"); }
        if (saved.Prepared is not { } prompt)
        { return; }
        var selection = saved.Selection;
        var choices = selection.Choice is { } choice ? ResearchFlowInteraction.ChoiceValues(choice).Append(-1)
            : ResearchGoalInteraction.Choices(selection.Goal?.Pending ?? selection.Encyclopedia!);
        ResearchFlowInteraction.ValidatePrepared(prompt, saved.Recipient, choices, selection.Choice is null,
            reference: selection.Choice is null ? selection.Goal?.Pending ?? selection.Encyclopedia : null);
    }
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted || advancing)
        { throw new InvalidOperationException("A failed or advancing research editor cannot resume"); }
        if (completed is not null)
        { return completed; }
        advancing = true;
        try
        {
            var previous = operation.Decision;
            if (previous is null && input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout)
            { return completed = new(CommandStatus.Cancelled, Code: "cancelled"); }
            var reply = previous is ResearchChoiceNotice && input.Kind == OperationInputKind.Choice && input.Choice == -1
                ? new ResearchReply(-1) : ResearchFlowInteraction.Reply(previous, input);
            var pending = operation.ResumeDecision(reply);
            if (pending != previous)
            { prepared = null; }
            if (pending is not null)
            {
                if (prepared is null)
                {
                    prepared = ResearchFlowInteraction.Prompt(context, pending, _ => recipient, ref prepared);
                    if (pending is ResearchChoiceNotice choice)
                    {
                        prepared = prepared with
                        {
                            Prompt = $"Choose research for the {CivilizationText.Adjective(context.World, context.Process.Rules, choice.Civilization)} civilization.",
                            Choices = new(prepared.Choices.Append(-1)),
                            Options = new(prepared.Options!.Append(new(-1, "None")))
                        };
                    }
                }
                context.Publish();
                return new(CommandStatus.AwaitingInteraction, Interaction: prepared);
            }
            var values = new OwnedList<NamedValue>([new("advance", new CommandValue.Integer(operation.Result))]);
            context.Effect("editor.research.selected", values);
            return completed = new(Result: values);
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
        finally { advancing = false; }
    }
    public void Dispose() { if (disposed) { return; } disposed = true; operation.Dispose(); }
}
