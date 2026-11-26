using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // V06 §3/embassy: menu capture precedes a real visit and its later victim notification.
    private static void MissionInstalledMenuAndVisitNames()
    {
        var f = new CityMissionFixture(); var world = f.World; var rules = f.Data.Process.Rules;
        InstalledPartyNames(world, rules); world.Globals.HumanPlayers = CivilizationSet.Only(1).With(2);
        using var op = f.Begin(); var menu = f.Menu(op); Equal("Alder", menu.ActorAdjective);
        rules.Leaders[7].Adjective = new("Later Alder"); rules.Leaders[7].Plural = new("Later Alders");
        Equal(menu, f.Menu(op));
        var visit = (CityMissionDecision.Mission)op.Resume(new((int)CityMission.Embassy))!;
        Equal(CityEspionageVisitKind.Intelligence, ((CityEspionageDecision.Visit)visit.Decision).Request.Kind);
        Equal(true, world.Civilizations[1].Treaties[2].Embassy); Equal(visit, op.Resume());
        op.Resume(new(0)); f.Complete(op);
        Equal("Later Alders", f.Visits.Single().ActorPlural); Equal("Alder", menu.ActorAdjective);
        Equal("Unused custom plural", world.Names[1].Tribe);
    }

    // V06 §9: the offer retains its target; subsequent victim text names the new owner.
    private static void BriberyInstalledNames()
    {
        var f = new UnitMissionFixture(); var world = f.World; var rules = f.Data.Process.Rules;
        InstalledPartyNames(world, rules); world.Globals.HumanPlayers = CivilizationSet.Only(1).With(2);
        using var op = f.Bribe(); var offer = (UnitMissionDecision.Bribe)op.Resume()!;
        Equal("Birch", offer.Offer.Target.Adjective); Equal(150, offer.Offer.Price);
        rules.Leaders[8].Adjective = new("Later Birch"); rules.Leaders[7].Plural = new("Later Alders");
        Equal(offer, op.Resume()); world.Multiplayer.LocalHuman = 2;
        Equal(null, op.Resume(1)); Equal(0, op.Result);
        Equal("Alder", f.Desertions.Single().Adjective); Equal(true, f.Order.Contains("deserted:Later Alders"));
        Equal("Birch", offer.Offer.Target.Adjective); Equal(new CivilizationSlot(1), f.Data.Unit(1).Owner);
        Equal(850, world.Civilizations[1].Gold); f.Lifecycle.Random.RequireChoicesConsumed();
    }

    // U06 opening: attacker/defender identities are captured into the actual viewer publication.
    private static void CombatOpeningInstalledNames()
    {
        var f = new OpeningFixture(); InstalledPartyNames(f.World, f.Data.Process.Rules); f.Combat.City();
        f.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2);
        var combat = f.Prepare() with { ShoreBombard = true, Scramble = true };
        f.World.Map.TileAt(combat.Origin).Terrain = Terrain.Ocean;
        f.Present(combat); var notices = f.Views.Single().Notices;
        var pearl = notices.Single(n => n.Kind == CombatOpeningNoticeKind.PearlHarbor);
        Equal("Alder|Custom attacker|Birch", string.Join('|', pearl.Arguments));
        Equal("Birch", notices.Single(n => n.Kind == CombatOpeningNoticeKind.Scramble).Arguments[0]);
        f.Data.Process.Rules.Leaders[7].Adjective = new("Later Alder");
        Equal("Alder", pearl.Arguments[0]); Equal(1, f.Publications);
    }

    // U04 chooser rows retain names through wake-only replies and cancellation.
    private static void StackRowsInstalledNames()
    {
        var f = new RevelationFixture(); InstalledPartyNames(f.World, f.Process.Rules);
        f.World.Globals.TurnCiv = 1; f.World.MovementMode = MovementMode.View;
        f.AddUnit(0, 1, 0, new(20, 12)); f.AddUnit(1, 1, 0, new(20, 12));
        f.Unit(1).Orders = UnitOrder.Fortified;
        using var op = StackSelector(f, new()).Begin(new(20, 12), 1, "named-stack");
        var menu = (UnitStackDecision.Choose)op.Resume()!; Equal("Alder", menu.Rows[0].Adjective);
        f.Process.Rules.Leaders[7].Adjective = new("Later Alder");
        var woken = (UnitStackDecision.Choose)op.Resume(new UnitStackReply.Choose(0, true))!;
        Equal("Alder", woken.Rows[0].Adjective); Equal(UnitOrder.None, f.Unit(1).Orders);
        Equal(null, op.Resume(new UnitStackReply.Choose(-1))); Equal(true, op.Completed);
    }

    // U05 player airlift: interception names the retained enemy with current installed text.
    private static void AirliftInstalledNames()
    {
        var f = new PlayerAirliftFixture([LiftRoll(0, 5), LiftRoll(1, 4), LiftRoll(2, 0)]);
        InstalledPartyNames(f.World, f.Data.Process.Rules); f.World.Civilizations[3].Tribe = 9;
        f.Data.Process.Rules.Leaders[9].Plural = new("Cedars");
        f.Fighter(1, 2, CargoPoint, true); f.Fighter(2, 3, new(20, 10));
        using var op = f.Begin(); op.Resume(); Equal(true, op.Resume(2) is AirliftDecision.Fighters);
        f.Data.Process.Rules.Leaders[9].Plural = new("Later Cedars");
        op.Resume(1); f.Finish(op);
        Equal(true, op.ShotDown); Equal(false, f.Data.Unit(0).Token.Occupied);
        Equal("Later Cedars", f.Notices.Single().Name);
    }

    // U07 targeted nuclear use precedes the actual SDI interception and leaves the target alive.
    private static void NuclearInstalledNames()
    {
        var f = new NuclearFixture(); InstalledPartyNames(f.World, f.Data.Process.Rules);
        f.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2);
        f.Data.AddCity(0, 2, new(10, 10), 9); BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.SdiDefense, true);
        f.Data.AddUnit(0, 2, 4, new(10, 10));
        using var op = f.Begin(); Equal(null, op.Resume()); Equal(0, op.Result);
        Equal("Alders", f.Notices.Single(n => n.Kind == NuclearNoticeKind.UseWeapons).Name);
        Equal(true, f.Data.Unit(0).Token.Occupied); Equal(0, f.Animations); f.Lifecycle.Random.RequireChoicesConsumed();
    }

    // C06: actual AI wonder selection and human completion both resolve installed identities.
    private static void ProductionInstalledNames()
    {
        var orders = new OrdersFixture(false); InstalledPartyNames(orders.World, orders.Data.Process.Rules);
        orders.Orders.Set(new(0), -39); Equal("Alders", orders.Notices.Single().Civilization);
        Equal((sbyte)-39, orders.City.Production);
        var production = new CityProductionFixture(); InstalledPartyNames(production.World, production.Units.Data.Process.Rules);
        Equal(CityProductionOutcome.Completed, production.Run(39).Outcome);
        var notice = production.Notices.Single(); Equal("Alder", notice.Adjective);
        Equal((short)0, production.World.Globals.WonderCity[0]);
        production.Units.Data.Process.Rules.Leaders[7].Adjective = new("Later Alder"); Equal("Alder", notice.Adjective);
    }

    // C07 report privacy and real reciprocal trade keep installed names separate from saved custom fields.
    private static void TradeInstalledNamesAndReportPrivacy()
    {
        var f = CommodityFixture(); InstalledPartyNames(f.World, f.Process.Rules); CargoNames(f);
        f.World.Civilizations[1].Advances = default(AdvanceSet).With(AdvanceIds.Trade);
        f.AddCity(1, 2, new(10, 6), 8); f.AddCity(2, 3, new(12, 6), 9);
        f.World.Civilizations[3].Tribe = -1; // Hidden records must not cause a name lookup.
        f.World.Entities.Cities.Storage[1].Demands[0] = 3; f.World.Entities.Cities.Storage[1].RememberedSize[1] = 2;
        f.World.Entities.Cities.Storage[2].Demands[0] = 3;
        using var search = new CommoditySearch(f.World, f.Process.Rules, 1); search.Resume();
        var report = (CommoditySearchReport)search.Resume(3)!; Equal(1, report.Cities.Count);
        Equal("Birch", report.Cities[0].Adjective); Equal(2, report.Cities[0].Size);
        f.Process.Rules.Leaders[8].Adjective = new("Later Birch"); Equal(report, search.Resume());
        search.Resume(0); var later = (CommoditySearchReport)search.Resume(3)!;
        Equal("Later Birch", later.Cities[0].Adjective); Equal("Birch", report.Cities[0].Adjective);
        Equal((sbyte)8, f.World.Entities.Cities.Storage[1].Size);
        var trade = new CaravanFixture(); InstalledPartyNames(trade.World, trade.Data.Process.Rules);
        trade.World.Globals.HumanPlayers = CivilizationSet.Only(1).With(2); trade.World.Multiplayer.LocalHuman = 2;
        using var delivery = trade.Deliver(); trade.Complete(delivery);
        Equal("Alder", trade.Reciprocals.Single().Adjective); Equal(false, trade.Data.Unit(0).Token.Occupied);
        Equal(true, trade.World.Civilizations[1].Gold > 10); Equal("Unused custom adjective", trade.World.Names[1].Adjective);
    }
}
