using System.Runtime.CompilerServices;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats.Content;

namespace OpenCiv2.Session;

/// <summary>U05 passenger confirmation. The owning U02 continuation consumes Restart and the updated movement state.</summary>
public sealed class LandfallOperation(TransportMovement.LandfallOperation operation, Func<int, ParticipantId> recipient) : IContinuation
{
    private LandfallChoice? pending;
    private OperationStep? completed;
    private bool faulted;
    public OperationStep Resume(OperationContext context, OperationInput input)
    {
        if (faulted)
        { throw new InvalidOperationException("A failed landfall presentation cannot resume"); }
        if (completed is not null)
        { return completed; }
        try
        {
            int? reply = input.Kind switch
            {
                OperationInputKind.Choice => input.Choice,
                OperationInputKind.Cancel or OperationInputKind.Timeout => 0,
                _ => null
            };
            pending = operation.Resume(pending is null ? null : reply);
            if (pending is not null)
            {
                context.Publish();
                return new(CommandStatus.AwaitingInteraction, Interaction: LandfallInteraction.Prompt(context, pending, recipient(pending.Actor), operation.SelectedPassenger, null));
            }
            var result = new OwnedList<NamedValue>([new("restart", new CommandValue.Boolean(operation.Restart))]);
            context.Effect("movement.landfall.completed", result);
            return completed = new(Result: result);
        }
        catch { faulted = true; operation.Dispose(); context.Publish(); throw; }
    }
    public void Dispose() => operation.Dispose();
}

internal static class LandfallInteraction
{
    internal static InteractionSpec Prompt(OperationContext context, LandfallChoice pending, ParticipantId recipient, UnitSlot? passenger, MapPoint? destination)
    {
        var spec = new InteractionSpec(MovementText.Read(context, MovementTextKind.Landfall, $"Disembark from {pending.ShipName}?", new(Unit: pending.ShipName)), recipient, new CommandValue.Unit(pending.Ship), new([0, 1]))
        { Options = new([new(0, MovementText.Read(context, MovementTextKind.StayAboard, "Stay aboard")), new(1, MovementText.Read(context, MovementTextKind.Disembark, "Disembark"))]) };
        LandingDisplay.Attach(context, spec, pending.Actor, passenger, destination);
        return spec;
    }
}
/// <summary>The resolved U05 passenger on the live prompt. No second selection pass.</summary>
public sealed record LandingDisplay(string Passenger, int UnitType, string? Destination)
{
    private static readonly ConditionalWeakTable<InteractionSpec, LandingDisplay> entries = new();
    public static LandingDisplay? Read(InteractionSpec spec) => entries.TryGetValue(spec, out var value) ? value : null;
    internal static void Attach(OperationContext context, InteractionSpec spec, int owner, UnitSlot? passenger, MapPoint? point)
    {
        if (passenger is not { } slot || !context.World.Entities.Units.Live(slot))
        {
            return;
        }

        ref var unit = ref context.World.Entities.Units.At(slot);
        if (unit.Owner.Value != owner)
        {
            return;
        }

        string name = RuleText.Display(context.Process.Rules.Definitions.Units[unit.Type.Value].Identity.Name);
        entries.Add(spec, new($"{name} · Unit {slot.Value}", unit.Type.Value, point is { } p ? $"Tile {p.X}, {p.Y}" : null));
    }
}
