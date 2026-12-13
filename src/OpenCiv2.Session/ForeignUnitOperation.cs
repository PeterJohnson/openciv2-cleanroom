using System.Runtime.CompilerServices;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>Private U02 expulsion/fatigue and nested combat decisions. The owning movement
/// continuation consumes the finish route and performs common finish/cleanup.</summary>
public sealed class ForeignUnitOperation(ForeignUnitMovement.Operation operation, Func<int, ParticipantId> recipient,
    Func<EmissaryIntelligence, InteractionSpec> intelligence, Func<CaptureCityVisit, InteractionSpec> city) : IContinuation
{
    private ForeignUnitDecision? pending;
    private InteractionSpec? intelligenceWindow, cityWindow;
    private OperationStep? completed;
    private bool faulted;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (faulted)
        { throw new InvalidOperationException("A failed foreign-unit presentation cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            var reply = ForeignUnitInteraction.Reply(pending, input);
            var previous = pending;
            pending = operation.Resume(pending is null ? null : reply);
            if (!ReferenceEquals(previous, pending))
            { intelligenceWindow = null; }
            if (pending is not null)
            {
                context.Publish();
                var prompt = ForeignUnitInteraction.Prompt(context, pending, recipient, intelligence, city, ref intelligenceWindow, ref cityWindow);
                return new(CommandStatus.AwaitingInteraction, Interaction: prompt);
            }
            if (!operation.Completed)
            { context.Publish(); return new(CommandStatus.Pending) { ReadyToContinue = true }; }
            var result = operation.Result!;
            var values = new OwnedList<NamedValue>([new("result", new CommandValue.Integer(result.Value)),
                new("finish", new CommandValue.Boolean(result.Finish)), new("x", new CommandValue.Integer(result.Destination.X)), new("y", new CommandValue.Integer(result.Destination.Y))]);
            context.Effect("movement.foreign-unit", values);
            return completed = new(Result: values);
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
    }
    public void Dispose() => operation.Dispose();
}

internal static class ForeignUnitInteraction
{
    internal static ResearchReply? Reply(ForeignUnitDecision? pending, OperationInput input) => pending is ForeignUnitDecision.Combat combat ? CombatInteraction.Reply(combat.Decision, input) : input.Kind switch
    {
        OperationInputKind.Choice when input.Choice is { } answer => new(answer),
        OperationInputKind.Cancel or OperationInputKind.Timeout => new(pending is ForeignUnitDecision.Expel ? 2 : 1),
        _ => null
    };
    internal static InteractionSpec Prompt(OperationContext context, ForeignUnitDecision pending, Func<int, ParticipantId> recipient,
        Func<EmissaryIntelligence, InteractionSpec> intelligence, Func<CaptureCityVisit, InteractionSpec> city,
        ref InteractionSpec? intelligenceWindow, ref InteractionSpec? cityWindow) => pending switch
        {
            ForeignUnitDecision.Expel expel => ExpulsionDisplay.Attach(context, expel.Offer, new InteractionSpec(MovementText.Read(context, MovementTextKind.ExpelPrompt, $"Expel the {expel.Offer.VictimAdjective} {expel.Offer.TargetName}?", new(Adjective: expel.Offer.VictimAdjective, Unit: expel.Offer.TargetName)),
                recipient(expel.Offer.Actor), null, new([0, 1, 2]))
            { Options = new([new(0, MovementText.Read(context, MovementTextKind.Expel, "Expel")), new(1, MovementText.Read(context, MovementTextKind.Attack, "Attack")), new(2, MovementText.Read(context, MovementTextKind.Cancel, "Cancel"))]) }),
            ForeignUnitDecision.Fatigue fatigue => MovementQuestionDisplay.Attach(context, fatigue.Choice.Mover, true, new InteractionSpec(MovementText.Read(context, MovementTextKind.Fatigue, $"Attack with {fatigue.Choice.MovementLeft} of {fatigue.Choice.RoadMultiplier} movement remaining?", new(Number: MovementText.Number(fatigue.Choice.MovementLeft), Remaining: MovementText.Number(fatigue.Choice.RoadMultiplier))),
                recipient(fatigue.Choice.Actor), null, new([0, 1]))
            { Options = new([new(0, MovementText.Read(context, MovementTextKind.Attack, "Attack")), new(1, MovementText.Read(context, MovementTextKind.Cancel, "Cancel"))]) }),
            ForeignUnitDecision.Combat child => CombatInteraction.Prompt(context, child.Decision, recipient, intelligence, city, ref intelligenceWindow, ref cityWindow),
            _ => throw new InvalidOperationException("Unknown foreign-unit decision")
        };
}

/// <summary>Local context for the current U02 offer. Never disclose the destination of a possible return.</summary>
public sealed record ExpulsionDisplay(string Territory, string Treaty)
{
    private static readonly ConditionalWeakTable<InteractionSpec, ExpulsionDisplay> entries = new();
    public static ExpulsionDisplay? Read(InteractionSpec spec) => entries.TryGetValue(spec, out var display) ? display : null;

    internal static InteractionSpec Attach(OperationContext context, ExpulsionOffer offer, InteractionSpec spec)
    {
        var world = context.World;
        ref var target = ref world.Entities.Units.At(offer.Target.Slot);
        var tile = target.Position;
        if (target.Token == offer.Target.Token && CityQueries.Nearest(world, tile).Slot is { } nearest &&
            world.Entities.Cities.At(nearest).Owner.Value == offer.Actor)
        {
            var treaty = world.Civilizations[offer.Actor].Treaties[offer.Victim];
            entries.Add(spec, new($"Near {world.Entities.Cities.At(nearest).Name} · Tile {tile.X}, {tile.Y}",
                treaty.Peace ? "Peace" : "Cease-fire"));
        }
        return spec;
    }
}


public sealed record MovementQuestionDisplay(string Actor, bool Fatigue)
{
    private static readonly ConditionalWeakTable<InteractionSpec, MovementQuestionDisplay> entries = new();
    public static MovementQuestionDisplay? Read(InteractionSpec spec) => entries.TryGetValue(spec, out var display) ? display : null;
    internal static InteractionSpec Attach(OperationContext context, UnitTarget target, bool fatigue, InteractionSpec spec)
    {
        var pool = context.World.Entities.Units;
        if (!pool.Live(target.Slot))
        {
            return spec;
        }

        ref var actor = ref pool.At(target.Slot);
        if (actor.Token != target.Token || actor.Owner.Value != context.World.Multiplayer.LocalHuman)
        {
            return spec;
        }

        string name = RuleText.Display(context.Process.Rules.Definitions.Units[actor.Type.Value].Identity.Name);
        string label = $"{name} · Tile {actor.Position.X}, {actor.Position.Y}";
        if (!fatigue && actor.Orders == UnitOrder.GoTo)
        {
            label += $" → {actor.Destination.X}, {actor.Destination.Y}";
        }

        entries.Add(spec, new(label, fatigue));
        return spec;
    }
}
