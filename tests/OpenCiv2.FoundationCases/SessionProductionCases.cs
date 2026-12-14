using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static CommandRequest CityRequest(PlaySessionFixture f, string name, int slot = 0, params NamedValue[] arguments) =>
        new(name, new([new("city", new CommandValue.City(new(new((ushort)slot), f.World.Entities.Cities.Storage[slot].Token))), .. arguments]));
    private static CommandRequest SetProduction(PlaySessionFixture f, int item) => CityRequest(f, SinglePlayerSession.Production, 0,
        new NamedValue("type", new CommandValue.Integer(item)));
    private static void ProductionRules(PlaySessionFixture f, int improvement = BuildingIds.Temple)
    {
        var rules = f.F.Data.Rules;
        for (int i = 0; i < RuleLimits.UnitTypes; ++i) { rules.Units[i] = rules.Units[i] with { Prerequisite = AdvanceReference.Never }; }
        for (int i = 1; i < rules.Improvements.Length; ++i) { rules.Improvements[i] = rules.Improvements[i] with { Prerequisite = AdvanceReference.Never }; }
        rules.Units[4] = rules.Units[4] with { Identity = new("guard", "City Guard"), Prerequisite = AdvanceReference.None, CostRows = 4, Attack = 1, Defense = 2, Firepower = 1 };
        rules.Improvements[improvement] = rules.Improvements[improvement] with { Identity = new("facility", "Selected Facility"), Prerequisite = AdvanceReference.None, CostRows = 2 };
        rules.Cosmic = rules.Cosmic with { ProductionSwitchLossPercent = 50 };
        f.World.Entities.Cities.Storage[0].Flags.ImprovementSold = false;
    }
    private static void ExistingUnitProduction(PlaySessionFixture f, short stock)
    {
        f.World.Entities.Cities.Storage[0].Production = 4; f.World.Entities.Cities.Storage[0].ShieldBox = stock;
        f.World.Civilizations[1].UnitsInProduction[4] = 1;
    }

    private static void SessionProductionFreeItems()
    {
        foreach (int item in new[] { 4, -BuildingIds.Temple, -(39 + WonderIds.Pyramids), -BuildingIds.Component })
        {
            using var f = new PlaySessionFixture([]);
            BeginOrders(f);
            ProductionRules(f, item < 0 ? -item : BuildingIds.Temple);
            ExistingUnitProduction(f, 17);
            var world = f.World;
            world.Globals.Year = 2000;
            world.Globals.WonderCity[WonderIds.Pyramids] = BuildingQueries.Unbuilt;
            world.Globals.WonderCity[WonderIds.Apollo] = BuildingQueries.Destroyed;
            world.Globals.Rules.Bloodlust = false;
            int initial = world.Entities.Units.End, money = world.Civilizations[1].Gold;
            int grant = item + ProductionDisplay.FreeOffset;
            var choose = CityRequest(f, SinglePlayerSession.ChooseProduction);
            var result = f.Run(choose);
            Equal(false, result.Interaction!.Spec.Choices.Contains(grant));
            Equal(false, f.Player.Reply(RequiredInteraction(f.Player, result.Correlation.Command), grant).Accepted);
            Equal(true, f.Player.Cancel(result.Correlation.Command).Accepted);
            Equal(CommandStatus.Cancelled, f.Drive(result.Correlation.Command).Status);
            world.Globals.GameOptions.CheatMode = true;
            result = f.Run(choose);
            Equal(true, result.Interaction!.Spec.Choices.Contains(grant));
            result = ReplyOrder(f, result, grant);
            if (item == -BuildingIds.Component)
            {
                Equal(2, SpaceshipPartMeter.Read(result.Interaction!.Spec)!.Count);
                result = ReplyOrder(f, result, 1);
                Equal((short)1, world.Civilizations[1].SpaceshipParts[2]);
            }
            else if (item > 0)
            { Equal(initial + 1, world.Entities.Units.End); }
            else if (item == -BuildingIds.Temple)
            { Equal(true, BuildingQueries.HasBuilding(world, new(0), BuildingIds.Temple)); }
            else
            { Equal((short)0, world.Globals.WonderCity[WonderIds.Pyramids]); }
            Equal(true, result.Interaction!.Spec.Prompt.Contains("without spending shields", StringComparison.Ordinal));
            Equal(CommandStatus.Completed, ReplyOrder(f, result, 1).Status);
            Equal((short)17, world.Entities.Cities.Storage[0].ShieldBox);
            Equal(money, world.Civilizations[1].Gold);
            f.Done();
        }
    }

    // C06 ordinary selection owns the opening stock through its private penalty decision.
    private static void SessionProductionSelection()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); ProductionRules(f); ExistingUnitProduction(f, 40);
        f.World.Globals.Difficulty = Difficulty.Prince;
        f.World.Entities.Cities.Storage[0].Flags.Autobuild = true;
        var step = f.Run(CityRequest(f, SinglePlayerSession.ChooseProduction)); Equal(CommandStatus.AwaitingInteraction, step.Status);
        Sequence(new[] { 4, -BuildingIds.Temple }, step.Interaction!.Spec.Choices);
        Equal(null, step.Interaction.Spec.DefaultChoice); Equal(40, f.World.Production.SavedStock);
        Equal(false, f.Other.Reply(RequiredInteraction(f.Player, step.Correlation.Command), -BuildingIds.Temple).Accepted);
        step = ReplyOrder(f, step, -BuildingIds.Temple); Equal(CommandStatus.AwaitingInteraction, step.Status);
        Equal(true, step.Interaction!.Spec.Prompt.Contains("leaves 20 shields", StringComparison.Ordinal));
        Equal(false, f.World.Entities.Cities.Storage[0].Flags.Autobuild);
        step = ReplyOrder(f, step, 0); Equal(CommandStatus.Cancelled, step.Status);
        Equal((sbyte)4, f.World.Entities.Cities.Storage[0].Production); Equal((short)40, f.World.Entities.Cities.Storage[0].ShieldBox);
        Equal((byte)1, f.World.Civilizations[1].UnitsInProduction[4]);
        step = f.Run(SetProduction(f, -BuildingIds.Temple)); step = ReplyOrder(f, step, 1);
        Equal(CommandStatus.Completed, step.Status); Equal((sbyte)-BuildingIds.Temple, f.World.Entities.Cities.Storage[0].Production);
        Equal((short)20, f.World.Entities.Cities.Storage[0].ShieldBox); Equal((byte)0, f.World.Civilizations[1].UnitsInProduction[4]);
        Equal(40, f.World.Production.SavedStock); // Choosing does not refresh the opening snapshot.
        f.World.Globals.MessageOptions.ProductionPenalty = true;
        Equal(CommandStatus.Completed, f.Run(SetProduction(f, 4)).Status); Equal((short)10, f.World.Entities.Cities.Storage[0].ShieldBox);
        f.Done();
    }

    // Buying fills stock now; the real following human upkeep creates the unit.
    private static void SessionProductionPurchaseAndTurn()
    {
        using var f = new PlaySessionFixture([(0, 2), (1, 1)]); BeginOrders(f); ProductionRules(f); ExistingUnitProduction(f, 10);
        int units = f.World.Entities.Units.End;
        var step = f.Run(CityRequest(f, SinglePlayerSession.Buy)); Equal(CommandStatus.AwaitingInteraction, step.Status);
        Equal(true, step.Interaction!.Spec.Prompt.Contains("105 gold", StringComparison.Ordinal));
        Equal(false, f.Other.Reply(RequiredInteraction(f.Player, step.Correlation.Command), 1).Accepted);
        step = ReplyOrder(f, step, 1); Equal(CommandStatus.Completed, step.Status);
        Equal(895, f.World.Civilizations[1].Gold); Equal((short)40, f.World.Entities.Cities.Storage[0].ShieldBox);
        Equal(units, f.World.Entities.Units.End); Equal(40, f.World.Production.SavedStock);
        Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.EndTurn).Status);
        Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Advance).Status);
        Equal(units + 1, f.World.Entities.Units.End);
        Equal((byte)4, f.World.Entities.Units.Storage[units].Type.Value);
        Equal((CitySlot?)new CitySlot(0), f.World.Entities.Units.Storage[units].Home);
        Equal(true, f.CompletedCities.Any(c => c.Slot.Value == 0)); f.Done();
    }

    private static void SessionProductionSale()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); ProductionRules(f);
        BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.Temple, true);
        BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.Palace, true);
        CommandRequest Sale(int item) => CityRequest(f, SinglePlayerSession.Sell, 0, new NamedValue("improvement", new CommandValue.Integer(item)));
        var step = f.Run(Sale(BuildingIds.Palace)); Equal("sale_not_available", step.Code);
        Equal(true, step.Committed.Any(e => e.Name == "city.sale_denied"));
        step = f.Run(Sale(BuildingIds.Temple)); Equal(true, step.Interaction!.Spec.Prompt.Contains("20 gold", StringComparison.Ordinal));
        step = ReplyOrder(f, step, 0); Equal(CommandStatus.Cancelled, step.Status);
        Equal(1000, f.World.Civilizations[1].Gold); Equal(true, BuildingQueries.HasBuilding(f.World, new(0), BuildingIds.Temple));
        step = f.Run(Sale(BuildingIds.Temple)); step = ReplyOrder(f, step, 1); Equal(CommandStatus.Completed, step.Status);
        Equal(1020, f.World.Civilizations[1].Gold); Equal(false, BuildingQueries.HasBuilding(f.World, new(0), BuildingIds.Temple));
        Equal(true, f.World.Entities.Cities.Storage[0].Flags.ImprovementSold);
        Equal("sale_not_available", f.Run(Sale(BuildingIds.Palace)).Code); f.Done();
    }

    // A02 advice is explicit preparation, not an observation; ordinary polling does not rerun it.
    private static void SessionProductionAdviceAndAutomation()
    {
        foreach (int mode in new[] { 0, 1, 2 })
        {
            using var f = new PlaySessionFixture([]); BeginOrders(f); ProductionRules(f, BuildingIds.Barracks);
            f.F.Data.Stacks.Relocate(0, new(12, 8), false);
            var advice = f.Run(CityRequest(f, SinglePlayerSession.ProductionAdvice)); Equal(CommandStatus.Completed, advice.Status);
            Equal(new CommandValue.Integer(4), advice.Result.Single(v => v.Name == "unit").Value);
            Equal(new CommandValue.Integer(-BuildingIds.Barracks), advice.Result.Single(v => v.Name == "building").Value);
            Equal(1, advice.Committed.Count(e => e.Name == "city.production.advice"));
            f.World.Globals.GameOptions.Advice = true;
            var menu = f.Run(CityRequest(f, SinglePlayerSession.ChooseProduction)); Equal(CommandStatus.AwaitingInteraction, menu.Status);
            Equal(1, menu.Committed.Count(e => e.Name == "city.production.advice"));
            Equal(menu, RequiredResult(f.Player, menu.Correlation.Command));
            Equal(true, f.Player.Cancel(menu.Correlation.Command).Accepted); Equal(CommandStatus.Cancelled, f.Drive(menu.Correlation.Command).Status);
            var step = f.Run(CityRequest(f, SinglePlayerSession.AutomateProduction, 0, new NamedValue("mode", new CommandValue.Integer(mode))));
            Equal(CommandStatus.Completed, step.Status); Equal(true, f.World.Entities.Cities.Storage[0].Flags.Autobuild);
            Equal(mode == 1, f.World.Entities.Cities.Storage[0].Flags.UnitsOnlyAutomation);
            Equal(mode == 2, f.World.Entities.Cities.Storage[0].Flags.ImprovementsOnlyAutomation);
            if (mode == 1) { Equal((sbyte)4, f.World.Entities.Cities.Storage[0].Production); }
            if (mode == 2) { Equal((sbyte)-BuildingIds.Barracks, f.World.Entities.Cities.Storage[0].Production); }
            Equal(CivilizationSet.Only(1), f.World.Globals.HumanPlayers); f.Done();
        }
    }

    private static void SessionProductionAdmissionAndCancellation()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); ProductionRules(f); ExistingUnitProduction(f, 10);
        Equal("city_not_available", f.Run(CityRequest(f, SinglePlayerSession.Buy, 1)).Code);
        Equal("production_not_available", f.Run(SetProduction(f, int.MaxValue)).Code);
        Equal("automation_mode_not_available", f.Run(CityRequest(f, SinglePlayerSession.AutomateProduction, 0,
            new NamedValue("mode", new CommandValue.Integer(3)))).Code);
        var stale = CityRequest(f, SinglePlayerSession.Buy); var target = f.World.Entities.Cities.Storage[0].Token;
        f.World.Entities.Cities.Storage[0].Token = new(target.Value + 1);
        Equal("city_not_available", f.Run(stale).Code); f.World.Entities.Cities.Storage[0].Token = target;
        f.World.Civilizations[1].Gold = 1;
        var step = f.Run(CityRequest(f, SinglePlayerSession.Buy)); Sequence(new[] { 0 }, step.Interaction!.Spec.Choices);
        step = ReplyOrder(f, step, 0); Equal(CommandStatus.Cancelled, step.Status); Equal((short)10, f.World.Entities.Cities.Storage[0].ShieldBox);
        f.World.Civilizations[1].Gold = 1000;
        var queued = f.Player.Submit(CityRequest(f, SinglePlayerSession.Buy));
        f.World.Entities.Cities.Storage[0].Owner = new(2);
        Equal("city_not_available", f.Drive(queued.Correlation.Command).Code); f.Done();
    }

    // C06 restrictions read the live S01 settings through the full player production graph.
    private static void SessionProductionScenarioRestrictions()
    {
        foreach (bool prohibited in new[] { false, true })
        {
            using var f = new PlaySessionFixture([]);
            BeginOrders(f); ProductionRules(f, 39 + WonderIds.Pyramids);
            int manhattan = 39 + WonderIds.Manhattan;
            f.F.Data.Rules.Improvements[manhattan] = f.F.Data.Rules.Improvements[manhattan] with
            { Identity = new("manhattan", "Manhattan Project"), Prerequisite = AdvanceReference.None, CostRows = 2 };
            f.World.Globals.Status.Scenario = true;
            f.World.Scenario.Flags.WonderObjectives = prohibited;
            f.World.Globals.WonderCity[WonderIds.Pyramids] = BuildingQueries.Unbuilt;
            f.World.Globals.WonderCity[WonderIds.Manhattan] = BuildingQueries.Unbuilt;
            var target = new CityTarget(new(0), f.World.Entities.Cities.Storage[0].Token);
            bool Offered(int item) => f.Player.ObserveProductionChoices(target)!.Options.Any(option => option.Id == -item);
            Equal(!prohibited, Offered(39 + WonderIds.Pyramids));
            Equal(!prohibited, Offered(manhattan));
            // Mutate after construction to prove all callers use live settings.
            f.World.Scenario.Flags.HistoricalAi = true;
            Equal(true, Offered(manhattan));
            var step = f.Run(CityRequest(f, SinglePlayerSession.ChooseProduction));
            Equal(CommandStatus.AwaitingInteraction, step.Status);
            Equal(!prohibited, step.Interaction!.Spec.Choices.Contains(-(39 + WonderIds.Pyramids)));
            Equal(true, step.Interaction.Spec.Choices.Contains(-manhattan));
            Equal(true, f.Player.Cancel(step.Correlation.Command).Accepted);
            Equal(CommandStatus.Cancelled, f.Drive(step.Correlation.Command).Status);
            f.World.Scenario.Flags.HistoricalAi = false;
            Equal(!prohibited, Offered(manhattan));
            f.World.Globals.RevealMap = 1;
            Equal(true, Offered(39 + WonderIds.Pyramids));
            f.Done();
        }
    }

    private static void PlayerProductionAdapterFailure()
    {
        var f = new CityPassFixture(maintenance: []); var city = new CityTarget(new(0), f.World.Entities.Cities.Storage[0].Token);
        f.Data.Rules.Units[4] = f.Data.Rules.Units[4] with { CostRows = 4 };
        f.World.Entities.Cities.Storage[0].Production = 4; f.World.Entities.Cities.Storage[0].ShieldBox = 10;
        var context = new OperationContext(f.World, f.Data.Process, f.Game.F.Life.Random, new(1, "purchase-failure"),
            new(new(1), new(1)), default, (_, _) => throw new IOException("Effect presentation unavailable"), () => { });
        using var op = new PlayerProductionOperation(f.Game.Services, city, PlayerProductionAction.Buy, 0, c => new((ulong)c));
        Equal(CommandStatus.AwaitingInteraction, op.Resume(context, new()).Status);
        Throws<IOException>(() => op.Resume(context, new(OperationInputKind.Choice, 1)));
        Equal(895, f.World.Civilizations[1].Gold); Equal((short)40, f.World.Entities.Cities.Storage[0].ShieldBox);
        Throws<InvalidOperationException>(() => op.Resume(context, new(OperationInputKind.Choice, 1)));
        Equal(895, f.World.Civilizations[1].Gold); f.Game.F.Consumed();
    }
}
