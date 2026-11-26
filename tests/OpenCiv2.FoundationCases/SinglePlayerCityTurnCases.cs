using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class CityPassPresentation : ICityFoodEffects, ICityUnitProductionEffects, ICityProductionEffects,
        ISpaceshipConstructionEffects, ICityRetirementEffects, ICityMoodEffects, ICityPollutionEffects
    {
        public List<string> Events { get; } = [];
        public List<CityTarget> Completed { get; } = [];
        public List<ImprovementLostNotice> Lost { get; } = [];
        public ResearchFlowFixture Research { get; } = new();
        public bool FailCompletion;
        public bool WindowShown => false;
        public SinglePlayerCityTurnEffects Effects => new(this, this, this, this, this, this, this, Lost.Add,
            Research, Research, city => Events.Add("overflow:" + city.Value), (city, zoom) =>
            { Completed.Add(city); if (FailCompletion) throw new IOException("Window unavailable"); });
        public void Famine(CitySlot city, FamineCause cause, string? detail) => Events.Add("famine:" + city.Value);
        public void GrowthHalted(CitySlot city, int facility) => Events.Add("growth:" + city.Value);
        public void FoodShortage(CitySlot city) => Events.Add("food:" + city.Value);
        public void RedrawCity(CitySlot city) { }
        public void Upgraded(CitySlot city, UnitType oldType, UnitType newType) => Events.Add("upgrade:" + city.Value);
        public void Built(UnitCompletionNotice notice) => Events.Add("unit:" + notice.City.Slot.Value);
        public void Redraw(MapPoint point) { }
        public void AlmostWonder(AlmostWonderNotice notice) => Events.Add("almost");
        public void DrawProduction(CitySlot city) { }
        public void DrawImprovements(CitySlot city) { }
        public void InvalidBuild(CitySlot city, int improvement, string name) => Events.Add("invalid");
        public void BadSpace(CitySlot city, int improvement, string name) => Events.Add("bad-space");
        public void Manhattan(CitySlot city, int recipient) => Events.Add("manhattan");
        public void CompletionSound(CitySlot city, int improvement) { }
        public void Built(ImprovementCompletionNotice notice) => Events.Add("building:" + notice.City.Slot.Value);
        public void WonderMovie(int wonder) { }
        public void CapitalMoved(CitySlot city, int owner, string name, string adjective) => Events.Add("capital");
        public void RedrawMaps() { }
        public void Astronauts() => Events.Add("astronauts");
        public int ChoosePart(SpaceshipPartChoice choice) => throw new InvalidOperationException("Use retained part selection");
        public void NoFurther(int civilization, int part) => Events.Add("full-part");
        public void Launched(SpaceshipLaunchNotice notice) => Events.Add("launched");
        public void ShowShip(int civilization) => Events.Add("ship");
        public void SupportShortage(CitySlot city, UnitTarget selected, UnitType type) => Events.Add("support:" + city.Value);
        public void UnitRemoved(CitySlot city, UnitTarget selected, bool shortage) => Events.Add("removed:" + city.Value);
        public void MoodNotice(CityMoodNotice notice) => Events.Add("mood:" + notice.Kind);
        public void CenterPrimary(MapPoint point) { }
        public void EnsureVisible(MapPoint point, int owner) { }
        public void AnimateNuclear(MapPoint point) { }
        public void Notice(CityPollutionNotice notice) => Events.Add("pollution:" + notice.City.Value);
    }

    private sealed class CityPassFixture
    {
        public GameplayFixture Game { get; }
        public GameState World => Game.World;
        public RevelationFixture Data => Game.Data;
        public CityPassPresentation View { get; } = new();
        public SinglePlayerCityTurns Turns { get; }
        public OperationContext Context { get; }
        public List<int> Produced { get; } = [];
        private readonly string call;
        public CityPassFixture(bool human = true, int[]? maintenance = null, RevelationFixture? data = null, List<Choice>? additional = null, string call = "pass",
            SinglePlayerGameplayEffects? presentation = null)
        {
            this.call = call;
            var choices = (maintenance ?? (human ? new[] { 2, 0 } : [])).Select(city => Choice.Create(
                new("W05.city-risk", $"{call}/city/{city}/maintenance"), new SamplingLaw.PrimaryModulo(256), ChoiceCode.Primary(255))).ToList();
            if (additional is not null) { choices.InsertRange(0, additional); }
            Game = new(choices, data: data, presentation: presentation);
            var w = World; var rules = Data.Rules;
            w.Entities.InvalidateForNewSession();
            foreach (ref var tile in w.Map.Tiles)
            { tile.Features = default; tile.Terrain = Terrain.Plains; tile.Owner = 0; tile.RevealedTo = CivilizationSet.Only(1); }
            foreach (ref var civ in w.Civilizations.AsSpan()) { civ = default; }
            w.Globals.CivsAlive = CivilizationSet.Only(1).With(2);
            w.Globals.HumanPlayers = CivilizationSet.Only(human ? 1 : 2); w.Multiplayer.LocalHuman = human ? (short)1 : (short)2;
            w.Multiplayer.Saved.AutoplayActive = false; w.Globals.Difficulty = Difficulty.Chieftain;
            w.Globals.Status.Scenario = false; w.Events.Loaded = false;
            w.Globals.Turn = 10; w.Mood.City = null;
            w.Calculation.Processing = w.Calculation.Reallocating = false;
            for (int wonder = 0; wonder < RuleLimits.Wonders; ++wonder) { w.Globals.WonderCity[wonder] = -1; }
            for (int owner = 1; owner <= 2; ++owner)
            {
                w.Civilizations[owner].Government = Government.Monarchy;
                w.Civilizations[owner].Gold = 1000; w.Civilizations[owner].TaxRate = 10;
                w.Civilizations[owner].Tribe = 0; w.Civilizations[owner].Researching = 1;
                w.Civilizations[owner].ResearchCostAdvances = 10;
            }
            rules.Cosmic = rules.Cosmic with
            {
                FoodPerCitizen = 2,
                FoodBoxRows = 10,
                ShieldBoxRows = 10,
                AqueductSize = 8,
                SewerSize = 12,
                TechnologyCostParadigm = 100,
                UnhappinessCitySize = 20,
                UnhappinessEmpireSize = 20,
                MonarchyFreeSupport = 0
            };
            for (int terrain = 0; terrain < 11; ++terrain)
            {
                rules.Terrain[terrain] = new()
                {
                    Food = 2,
                    Shields = 2,
                    Trade = 2,
                    MovementCost = 1,
                    Work = new(new(TerrainResult.ImproveInPlace, 1), new(TerrainResult.ImproveInPlace, 1))
                };
            }
            for (int advance = 0; advance < RuleLimits.Advances; ++advance)
            { rules.Advances[advance] = new() { Enabled = false, Prerequisites = new([AdvanceReference.Never, AdvanceReference.Never]) }; }
            rules.Advances[1] = new()
            {
                Identity = new("field-studies", "Field Studies"),
                Enabled = true,
                Prerequisites = new([AdvanceReference.None, AdvanceReference.None])
            };
            rules.Units[4] = new()
            {
                Role = RuleRole.Defend,
                Domain = RuleDomain.Land,
                HitPoints = 10,
                Defense = 1,
                Movement = 3,
                CostRows = 10,
                Prerequisite = AdvanceReference.None
            };
            rules.Improvements[BuildingIds.Temple] = new() { CostRows = 2, Upkeep = 1, Prerequisite = AdvanceReference.None };
            Data.AddCity(0, 1, new(8, 8), 2); Data.AddCity(1, 2, new(18, 8), 2); Data.AddCity(2, 1, new(28, 8), 2);
            w.Civilizations[1].CityCount = 2; w.Civilizations[2].CityCount = 1;
            for (int city = 0; city < 3; ++city)
            {
                ref var record = ref w.Entities.Cities.Storage[city]; record.Name = "City " + city;
                record.Production = -BuildingIds.Capitalization; record.FoodBox = 5;
                record.Flags.Airlifted = record.Flags.ImprovementSold = record.Flags.Investigated = record.Flags.SettlerNearby = true;
                record.TurnsCaptured = 11; record.Founder = new(2);
            }
            Turns = new(w, Data.Process, Game.F.Life.Random, Game.Services, GameplayContent.Builtin.Values, "Food", View.Effects);
            Context = new(w, Data.Process, Game.F.Life.Random, new PresentationRandom(3, "city-pass"),
                new(default, new(1)), default, (_, _) => { }, () => { }, (_, item) => Produced.Add(item));
        }
        public IContinuation Begin() => Turns.Begin(1, c => new((ulong)c), _ => throw new InvalidOperationException("Unexpected intelligence"), call);
        public OperationStep Finish(IContinuation operation)
        {
            for (int steps = 0; steps < 20; ++steps)
            {
                var result = operation.Resume(Context, new());
                if (result.Status.Terminal()) { return result; }
                Equal(CommandStatus.Pending, result.Status); Equal(true, result.ReadyToContinue);
            }
            throw new InvalidOperationException("City pass did not finish");
        }
    }

    private static void SinglePlayerCityPassActualEconomy()
    {
        var f = new CityPassFixture(); var w = f.World;
        w.Entities.Cities.Storage[2].Production = -BuildingIds.Temple; w.Entities.Cities.Storage[2].ShieldBox = 20;
        w.Entities.Cities.Storage[0].Production = 4; w.Entities.Cities.Storage[0].ShieldBox = 100;
        w.Civilizations[1].Treaties[2].Alliance = true;
        w.Civilizations[1].BestShieldSurplus = -123;
        using var operation = f.Begin();
        Equal(CommandStatus.Pending, operation.Resume(f.Context, new()).Status);
        Equal(true, BuildingQueries.HasBuilding(w, new(2), BuildingIds.Temple));
        Equal(2, f.View.Completed.Single().Slot.Value); Equal(0, w.Entities.Units.End);
        Equal(CommandStatus.Completed, f.Finish(operation).Status);
        Sequence(new[] { 2, 0 }, f.View.Completed.Select(c => (int)c.Slot.Value));
        Sequence(new[] { -BuildingIds.Temple, 4 }, f.Produced);
        Equal(1, w.Entities.Units.End); Equal(new CitySlot(0), w.Entities.Units.Storage[0].Home!.Value);
        Equal(1, w.Calculation.ShieldSupport); Equal(false, w.Calculation.Processing || w.Calculation.Reallocating);
        Equal((CitySlot?)null, w.Mood.City); Equal(true, w.Civilizations[1].BestShieldSurplus > 0);
        foreach (int city in new[] { 0, 2 })
        {
            var value = w.Entities.Cities.Storage[city]; Equal(new CivilizationSlot(1), value.Founder);
            Equal(false, value.Flags.Airlifted || value.Flags.Investigated || value.Flags.SettlerNearby);
            Equal((byte)value.Size, value.RememberedSize[2]); Equal(true, value.FoodBox > 5);
        }
        Equal(true, w.Entities.Cities.Storage[1].Flags.Airlifted); Equal((short)5, w.Entities.Cities.Storage[1].FoodBox);
        var gold = w.Civilizations[1].Gold; Equal(CommandStatus.Completed, operation.Resume(f.Context, new()).Status);
        Equal(gold, w.Civilizations[1].Gold); f.Game.F.Consumed();
    }

    private static void SinglePlayerCityPassAiAndPresentationFailure()
    {
        foreach (bool human in new[] { false, true })
        {
            var f = new CityPassFixture(human); f.View.FailCompletion = true;
            using var operation = f.Begin(); var result = f.Finish(operation);
            Equal(CommandStatus.Failed, result.Status); Equal("city_turn_presentation_failed", result.Code);
            Sequence(new[] { 2, 0 }, f.View.Completed.Select(c => (int)c.Slot.Value));
            Equal((CitySlot?)null, f.World.Mood.City); Equal(false, f.World.Calculation.Processing);
            Equal(true, f.World.Civilizations[1].Gold > 1000); f.Game.F.Consumed();
        }
    }

    private static void SinglePlayerCityPassFamineAndDisposal()
    {
        var f = new CityPassFixture(maintenance: [0]); var w = f.World;
        w.Entities.Cities.Storage[2].FoodBox = -1; w.Entities.Cities.Storage[2].Size = 1;
        w.Calculation.Processing = true; w.Mood.City = new(1);
        using var operation = f.Begin();
        Equal(CommandStatus.Pending, operation.Resume(f.Context, new()).Status);
        Equal(false, w.Entities.Cities.Storage[2].Token.Occupied); Equal(0, f.View.Completed.Count);
        Equal(true, w.Calculation.Processing); Equal(new CitySlot(1), w.Mood.City!.Value);
        Equal(CommandStatus.Completed, f.Finish(operation).Status); Equal(0, f.View.Completed.Single().Slot.Value);
        f.Game.F.Consumed();
        f = new(maintenance: [2]); using var stopped = f.Begin();
        Equal(CommandStatus.Pending, stopped.Resume(f.Context, new()).Status);
        int food = f.World.Entities.Cities.Storage[0].FoodBox; stopped.Dispose();
        Throws<ObjectDisposedException>(() => stopped.Resume(f.Context, new()));
        Equal(food, f.World.Entities.Cities.Storage[0].FoodBox); f.Game.F.Consumed();
    }

    private static void SinglePlayerCityPassPrivateResearch()
    {
        using var runtime = new SessionRuntime(new(), new(811));
        var f = new CityPassFixture(data: new(runtime.Process, runtime.World), additional:
            [Choice.Create(new("V03.recommend.human", "pass/city/2/research/choose", 1), new SamplingLaw.PrimaryModulo(3), ChoiceCode.Primary(0))]);
        var w = f.World;
        w.Globals.HumanPlayers = CivilizationSet.Only(2); w.Multiplayer.LocalHuman = 2;
        w.Civilizations[2].ScienceRate = 10; w.Civilizations[2].TaxRate = 0; w.Civilizations[2].Researching = -1;
        w.Civilizations[1].CityCount = 1; w.Civilizations[2].CityCount = 2;
        w.Entities.Cities.Storage[1].Owner = new(1);
        foreach (int slot in new[] { 0, 2 })
        {
            w.Entities.Cities.Storage[slot].Owner = new(2);
            w.Map.TileAt(w.Entities.Cities.Storage[slot].Position).Owner = 2;
            BuildingQueries.SetBuilding(w, new((ushort)slot), BuildingIds.Palace, true);
        }
        foreach (ref var tile in w.Map.Tiles) { tile.RevealedTo = CivilizationSet.Only(2); }
        runtime.RegisterCommand(new(new(1, "test.city-pass", "Shared city pass", AccessClass.Player, new([]), new([])),
            (_, _, _) => new(), _ => f.Turns.Begin(2, c => new((ulong)c), _ => throw new InvalidOperationException("Unexpected report"), "pass")));
        runtime.BeginClientSession(new()); var initiator = SessionClient(runtime); var owner = SessionClient(runtime, 2);
        var command = initiator.Submit(new("test.city-pass", new([]))).Correlation.Command;
        Equal(true, runtime.AdvanceOne());
        var initial = RequiredResult(initiator, command);
        if (initial.Status != CommandStatus.AwaitingInteraction)
        { throw new InvalidOperationException($"Research pass: {initial.Status}/{initial.Code}, science={w.Civilizations[2].ResearchProgress}"); }
        var choice = RequiredInteraction(owner, command);
        Equal(null, RequiredResult(initiator, command).Interaction); Equal((short)-1, w.Civilizations[2].Researching);
        int food = w.Entities.Cities.Storage[2].FoodBox, science = w.Civilizations[2].ResearchProgress;
        Equal(true, science > 0); Equal(false, runtime.AdvanceOne()); Equal(choice, RequiredInteraction(owner, command));
        Equal(food, w.Entities.Cities.Storage[2].FoodBox); Equal(science, (int)w.Civilizations[2].ResearchProgress);
        Equal(false, initiator.Reply(choice, 1).Accepted); Equal(false, owner.Cancel(command).Accepted);
        Equal(true, owner.Reply(choice, 1).Accepted);
        for (int steps = 0; steps < 10 && runtime.AdvanceOne(); ++steps) { }
        Equal(CommandStatus.Completed, RequiredResult(initiator, command).Status);
        Equal((short)1, w.Civilizations[2].Researching);
        Sequence(new[] { 2, 0 }, f.View.Completed.Select(c => (int)c.Slot.Value)); f.Game.F.Consumed();
    }

    private static void SinglePlayerCityPassCreationContact()
    {
        foreach (bool dispose in new[] { false, true })
        {
            var f = new CityPassFixture(maintenance: dispose ? [] : [2, 0]); var w = f.World;
            f.Data.AddUnit(0, 2, 4, new(30, 8));
            w.Entities.Cities.Storage[2].Production = 4; w.Entities.Cities.Storage[2].ShieldBox = 100;
            BuildingQueries.SetBuilding(w, new(2), BuildingIds.Barracks, true);
            w.Events.Loaded = true;
            var entry = NegotiationEvent(w, 1, 2, deny: true);
            entry.Values.Actions = new() { Text = true, JustOnce = true };
            entry.SetString(Event.TextBegin, new("Contact during city production"));
            using var operation = f.Begin(); var pending = operation.Resume(f.Context, new());
            Equal(CommandStatus.AwaitingInteraction, pending.Status);
            Equal(true, pending.Interaction!.Prompt.Contains("Contact during city production", StringComparison.Ordinal));
            Equal(2, w.Entities.Units.End); var token = w.Entities.Units.Storage[1].Token;
            int stock = w.Entities.Cities.Storage[2].ShieldBox;
            Equal(true, stock < 100); Equal(false, w.Entities.Units.Storage[1].Flags.Veteran);
            Equal(0, f.Produced.Count); Equal(0, f.View.Completed.Count);
            Equal(pending.Interaction, operation.Resume(f.Context, new()).Interaction);
            Equal(stock, (int)w.Entities.Cities.Storage[2].ShieldBox); Equal(2, w.Entities.Units.End);
            if (dispose)
            {
                operation.Dispose(); Throws<ObjectDisposedException>(() => operation.Resume(f.Context, new(OperationInputKind.Choice, 0)));
                Equal(false, entry.Values.Actions.Consumed); Equal(false, w.Entities.Units.Storage[1].Flags.Veteran);
                Equal(0, f.View.Completed.Count);
            }
            else
            {
                Equal(CommandStatus.Pending, operation.Resume(f.Context, new(OperationInputKind.Choice, 0)).Status);
                Equal(CommandStatus.Completed, f.Finish(operation).Status);
                Equal(true, entry.Values.Actions.Consumed); Equal(true, w.Entities.Units.Storage[1].Flags.Veteran);
                Equal(4, f.Produced.Single()); Equal(2, f.View.Completed.Count);
                Equal(false, w.Civilizations[1].Treaties[2].Contact);
            }
            Equal(token, w.Entities.Units.Storage[1].Token); f.Game.F.Consumed();
        }
    }
}
