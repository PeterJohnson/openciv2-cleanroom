using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static CaravanFixture CloneCaravan(CaravanFixture f) => new(CloneElimination(f.Life))
    { FailSound = f.FailSound, FailStatus = f.FailStatus, FailDelivery = f.FailDelivery };
    private static void ClearCaravanEffects(CaravanFixture f)
    { f.Life.Order.Clear(); f.Sounds.Clear(); f.Deliveries.Clear(); f.Reciprocals.Clear(); f.Donations.Clear(); f.Status = 0; }
    private static void EqualCaravan(CaravanFixture f, CaravanFixture clone)
    {
        EqualEliminationWorld(f.Life, clone.Life); Sequence(f.Sounds, clone.Sounds); Sequence(f.Deliveries, clone.Deliveries);
        Sequence(f.Reciprocals, clone.Reciprocals); Sequence(f.Donations, clone.Donations); Equal(f.Status, clone.Status);
    }
    private static void CompleteCaravanPair(CaravanFixture f, CaravanTrade.Operation op, CaravanFixture clone, CaravanTrade.Operation restored)
    {
        for (int i = 0; i < 100 && !op.Completed; ++i)
        { Equal(op.Resume(), restored.Resume()); Equal(op.Capture(), restored.Capture()); EqualCaravan(f, clone); }
        Equal(true, op.Completed && restored.Completed); Equal(op.Capture(), restored.Capture()); EqualCaravan(f, clone);
        f.Life.Random.RequireChoicesConsumed(); clone.Life.Random.RequireChoicesConsumed();
    }
    // C07 entry/delivery: initial and terminal restoration over independently decoded worlds.
    private static void CaravanCheckpointEntry()
    {
        foreach (int variant in Enumerable.Range(0, 5))
        {
            bool deliver = variant >= 2;
            var f = new CaravanFixture(deliver ? DeliveryChoices(variant == 4 ? "entry/delivery" : "deliver") : []);
            if (variant is 0 or 3) f.World.Multiplayer.Saved.AutoplayActive = true;
            if (variant == 1)
            { f.World.Globals.HumanPlayers = default; f.World.Entities.Cities.Storage[1].Owner = new(1); f.World.Entities.Cities.Storage[1].Flags.FerryPort = true; }
            using var op = variant is 2 or 3 ? f.Deliver() : f.Enter(); var saved = op.Capture();
            var clone = CloneCaravan(f); using var restored = clone.Trade.Restore(saved);
            Equal(saved, restored.Capture()); EqualCaravan(f, clone); CompleteCaravanPair(f, op, clone, restored);
            Equal(deliver ? 1 : 0, restored.Result); Equal(deliver ? 26 : (int?)null, restored.Payment?.Payment);
            var done = restored.Capture(); clone.World.Civilizations[1].Gold = 555;
            var bytes = NativeWorldCodec.Encode(clone.World, clone.Data.Process); int sounds = clone.Sounds.Count;
            using var terminal = clone.Trade.Restore(done); Equal(null, terminal.Resume(2)); Equal(done, terminal.Capture());
            Sequence(bytes, NativeWorldCodec.Encode(clone.World, clone.Data.Process)); Equal(sounds, clone.Sounds.Count);
        }
    }
    private static void CaravanCheckpointMenu()
    {
        foreach (int answer in new[] { -1, 0, 1, 2, 7 })
        {
            var f = new CaravanFixture(answer == 1 ? DeliveryChoices("entry/delivery") : []) { FailSound = true };
            f.World.Entities.Cities.Storage[1].Owner = new(1); f.World.Entities.Cities.Storage[1].Production = -39;
            using var op = f.Enter(); var pending = (CaravanDecision.Menu)op.Resume()!;
            Equal("Cargo 0", pending.Request.CargoName); Equal("Destination", pending.Request.CityName);
            f.World.Multiplayer.Saved.AutoplayActive = true; f.World.Multiplayer.LocalHuman = 2;
            f.World.Entities.Cities.Storage[1].Owner = new(2); f.World.Entities.Cities.Storage[1].Name = "Later city";
            f.World.Entities.Cities.Storage[1].Production = 4; f.Data.Rules.Improvements[4] = new() { CostRows = 12 };
            f.Data.Rules.Units[48] = f.Data.Rules.Units[48] with { CostRows = 7 }; f.Data.Unit(0).Counter = 3;
            var saved = op.Capture(); var clone = CloneCaravan(f); using var restored = clone.Trade.Restore(saved);
            Equal(saved, restored.Capture()); Equal(pending, restored.Resume()); EqualCaravan(f, clone);
            Equal(op.Resume(answer), restored.Resume(answer)); CompleteCaravanPair(f, op, clone, restored);
            Equal(answer is 1 or 2 ? 1 : 0, restored.Result); Equal(answer is 1 or 2 ? 1 : 0, restored.PresentationFailures.Count);
            if (answer == 2)
            { Equal((short)70, clone.World.Entities.Cities.Storage[1].ShieldBox); Equal(70, clone.Donations.Single().Shields); Equal(50, clone.Donations.Single().Remaining); }
            if (answer == 1) { Equal(3, restored.Payment!.Cargo); Equal(2, restored.Payment.Victim); }
        }
    }
    private static void CaravanCheckpointDelivery()
    {
        foreach (bool food in new[] { false, true })
        {
            var f = new CaravanFixture(food ? [DeliveryCap()] : DeliveryChoices()) { FailSound = true, FailStatus = true };
            if (food) { f.Cargo(255); f.World.Calculation.FoodRows = 7; }
            f.NestedLoss(); using var op = f.Deliver(); Equal(true, op.Resume() is CaravanDecision.Lifecycle);
            Equal(CaravanPhase.DeliveryDeletion, op.Capture().Phase); Equal(false, f.Data.Unit(0).Token.Occupied);
            Equal(food ? 10 : 36, f.World.Civilizations[1].Gold); Equal(food ? (short)14 : (short)0, f.World.Entities.Cities.Storage[1].FoodBox);
            // Post-deletion route inputs remain live; payment, home, cargo, recipients and type stay captured.
            f.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2); f.World.Multiplayer.LocalHuman = 2;
            f.Life.Recreate = c => Creation(f.Data, c, f.Life.Random);
            f.Data.Unit(0).Type = new(UnitTypeIds.Freight); f.Data.Unit(0).Counter = 9; f.Data.Unit(0).Home = new(1);
            f.World.Entities.Cities.Storage[0].BaseTrade = f.World.Entities.Cities.Storage[1].BaseTrade = 30000;
            f.World.Entities.Cities.Storage[0].Name = "Renamed home";
            f.World.Entities.Cities.Storage[0].RouteCount = 1; TradeRoutes.Write(f.World, new(0), 0, 1, food ? -1 : 0);
            f.World.Entities.Cities.Storage[0].Flags.TradeDirty = false;
            for (int i = 0; i < 3; ++i) { f.World.Entities.Cities.Storage[1].Supplies[i] = (sbyte)(i + 6); f.World.Entities.Cities.Storage[0].Demands[i] = 7; }
            var saved = op.Capture(); ClearCaravanEffects(f); var clone = CloneCaravan(f);
            clone.Life.Recreate = c => Creation(clone.Data, c, clone.Life.Random);
            using var restored = clone.Trade.Restore(saved);
            Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualCaravan(f, clone);
            Equal(op.Resume(0), restored.Resume(0)); CompleteCaravanPair(f, op, clone, restored);
            Equal(food ? null : (int?)7, restored.ReturnCargo); Equal(saved.Payment, restored.Payment);
            Equal(food ? 1 : 3, restored.PresentationFailures.Count); Equal(0, clone.Status); Equal(0, clone.Deliveries.Count);
            Equal(food ? 10 : 36, clone.World.Civilizations[1].Gold);
            if (!food)
            { var notice = clone.Reciprocals.Single(); Equal(new UnitType(48), notice.Type); Equal(0, notice.Cargo); Equal("Renamed home", notice.HomeName); }
        }
    }
    private static void CaravanCheckpointDonation()
    {
        var f = new CaravanFixture([]) { FailSound = true }; f.NestedLoss(); f.World.Entities.Cities.Storage[1].Owner = new(1);
        f.World.Entities.Cities.Storage[1].Production = -39; using var op = f.Enter(); Equal(true, op.Resume() is CaravanDecision.Menu);
        f.World.Entities.Cities.Storage[1].Owner = new(2); Equal(true, op.Resume(2) is CaravanDecision.Lifecycle);
        Equal((short)50, f.World.Entities.Cities.Storage[1].ShieldBox); Equal(CaravanPhase.DonationDeletion, op.Capture().Phase);
        f.World.Entities.Cities.Storage[1].ShieldBox = 123; f.World.Entities.Cities.Storage[1].Production = 4;
        f.Data.Rules.Units[48] = f.Data.Rules.Units[48] with { CostRows = 99 };
        var saved = op.Capture(); ClearCaravanEffects(f); var clone = CloneCaravan(f); using var restored = clone.Trade.Restore(saved);
        Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualCaravan(f, clone);
        Equal(op.Resume(0), restored.Resume(0)); CompleteCaravanPair(f, op, clone, restored);
        Equal((short)123, clone.World.Entities.Cities.Storage[1].ShieldBox); Equal(0, clone.Donations.Count);
        Equal(1, restored.PresentationFailures.Count); Equal(null, restored.Payment); Equal(null, restored.ReturnCargo);
    }
    private static void CaravanCheckpointRecreation()
    {
        var research = new RestartGrantFixture(later: true, placement: true);
        var life = new EliminationFixture(data: research.Data, random: research.Random, initialize: false) { Recreate = _ => research.Create() };
        var f = new CaravanFixture(life); f.Data.AddCity(1, 2, new(34, 20)); f.World.Entities.Cities.Storage[1].Production = -39;
        f.Data.AddUnit(0, 2, 0, new(32, 20)); f.Data.Unit(0).Counter = 255; f.Data.Unit(0).Home = new(0); f.World.Civilizations[2].UnitsActive[0] = 1;
        f.World.Globals.HumanPlayers = f.World.Globals.HumanPlayers.With(2); f.World.Multiplayer.LocalHuman = 2;
        using var op = f.Enter(); Equal(true, op.Resume() is CaravanDecision.Menu);
        f.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(4); f.World.Multiplayer.LocalHuman = 1;
        f.World.Entities.Cities.Storage[1].Owner = new(3); f.World.Civilizations[2].CityCount = 0;
        Equal(true, op.Resume(2) is CaravanDecision.Lifecycle { Decision: ResearchGrantDecision.Government });
        var saved = op.Capture(); var grants = RestoreGrantFixture(research.Research);
        var clone = new CaravanFixture(new EliminationFixture(data: grants.G.Data, random: grants.G.Random, initialize: false));
        Throws<ArgumentException>(() => clone.Trade.Restore(saved));
        using var restored = clone.Trade.Restore(saved, child =>
        { using var factory = Creation(clone.Data, child.Civilization, clone.Life.Random, grants: grants.Grants); return factory.Restore(child); });
        ClearCaravanEffects(f); Equal(saved, restored.Capture()); Equal(op.Pending, restored.Resume()); EqualCaravan(f, clone);
        Equal(op.Resume(1), restored.Resume(1)); CompleteCaravanPair(f, op, clone, restored);
        Equal(0, clone.Life.Restarts); Equal(0, clone.Donations.Count); Equal(1, clone.Life.MapRefreshes);
    }
    private static void CaravanCheckpointAdmission()
    {
        var f = new CaravanFixture([]); using var op = f.Enter(); var initial = op.Capture();
        foreach (var bad in new[] { initial with { Unit = new(EntityLimits.Units) }, initial with { City = new(EntityLimits.Cities) },
            initial with { Call = "" }, initial with { Phase = (CaravanPhase)99 }, initial with { Result = 1 }, initial with { ReturnCargo = 0 },
            initial with { Type = new(0) }, initial with { PresentationFailures = new(["unexpected"]) } })
            Throws<ArgumentException>(() => f.Trade.Restore(bad));
        f.World.Entities.Cities.Storage[1].Owner = new(1); op.Resume(); var menu = op.Capture();
        foreach (var bad in new[] { menu with { Entry = false }, menu with { Menu = null },
            menu with { Menu = menu.Menu! with { Unit = new(new(1), default) } },
            menu with { Menu = menu.Menu! with { Actions = new([CaravanAction.Continue, CaravanAction.Continue]) } } })
            Throws<ArgumentException>(() => f.Trade.Restore(bad));
        op.Dispose(); Equal(false, op.CanCapture); Throws<InvalidOperationException>(() => op.Capture()); Throws<ObjectDisposedException>(() => op.Resume());
        var loss = new CaravanFixture(); loss.NestedLoss(); using var pending = loss.Deliver(); pending.Resume(); var saved = pending.Capture();
        foreach (var bad in new[] { saved with { Deletion = null }, saved with { Unit = new(1) }, saved with { Call = "other" },
            saved with { Payment = null, Type = null }, saved with { Payment = saved.Payment! with { Cargo = 128 } },
            saved with { Phase = CaravanPhase.DonationDeletion }, saved with { ReturnCargo = 0 } })
            Throws<ArgumentException>(() => loss.Trade.Restore(bad));
        var failed = new CaravanFixture([DeliveryCap()]) { FailDelivery = true }; using var fault = failed.Deliver();
        Throws<InvalidOperationException>(() => fault.Resume()); Equal(false, fault.CanCapture); Throws<InvalidOperationException>(() => fault.Capture());
        Throws<InvalidOperationException>(() => fault.Resume()); Equal(26, fault.Payment!.Payment); Equal(10, failed.World.Civilizations[1].Gold);
        var callback = new CaravanFixture(); using var executing = callback.Deliver(); int observed = 0;
        callback.Observe = () => { ++observed; Equal(false, executing.CanCapture); Throws<InvalidOperationException>(() => executing.Capture()); Throws<InvalidOperationException>(() => executing.Resume()); };
        callback.Complete(executing); Equal(true, observed > 0); Equal(true, executing.CanCapture);
        var terminal = executing.Capture(); Throws<ArgumentException>(() => callback.Trade.Restore(terminal with { ReturnCargo = null }));
        Throws<ArgumentException>(() => callback.Trade.Restore(terminal with { Result = 0 }));
    }
}
