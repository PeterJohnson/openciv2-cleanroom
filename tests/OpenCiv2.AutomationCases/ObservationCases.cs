using OpenCiv2.Automation;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;

namespace OpenCiv2.AutomationCases;

public static partial class AutomationSuite
{
    // Actual Session/W03 filtering, not a script-side mock of visibility or ownership.
    private static void ObservationPages()
    {
        using var f = new Fixture();
        var world = f.Runtime.World;
        world.Entities.Cities.SetEnd(2);
        world.Entities.Cities.Storage[0] = new() { Token = new(600), Owner = new(1), Position = new(2, 2), Name = "Évora", Size = 3, Production = -4 };
        world.Entities.Cities.Storage[1] = new() { Token = new(601), Owner = new(2), Position = new(4, 2), Name = "Private", Size = 9 };
        world.Map.TileAt(new(2, 2)) = new() { Terrain = Terrain.Grassland, RevealedTo = CivilizationSet.Only(1), Owner = 2, Features = MapFeatures.Mine };
        world.Map.Remembered(1, new(2, 2)) = MapFeatures.Road | MapFeatures.Unit;
        world.Entities.Units.Storage[3].Visibility = CivilizationSet.Only(1);
        var before = f.Client.ObserveMap();
        var units = f.Client.OwnUnits(); var cities = f.Client.OwnCities();
        var random = f.Runtime.GameplayRandom.Capture(); var presentation = f.Runtime.PresentationRandom.Capture();
        using var task = f.Task("""
            local p = game.units_page(0, 2)
            assert(p.total == 3 and #p.items == 2 and p.next == 2 and not p.stale)
            assert(p.observation.observer == 1 and p.observation.provenance == 'OwnedCurrent')
            assert(type(p.observation.runtime) == 'string' and type(p.observation.session) == 'string')
            assert(p.items[1].target.token == '100' and p.items[1].moves_used == 0)
            local q = game.units_page(p.next, 2, p.observation.revision)
            assert(#q.items == 1 and q.next == nil and q.items[1].target.slot == 2)
            assert(#game.units_page(2147483647, 1).items == 0)
            assert(game.units_page(0, 1, '18446744073709551615').stale)
            local c = game.cities_page()
            assert(c.total == 1 and c.items[1].name == 'Évora' and c.items[1].target.token == '600' and c.items[1].production == -4)
            local m = game.map_page('tiles', 8, 3)
            assert(m.observation.provenance == 'ObserverFiltered' and m.map.width == 8 and m.map.height == 6)
            assert(m.items[1].position.x == 0 and m.items[1].position.y == 2 and m.items[1].terrain == nil)
            assert(m.items[2].position.x == 2 and m.items[2].terrain == 2 and m.items[2].improvements == 16)
            assert(m.items[2].ownership.state == 'Known' and m.items[2].ownership.value == 1)
            assert(m.items[3].terrain == nil and m.items[3].ownership.state == 'Unavailable')
            local seen = game.map_page('units')
            assert(seen.total == 4 and seen.items[1].owner == 2 and seen.items[1].target == nil)
            assert(seen.items[1].health.state == 'Withheld' and seen.items[1].health.value == nil)
            assert(seen.items[1].orders.state == 'Withheld' and seen.items[1].work.value == nil)
            local towns = game.map_page('cities')
            assert(towns.total == 1 and towns.items[1].target.token == '600')
            local stale = game.map_page('units', 0, 2, '18446744073709551615')
            assert(stale.stale and stale.items == nil and stale.total == nil and stale.observation.provenance == 'ObserverFiltered')
            assert(game.city_report({slot=1,token='601'}) == nil)
            assert(game.city_report({slot=0,token='600'}) == nil)
            assert(game.advisor_report(0) == nil and game.status() == nil and game.advances_page() == nil)
            """);
        f.Pump(task); Check(task.Status == ScriptStatus.Completed, task.Error);
        Check(f.Client.ObserveMap() == before && f.Client.OwnUnits() == units && f.Client.OwnCities() == cities);
        Check(f.Runtime.GameplayRandom.Capture() == random && f.Runtime.PresentationRandom.Capture() == presentation);
        Check(task.CommandAttempts.Count == 0);
        using var changed = f.Task("local p=game.cities_page(); game.log('captured'); game.wait(); local q=game.cities_page(0,1,p.observation.revision); assert(q.stale and q.items==nil)");
        for (int i = 0; i < 10 && changed.Output.Length == 0; ++i) { changed.Tick(); }
        Check(changed.Output == "captured\n"); f.Runtime.Publish(); f.Pump(changed);
        Check(changed.Status == ScriptStatus.Completed, changed.Error);
    }

    private static void ObservationPageBounds()
    {
        foreach (string script in new[]
        {
            "game.units_page(false,1)", "game.units_page(0,false)", "game.units_page(0,1,'')", "game.notices('0',false)",
            "game.city_report({slot=0,token='1'},false)", "game.advisor_report(0,false)",
            "game.units_page(-1,1)", "game.cities_page(0,0)", "game.units_page(0,33)", "game.units_page(2147483648,1)",
            "game.map_page('hidden',0,1)", "game.map_page('tiles',0,1,'01')", "game.units_page(0,1,3)",
            "game.notices('0',33)", "game.notices(1)", "game.notices('18446744073709551616')",
            "game.city_report({slot=65536,token='1'})", "game.city_report({slot=0,token='4294967296'})",
            "game.city_report({slot=0,token='1'},'secret')", "game.advisor_report(9)", "game.advisor_report(0,'buildings')"
        })
        {
            using var f = new Fixture(); using var task = f.Task(script); f.Pump(task);
            Check(task.Status == ScriptStatus.Failed && task.CommandAttempts.Count == 0, script + ": " + task.Error);
        }
        using var large = new Fixture();
        large.Runtime.World.Entities.Cities.SetEnd(1);
        large.Runtime.World.Entities.Cities.Storage[0] = new() { Token = new(1), Owner = new(1), Name = new('x', 65536) };
        using var query = large.Task("game.cities_page(0,1)"); large.Pump(query);
        Check(query.Status == ScriptStatus.Failed && query.Error == "host_reply_budget", query.Error);
    }

    // Report/notice serialization vectors. The wrapper supplies already admitted immutable
    // contracts only; actual provider preparation/privacy remains covered by Session cases
    // and the full desktop script. Every read still validates the real revocable lease.
    private sealed class ReportsClient(IPlayerClient inner) : IPlayerClient
    {
        public PreparedCityReport? CityReport;
        public PreparedAdvisorReport? AdvisorReport;
        public PlayerNotices? Notices;
        public SinglePlayerObservation? Play;
        private void CheckLease() { _ = inner.Identity; }
        public ClientIdentity Identity => inner.Identity;
        public ulong SubmissionCursor => inner.SubmissionCursor;
        public LiveRecords<OwnUnit> OwnUnits() => inner.OwnUnits();
        public LiveRecords<OwnCity> OwnCities() => inner.OwnCities();
        public MapObservation? ObserveMap() => inner.ObserveMap();
        public SinglePlayerObservation? ObserveSinglePlayer() { CheckLease(); return Play; }
        public PreparedCityReport? ObserveCity(CityTarget city) { CheckLease(); return CityReport?.City.City == city ? CityReport : null; }
        public PreparedAdvisorReport? ObserveAdvisor(AdvisorKind kind) { CheckLease(); return AdvisorReport?.Report.Kind == kind ? AdvisorReport : null; }
        public PlayerNotices? ObserveNotices() { CheckLease(); return Notices; }
        public OwnedList<CommandDescriptor> Commands() => inner.Commands();
        public CommandUpdate Submit(CommandRequest request) => inner.Submit(request);
        public OwnedList<CommandUpdate> Updates() => inner.Updates();
        public CommandUpdate? Result(CommandId id) => inner.Result(id);
        public InputReceipt Reply(InteractionId id, int choice) => inner.Reply(id, choice);
        public InputReceipt Cancel(CommandId id) => inner.Cancel(id);
    }
    private static void ObservationReports()
    {
        using var f = new Fixture();
        var stamp = f.Client.OwnCities().Observation;
        var client = new ReportsClient(f.Client);
        var target = new CityTarget(new(0), new(600));
        var city = new CityManagementReport(target, new(1), "Report city", new(2, 2), 4, 5, false, true, false,
            new(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14), new(3, 6, 1, 8), new(1, 2, 3, new([1, 3])),
            new(-4, "Temple", 9, 40, 8, true, false, true),
            new([new(20, new(2, 2), true, false, null, null, null)]), new([new(4, "Temple", 1, false)]),
            new([new(null, new(4), new(2), "Guest", null)]), new([]),
            new([new(null, "Remembered partner", 0, 3)]), new([0]), new([1]))
        { CommodityNames = new(["Copper", "Silk"]) };
        client.CityReport = new(stamp, city);
        client.Notices = new(stamp, new([new(ulong.MaxValue - 1, 1, "First"), new(ulong.MaxValue, 2, "Last")]), ulong.MaxValue - 2);
        void Run(string source)
        {
            using var task = new ScriptTask(client, source); f.Pump(task); Check(task.Status == ScriptStatus.Completed, task.Error);
        }
        Run("""
            local c = {slot=0,token='600'}
            local s = game.city_report(c)
            assert(s.name == 'Report city' and s.resources.pollution == 14 and s.resources.food_out == 5)
            assert(s.production.item == -4 and s.production.improvements_only and s.citizens.specialists == 2)
            local tiles = game.city_report(c,'tiles')
            assert(tiles.items[1].food == nil and tiles.items[1].index == 20 and tiles.items[1].worked)
            assert(game.city_report(c,'specialists',1,1).items[1] == 3)
            assert(game.city_report(c,'facilities').items[1].upkeep == 1)
            local guest = game.city_report(c,'units').items[1]
            assert(guest.target == nil and guest.owned == nil and guest.owner == 2)
            assert(#game.city_report(c,'supported').items == 0)
            assert(game.city_report(c,'routes').items[1].partner == nil)
            assert(game.city_report(c,'supplies').items[1].name == 'Copper' and game.city_report(c,'demands').items[1].name == 'Silk')
            assert(game.city_report(c,'summary',0,1,'18446744073709551615').stale)
            local n = game.notices('0',1)
            assert(n.next == '18446744073709551614' and n.oldest == n.next and n.omitted == '18446744073709551613')
            assert(game.notices(n.next).items[1].sequence == '18446744073709551615')
            assert(#game.notices('18446744073709551615').items == 0)
            assert(game.notices('0',1).items[1].text == 'First')
            """);
        var heading = new AdvisorHeading(new(1), "People", "Title", "Ruler", "Republic", 1000);
        var attitude = new CityAttitudeRow(target, new(1), "City", 4, CityAttitude.Content, 1, 2, 0, new([3]));
        AdvisorReport[] reports = [
            new CityStatusReport(heading, new([new(target, "City", 1, 2, 3, -4, "Temple", 5, 40)])),
            new CityAttitudesReport(heading, new([attitude])),
            new TopCitiesReport(heading, new([new(attitude, 100, new([1,2]))])),
            new MilitaryReport(heading, new([new(4,"Guard",1,2,3,10,1,0,new([MilitaryAbility.Alpine]),2,1)])),
            new MilitaryLossReport(heading, new([new(4,"Guard",new([new(new(1),"People",3)]))])),
            new TradeAdvisorReport(heading, new([new(target,"City",true,null,null)]), new([new(4,"Temple",1,2)]),1,2,3,4),
            new ScienceAdvisorReport(heading,null,null,100,3,5,null,new([new(1,"Alphabet",2,3,true)])),
            new WondersReport(heading,new([new(1,0,"Wonder",true,null,null,new(1),"Own")])),
            new DemographicsReport(heading,new([new(DemographicMetric.Literacy,20,2,null)]))
        ];
        foreach (var report in reports)
        {
            client.AdvisorReport = new(stamp, report);
            Run($"local p=game.advisor_report({(int)report.Kind},'rows',0,1); assert(p.total==1 and p.next==nil and p.heading.ruler=='Ruler' and #p.items==1); " +
                $"assert(game.advisor_report({(int)report.Kind},'rows',0,1,'18446744073709551615').stale)");
            if (report is TradeAdvisorReport) Run("local p=game.advisor_report(5); assert(p.items[1].tax==nil and p.items[1].science==nil and p.totals.upkeep==3); assert(game.advisor_report(5,'buildings').items[1].count==1)");
            if (report is ScienceAdvisorReport) Run("local p=game.advisor_report(6); assert(p.research.advance==nil and p.research.turns==nil and p.items[1].first_discoverer)");
            if (report is WondersReport) Run("local p=game.advisor_report(7).items[1]; assert(p.location_slot==nil and p.city_name==nil and p.destroyed)");
            if (report is DemographicsReport) Run("assert(game.advisor_report(8).items[1].leader==nil)");
        }
        var ownUnit = f.Client.OwnUnits().Records[0];
        client.Play = new(stamp, 1, -3000, true, false, true, true, true, false, true, false, 9007199254740993,
            "People", "Title", "Ruler", 100, new(3, "Monarchy"), new(3, 7, 0, 8), true,
            new(null, null, 3, 4, 5, new([new(1, "Alphabet")])), new(ownUnit.Slot, ownUnit.Token),
            new([new(ownUnit, "Guard", 0, 3, 2, 10, 8, true)]));
        Run("""
            local s=game.status()
            assert(s.completed_rounds=='9007199254740993' and s.research.advance==nil and s.rates.science==7 and s.can_act)
            assert(s.active_unit.token=='100' and game.advances_page().items[1].name=='Alphabet')
            local u=game.units_page(0,1).items[1]
            assert(u.status.name=='Guard' and u.status.hit_points==8 and u.status.veteran and u.status.moves_left==2)
            """);
        client.CityReport = null; client.AdvisorReport = null;
        Run("assert(game.city_report({slot=0,token='600'})==nil and game.advisor_report(8)==nil)");
        using var revoked = new ScriptTask(client, "game.notices()"); f.Runtime.Revoke(client.Identity.Controller);
        revoked.Tick(); Check(revoked.Status == ScriptStatus.Failed && revoked.Error.Contains("revoked", StringComparison.Ordinal));
    }
}
