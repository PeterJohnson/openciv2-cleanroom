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
    private static CommandRequest AdvisorRequest(AdvisorKind kind) => new(SinglePlayerSession.PrepareAdvisor,
        new([new("kind", new CommandValue.Integer((int)kind))]));
    private static T PrepareAdvisor<T>(PlaySessionFixture f, AdvisorKind kind) where T : AdvisorReport
    {
        Equal(CommandStatus.Completed, f.Run(AdvisorRequest(kind)).Status);
        return (T)(f.Player.ObserveAdvisor(kind)?.Report ?? throw new InvalidOperationException("Missing advisor report"));
    }
    private static void NoAdvisorCalculation(PlaySessionFixture f)
    {
        var rules = f.F.Data.Rules;
        rules.Terrain[(int)Terrain.Plains] = rules.Terrain[(int)Terrain.Plains] with { Work = null };
        f.World.Mood.City = null;
    }

    // P07 §3 City Status reads stored signed yields and custom production costs, without C03.
    private static void AdvisorCityStatus()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); ProductionRules(f); NoAdvisorCalculation(f);
        ref var city = ref f.World.Entities.Cities.Storage[0];
        city.TotalFood = 255; city.TotalShields = 254; city.Trade = -3; city.Production = 4; city.ShieldBox = 27;
        f.F.Data.Rules.Units[4] = f.F.Data.Rules.Units[4] with { CostRows = 255 };
        f.F.Data.Rules.Cosmic = f.F.Data.Rules.Cosmic with { ShieldBoxRows = 7 };
        ref var temple = ref f.World.Entities.Cities.Storage[2];
        temple.Production = -BuildingIds.Temple;
        temple.TotalShields = 5;
        temple.ShieldBox = 1383;
        f.F.Data.Unit(0).Home = new(2);
        f.F.Data.Unit(0).Flags.CostsShield = true;
        f.F.Data.Rules.Improvements[BuildingIds.Temple] = f.F.Data.Rules.Improvements[BuildingIds.Temple] with { CostRows = 200 };
        Equal(null, f.Player.ObserveAdvisor(AdvisorKind.CityStatus));
        var report = PrepareAdvisor<CityStatusReport>(f, AdvisorKind.CityStatus);
        Sequence(new ushort[] { 0, 2 }, report.Cities.Select(c => c.City.Slot.Value));
        Equal((-1, -2, -3, -7, 27), (report.Cities[0].Food, report.Cities[0].Shields, report.Cities[0].Trade,
            report.Cities[0].ShieldCost, report.Cities[0].ShieldStock));
        Equal("City Guard", report.Cities[0].ProductionName); Equal(1400, report.Cities[1].ShieldCost);
        Equal("1 turn", ProductionDisplay.Turns(report.Cities[0]));
        Equal("5 turns", ProductionDisplay.Turns(report.Cities[1])); // 17 remaining, 5 output less 1 upkeep.
        f.F.Data.Unit(0).Flags.CostsShield = false;
        Equal((CitySlot?)null, f.World.Mood.City); Equal(null, f.Other.ObserveAdvisor(AdvisorKind.CityStatus));
        var prepared = f.Player.ObserveAdvisor(AdvisorKind.CityStatus)!;
        ulong draws = f.F.Game.F.Life.Random.Draws;
        city.Name = "Later city name";
        for (int i = 0; i < 4; ++i) { Equal(prepared, f.Player.ObserveAdvisor(AdvisorKind.CityStatus)); }
        Equal("City 0", report.Cities[0].Name); Equal(draws, f.F.Game.F.Life.Random.Draws);
        Equal(prepared.Observation.Revision, f.Player.OwnCities().Observation.Revision);
        var refreshed = PrepareAdvisor<CityStatusReport>(f, AdvisorKind.CityStatus);
        Equal("Later city name", refreshed.Cities[0].Name);
        Equal("4 turns", ProductionDisplay.Turns(refreshed.Cities[1]));
        Equal("5 turns", ProductionDisplay.Turns(report.Cities[1]));
        Equal(true, f.Player.ObserveAdvisor(AdvisorKind.CityStatus)!.Observation.Revision > prepared.Observation.Revision); f.Done();
    }

    // P07 preparation repair: consume one request and calculate every owned city, independent of pages.
    private static void AdvisorAttitudePreparation()
    {
        foreach (var government in new[] { Government.Monarchy, Government.Republic, Government.Democracy })
        {
            using var f = new PlaySessionFixture([]); BeginOrders(f);
            f.World.Civilizations[1].Government = government; f.World.Globals.TransientFlags.AttitudeDirty = true;
            foreach (int city in new[] { 0, 1, 2 }) { f.World.Entities.Cities.Storage[city].Tax = -123; }
            f.World.Mood.City = null;
            var first = PrepareAdvisor<CityAttitudesReport>(f, AdvisorKind.Attitudes);
            Sequence(new ushort[] { 0, 2 }, first.Cities.Select(c => c.City.Slot.Value));
            Equal(false, f.World.Globals.TransientFlags.AttitudeDirty);
            Equal((short)-123, f.World.Entities.Cities.Storage[1].Tax);
            if (government == Government.Monarchy)
            { Equal((CitySlot?)null, f.World.Mood.City); Equal((short)-123, f.World.Entities.Cities.Storage[0].Tax); }
            else
            {
                Equal((CitySlot?)new CitySlot(2), f.World.Mood.City);
                Equal(false, f.World.Entities.Cities.Storage[0].Tax == -123); Equal(false, f.World.Entities.Cities.Storage[2].Tax == -123);
            }
            NoAdvisorCalculation(f); // Without a new request, no report refresh may invoke C03.
            var city0 = f.World.Entities.Cities.Storage[0];
            f.World.Entities.Cities.Storage[0].Size = 5;
            f.World.Entities.Cities.Storage[0].Happy = 3; f.World.Entities.Cities.Storage[0].Unhappy = 0;
            f.World.Entities.Cities.Storage[0].SpecialistCount = 1; f.World.Entities.Cities.Storage[0].Specialists[0] = SpecialistKind.Scientist;
            f.World.Entities.Cities.Storage[2].Happy = 0; f.World.Entities.Cities.Storage[2].Unhappy = 2;
            f.World.Entities.Cities.Storage[2].SpecialistCount = 0;
            var next = PrepareAdvisor<CityAttitudesReport>(f, AdvisorKind.Attitudes);
            Equal(CityAttitude.Content, next.Cities[0].Attitude); Equal(1, next.Cities[0].Ordinary);
            Sequence(new[] { (int)SpecialistKind.Scientist }, next.Cities[0].Specialists);
            Equal(CityAttitude.Unhappy, next.Cities[1].Attitude); Equal(0, f.World.Calculation.SpecialistCount);
            Equal((CitySlot?)null, f.World.Mood.City); Equal(city0.Size, first.Cities[0].Size); f.Done();
        }
    }

    // P07 §4 global ranking includes unknown/dead owners, favors earlier tied slots and stops at five.
    private static void AdvisorTopCities()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); NoAdvisorCalculation(f);
        for (int i = 3; i < 8; ++i) { f.F.Data.AddCity(i, 2, new(6 + 2 * i, 14), 10); }
        for (int i = 0; i < 8; ++i)
        {
            ref var city = ref f.World.Entities.Cities.Storage[i]; city.Size = 10; city.Happy = city.Unhappy = 0;
            city.KnownTo = default; city.SpecialistCount = 0;
        }
        f.World.Entities.Cities.Storage[6].Size = -1;
        f.World.Entities.Cities.Storage[7].Happy = 255; // Signed -1 yields 9, below every size-ten tie.
        f.World.Entities.Cities.Storage[3].SpecialistCount = 17;
        f.World.Globals.WonderCity[2] = 1; f.World.Globals.WonderCity[5] = 1;
        var names = f.Runtime.Process.Rules;
        names.Definitions.Improvements[41] = names.Definitions.Improvements[41] with { Identity = new("wonder.test", "Custom monument") };
        names.Definitions.Improvements[44] = names.Definitions.Improvements[44] with { Identity = new("wonder.other", "Other monument") };
        var tribe = f.World.Civilizations[2].Tribe;
        names.Leaders[tribe].Plural = new("unused", Custom: true); f.World.Names[2].Tribe = "Custom nation";
        names.Labels.Entries.Clear(); names.Labels.Entries.AddRange(Enumerable.Repeat<string?>(null, 432));
        names.Labels.Entries[421] = "Authored month";
        f.World.Globals.Status.Scenario = true; f.World.Scenario.YearIncrement = -1; f.World.Globals.Year = 1201;
        f.World.Globals.CivsAlive = CivilizationSet.Only(1);
        var report = PrepareAdvisor<TopCitiesReport>(f, AdvisorKind.TopCities);
        Sequence(new ushort[] { 1, 0, 2, 3, 4 }, report.Cities.Select(c => c.City.City.Slot.Value));
        Equal(30, report.Cities[0].Score); Sequence(new[] { 2, 5 }, report.Cities[0].Wonders);
        Equal("Custom nation", report.Cities[0].Names!.Civilization); Sequence(new[] { "Custom monument", "Other monument" }, report.Cities[0].Names!.Wonders);
        Equal("Authored month 100", report.Heading.DateText);
        f.World.Names[2].Tribe = "Later nation"; names.Labels.Entries[421] = "Later month";
        Equal("Custom nation", report.Cities[0].Names!.Civilization); Equal("Authored month 100", report.Heading.DateText);
        Equal(17, report.Cities[3].City.Specialists.Count); Equal((int)SpecialistKind.Entertainer, report.Cities[3].City.Specialists[16]);
        Equal((CitySlot?)null, f.World.Mood.City); f.Done();
    }

    // P07 §7 includes upkeep for disorder cities, excludes their stored income and floors only the estimate.
    private static void AdvisorTrade()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); NoAdvisorCalculation(f);
        f.World.Globals.Difficulty = Difficulty.Prince;
        f.World.Entities.Cities.Storage[0].Tax = 13; f.World.Entities.Cities.Storage[0].Science = -2;
        f.World.Entities.Cities.Storage[0].Flags.Disorder = false;
        f.World.Entities.Cities.Storage[2].Tax = 500; f.World.Entities.Cities.Storage[2].Science = 700;
        f.World.Entities.Cities.Storage[2].Flags.Disorder = true;
        f.F.Data.Rules.Improvements[BuildingIds.Temple] = new() { Identity = new("temple", "Custom Shrine"), Upkeep = 3 };
        foreach (int i in new[] { 0, 2 }) { BuildingQueries.SetBuilding(f.World, new((ushort)i), BuildingIds.Temple, true); }
        f.World.Civilizations[1].NumAdvances = f.World.Civilizations[1].ResearchCostAdvances = 0;
        f.F.Data.Rules.Cosmic = f.F.Data.Rules.Cosmic with { TechnologyCostParadigm = 10 };
        var report = PrepareAdvisor<TradeAdvisorReport>(f, AdvisorKind.Trade);
        Equal(13, report.Tax); Equal(-2, report.Science); Equal(6, report.Upkeep); Equal(10, report.ResearchTurns);
        Equal((int?)null, report.Cities[1].Science); Equal((int?)null, report.Cities[1].Tax);
        Equal(new TradeBuildingRow(BuildingIds.Temple, "Custom Shrine", 2, 6), report.Buildings.Single());
        Equal((short)-2, f.World.Entities.Cities.Storage[0].Science); Equal((CitySlot?)null, f.World.Mood.City);
        f.World.Civilizations[1].Government = Government.Fundamentalism;
        report = PrepareAdvisor<TradeAdvisorReport>(f, AdvisorKind.Trade); Equal(0, report.Upkeep); Equal(0, report.Buildings.Count);
        f.World.Entities.Cities.Storage[0].Science = 3;
        report = PrepareAdvisor<TradeAdvisorReport>(f, AdvisorKind.Trade); Equal(4, report.ResearchTurns); f.Done();
    }

    // P07 §8 differs from Trade: disorder science counts, zero omits estimate, negatives stay signed.
    private static void AdvisorScience()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); NoAdvisorCalculation(f);
        f.World.Globals.Difficulty = Difficulty.Prince;
        f.World.Civilizations[1].NumAdvances = f.World.Civilizations[1].ResearchCostAdvances = 0;
        f.World.Civilizations[1].Researching = 2; f.World.Civilizations[1].ResearchProgress = 9;
        f.World.Civilizations[1].Advances = default(AdvanceSet).With(1).With(3);
        f.F.Data.Rules.Cosmic = f.F.Data.Rules.Cosmic with { TechnologyCostParadigm = 10 };
        f.F.Data.Rules.Advances[1] = new() { Identity = new("alpha", "Custom Letters"), Category = AdvanceCategory.Academic, Epoch = AdvanceEpoch.Modern };
        f.World.Globals.FirstDiscoverer[1] = 1; f.World.Globals.FirstDiscoverer[3] = 2;
        f.World.Entities.Cities.Storage[0].Science = 1; f.World.Entities.Cities.Storage[2].Science = 2;
        f.World.Entities.Cities.Storage[2].Flags.Disorder = true;
        var report = PrepareAdvisor<ScienceAdvisorReport>(f, AdvisorKind.Science);
        Equal(10, report.Cost); Equal(9, report.Progress); Equal(3, report.Science); Equal((int?)4, report.ResearchTurns);
        Sequence(new[] { 1, 3 }, report.Advances.Select(a => a.Advance));
        Equal(new ScienceAdvanceRow(1, "Custom Letters", (int)AdvanceCategory.Academic, (int)AdvanceEpoch.Modern, true), report.Advances[0]);
        Equal(false, report.Advances[1].FirstDiscoverer); Equal((CitySlot?)null, f.World.Mood.City);
        f.World.Entities.Cities.Storage[2].Science = -1;
        Equal((int?)null, PrepareAdvisor<ScienceAdvisorReport>(f, AdvisorKind.Science).ResearchTurns);
        f.World.Entities.Cities.Storage[0].Science = -1;
        Equal((int?)-3, PrepareAdvisor<ScienceAdvisorReport>(f, AdvisorKind.Science).ResearchTurns);
        f.World.Civilizations[1].Researching = -1;
        Equal((int?)null, PrepareAdvisor<ScienceAdvisorReport>(f, AdvisorKind.Science).Research); f.Done();
    }

    // P07 §6 stored census, signed custom rules and loss intelligence without alive/contact gates.
    private static void AdvisorMilitary()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); NoAdvisorCalculation(f);
        f.World.Civilizations[1].UnitsInProduction[5] = 3;
        f.F.Data.Rules.Cosmic = f.F.Data.Rules.Cosmic with { RoadMovementMultiplier = 3 };
        f.F.Data.Rules.Units[5] = new()
        {
            Identity = new("custom", "Sky Guard"),
            Attack = 255,
            Defense = 254,
            Movement = 253,
            HitPoints = 30,
            Firepower = 252,
            Capacity = 251,
            Domain = RuleDomain.Air,
            Abilities = new() { AttackAir = true, AntiHorseDefense = true, Submarine = true, DetectSubmarines = true }
        };
        var report = PrepareAdvisor<MilitaryReport>(f, AdvisorKind.Military);
        Sequence(new[] { 4, 5 }, report.Units.Select(u => u.Type)); var unit = report.Units[1];
        Equal((-1, -2, -1, 3, -4, -5, 0, 3), (unit.Attack, unit.Defense, unit.Movement, unit.HitPoints, unit.Firepower, unit.Capacity, unit.Owned, unit.InProduction));
        Sequence(new[] { MilitaryAbility.AirToAir, MilitaryAbility.CarryMissiles, MilitaryAbility.AntiHorseDefense, MilitaryAbility.SubmarineCharacteristics }, unit.Abilities);
        f.World.Civilizations[2].UnitsLost[5] = 7; f.World.Civilizations[3].UnitsLost[6] = 8;
        f.World.Globals.CivsAlive = CivilizationSet.Only(1);
        f.World.Civilizations[2].Treaties[1].Embassy = true; // Reverse direction grants no information.
        Equal(0, PrepareAdvisor<MilitaryLossReport>(f, AdvisorKind.MilitaryLosses).Units.Count);
        f.World.Civilizations[1].Treaties[2].Embassy = true;
        var losses = PrepareAdvisor<MilitaryLossReport>(f, AdvisorKind.MilitaryLosses);
        Equal(1, losses.Units.Count); Equal(5, losses.Units[0].Type);
        Sequence(new[] { 0, 7 }, losses.Units[0].Losses.Select(l => l.Count));
        f.World.Globals.WonderCity[WonderIds.MarcoPolo] = 0;
        f.F.Data.Rules.WonderObsolescence[WonderIds.MarcoPolo] = (AdvanceReference)10;
        losses = PrepareAdvisor<MilitaryLossReport>(f, AdvisorKind.MilitaryLosses); Sequence(new[] { 5, 6 }, losses.Units.Select(u => u.Type));
        f.World.Civilizations[7].Advances = default(AdvanceSet).With(10); // Even a dead civilization expires the wonder.
        Equal(1, PrepareAdvisor<MilitaryLossReport>(f, AdvisorKind.MilitaryLosses).Units.Count);
        Equal((CitySlot?)null, f.World.Mood.City); f.Done();
    }

    // P07 §11 includes destroyed wonders and backed locations regardless of city life or knowledge.
    private static void AdvisorWonders()
    {
        using var f = new PlaySessionFixture([]); BeginOrders(f); NoAdvisorCalculation(f);
        f.World.Globals.WonderCity[0] = -2; f.World.Globals.WonderCity[7] = 1; f.World.Globals.WonderCity[27] = -3;
        f.F.Data.Rules.Improvements[46] = new() { Identity = new("wonder", "Custom Wonder") };
        f.World.Entities.Cities.Storage[1].Token = default; f.World.Entities.Cities.Storage[1].KnownTo = default;
        f.World.Names[2].Adjective = "Foreign";
        CustomCivilizationNames(f.World, f.Runtime.Process.Rules, 2);
        f.World.Names[0].Adjective = "Must not label destroyed wonders";
        var report = PrepareAdvisor<WondersReport>(f, AdvisorKind.Wonders);
        Sequence(new[] { 0, 7, 27 }, report.Wonders.Select(w => w.Wonder));
        Equal(true, report.Wonders[0].Destroyed); Equal(new CivilizationSlot(0), report.Wonders[0].Owner);
        Equal((CitySlot?)null, report.Wonders[0].Location); Equal("", report.Wonders[0].OwnerAdjective);
        Equal("Custom Wonder", report.Wonders[1].Name); Equal("City 1", report.Wonders[1].CityName);
        Equal("Foreign", report.Wonders[1].OwnerAdjective); Equal(1, report.Wonders[1].Era);
        Equal(true, report.Wonders[2].Destroyed); Equal(3, report.Wonders[2].Era);
        Equal((CitySlot?)null, f.World.Mood.City); f.Done();
    }

    private static void AdvisorAdmissionFailureAndLifetime()
    {
        using var f = new PlaySessionFixture([]);
        Equal("player_input_required", f.Run(AdvisorRequest(AdvisorKind.Attitudes)).Code); BeginOrders(f);
        Equal("local_player_required", f.Other.Submit(AdvisorRequest(AdvisorKind.Attitudes)).Code);
        Equal("advisor_not_available", f.Run(AdvisorRequest((AdvisorKind)99)).Code);
        var old = PrepareAdvisor<CityStatusReport>(f, AdvisorKind.CityStatus);
        f.World.Globals.TransientFlags.AttitudeDirty = true; f.World.Civilizations[1].Government = Government.Republic;
        var queued = f.Player.Submit(AdvisorRequest(AdvisorKind.Attitudes));
        Equal(true, f.Player.Cancel(queued.Correlation.Command).Accepted);
        Equal(CommandStatus.Cancelled, f.Drive(queued.Correlation.Command).Status);
        Equal(true, f.World.Globals.TransientFlags.AttitudeDirty);
        NoAdvisorCalculation(f);
        var step = f.Run(AdvisorRequest(AdvisorKind.Attitudes)); Equal(CommandStatus.Failed, step.Status); Equal("operation_exception", step.Code);
        Equal(false, f.World.Globals.TransientFlags.AttitudeDirty); Equal((CitySlot?)new CitySlot(0), f.World.Mood.City);
        Equal(null, f.Player.ObserveAdvisor(AdvisorKind.Attitudes)); Equal(null, f.Player.ObserveAdvisor(AdvisorKind.CityStatus));
        Equal("City 0", old.Cities[0].Name);
        queued = f.Player.Submit(AdvisorRequest(AdvisorKind.CityStatus)); f.World.PlayerPhaseActive = false;
        Equal("player_phase_required", f.Drive(queued.Correlation.Command).Code); f.World.PlayerPhaseActive = true;
        PrepareAdvisor<CityStatusReport>(f, AdvisorKind.CityStatus);
        f.Done(); f.Session.Dispose(); f.Runtime.EndClientSession();
        Throws<AccessException>(() => f.Player.ObserveAdvisor(AdvisorKind.CityStatus));
    }
}
