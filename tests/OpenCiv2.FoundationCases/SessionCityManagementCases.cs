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
    private static CityTarget ManagedCity(PlaySessionFixture f) => new(new(0), f.World.Entities.Cities.Storage[0].Token);
    private static PreparedCityReport PrepareManagedCity(PlaySessionFixture f)
    {
        var step = f.Run(CityRequest(f, SinglePlayerSession.PrepareCity));
        Equal(CommandStatus.Completed, step.Status);
        return f.Player.ObserveCity(ManagedCity(f)) ?? throw new InvalidOperationException("Missing prepared city report");
    }
    private static CommandRequest WorkerRequest(PlaySessionFixture f, int tile) =>
        CityRequest(f, SinglePlayerSession.Worker, 0, new NamedValue("tile", new CommandValue.Integer(tile)));
    private static CommandRequest CitizenRequest(PlaySessionFixture f, int citizen) =>
        CityRequest(f, SinglePlayerSession.Citizen, 0, new NamedValue("citizen", new CommandValue.Integer(citizen)));

    // C02 manual changes run actual full C03 after cached preparation; center/no-specialist
    // clicks request default allocation, not a forced swap onto the clicked square.
    private static void SessionCityWorkerActions()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        var initial = PrepareManagedCity(f).City;
        Equal(0, initial.Citizens.Specialists.Count);
        var worked = initial.Tiles.First(t => t.Index != 20 && t.Worked);
        Equal(CommandStatus.Completed, f.Run(WorkerRequest(f, worked.Index)).Status);
        Equal(null, f.Player.ObserveCity(ManagedCity(f)));
        Equal(null, f.Player.ObserveCityDetails(ManagedCity(f)));
        var removed = PrepareManagedCity(f).City;
        Equal(false, removed.Tiles[worked.Index].Worked);
        Sequence(new[] { (int)SpecialistKind.Entertainer }, removed.Citizens.Specialists);
        Equal(initial.Resources.Food - worked.Food, removed.Resources.Food);
        Equal(CommandStatus.Completed, f.Run(WorkerRequest(f, worked.Index)).Status);
        var restored = PrepareManagedCity(f).City;
        Equal(true, restored.Tiles[worked.Index].Worked); Equal(0, restored.Citizens.Specialists.Count);
        var unused = restored.Tiles.First(t => t.Available && !t.Worked);
        Equal(CommandStatus.Completed, f.Run(WorkerRequest(f, unused.Index)).Status);
        var reset = PrepareManagedCity(f).City;
        Sequence(initial.Tiles.Select(t => t.Worked), reset.Tiles.Select(t => t.Worked));
        Equal(CommandStatus.Completed, f.Run(WorkerRequest(f, worked.Index)).Status);
        Equal(CommandStatus.Completed, f.Run(WorkerRequest(f, 20)).Status);
        Equal(0, PrepareManagedCity(f).City.Citizens.Specialists.Count);
        Equal("worker_not_available", f.Run(WorkerRequest(f, 21)).Code); f.Done();
    }

    private static void SessionCityWorkerBlockers()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        var initial = PrepareManagedCity(f).City;
        var tile = initial.Tiles.First(t => t.Available && !t.Worked);
        f.F.Data.Rules.Units[5] = f.F.Data.Rules.Units[4] with { Attack = 1 };
        f.F.Data.AddUnit(1, 2, 5, tile.Position);
        var blocked = PrepareManagedCity(f).City;
        Equal(false, blocked.Tiles[tile.Index].Available);
        Equal("worker_not_available", f.Run(WorkerRequest(f, tile.Index)).Code);
        var state = f.World.Entities.Cities.Storage[0];
        Equal(false, state.WorkedTiles.Contains(tile.Index)); Equal((byte)0, state.SpecialistCount);
        f.World.Civilizations[1].Treaties[2].Alliance = true;
        Equal(true, PrepareManagedCity(f).City.Tiles[tile.Index].Available);
        f.Done();
    }

    private static void SessionCitySpecialistActions()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        ref var city = ref f.World.Entities.Cities.Storage[0];
        city.Size = 5; city.SpecialistCount = 1; city.WorkedTiles = default;
        var initial = PrepareManagedCity(f).City;
        Equal(1, initial.Citizens.Specialists.Count);
        Equal("citizen_not_specialist", f.Run(CitizenRequest(f, 3)).Code);
        Equal(CommandStatus.Completed, f.Run(CitizenRequest(f, 4)).Status);
        var tax = PrepareManagedCity(f).City;
        Sequence(new[] { (int)SpecialistKind.TaxCollector }, tax.Citizens.Specialists);
        Equal(initial.Resources.Tax + 3, tax.Resources.Tax);
        Equal(CommandStatus.Completed, f.Run(CitizenRequest(f, 4)).Status);
        var science = PrepareManagedCity(f).City;
        Sequence(new[] { (int)SpecialistKind.Scientist }, science.Citizens.Specialists);
        Equal(initial.Resources.Science + 3, science.Resources.Science);
        Equal(CommandStatus.Completed, f.Run(CitizenRequest(f, 4)).Status);
        Sequence(initial.Citizens.Specialists, PrepareManagedCity(f).City.Citizens.Specialists);
        Equal("citizen_not_specialist", f.Run(CitizenRequest(f, 5)).Code);
        Equal("worker_not_available", f.Run(CitizenRequest(f, -1)).Code); f.Done();
    }

    private static void SessionCitySpecialistBoundaries()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        ref var city = ref f.World.Entities.Cities.Storage[0];
        city.Size = 4; city.SpecialistCount = 1; city.WorkedTiles = default;
        PrepareManagedCity(f);
        Equal("city_too_small", f.Run(CitizenRequest(f, 3)).Code);
        Equal(SpecialistKind.Entertainer, city.Specialists[0]);
        Equal(true, f.Player.ObserveNotices()!.Items.Any(n => n.Text.Contains("size 5", StringComparison.Ordinal)));
        Equal(0, f.Other.ObserveNotices()!.Items.Count);
        city.Specialists[0] = SpecialistKind.Scientist;
        Equal(CommandStatus.Completed, f.Run(CitizenRequest(f, 3)).Status);
        Equal(SpecialistKind.Entertainer, city.Specialists[0]);
        city.Size = 20; city.SpecialistCount = 17; city.WorkedTiles = default;
        var many = PrepareManagedCity(f).City;
        Equal(17, many.Citizens.Specialists.Count);
        Equal(CommandStatus.Completed, f.Run(CitizenRequest(f, 19)).Status);
        Sequence(many.Citizens.Specialists, PrepareManagedCity(f).City.Citizens.Specialists);
        Equal((byte)17, city.SpecialistCount); f.Done();
    }

    // P06 preparation owns C03/C02 effects; read-only publication owns immutable values and privacy.
    private static void SessionCityPreparedInformation()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); ProductionRules(f); ExistingUnitProduction(f, 10);
        f.World.Entities.Units.Storage[0].Home = new(0);
        f.F.Data.AddUnit(1, 2, 4, new(8, 8));
        f.World.Entities.Units.Storage[1].Home = new(1);
        f.F.Data.AddUnit(2, 2, 4, new(12, 8));
        f.World.Entities.Units.Storage[2].Home = new(0);
        BuildingQueries.SetBuilding(f.World, new(0), BuildingIds.Temple, true);
        f.World.Globals.WonderCity[WonderIds.Pyramids] = 0;
        f.F.Data.Rules.WonderObsolescence[WonderIds.Pyramids] = AdvanceReference.None;
        var working = new CityWorking(f.World, f.F.Data.Rules, f.Session.Gameplay.Stacks);
        var pollution = working.TilePosition(new(0), 0);
        f.World.Map.TileAt(pollution).Features |= MapFeatures.Pollution;
        var unseen = working.TilePosition(new(0), 1);
        f.World.Map.TileAt(unseen).RevealedTo = default;
        Equal(null, f.Player.ObserveCity(ManagedCity(f)));
        var report = PrepareManagedCity(f); var info = report.City;
        var details = f.Player.ObserveCityDetails(info.City)!;
        Equal(null, f.Other.ObserveCityDetails(info.City));
        Equal(5, details.Mood.Count);
        Equal(true, details.Mood[0].Display);
        Equal(true, details.Mood[2].Display);
        for (int stage = 0; stage < 5; stage++)
        {
            Equal((int)f.World.Calculation.HistoryHappy[stage], details.Mood[stage].Happy);
            Equal((int)f.World.Calculation.HistoryUnhappy[stage], details.Mood[stage].Unhappy);
            Equal((int)f.World.Calculation.HistoryExcess[stage], details.Mood[stage].Excess);
        }
        Equal(1, details.Support.Count);
        Equal(new UnitSlot(0), details.Support[0].Unit.Slot);
        Equal(info.Resources.ShieldSupport, details.Support.Sum(unit => unit.Shields));
        Equal(21, info.Tiles.Count); Equal(new MapPoint(8, 8), info.Tiles[20].Position);
        Equal((int?)null, info.Tiles[1].Food); Equal(false, info.Tiles[1].Available);
        Equal(40, info.Production.Cost); Equal(10, info.Production.Stock);
        Equal(1, info.Facilities.Single(i => i.Item == BuildingIds.Temple).Upkeep);
        Equal(1, info.PresentUnits.Count); Equal(2, info.SupportedUnits.Count);
        var supportedVisitor = info.SupportedUnits.Single(u => u.Owner.Value == 2);
        Equal(new UnitSlot(2), supportedVisitor.Target.Slot); Equal(new MapPoint(12, 8), supportedVisitor.Position);
        Equal((OwnUnit?)null, supportedVisitor.Owned);
        Equal(0, info.Supplies.Count); Equal(0, info.Demands.Count); Equal(10, info.Rates.Tax);
        Equal(ManagedCity(f), info.City); Equal(10, f.World.Production.SavedStock);
        Equal(null, f.Other.ObserveCity(ManagedCity(f)));
        int jobs = f.World.Calculation.JobPriority;
        Equal(true, jobs > 0);
        for (int i = 0; i < 4; ++i) { Equal(report, f.Player.ObserveCity(ManagedCity(f))); }
        Equal(jobs, f.World.Calculation.JobPriority);
        Equal(report.Observation.Revision, f.Player.OwnCities().Observation.Revision);
        // A second explicit preparation repeats required calculation; an old owned report remains immutable.
        f.World.Entities.Units.Storage[1].Visibility = CivilizationSet.Only(1);
        f.World.Civilizations[1].Advances = f.World.Civilizations[1].Advances.With(AdvanceIds.Trade);
        var next = PrepareManagedCity(f);
        Equal(2, next.City.PresentUnits.Count); Equal(1, info.PresentUnits.Count);
        Equal(3, next.City.Supplies.Count); Equal(3, next.City.Demands.Count);
        var visitor = next.City.PresentUnits.Single(u => u.Owner.Value == 2);
        Equal((UnitTarget?)null, visitor.Target); Equal((OwnUnit?)null, visitor.Owned); Equal(new UnitType(4), visitor.Type);
        Equal(true, next.Observation.Revision > report.Observation.Revision);
        Equal(true, f.World.Calculation.JobPriority > jobs);
        f.World.Entities.Cities.Storage[0].Name = "Changed outside the retained model";
        Equal("City 0", info.Name);
        Equal(CommandStatus.Completed, f.Run(WorkerRequest(f, 20)).Status);
        Equal(null, f.Player.ObserveCity(ManagedCity(f)));
        f.Done();
    }

    private static void SessionCityManagementAdmissionAndRename()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        var target = ManagedCity(f);
        CommandRequest Rename(string name) => CityRequest(f, SinglePlayerSession.RenameCity, 0, new NamedValue("name", new CommandValue.Text(name)));
        Equal("city_not_available", f.Run(CityRequest(f, SinglePlayerSession.PrepareCity, 1)).Code);
        Equal("invalid_city_name", f.Run(Rename("\n")).Code);
        const string name = "新しい都市 — River of Silver";
        Equal(CommandStatus.Completed, f.Run(Rename(name)).Status);
        Equal(name, PrepareManagedCity(f).City.Name);
        f.World.Entities.Cities.Storage[0].Owner = new(2);
        Equal(null, f.Player.ObserveCity(target)); Equal(null, f.Other.ObserveCity(target));
        f.World.Entities.Cities.Storage[0].Owner = new(1);
        var queued = f.Player.Submit(WorkerRequest(f, 20));
        f.World.Entities.Cities.Storage[0].Token = new(target.Token.Value + 1);
        Equal("city_not_available", f.Drive(queued.Correlation.Command).Code);
        Equal(null, f.Player.ObserveCity(target));
        f.World.Entities.Cities.Storage[0].Token = target.Token;
        f.Done();
    }

    private static void SessionCityPreparationFailureAndLifetime()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f);
        var report = PrepareManagedCity(f);
        var terrain = f.F.Data.Rules.Terrain[(int)Terrain.Plains];
        f.F.Data.Rules.Terrain[(int)Terrain.Plains] = terrain with { Work = null };
        var step = f.Run(CityRequest(f, SinglePlayerSession.RenameCity, 0,
            new NamedValue("name", new CommandValue.Text("Retained after calculation failure"))));
        Equal(CommandStatus.Failed, step.Status); Equal("operation_exception", step.Code);
        Equal("Retained after calculation failure", f.World.Entities.Cities.Storage[0].Name);
        Equal(null, f.Player.ObserveCity(ManagedCity(f))); Equal("City 0", report.City.Name);
        f.F.Data.Rules.Terrain[(int)Terrain.Plains] = terrain;
        Equal("Retained after calculation failure", PrepareManagedCity(f).City.Name);
        f.Done(); f.Session.Dispose(); f.Runtime.EndClientSession();
        Throws<AccessException>(() => f.Player.ObserveCity(ManagedCity(f)));
    }
}
