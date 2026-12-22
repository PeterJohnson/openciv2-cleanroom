using System.Runtime.CompilerServices;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>Private C01 decoration. Keep the existing text entry, visit and reply contracts.</summary>
public sealed record FoundingDisplay(CivilizationSlot Observer, FoundingDisplay.Worker? Settler)
{
    public sealed record Worker(UnitType Type, MapPoint Position, string Name);
    private static readonly ConditionalWeakTable<InteractionSpec, FoundingDisplay> entries = new();
    public static FoundingDisplay? Read(InteractionSpec spec) => entries.TryGetValue(spec, out var value) ? value : null;
    internal static void Attach(OperationContext context, InteractionSpec spec, UnitTarget target)
    {
        var observer = context.Actor.Civilization;
        if (spec.CityReport is { } visit && visit.Owner == observer)
        {
            entries.Add(spec, new(observer, null));
        }
        else if (spec.TextInput is not null && context.World.Entities.Units.Live(target.Slot))
        {
            ref var unit = ref context.World.Entities.Units.At(target.Slot);
            if (unit.Owner != observer || unit.Token != target.Token)
            {
                return;
            }

            entries.Add(spec, new(observer, new(unit.Type, unit.Position,
                RuleText.Display(context.Process.Rules.Definitions.Units[unit.Type.Value].Identity.Name))));
        }
    }
}

/// <summary>C01 private naming, nested lifecycle decisions and actual final city visit.</summary>
public sealed class CityFoundingOperation(CityFounding.Operation operation, Func<int, ParticipantId> recipient,
    Func<CaptureCityVisit, InteractionSpec> window, Func<EmissaryIntelligence, InteractionSpec>? intelligence = null, UnitTarget? settler = null) : IContinuation
{
    private FoundingDecision? pending;
    internal FoundingDecision? Pending => pending;
    private InteractionSpec? visit, intelligenceWindow;
    private OperationStep? completed;
    private bool faulted;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (faulted)
        {
            throw new InvalidOperationException("Failed founding presentation cannot resume");
        }

        if (completed is not null)
        {
            return completed;
        }

        try
        {
            var answer = CityFoundingInteraction.Reply(pending, input);
            pending = operation.Resume(answer);
            if (pending is not null)
            {
                context.Publish();
                var prompt = CityFoundingInteraction.Prompt(context, pending, recipient, window, ref visit, ref intelligenceWindow, intelligence);
                if (settler is { } builder && pending is FoundingDecision.Name or FoundingDecision.Window)
                {
                    FoundingDisplay.Attach(context, prompt, builder);
                }

                return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
            }
            if (!operation.Completed)
            { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
            var result = new OwnedList<NamedValue>([new("outcome", new CommandValue.Text(operation.Result!.Value.ToString()))]);
            context.Effect("city.founding-completed", result);
            return completed = operation.PresentationFailures.Count == 0 ? new(Result: result)
                : new(CommandStatus.Failed, Result: result, Code: "city_founding_presentation_failed");
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
    }
    public void Dispose() => operation.Dispose();
}

internal static class CityFoundingInteraction
{
    internal static FoundingReply? Reply(FoundingDecision? pending, OperationInput input) => pending switch
    {
        FoundingDecision.Lifecycle life => LifecycleInteraction.ResearchReply(life.Decision, input) is { } choice ? new(choice.Selected, Research: choice) : null,
        FoundingDecision.Name => input.Kind switch
        {
            OperationInputKind.Choice => new(input.Choice ?? 1, input.Text),
            OperationInputKind.Cancel => new(1),
            OperationInputKind.Timeout => new(input.Choice ?? 1, input.Text),
            _ => null
        },
        FoundingDecision.Window when input.Kind is OperationInputKind.Choice or OperationInputKind.Cancel or OperationInputKind.Timeout => new(0),
        _ => null
    };
    internal static InteractionSpec Prompt(OperationContext context, FoundingDecision pending, Func<int, ParticipantId> recipient,
        Func<CaptureCityVisit, InteractionSpec> window, ref InteractionSpec? visit, ref InteractionSpec? intelligenceWindow,
        Func<EmissaryIntelligence, InteractionSpec>? intelligence) => pending switch
        {
            FoundingDecision.Name name => new InteractionSpec(UnitActionText.Read(context, UnitActionTextKind.NameCity, "Name the new city"), recipient(name.Owner), new CommandValue.City(name.City), new([0]))
            { Options = new([new(0, UnitActionText.Read(context, UnitActionTextKind.FoundCity, "Found city"))]), TextInput = new(UnitActionText.Read(context, UnitActionTextKind.CityName, "City name"), name.InitialName, name.MaximumLength, 0) },
            FoundingDecision.Lifecycle life => LifecycleInteraction.Prompt(context, life.Decision, recipient, ref intelligenceWindow, intelligence),
            FoundingDecision.Window city => (visit ??= window(city.Request)) with { Recipient = recipient(city.Request.Owner) },
            _ => throw new InvalidOperationException("Unknown founding decision")
        };
}
