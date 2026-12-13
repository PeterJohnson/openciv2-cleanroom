using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>V02 §5 player revolution, shared by the authored and general session hosts.
/// GovernmentChanged enters the actual government/rate children; a confirmed ordinary
/// revolution invokes the actual Anarchy setter without setting the Revolution flag.</summary>
public sealed class PlayerRevolutionOperation(IPreferenceWriter preferences, RateDecisionPreferences choices) : IContinuation
{
    private GovernmentSelectionOperation? picker;
    private InteractionSpec? decision;
    private OperationStep? completed;
    private bool disposed, faulted;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted)
        { throw new InvalidOperationException("A failed revolution cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            var result = ResumeStep(context, input);
            if (result.Status.Terminal())
            { completed = result; }
            return result;
        }
        catch { faulted = true; picker?.Dispose(); context.Publish(); throw; }
    }
    private OperationStep ResumeStep(OperationContext context, OperationInput input)
    {
        if (LocalPlayCommands.ValidatePhase(context.Actor, context.World) is { } error)
        { return new(CommandStatus.Failed, Code: error); }
        if (picker is not null)
        { return picker.Resume(context, input); }
        if (input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout)
        { return new(CommandStatus.Cancelled, Code: "cancelled"); }
        var world = context.World;
        int owner = context.Actor.Civilization.Value;
        var values = GovernmentSelectionOperation.Values(context, owner);
        if (decision is null)
        {
            if (world.Globals.Status.HasScenario && world.Scenario.Flags.GovernmentLock)
            { return new(Result: values); }
            if (world.Civilizations[owner].Flags.GovernmentChanged)
            {
                GovernmentSelectionOperation.Changes(context,
                    _ => picker = new(owner, context.Actor.Participant, preferences, choices),
                    _ => throw new InvalidOperationException("Selection precedes its rate decision")).Change(owner, 1);
                context.Effect("civilization.government.selection", values);
                return picker!.Resume(context, new());
            }
            if (world.Civilizations[owner].Government == Government.Anarchy)
            { return new(Result: values); }
            var name = RuleText.Display(context.Process.Rules.Definitions.Governments[(byte)world.Civilizations[owner].Government].Identity.Name);
            var text = GovernmentText.Read(context, GovernmentTextKind.Revolution, name);
            decision = new(text.Prompt, context.Actor.Participant, null, new([0, 1]))
            { Options = new([new(0, text.StartRevolution), new(1, text.KeepCurrent)]) };
            GovernmentDisplay.Bind(decision, context.Process.Rules.Definitions, world.Civilizations[owner].Government, 1);
        }
        else if (input.Kind == OperationInputKind.Choice)
        {
            if (input.Choice == 0)
            {
                context.Effect("civilization.revolution.started", values);
                context.Notify?.Invoke(new((byte)owner), $"A revolution has begun. Your civilization enters {RuleText.Display(context.Process.Rules.Definitions.Governments[0].Identity.Name)}.");
                GovernmentSelectionOperation.Changes(context,
                    _ => throw new InvalidOperationException("Anarchy does not select a government"),
                    _ => throw new InvalidOperationException("Anarchy does not open rates")).Set(owner, 0);
                values = GovernmentSelectionOperation.Values(context, owner);
                context.Effect("civilization.government", values);
            }
            return new(Result: values);
        }
        return new(CommandStatus.AwaitingInteraction, Interaction: decision);
    }
    public void Dispose() { disposed = true; picker?.Dispose(); }
}
