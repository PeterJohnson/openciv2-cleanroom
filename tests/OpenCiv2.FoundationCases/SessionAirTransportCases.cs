using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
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
    // U05 command composition, with controlled semantic choices keyed to the admitted command.
    private static CommandUpdate RunAirChoices(PlaySessionFixture f, CommandRequest request, string action,
        Func<string, IEnumerable<Choice>> choices)
    {
        var admitted = f.Player.Submit(request); Equal(false, admitted.Status == CommandStatus.Rejected);
        var records = new OwnedList<Choice>(choices($"{action}/{admitted.Correlation.Session.Value}/{admitted.Correlation.Command.Value}"));
        var random = f.F.Game.F.Life.Random;
        random.RequireChoicesConsumed();
        random.Restore(random.Capture() with { Controlled = new(records), Trace = new(records.Count, OwnedList<Choice>.Empty) }, 0);
        return f.Drive(admitted.Correlation.Command);
    }
    private static CommandRequest DropRequest(PlaySessionFixture f, MapPoint target) => WithOrderArguments(f, SinglePlayerSession.Paradrop,
        new("x", new CommandValue.Integer(target.X)), new("y", new CommandValue.Integer(target.Y)));
    private static IEnumerable<Choice> SessionDropRolls(string call) => Enumerable.Range(0, 8).Select(i =>
        Choice.Create(new("U05.paradrop-approach", call, i), new SamplingLaw.PrimaryModulo(6), ChoiceCode.Primary(0)));
    private static bool AirResult(CommandUpdate step, string name) => ((CommandValue.Boolean)step.Result.Single(v => v.Name == name).Value).Value;
    private static void AddAirports(PlaySessionFixture f)
    {
        BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.Airport, true);
        BuildingQueries.SetBuilding(f.World, new(1), BuildingIds.Airport, true);
        BuildingQueries.SetBuilding(f.World, new(2), BuildingIds.Airport, true);
        for (int city = 0; city < 3; ++city) { f.World.Entities.Cities.Storage[city].Flags.Airlifted = false; }
    }

    private static void SessionTransportUnload()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        var rules = f.F.Data.Rules;
        rules.Units[5] = rules.Units[4] with { Domain = RuleDomain.Land };
        rules.Units[6] = rules.Units[4] with { Domain = RuleDomain.Air };
        rules.Units[4] = rules.Units[4] with { Domain = RuleDomain.Sea, Capacity = 3 };
        f.F.Data.Unit(0).MovesUsed = 9;
        for (int slot = 1; slot <= 4; ++slot)
        {
            f.F.Data.AddUnit(slot, 1, slot == 4 ? 6 : 5, new(8, 8));
            f.F.Data.Unit(slot).Orders = UnitOrder.Sleeping; f.F.Data.Unit(slot).Carrier = new(0);
        }
        f.F.Data.Unit(2).Owner = new(2); // Imported mixed-owner link; ordinary attachment separates owners.
        Equal(CommandStatus.Completed, f.Run(f.UnitRequest(SinglePlayerSession.Unload)).Status);
        Equal(true, f.F.Data.Unit(0).Flags.Waiting); Equal((byte)9, f.F.Data.Unit(0).MovesUsed);
        // AddUnit attaches at the front: traversal is 4,3,2,1,0, so 1 is the last selectable passenger.
        Equal((UnitSlot?)new UnitSlot(1), f.World.Globals.ActiveUnit); Equal(MovementMode.MoveUnits, f.World.MovementMode);
        for (int slot = 1; slot <= 3; ++slot)
        {
            Equal(UnitOrder.None, f.F.Data.Unit(slot).Orders); Equal((UnitSlot?)new UnitSlot(0), f.F.Data.Unit(slot).Carrier);
            Equal((byte)0, f.F.Data.Unit(slot).MovesUsed);
        }
        Equal(UnitOrder.Sleeping, f.F.Data.Unit(4).Orders); f.Done();
    }

    private static void SessionAirliftChoicesAndTransfer()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); AddAirports(f);
        f.F.Data.Unit(0).MovesUsed = 9; f.F.Data.Unit(0).Flags.Paradropped = true;
        f.F.Data.Unit(0).Orders = UnitOrder.Fortifying;
        f.World.Entities.Cities.Storage[2].Flags.Airlifted = true;
        var step = f.Run(f.UnitRequest(SinglePlayerSession.Airlift));
        Equal(CommandStatus.AwaitingInteraction, step.Status);
        Sequence(new[] { -1, 2 }, step.Interaction!.Spec.Options!.Select(o => o.Value));
        Equal(false, f.Other.Reply(RequiredInteraction(f.Player, step.Correlation.Command), 2).Accepted);
        step = ReplyOrder(f, step, -1); Equal(CommandStatus.Completed, step.Status); Equal(false, AirResult(step, "transferred"));
        Equal(UnitOrder.Fortifying, f.F.Data.Unit(0).Orders); Equal(false, f.World.Entities.Cities.Storage[0].Flags.Airlifted);
        step = f.Run(f.UnitRequest(SinglePlayerSession.Airlift)); step = ReplyOrder(f, step, 2);
        Equal(false, AirResult(step, "transferred")); Equal(false, f.World.Entities.Cities.Storage[0].Flags.Airlifted);
        Equal(true, f.Player.ObserveNotices()!.Items.Any(n => n.Text.Contains("City 2 has already been used", StringComparison.Ordinal)));
        f.World.Entities.Cities.Storage[2].Flags.Airlifted = false;
        step = f.Run(f.UnitRequest(SinglePlayerSession.Airlift)); step = ReplyOrder(f, step, 2);
        Equal(CommandStatus.Completed, step.Status); Equal(true, AirResult(step, "transferred")); Equal(false, AirResult(step, "shotDown"));
        Equal(new MapPoint(28, 8), f.F.Data.Unit(0).Position); Equal((byte)9, f.F.Data.Unit(0).MovesUsed);
        Equal(UnitOrder.None, f.F.Data.Unit(0).Orders); Equal(true, f.F.Data.Unit(0).Flags.Paradropped);
        Equal(true, f.World.Entities.Cities.Storage[0].Flags.Airlifted); Equal(true, f.World.Entities.Cities.Storage[2].Flags.Airlifted);
        Equal(true, f.Player.ObserveNotices()!.Items.Any(n => n.Text.Contains("from City 0 arrived at City 2", StringComparison.Ordinal)));
        Equal(0, f.Other.ObserveNotices()!.Items.Count); f.Done();
    }

    private static void SessionAirliftThreatAndLoss()
    {
        foreach (bool intercepted in new[] { false, true })
        {
            using var f = new PlaySessionFixture([]); BeginOrders(f); AddAirports(f);
            f.F.Data.Rules.Units[5] = f.F.Data.Rules.Units[4] with { Domain = RuleDomain.Air, Role = RuleRole.AirSuperiority };
            f.F.Data.AddUnit(1, 2, 5, new(8, 10)); f.F.Data.Unit(1).Flags.Veteran = true;
            f.World.Civilizations[1].Treaties[2].War = true; f.World.Names[2] = new() { Tribe = "Cedar" };
            CustomCivilizationNames(f.World, f.F.Data.Process.Rules, 2);
            var cancelled = f.Run(f.UnitRequest(SinglePlayerSession.Airlift)); cancelled = ReplyOrder(f, cancelled, 2);
            Equal("Enemy fighters threaten this airlift. Proceed?", cancelled.Interaction!.Spec.Prompt);
            cancelled = ReplyOrder(f, cancelled, 0); Equal(false, AirResult(cancelled, "transferred"));
            Equal(false, f.World.Entities.Cities.Storage[0].Flags.Airlifted);
            var step = RunAirChoices(f, f.UnitRequest(SinglePlayerSession.Airlift), "airlift", call => new[] { 1, intercepted ? 0 : 5 }.Select((roll, i) =>
                Choice.Create(new("U05.player-airlift", call, i), new SamplingLaw.PrimaryModulo(6), ChoiceCode.Primary(roll))));
            step = ReplyOrder(f, step, 2); Equal(CommandStatus.AwaitingInteraction, step.Status);
            step = ReplyOrder(f, step, 1); Equal(CommandStatus.Completed, step.Status);
            Equal(true, AirResult(step, "transferred")); Equal(intercepted, AirResult(step, "shotDown"));
            Equal(!intercepted, f.F.Data.Unit(0).Token.Occupied);
            if (!intercepted) { Equal(new MapPoint(28, 8), f.F.Data.Unit(0).Position); }
            Equal(true, f.World.Entities.Cities.Storage[0].Flags.Airlifted); Equal(true, f.World.Entities.Cities.Storage[2].Flags.Airlifted);
            Equal(false, f.World.UnitDeletion.Active); Equal(0, f.Other.ObserveNotices()!.Items.Count);
            if (intercepted)
            { Equal(true, f.Player.ObserveNotices()!.Items.Any(n => n.Text == "Cedar fighters shot down the airlift.")); }
            f.Done();
        }
    }

    private static void SessionParadropEntryAndTarget()
    {
        foreach (int variant in Enumerable.Range(0, 6))
        {
            using var f = new PlaySessionFixture([]); BeginOrders(f);
            f.F.Data.Rules.Cosmic = f.F.Data.Rules.Cosmic with { ParadropRange = 1 };
            if (variant == 0) { f.F.Data.Unit(0).MovesUsed = 9; }
            if (variant == 1) { f.F.Data.Unit(0).Flags.Paradropped = true; }
            if (variant == 2) { f.F.Data.Stacks.Relocate(0, new(6, 8), false); }
            if (variant == 3) { f.World.Map.TileAt(new(10, 8)).Terrain = Terrain.Ocean; }
            if (variant == 4) { f.F.Data.AddUnit(1, 2, 4, new(10, 8)); }
            var origin = f.F.Data.Unit(0).Position;
            var step = f.Run(DropRequest(f, variant == 5 ? new(12, 8) : new(10, 8)));
            Equal(CommandStatus.Completed, step.Status); Equal(false, AirResult(step, "landed"));
            Equal(origin, f.F.Data.Unit(0).Position); Equal(1, f.Player.ObserveNotices()!.Items.Count);
            Equal(0, f.Other.ObserveNotices()!.Items.Count);
            Equal("destination_not_available", f.Run(DropRequest(f, new(-1, 8))).Code); f.Done();
        }
    }

    private static void SessionParadropLanding()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        f.F.Data.Rules.Cosmic = f.F.Data.Rules.Cosmic with { ParadropRange = 6 };
        f.F.Data.Unit(0).Flags.Garrison = true; f.F.Data.Unit(0).Damage = 3;
        f.F.Data.Unit(0).Orders = UnitOrder.Fortifying;
        var step = RunAirChoices(f, DropRequest(f, new(10, 8)), "paradrop", SessionDropRolls);
        Equal(CommandStatus.Completed, step.Status); Equal(true, AirResult(step, "landed"));
        Equal(new MapPoint(10, 8), f.F.Data.Unit(0).Position); Equal(UnitOrder.None, f.F.Data.Unit(0).Orders);
        Equal((byte)0, f.F.Data.Unit(0).MovesUsed); Equal((byte)3, f.F.Data.Unit(0).Damage);
        Equal(true, f.F.Data.Unit(0).Flags.Paradropped); Equal(false, f.F.Data.Unit(0).Flags.Moved); Equal(false, f.F.Data.Unit(0).Flags.Garrison);
        Equal(false, AirResult(f.Run(DropRequest(f, new(12, 8))), "landed")); f.Done();
    }

    private static void SessionParadropCapture()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        f.F.Data.Rules.Cosmic = f.F.Data.Rules.Cosmic with { ParadropRange = 10 };
        f.F.Data.AddCity(3, 2, new(36, 12), 2); f.World.Civilizations[2].CityCount = 2;
        f.World.Civilizations[1].Treaties[2].Peace = true;
        var step = f.Run(DropRequest(f, new(18, 8))); Equal(CommandStatus.AwaitingInteraction, step.Status);
        Equal(false, f.Other.Reply(RequiredInteraction(f.Player, step.Correlation.Command), 1).Accepted);
        step = ReplyOrder(f, step, 0); Equal(false, AirResult(step, "landed")); Equal(new MapPoint(8, 8), f.F.Data.Unit(0).Position);
        step = RunAirChoices(f, DropRequest(f, new(18, 8)), "paradrop", call => [.. SessionDropRolls(call),
            Choice.Create(new("C09.capture.building-parity", call + "/capture"), new SamplingLaw.PrimaryModulo(2), ChoiceCode.Primary(0))]);
        step = ReplyOrder(f, step, 1); Equal(CommandStatus.AwaitingInteraction, step.Status);
        Equal("City: City 1", step.Interaction!.Spec.Prompt); Equal(1, f.CityVisits.Count);
        Equal((byte)1, f.World.Entities.Cities.Storage[1].Owner.Value); Equal(new MapPoint(18, 8), f.F.Data.Unit(0).Position);
        step = ReplyOrder(f, step, 0); Equal(CommandStatus.Completed, step.Status); Equal(true, AirResult(step, "landed"));
        Equal(false, f.World.Calculation.Processing); Equal((byte)0, f.F.Data.Unit(0).MovesUsed); f.Done();
    }
}
