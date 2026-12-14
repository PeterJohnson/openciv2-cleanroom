using System.Runtime.CompilerServices;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>Private preview only. U04 reads the live position and cost again on acceptance.</summary>
public sealed record DisbandDisplay(string Consequences)
{
    private static readonly ConditionalWeakTable<InteractionSpec, DisbandDisplay> previews = new();
    public static DisbandDisplay? Read(InteractionSpec prompt) => previews.TryGetValue(prompt, out var value) ? value : null;
    internal static void AttachCity(InteractionSpec prompt) =>
        previews.Add(prompt, new("Disbanding removes the city and its improvements. Choose Keep to leave it intact."));
    internal static void Attach(OperationContext context, InteractionSpec prompt, DisbandDecision.Unit choice)
    {
        var world = context.World;
        ref var unit = ref world.Entities.Units.At(choice.Target.Slot);
        if (unit.Owner.Value != choice.Actor || unit.Token != choice.Target.Token)
        { return; }
        string consequence = "The unit will be removed. No city receives shields.";
        if (CityQueries.At(world, unit.Position) is { } location)
        {
            ref var city = ref world.Entities.Cities.At(location);
            if (city.Owner.Value != choice.Actor)
            { return; }
            int credit = UnitDisband.ShieldCredit(context.Process.Rules.Definitions, unit.Type);
            consequence = $"The unit will be removed. {city.Name} receives {credit} {(credit == 1 ? "shield" : "shields")} toward production.";
        }
        previews.Add(prompt, new(consequence));
    }
}

/// <summary>Private U04 confirmation and actual nested lifecycle choices. Cancellation
/// declines only the current confirmation; accepted removal is never rolled back.</summary>
public sealed class UnitDisbandOperation(UnitDisband.Operation operation, Func<int, ParticipantId> recipient,
    Func<EmissaryIntelligence, InteractionSpec>? intelligence = null) : IContinuation
{
    private DisbandDecision? pending;
    private InteractionSpec? intelligenceWindow;
    private OperationStep? completed;
    private bool faulted;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (faulted)
        { throw new InvalidOperationException("A failed disband continuation cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            ResearchReply? reply = input.Kind switch
            {
                OperationInputKind.Choice => new(input.Choice!.Value),
                OperationInputKind.Cancel or OperationInputKind.Timeout => new(0),
                _ => null
            };
            if (pending is DisbandDecision.Lifecycle child)
            { reply = LifecycleInteraction.ResearchReply(child.Decision, input); }
            var previous = pending;
            pending = operation.ResumeDecision(pending is null ? null : reply);
            if (!ReferenceEquals(previous, pending))
            { intelligenceWindow = null; }
            if (pending is not null)
            {
                var prompt = pending switch
                {
                    DisbandDecision.Unit unit => Confirm(context, unit.Actor, new CommandValue.Unit(unit.Target), unit.Name),
                    DisbandDecision.City city => Confirm(context, city.Actor, new CommandValue.City(city.Target), city.Name),
                    DisbandDecision.Lifecycle nested => LifecycleInteraction.Prompt(context, nested.Decision, recipient, ref intelligenceWindow, intelligence),
                    _ => throw new InvalidOperationException("Unknown disband decision")
                };
                if (pending is DisbandDecision.Unit subject)
                { DisbandDisplay.Attach(context, prompt, subject); }
                else if (pending is DisbandDecision.City)
                { DisbandDisplay.AttachCity(prompt); }
                context.Publish();
                return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
            }
            if (!operation.Completed)
            { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
            var result = new OwnedList<NamedValue>([new("disbanded", new CommandValue.Boolean(operation.Disbanded))]);
            context.Effect("unit.disband.completed", result);
            return completed = operation.PresentationFailures.Count == 0 ? new(Result: result)
                : new(CommandStatus.Failed, result, "disband_presentation_failed");
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
    }
    private InteractionSpec Confirm(OperationContext context, int actor, CommandValue target, string name) =>
        new(UnitActionText.Read(context, UnitActionTextKind.DisbandPrompt, $"Disband {name}?", new(Name: name)), recipient(actor), target, new([0, 1]))
        { Options = new([new(0, UnitActionText.Read(context, UnitActionTextKind.Keep, "Keep")), new(1, UnitActionText.Read(context, UnitActionTextKind.Disband, "Disband"))]) };
    public void Dispose() => operation.Dispose();
}
