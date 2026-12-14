using System.Runtime.CompilerServices;
using OpenCiv2.Contracts;

namespace OpenCiv2.Session;

/// <summary>Presentation only. Use the kind of the admitted action, never an
/// authored prefix. Recipient, text, deadlines and replies stay in the spec.</summary>
public sealed record ScenarioDisplay(string Title, bool Event)
{
    private static readonly ConditionalWeakTable<InteractionSpec, ScenarioDisplay> cards = new();
    public static ScenarioDisplay? Read(InteractionSpec spec) => cards.TryGetValue(spec, out var card) ? card : null;

    internal static InteractionSpec Attach(InteractionSpec spec, PlayerDialog? dialog = null)
    {
        cards.GetValue(spec, _ => dialog is null ? new("Scenario event", true) :
            new(dialog.Kind == "message" ? "Scenario message" : "Scenario  ·  Choose a response", false));
        return spec;
    }

    internal static void Restore(ScenarioTriggerOperationState? trigger, CommandUpdate update)
    {
        if (trigger?.Trigger.Dispatch?.Text is not null && update.Interaction is { } pending)
        { Attach(pending.Spec); }
    }
}
