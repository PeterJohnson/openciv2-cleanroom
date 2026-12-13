using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>C06 production retains research, cargo, spaceship assembly and lifecycle decisions.</summary>
public sealed class CityProductionOperation(CityProduction.Operation operation, Func<int, ParticipantId> recipient,
    Func<EmissaryIntelligence, InteractionSpec>? intelligence = null) : IContinuation
{
    private ResearchDecision? research;
    private UnitProductionDecision? unit;
    private SpaceshipPartChoice? part;
    private InteractionSpec? intelligenceWindow;
    private OperationStep? completed;
    private bool faulted, disposed;
    public CityProductionResult? Result => operation.Result;
    public bool ZoomRequested => operation.ZoomRequested;

    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (faulted)
        {
            throw new InvalidOperationException("A failed production presentation cannot resume");
        }

        if (completed is not null)
        {
            return completed;
        }

        try
        {
            ResearchReply? reply = part is not null
                ? input.Kind == OperationInputKind.Choice && input.Choice is { } selected ? new(selected) : null
                : unit switch
                {
                    SettlerAbandonment => input.Kind is OperationInputKind.Cancel or OperationInputKind.Timeout ? new(0)
                        : input.Kind == OperationInputKind.Choice && input.Choice is { } choice ? new(choice) : null,
                    UnitProductionLifecycle lifecycle => LifecycleInteraction.ResearchReply(lifecycle.Decision, input),
                    UnitProductionCargo cargo => CargoInteraction.Reply(cargo.Decision, input),
                    UnitProductionContact contact => DiplomaticContactInteraction.Reply(contact.Decision, input),
                    _ => ResearchFlowInteraction.Reply(research, input)
                };
            var previousResearch = research;
            var previousUnit = unit;
            research = operation.Resume(reply);
            unit = operation.UnitDecision;
            part = operation.PartDecision;
            if (!ReferenceEquals(previousResearch, research) || !ReferenceEquals(previousUnit, unit))
            {
                intelligenceWindow = null;
            }

            InteractionSpec? prompt = part is not null ? SpaceshipPartInteraction.Prompt(context, part, recipient, operation.PartMaximum) : unit switch
            {
                SettlerAbandonment abandon => new(ProductionText.Read(context, ProductionTextKind.Abandon, $"Abandon {abandon.CityName} to keep the new {abandon.UnitName}? "
                    + "Keeping the city removes the new unit without refunding its shields.", new(City: abandon.CityName, Unit: abandon.UnitName)),
                    recipient(abandon.Owner), null, new([0, 1]))
                { Options = new([new(0, ProductionText.Read(context, ProductionTextKind.KeepCity, "Keep city")), new(1, ProductionText.Read(context, ProductionTextKind.AbandonCity, "Abandon city"))]) },
                UnitProductionLifecycle lifecycle => LifecycleInteraction.Prompt(context, lifecycle.Decision, recipient,
                    ref intelligenceWindow, intelligence),
                UnitProductionCargo cargo => CargoInteraction.Prompt(context, cargo.Decision, recipient),
                UnitProductionContact contact => DiplomaticContactInteraction.Prompt(context, contact.Decision, recipient,
                    intelligence ?? ResearchGrantInteraction.RequiredIntelligence, ref intelligenceWindow),
                _ => research is null ? null : ResearchFlowInteraction.Prompt(context, research, recipient, ref intelligenceWindow, intelligence)
            };
            if (prompt is not null)
            {
                if (unit is SettlerAbandonment finalCitizen)
                {
                    new ProductionDisplay($"{finalCitizen.CityName} · Last citizen", null, OwnedList<string>.Empty).Attach(prompt);
                }
                context.Publish();
                return new(CommandStatus.AwaitingInteraction, Interaction: prompt)
                { DismissWithinRound = research is ResearchDecision.Goal || unit is UnitProductionCargo { Decision: CargoReport or CargoConfirmation } };
            }
            if (!operation.Finished)
            { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
            context.Effect("city.production.completed", OwnedList<NamedValue>.Empty);
            return completed = operation.PresentationFailures.Count == 0 ? new()
                : new(CommandStatus.Failed, Code: "city_production_presentation_failed");
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
    }
    public void Dispose() { disposed = true; operation.Dispose(); }
}
