using System.Runtime.CompilerServices;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>U05 destination/warning choices and actual nested deletion decisions. P05 owns command availability.</summary>
public sealed class PlayerAirliftOperation(PlayerAirlift.Operation operation, Func<int, ParticipantId> recipient, Func<EmissaryIntelligence, InteractionSpec>? intelligence = null) : IContinuation
{
    private AirliftDisplay? route;
    private AirliftDecision? pending;
    private OperationStep? completed;
    private InteractionSpec? intelligenceWindow;
    private bool faulted;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (faulted)
        { throw new InvalidOperationException("A failed airlift presentation cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            int? reply = input.Kind switch
            {
                OperationInputKind.Choice => input.Choice,
                OperationInputKind.Cancel or OperationInputKind.Timeout => pending is AirliftDecision.Destination ? -1 : 0,
                _ => null
            };
            ResearchReply? answer = LifecycleInteraction.Selection(reply);
            if (pending is AirliftDecision.Lifecycle lifecycle)
            { answer = LifecycleInteraction.ResearchReply(lifecycle.Decision, input); }
            var previous = pending;
            pending = operation.ResumeDecision(pending is null ? null : answer);
            if (!ReferenceEquals(previous, pending))
            { intelligenceWindow = null; }
            if (pending is not null)
            {
                context.Publish();
                var prompt = pending switch
                {
                    AirliftDecision.Destination d => Destination(context, d),
                    AirliftDecision.Fighters f => new InteractionSpec(UnitActionText.Read(context, UnitActionTextKind.AirliftWarning, "Enemy fighters threaten this airlift. Proceed?"), recipient(f.Actor),
                        new CommandValue.Unit(f.Unit), new([0, 1]))
                    { Options = new([new(0, UnitActionText.Read(context, UnitActionTextKind.Cancel, "Cancel")), new(1, UnitActionText.Read(context, UnitActionTextKind.Airlift, "Airlift"))]) },
                    AirliftDecision.Lifecycle i => LifecycleInteraction.Prompt(context, i.Decision, recipient, ref intelligenceWindow, intelligence),
                    _ => throw new InvalidOperationException("Unknown airlift decision")
                };
                if (pending is AirliftDecision.Destination destination)
                {
                    route = AirliftDisplay.Create(context, destination);
                    route?.Attach(prompt);
                }
                else if (pending is AirliftDecision.Fighters && route is not null &&
                    route.Airports.FirstOrDefault(a => a.Id == reply) is { } airport)
                {
                    (route with { Destination = $"{airport.Name} ({airport.Position.X}, {airport.Position.Y})" }).Attach(prompt);
                }
                return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
            }
            if (!operation.Completed)
            { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
            var result = new OwnedList<NamedValue>([new("transferred", new CommandValue.Boolean(operation.Transferred)), new("shotDown", new CommandValue.Boolean(operation.ShotDown))]);
            context.Effect("movement.airlift.completed", result);
            return completed = new(Result: result);
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
    }
    private InteractionSpec Destination(OperationContext context, AirliftDecision.Destination request)
    {
        var options = request.Cities.Select(c => new InteractionOption(c.City.Value, c.Name)).Prepend(new(-1, UnitActionText.Read(context, UnitActionTextKind.Cancel, "Cancel"))).ToArray();
        return new(UnitActionText.Read(context, UnitActionTextKind.AirliftDestination, "Select an airlift destination"), recipient(request.Actor), new CommandValue.Unit(request.Unit), new(options.Select(o => o.Value)))
        { Options = new(options) };
    }
    public void Dispose() => operation.Dispose();
}

/// <summary>Owned airport information only. The U05 warning authorizes no enemy location, count or identity.</summary>
public sealed record AirliftDisplay(string Origin, string? Destination, int UnitType, OwnedList<AirliftDisplay.Airport> Airports)
{
    public static RuleIllustration AirportIcon => new(RuleIllustrationKind.Building, BuildingIds.Airport);
    public sealed record Airport(int Id, string Name, MapPoint Position, bool Used);
    private static readonly ConditionalWeakTable<InteractionSpec, AirliftDisplay> entries = new();
    public static AirliftDisplay? Read(InteractionSpec spec) => entries.TryGetValue(spec, out var display) ? display : null;
    internal void Attach(InteractionSpec spec) => entries.Add(spec, this);

    internal static AirliftDisplay? Create(OperationContext context, AirliftDecision.Destination selection)
    {
        var world = context.World;
        ref var actor = ref world.Entities.Units.At(selection.Unit.Slot);
        if (actor.Owner.Value != selection.Actor || actor.Token != selection.Unit.Token ||
            CityQueries.At(world, actor.Position) is not { } origin)
        {
            return null;
        }

        ref var from = ref world.Entities.Cities.At(origin);
        if (from.Owner != actor.Owner)
        {
            return null;
        }

        var airports = new List<Airport>();
        foreach (var item in selection.Cities)
        {
            ref var city = ref world.Entities.Cities.At(item.City);
            if (city.Owner != actor.Owner)
            {
                continue;
            }

            airports.Add(new(item.City.Value, item.Name, city.Position, city.Flags.Airlifted));
        }
        return new($"{RuleText.Display(context.Process.Rules.Definitions.Units[actor.Type.Value].Identity.Name)} from {from.Name} ({from.Position.X}, {from.Position.Y})",
            null, actor.Type.Value, new(airports));
    }
}
