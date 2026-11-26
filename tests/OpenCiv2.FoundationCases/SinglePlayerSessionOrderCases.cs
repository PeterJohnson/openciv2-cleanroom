using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static CommandRequest WithOrderArguments(PlaySessionFixture f, string name, params NamedValue[] arguments) =>
        new(name, new([.. f.UnitRequest(name).Arguments, .. arguments]));
    private static CommandUpdate ReplyOrder(PlaySessionFixture f, CommandUpdate result, int choice, string? text = null)
    {
        var pending = RequiredInteraction(f.Player, result.Correlation.Command);
        Equal(true, text is null ? f.Player.Reply(pending, choice).Accepted : f.Player.Reply(pending, choice, text).Accepted);
        return f.Drive(result.Correlation.Command);
    }
    private static void BeginOrders(PlaySessionFixture f)
    { Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Advance).Status); Equal(true, f.Session.NeedsInput); }

    // U04: actual wait selection, sleep field preservation, and fortification's queued stage are distinct operations.
    private static void SinglePlayerSessionBasicOrders()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        f.F.Data.AddUnit(1, 1, 4, new(10, 8));
        Equal(CommandStatus.Completed, f.Run(f.UnitRequest(SinglePlayerSession.Wait)).Status);
        Equal((UnitSlot?)new UnitSlot(1), f.World.Globals.ActiveUnit);
        Equal(true, f.F.Data.Unit(0).Flags.Waiting); Equal((byte)0, f.F.Data.Unit(0).MovesUsed);
        f.F.Data.Unit(1).Destination = new(20, 12); f.F.Data.Unit(1).Carrier = new(0);
        Equal(CommandStatus.Completed, f.Run(f.UnitRequest(SinglePlayerSession.Sleep, 1)).Status);
        Equal(UnitOrder.Sleeping, f.F.Data.Unit(1).Orders); Equal(new MapPoint(-1, 12), f.F.Data.Unit(1).Destination);
        Equal((UnitSlot?)null, f.F.Data.Unit(1).Carrier); Equal((byte)0, f.F.Data.Unit(1).MovesUsed);
        Equal("unit_not_selectable", f.Run(f.UnitRequest(SinglePlayerSession.Fortify, 1)).Code);
        Equal(CommandStatus.Completed, f.Run(f.UnitRequest(SinglePlayerSession.Fortify)).Status);
        Equal(UnitOrder.Fortifying, f.F.Data.Unit(0).Orders); Equal((byte)9, f.F.Data.Unit(0).MovesUsed);
        Equal("unit_not_selectable", f.Run(f.UnitRequest(SinglePlayerSession.Wait)).Code); f.Done();
    }

    // Home outside a city selects a real recovery destination; automation preserves prior work/target/timer state.
    private static void SinglePlayerSessionHomeAndAutomation()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        f.F.Data.Stacks.Relocate(0, new(12, 8), false);
        f.F.Data.Unit(0).Home = new(2); f.F.Data.Unit(0).Counter = 7;
        Equal(CommandStatus.Completed, f.Run(f.UnitRequest(SinglePlayerSession.Home)).Status);
        Equal(UnitOrder.GoTo, f.F.Data.Unit(0).Orders); Equal(new MapPoint(8, 8), f.F.Data.Unit(0).Destination);
        Equal((CitySlot?)new CitySlot(2), f.F.Data.Unit(0).Home); Equal((byte)0, f.F.Data.Unit(0).MovesUsed);
        f.F.Data.Rules.Units[4] = f.F.Data.Rules.Units[4] with { Role = RuleRole.Settle };
        Equal(CommandStatus.Completed, f.Run(f.UnitRequest(SinglePlayerSession.Automate)).Status);
        Equal(true, f.F.Data.Unit(0).Flags.Automated); Equal(UnitOrder.GoTo, f.F.Data.Unit(0).Orders);
        Equal((byte)7, f.F.Data.Unit(0).Counter); Equal(new MapPoint(8, 8), f.F.Data.Unit(0).Destination);
        f.F.Data.Stacks.Relocate(0, new(8, 8), false);
        f.F.Data.Rules.Units[4] = f.F.Data.Rules.Units[4] with { Role = RuleRole.Trade };
        Equal("caravan_home_fixed", f.Run(f.UnitRequest(SinglePlayerSession.Home)).Code);
        Equal((CitySlot?)new CitySlot(2), f.F.Data.Unit(0).Home); f.Done();
    }

    // W04 work begins immediately and the real next-round order pass finishes it; spent actors cannot repeat input work.
    private static void SinglePlayerSessionTerrainWork()
    {
        using var f = new PlaySessionFixture([(0, 2), (1, 1), (1, 2)]); BeginOrders(f);
        f.F.Data.Rules.Units[4] = f.F.Data.Rules.Units[4] with { Role = RuleRole.Settle };
        Equal(CommandStatus.Completed, f.Run(f.UnitRequest(PlayerMovementCommands.Move, direction: 1)).Status);
        var point = f.F.Data.Unit(0).Position;
        var request = WithOrderArguments(f, SinglePlayerSession.Work, new NamedValue("job", new CommandValue.Integer((int)UnitOrder.Road)));
        Equal(CommandStatus.Completed, f.Run(request).Status);
        Equal(UnitOrder.Road, f.F.Data.Unit(0).Orders); Equal((byte)1, f.F.Data.Unit(0).Counter);
        Equal(false, f.World.Map.TileAt(point).Features.HasFlag(MapFeatures.Road));
        Equal("unit_not_selectable", f.Run(request).Code); Equal((byte)1, f.F.Data.Unit(0).Counter);
        Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Advance).Status); Equal(1L, f.Session.CompletedRounds);
        Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Advance).Status);
        Equal(true, f.World.Map.TileAt(point).Features.HasFlag(MapFeatures.Road));
        Equal(true, f.World.Map.Remembered(1, point).HasFlag(MapFeatures.Road));
        Equal(UnitOrder.None, f.F.Data.Unit(0).Orders); Equal((byte)0, f.F.Data.Unit(0).Counter);
        Equal(true, f.Session.NeedsInput); Equal(1L, f.Session.CompletedRounds);
        Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.EndTurn).Status);
        Equal(2L, f.Session.CompletedRounds); f.Done();
    }

    // Accepted-coordinate Goto executes the actual first movement; Skip traverses common completion and focus.
    private static void SinglePlayerSessionGotoAndSkip()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        f.F.Data.Unit(0).AuxiliaryTimer = 7; f.F.Data.Unit(0).AiTask = 42;
        var invalid = WithOrderArguments(f, SinglePlayerSession.Goto, new("x", new CommandValue.Integer(-1)), new("y", new CommandValue.Integer(8)));
        Equal("destination_not_available", f.Run(invalid).Code); Equal(UnitOrder.None, f.F.Data.Unit(0).Orders);
        var move = WithOrderArguments(f, SinglePlayerSession.Goto, new("x", new CommandValue.Integer(14)), new("y", new CommandValue.Integer(8)));
        Equal(CommandStatus.Completed, f.Run(move).Status);
        Equal(new MapPoint(10, 8), f.F.Data.Unit(0).Position); Equal(new MapPoint(14, 8), f.F.Data.Unit(0).Destination);
        // Goto assignment preserves the timer; actual U04 long-move handling increments it.
        Equal(UnitOrder.GoTo, f.F.Data.Unit(0).Orders); Equal((byte)8, f.F.Data.Unit(0).AuxiliaryTimer); Equal((byte)42, f.F.Data.Unit(0).AiTask);
        Equal(-1, f.World.Paths.Owner); f.Done();

        using var skip = new PlaySessionFixture([]); BeginOrders(skip);
        Equal("direction_not_available", skip.Run(skip.UnitRequest(PlayerMovementCommands.Move, direction: -1)).Code);
        Equal(CommandStatus.Completed, skip.Run(skip.UnitRequest(PlayerMovementCommands.Skip)).Status);
        Equal((byte)9, skip.F.Data.Unit(0).MovesUsed); Equal((byte)255, skip.F.Data.Unit(0).LastDirection);
        Equal(false, skip.F.Data.Unit(0).Flags.Moved); Equal(new MapPoint(8, 8), skip.F.Data.Unit(0).Position);
        Equal(false, skip.World.UnitMovementActive); skip.Done();
    }

    // Actual C01 naming and final city window remain private; cancellation retains the settler and removes the provisional city.
    private static void SinglePlayerSessionFoundCity()
    {
        foreach (bool cancel in new[] { false, true })
        {
            using var f = new PlaySessionFixture([]); BeginOrders(f);
            f.F.Data.Rules.Units[4] = f.F.Data.Rules.Units[4] with { Role = RuleRole.Settle };
            f.F.Data.Stacks.Relocate(0, new(12, 12), false);
            int cities = f.World.Civilizations[1].CityCount;
            var result = f.Run(f.UnitRequest(SinglePlayerSession.Found)); Equal(CommandStatus.AwaitingInteraction, result.Status);
            var name = RequiredInteraction(f.Player, result.Correlation.Command);
            Equal("Name the new city", result.Interaction!.Spec.Prompt); Equal(cities + 1, (int)f.World.Civilizations[1].CityCount);
            Equal(false, f.Other.Reply(name, 0, "Foreign name").Accepted); Equal(false, f.Runtime.AdvanceOne());
            if (cancel)
            {
                Equal(true, f.Player.Cancel(result.Correlation.Command).Accepted); result = f.Drive(result.Correlation.Command);
                Equal(CommandStatus.Completed, result.Status); Equal(new CommandValue.Text("Cancelled"), result.Result.Single().Value);
                Equal(cities, (int)f.World.Civilizations[1].CityCount); Equal(true, f.F.Data.Unit(0).Token.Occupied);
            }
            else
            {
                result = ReplyOrder(f, result, 0, "New Haven"); Equal(CommandStatus.AwaitingInteraction, result.Status);
                var visit = f.CityVisits.Single(); Equal("New Haven", visit.Name);
                Equal(false, f.F.Data.Unit(0).Token.Occupied); Equal(true, f.World.Calculation.Processing);
                Equal("City: New Haven", result.Interaction!.Spec.Prompt);
                result = ReplyOrder(f, result, 0); Equal(CommandStatus.Completed, result.Status);
                Equal(new CommandValue.Text("Founded"), result.Result.Single().Value); Equal(false, f.World.Calculation.Processing);
                Equal("New Haven", f.World.Entities.Cities.At(visit.City.Slot).Name);
                Equal(true, f.Player.ObserveNotices()!.Items.Any(n => n.Text.Contains("Founded New Haven", StringComparison.Ordinal)));
            }
            Equal(0, f.Other.ObserveNotices()!.Items.Count); f.Done();
        }
    }

    // W04 retained menu cancellation versus actual removal and exhaustion.
    private static void SinglePlayerSessionPillage()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        f.F.Data.Rules.Units[4] = f.F.Data.Rules.Units[4] with { Attack = 2 };
        f.F.Data.Stacks.Relocate(0, new(10, 8), false);
        f.World.Map.TileAt(new(10, 8)).Features |= MapFeatures.Mine | MapFeatures.Road;
        var result = f.Run(f.UnitRequest(SinglePlayerSession.Pillage)); Equal(CommandStatus.AwaitingInteraction, result.Status);
        var menu = RequiredInteraction(f.Player, result.Correlation.Command); Equal(false, f.Other.Reply(menu, 0).Accepted);
        result = ReplyOrder(f, result, -1); Equal(new CommandValue.Text("Cancelled"), result.Result.Single().Value);
        Equal((byte)0, f.F.Data.Unit(0).MovesUsed);
        result = f.Run(f.UnitRequest(SinglePlayerSession.Pillage)); result = ReplyOrder(f, result, 0);
        Equal(CommandStatus.Completed, result.Status); Equal(new CommandValue.Text("Applied"), result.Result.Single().Value);
        Equal(MapFeatures.Unit | MapFeatures.Road, f.World.Map.TileAt(new(10, 8)).Features);
        Equal((byte)9, f.F.Data.Unit(0).MovesUsed); f.Done();
    }

    // U04 disband admits exhausted actors, retains confirmation, and completes V08 reports on last-settler defeat.
    private static void SinglePlayerSessionDisbandAndDefeat()
    {
        using (var f = new PlaySessionFixture([]))
        {
            BeginOrders(f); f.F.Data.Unit(0).MovesUsed = 9;
            int shields = f.World.Entities.Cities.Storage[0].ShieldBox;
            var result = f.Run(f.UnitRequest(SinglePlayerSession.Disband));
            Equal(CommandStatus.AwaitingInteraction, result.Status); result = ReplyOrder(f, result, 0);
            Equal(false, ((CommandValue.Boolean)result.Result.Single().Value).Value); Equal(true, f.F.Data.Unit(0).Token.Occupied);
            result = f.Run(f.UnitRequest(SinglePlayerSession.Disband)); result = ReplyOrder(f, result, 1);
            Equal(CommandStatus.Completed, result.Status); Equal(true, ((CommandValue.Boolean)result.Result.Single().Value).Value);
            Equal(shields + 50, (int)f.World.Entities.Cities.Storage[0].ShieldBox); Equal(false, f.F.Data.Unit(0).Token.Occupied); f.Done();
        }
        using var defeated = new PlaySessionFixture([], prepare: f =>
        {
            f.Game.Services.Lifecycle.Cities.Delete(2); f.Game.Services.Lifecycle.Cities.Delete(0);
            f.Data.Rules.Units[4] = f.Data.Rules.Units[4] with { Role = RuleRole.Settle };
            f.World.Civilizations[1].MilitaryCount = 0;
        });
        BeginOrders(defeated);
        var outcome = defeated.Run(defeated.UnitRequest(SinglePlayerSession.Disband)); outcome = ReplyOrder(defeated, outcome, 1);
        foreach (string heading in new[] { "Defeat", "Power history", "Civilization score", "Civilization rating", "Hall of Fame" })
        {
            Equal(CommandStatus.AwaitingInteraction, outcome.Status);
            Equal(true, outcome.Interaction!.Spec.Prompt.StartsWith(heading, StringComparison.Ordinal));
            outcome = ReplyOrder(defeated, outcome, 0);
        }
        Equal(CommandStatus.Completed, outcome.Status); Equal(true, ((CommandValue.Boolean)outcome.Result.Single().Value).Value);
        Equal(false, defeated.World.TurnLoopActive); Equal(EndReason.None, defeated.World.PendingEndReason);
        Equal(true, outcome.Committed.Any(e => e.Name == "game.closed"));
        Equal(CommandStatus.Completed, defeated.Run(SinglePlayerSession.Advance).Status); Equal(true, defeated.Session.Stopped); defeated.Done();
    }
}
