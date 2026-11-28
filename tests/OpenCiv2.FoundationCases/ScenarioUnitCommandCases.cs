using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S02 §9 MoveUnit, with native token/owner admission. This authored fixture is
    // shared with Lua task tests; it does not assert an original-game observation.
    public static void WithScenarioOrderOwner(Action<SinglePlayerGame, SessionRuntime, UnitTarget> run)
    {
        WithNativeScenarioOwner((game, runtime) =>
        {
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
            int slot = Enumerable.Range(0, runtime.World.Entities.Units.End).First(i =>
                runtime.World.Entities.Units.Storage[i].Token.Occupied
                && runtime.World.Entities.Units.Storage[i].Owner != game.Player.Identity.Observer);
            ref var unit = ref runtime.World.Entities.Units.Storage[slot];
            unit.Orders = UnitOrder.None;
            unit.Type = new(0);
            unit.MovesUsed = 3;
            unit.Damage = 1;
            unit.Position = runtime.World.Map.Geometry.Coordinates(0);
            runtime.World.Globals.CivsAlive = runtime.World.Globals.CivsAlive.With(unit.Owner.Value);
            run(game, runtime, new(new((ushort)slot), unit.Token));
        });
    }

    private static CommandRequest ScenarioOrderRequest(UnitTarget unit, CivilizationSlot owner, MapPoint destination) =>
        new(SessionRuntime.ScenarioOrderUnit, new([
            new("unit", new CommandValue.Unit(unit)), new("civilization", new CommandValue.Civilization(owner)),
            new("x", new CommandValue.Integer(destination.X)), new("y", new CommandValue.Integer(destination.Y))]));

    private static void ScenarioUnitCommandOwner() => WithScenarioOrderOwner((game, runtime, target) =>
    {
        var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.Units, [SessionRuntime.ScenarioOrderUnit]));
        var before = runtime.World.Entities.Units.At(target.Slot);
        var destination = runtime.World.Map.Geometry.Coordinates(3);
        var request = ScenarioOrderRequest(target, before.Owner, destination);
        var page = client.Units();
        var random = runtime.GameplayRandom.Capture();
        using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript);
        Equal("command_not_available", game.Player.Submit(request).Code);
        var command = client.Submit(request); Equal(CommandStatus.Pending, command.Status);
        var queued = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        WithRestoredNativeOwnerState(queued, (restored, other) =>
        {
            Equal(before, other.World.Entities.Units.At(target.Slot));
            Equal(true, restored.Game.AdvanceOne());
            Equal(CommandStatus.Completed, restored.Scenarios[0].Result(command.Correlation.Command)!.Status);
            Equal(destination, other.World.Entities.Units.At(target.Slot).Destination);
            Equal(false, restored.Game.AdvanceOne());
        });
        Equal(true, game.AdvanceOne());
        var result = client.Result(command.Correlation.Command)!;
        Equal(CommandStatus.Completed, result.Status); Equal(new CommandValue.Integer(1), CommandDescriptor.Value(result.Result, "result"));
        Equal(1, result.Committed.Count); Equal(SessionRuntime.ScenarioOrderUnit, result.Committed[0].Name);
        var ordered = runtime.World.Entities.Units.At(target.Slot);
        Equal(UnitOrder.GoTo, ordered.Orders); Equal((byte)55, ordered.AiTask); Equal(destination, ordered.Destination);
        ordered.Orders = before.Orders; ordered.AiTask = before.AiTask; ordered.Destination = before.Destination;
        Equal(before, ordered); Equal(random, runtime.GameplayRandom.Capture());
        Equal(true, client.Units(revision: page.Revision).Stale);
        Equal(UnitOrder.None, page.Items.Single(u => u.Target == target).Orders);
        WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, other) =>
        {
            Equal(false, restored.Game.AdvanceOne()); SameNativeReplayWorld(runtime, other);
            Equal(1, restored.Scenarios[0].Result(command.Correlation.Command)!.Committed.Count);
        });
        WithReplayedNativeScenario(recording.Capture(), (_, other) => SameNativeReplayWorld(runtime, other));
    });

    private static void ScenarioUnitCommandAdmission()
    {
        foreach (string change in new[] { "deleted", "reused", "owner", "cancel", "revoke", "human", "dead", "sleep", "idle", "working", "off-map" })
        {
            WithScenarioOrderOwner((game, runtime, target) =>
            {
                var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None, [SessionRuntime.ScenarioOrderUnit]));
                var world = runtime.World;
                ref var unit = ref world.Entities.Units.At(target.Slot);
                var request = ScenarioOrderRequest(target, unit.Owner, world.Map.Geometry.Coordinates(3));
                Equal("invalid_destination", client.Submit(ScenarioOrderRequest(target, unit.Owner, new(int.MaxValue, 0))).Code);
                Equal("stale_unit", client.Submit(ScenarioOrderRequest(target with { Token = default }, unit.Owner, unit.Position)).Code);
                var denied = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All, []));
                Equal("command_not_available", denied.Submit(request).Code);
                var command = client.Submit(request); Equal(CommandStatus.Pending, command.Status);
                switch (change)
                {
                    case "deleted": unit.Token = default; break;
                    case "reused": unit.Token = new(target.Token.Value + 1); break;
                    case "owner": unit.Owner = game.Player.Identity.Observer; break;
                    case "cancel": Equal(true, client.Cancel(command.Correlation.Command).Accepted); break;
                    case "revoke": game.Revoke(client.Identity); break;
                    case "human": world.Globals.HumanPlayers = world.Globals.HumanPlayers.With(unit.Owner.Value); break;
                    case "dead": world.Globals.CivsAlive = world.Globals.CivsAlive.With(unit.Owner.Value, false); break;
                    case "sleep": unit.Orders = UnitOrder.Sleeping; break;
                    case "idle": unit.Orders = UnitOrder.AiIdle; break;
                    case "working": unit.Orders = (UnitOrder)4; break;
                    case "off-map": unit.Position = new(-1, -1); break;
                }
                var before = unit;
                while (game.AdvanceOne()) { }
                Equal(before, unit);
                if (change == "revoke") { return; }
                var result = client.Result(command.Correlation.Command)!;
                Equal(0, result.Committed.Count);
                if (change is "deleted" or "reused" or "owner")
                {
                    Equal(CommandStatus.Failed, result.Status);
                    Equal(change == "owner" ? "unit_owner_changed" : "stale_unit", result.Code);
                }
                else if (change == "cancel") { Equal(CommandStatus.Cancelled, result.Status); }
                else { Equal(CommandStatus.Completed, result.Status); Equal(new CommandValue.Integer(0), CommandDescriptor.Value(result.Result, "result")); }
            });
        }
    }
}
