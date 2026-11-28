using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;

namespace OpenCiv2.Session;

public sealed partial class SessionRuntime
{
    private static MapPoint ScenarioOrderDestination(CommandRequest request) => new(
        ((CommandValue.Integer)CommandDescriptor.Value(request.Arguments, "x")).Value,
        ((CommandValue.Integer)CommandDescriptor.Value(request.Arguments, "y")).Value);

    private static string? ScenarioOrderError(GameState world, CommandRequest request)
    {
        var target = ((CommandValue.Unit)CommandDescriptor.Value(request.Arguments, "unit")).Value;
        var owner = ((CommandValue.Civilization)CommandDescriptor.Value(request.Arguments, "civilization")).Value;
        if (target.Slot.Value >= world.Entities.Units.End || !target.Token.Occupied
            || world.Entities.Units.At(target.Slot).Token != target.Token)
        { return "stale_unit"; }
        if (world.Entities.Units.At(target.Slot).Owner != owner)
        { return "unit_owner_changed"; }
        var destination = ScenarioOrderDestination(request);
        if (!world.Map.Allocated || !world.Map.Geometry.InBounds(destination)
            || destination.X is < short.MinValue or > short.MaxValue || destination.Y is < short.MinValue or > short.MaxValue)
        { return "invalid_destination"; }
        return null;
    }

    private static OperationStep OrderScenarioUnit(OperationContext context, CommandRequest request)
    {
        // Revalidate at execution, including commands restored from a queued checkpoint.
        if (ScenarioOrderError(context.World, request) is { } error)
        { return new(CommandStatus.Failed, Code: error); }
        var target = ((CommandValue.Unit)CommandDescriptor.Value(request.Arguments, "unit")).Value;
        var owner = ((CommandValue.Civilization)CommandDescriptor.Value(request.Arguments, "civilization")).Value;
        bool assigned = ScenarioUnitActions.Order(context.World, context.Process.Rules.Definitions,
            target.Slot, owner.Value, ScenarioOrderDestination(request));
        var values = new OwnedList<NamedValue>([new("result", new CommandValue.Integer(assigned ? 1 : 0))]);
        if (assigned)
        { context.Effect(ScenarioOrderUnit, request.Arguments); }
        return new(Result: values);
    }
}
