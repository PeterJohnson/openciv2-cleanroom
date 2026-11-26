using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats.Classic;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static NameCatalog ConfigureGeneratedPlay(EntryFixture entry, bool flat)
    {
        var rules = entry.Input.Definitions;
        var terrain = GenerationRules().Terrain.Select(t => t with
        { Food = 2, Shields = 2, Trade = 1, MovementCost = 1 }).ToArray();
        var units = Enumerable.Range(0, RuleLimits.UnitTypes).Select(i => new UnitRule
        { Identity = new("unit" + i, "Unit " + i), HitPoints = 10, Firepower = 1 }).ToArray();
        units[0] = units[0] with
        {
            Role = RuleRole.Settle,
            Movement = 3,
            Defense = 1,
            CostRows = 4,
            Prerequisite = AdvanceReference.None
        };
        units[2] = units[2] with
        {
            Role = RuleRole.Defend,
            Movement = 3,
            Attack = 1,
            Defense = 1,
            CostRows = 1,
            Prerequisite = AdvanceReference.None
        };
        units[33] = units[33] with { Domain = RuleDomain.Sea };
        // W06 hut rewards inspect Armor's discovery prerequisite directly.
        units[UnitTypeIds.Armor] = units[UnitTypeIds.Armor] with { Prerequisite = (AdvanceReference)AdvanceIds.MobileWarfare };
        entry.Input = entry.Input with
        {
            MovementPoints = new(units.Select(u => (int)u.Movement / 3)),
            Definitions = rules with
            {
                Cosmic = new()
                {
                    RoadMovementMultiplier = 3,
                    FoodPerCitizen = 2,
                    FoodBoxRows = 10,
                    ShieldBoxRows = 10,
                    AqueductSize = 8,
                    SewerSize = 12,
                    TechnologyCostParadigm = 10,
                    UnhappinessCitySize = 6,
                    UnhappinessEmpireSize = 10,
                    TriremeLossDenominator = 2
                },
                Terrain = new(terrain),
                Units = new(units),
                Tribes = new(rules.Tribes.Select((t, i) => t with { PreferredColor = (byte)(i % 7 + 1) })),
                Advances = new(Enumerable.Range(0, RuleLimits.Advances).Select(i => new AdvanceRule
                {
                    Identity = new("advance" + i, "Advance " + i),
                    Enabled = true,
                    AiValue = 10,
                    Prerequisites = new([AdvanceReference.None, AdvanceReference.None])
                })),
                Improvements = new(rules.Improvements.Select(i => i with { Prerequisite = AdvanceReference.Never }))
            }
        };
        entry.Players.CustomRules(new(FlatWorld: flat, NoRestart: true));
        entry.Players.Barbarians = _ => new SetupNumericChoice.Selected(0);
        var names = NamingCatalog(["First", "Second"], Enumerable.Range(0, 100).Select(i => "Town " + i).ToArray());
        entry.Services = entry.Services with
        {
            GenerateWorld = null,
            Generation = new(91),
            Initialize = null,
            Accelerate = null,
            Acceleration = new(names)
        };
        return names;
    }

    // G01/G04/G08: authored custom rules, real F05/W02 startup and complete local
    // gameplay children. The driver supplies only setup choices and human replies.
    private sealed class GeneratedPlayFixture : IDisposable
    {
        public EntryFixture Entry { get; } = new();
        public SessionRuntime Runtime => Entry.Runtime;
        public GameState World => Runtime.World;
        public SinglePlayerSession Session { get; }
        public IPlayerClient Player { get; }
        public List<string> Decisions { get; } = [];
        public List<int> Upkeeps { get; } = [];
        public List<CommandRequest> Requests { get; } = [];
        public List<(string Prompt, int Choice, string? Text)> Replies { get; } = [];
        public Queue<(string Prompt, int Choice, string? Text)>? ReplayReplies;
        public int? FailUpkeep;
        public bool ObserveBetweenSteps;
        public GeneratedPlayFixture(bool flat, ulong seed = 99)
        {
            var names = ConfigureGeneratedPlay(Entry, flat);
            var random = new GameplayRandom(seed, "generated-play");
            Equal(true, Entry.Run(random));
            Equal(0, World.Entities.Cities.End);
            Equal(3, World.Globals.CivsAlive.Except(CivilizationSet.Only(0)).Count);
            Equal(false, Runtime.Active);
            World.TurnLoopActive = true; // Host admission after accepted F05 setup.
            var text = new ClassicTextInput(); text.Files["scenario/CITY.TXT"] = "@BARBARIANS\n1\nPay the ransom\n";
            var content = new SinglePlayerGameplayContent(names, new(), Entry.Files.Starts, GameplayContent.Builtin.Values,
                new(World.Map), new ScenarioMedia(), lines => lines, () => null, () => null, "Food");
            InteractionSpec Visit(int owner, string prompt, CommandValue? target = null) =>
                new(prompt, new((ulong)owner), target, new([0])) { Options = new([new(0, "Continue")]) };
            Session = new(Runtime, random, new(seed + 1, "generated-play"), content,
                new(new(false), 0, 0, "", "Diplomat", ""), new ClassicRansomText(text.Reader()), current =>
                {
                    var view = new SinglePlayerGameplayPresentation(current, () => World.Multiplayer.LocalHuman,
                        _ => 197, _ => throw new InvalidOperationException("Unexpected paradrop"), () => { });
                    return new(view, view.Cities(() => false, (_, _) => { }, _ => { }, _ => { }),
                        new(current, () => World.Multiplayer.LocalHuman, () => null, () => { }, _ => { }),
                        view.Turns.Civilization((_, _) => null, (_, owner) =>
                        {
                            Upkeeps.Add(owner);
                            if (FailUpkeep == owner) { throw new IOException("Generated-game storage unavailable"); }
                        }),
                        view.Turns.Rounds(() => { }, _ => { }, _ => { }, () => { }, _ => { }, () => { }),
                        () => new(World.Views[World.Multiplayer.LocalHuman].Center, null),
                        visit => Visit(visit.Actor, visit.CityName, new CommandValue.City(visit.City)),
                        visit => Visit(visit.Observer, "Intelligence"),
                        visit => Visit(visit.Owner, visit.Name, new CommandValue.City(visit.City)),
                        visit => Visit(visit.Actor, visit.Name, new CommandValue.City(visit.City)));
                }, c => new((ulong)c), new BufferedPreferenceWriter(), new(), new(new BufferedHallStorage()), 0, "play");
            Player = SessionClient(Runtime);
        }

        public CommandUpdate Run(string name, OwnedList<NamedValue>? arguments = null)
            => Run(new CommandRequest(name, arguments ?? new([])));

        public CommandUpdate Run(CommandRequest request, CommandStatus expected = CommandStatus.Completed)
        {
            Requests.Add(request);
            var result = Player.Submit(request);
            if (result.Status == CommandStatus.Rejected) { throw new InvalidOperationException(request.Name + ": " + result.Code); }
            for (int steps = 0; steps < 100_000; ++steps)
            {
                result = RequiredResult(Player, result.Correlation.Command);
                if (result.Status.Terminal())
                {
                    if (result.Status != expected)
                    { throw new InvalidOperationException(request.Name + ": " + result.Status + " / " + result.Code); }
                    Runtime.RetireCommand(result.Correlation.Command);
                    return result;
                }
                if (result.Interaction is { } interaction)
                {
                    Equal(Player.Identity.Participant, interaction.Recipient);
                    var spec = interaction.Spec; Decisions.Add(spec.Prompt);
                    int choice; string? text;
                    if (ReplayReplies is { } replay)
                    {
                        var recorded = replay.Dequeue(); Equal(recorded.Prompt, spec.Prompt);
                        choice = recorded.Choice; text = recorded.Text;
                    }
                    else
                    {
                        choice = spec.TextInput?.SubmitChoice ?? spec.DefaultChoice ?? spec.Choices[0];
                        if (request.Name == SinglePlayerSession.Retire && spec.Prompt == "Retire from this game?") { choice = 1; }
                        text = spec.TextInput?.InitialText;
                    }
                    Replies.Add((spec.Prompt, choice, text));
                    var reply = text is not null ? Player.Reply(interaction.Id, choice, text) : Player.Reply(interaction.Id, choice);
                    Equal(true, reply.Accepted);
                }
                if (ObserveBetweenSteps)
                { Equal(SinglePlayerSnapshot.Capture(Player), SinglePlayerSnapshot.Capture(Player)); }
                Equal(true, Runtime.AdvanceOne());
            }
            throw new InvalidOperationException("Generated game exceeded its cooperative step budget: " + request.Name);
        }

        public byte[] Save()
        {
            var bytes = new List<byte>();
            var storage = new CallbackStorage
            {
                ReplaceFile = _ => new CallbackOutput(data =>
                { bytes.AddRange(data.ToArray()); return true; }, () => true)
            };
            Equal(CoreSaveStatus.Success, ClassicGameFiles.Save(Runtime, Entry.Files, "generated.SAV", false, storage));
            return bytes.ToArray();
        }

        public void ReachInput()
        {
            for (int i = 0; i < 100 && !Session.NeedsInput && !Session.Stopped; ++i) { Run(SinglePlayerSession.Advance); }
            Equal(true, Session.NeedsInput); Equal(false, Session.Stopped);
        }
        public void Dispose() { Session.Dispose(); Entry.Dispose(); }
    }

    private static void GeneratedPlayRounds()
    {
        foreach (bool flat in new[] { false, true })
        {
            using var f = new GeneratedPlayFixture(flat);
            f.ReachInput();
            var settler = f.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
            f.Run(SinglePlayerSession.Found, new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))]));
            Equal(1, f.Player.OwnCities().Records.Count);
            for (int i = 0; i < 12; ++i)
            {
                f.ReachInput(); f.Run(SinglePlayerSession.EndTurn);
            }
            f.ReachInput();
            Equal(true, f.World.Globals.Turn >= 12);
            Equal(true, f.Session.CompletedRounds >= 12);
            if (!f.Upkeeps.Contains(1) || !f.Upkeeps.Any(owner => owner > 1))
            { throw new InvalidOperationException($"Missing generated upkeep: flat={flat}, alive={f.World.Globals.CivsAlive}, upkeeps={string.Join(',', f.Upkeeps)}, units={f.World.Entities.Units.End}"); }
            Equal(true, f.World.Entities.Cities.Scanned.ToArray().Any(c => c.Token.Occupied && c.Owner.Value > 1));
            Equal(true, f.Player.ObserveSinglePlayer()!.CanAct);
            f.Run(SinglePlayerSession.Retire);
            Equal(false, f.World.TurnLoopActive);
            f.Run(SinglePlayerSession.Advance); Equal(true, f.Session.Stopped);
        }
    }

    private static void GeneratedPlayRecordedCommands()
    {
        foreach (bool flat in new[] { false, true })
        {
            using var first = new GeneratedPlayFixture(flat);
            var checkpoints = new List<GeneratedContinuationSnapshot>();
            void Capture() => checkpoints.Add(CaptureGeneratedContinuation(first));
            first.ReachInput(); Capture();
            var unit = first.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
            first.Run(SinglePlayerSession.Found, new([new("unit", new CommandValue.Unit(new(unit.Slot, unit.Token)))])); Capture();
            var city = first.Player.OwnCities().Records.Single();
            void ChooseProduction()
            {
                first.Run(SinglePlayerSession.ChooseProduction,
                    new([new("city", new CommandValue.City(new(city.Slot, city.Token)))])); Capture();
            }
            ChooseProduction();
            for (int i = 0; i < 4; ++i)
            {
                first.Run(SinglePlayerSession.EndTurn); Capture();
                first.Run(SinglePlayerSession.Advance); Capture();
                ChooseProduction();
            }
            first.Run(SinglePlayerSession.Retire); Capture();
            Equal(first.Requests.Count, checkpoints.Count);
            Equal(true, first.Replies.Count > 0);
            Equal(true, checkpoints.Any(c => c.Paths.CachedGoal.HasValue && c.Paths.Costs.Any(cost => cost != 0)));
            Equal(true, checkpoints.Any(c => c.Production.SavedStock > 0));
            Equal(true, checkpoints.Any(c => c.City.Totals.Any(total => total > 0)));
            Equal(true, checkpoints.Any(c => c.Score.Citizens > 0));
            // Replay exact emitted commands/replies with additional complete observation
            // reads between steps. No human policy runs in this second driver.
            using var replay = new GeneratedPlayFixture(flat) { ObserveBetweenSteps = true };
            replay.ReplayReplies = new(first.Replies);
            for (int i = 0; i < first.Requests.Count; ++i)
            {
                replay.Run(first.Requests[i]);
                Equal(checkpoints[i], CaptureGeneratedContinuation(replay));
            }
            Equal(0, replay.ReplayReplies.Count);
            Equal(first.Runtime.GameplayRandom.Capture(), replay.Runtime.GameplayRandom.Capture());
            Equal(first.Runtime.PresentationRandom.Capture(), replay.Runtime.PresentationRandom.Capture());
            Sequence(first.Upkeeps, replay.Upkeeps);
        }
    }

    // G04/G11: classic bytes do not include these retained inputs to later commands.
    // U03 uses the goal and cost grid on cache hits; flood queue/head/tail are reset
    // before reuse and are not continuation inputs. C06 consumes opening stock/category
    // and suppresses repeated wonder notices across later production changes.
    private sealed record GeneratedPathSnapshot(MapPoint? CachedGoal, MapPoint Goal,
        MapPoint CoarseStart, MapPoint GridCenter, int SelectedUnitType, int ResultCost,
        int Owner, bool UniformCost, bool RoadsOnly, OwnedList<int> Costs);
    private sealed record GeneratedProductionSnapshot(ProductionCategory SavedCategory,
        int SavedStock, int? CompletedImprovement, bool CivilizationTurnInProgress,
        CivilizationArray<WonderArray<WonderNoticeStatus>> WonderNotices);
    // C03's cached path reads Mood without recalculation; A03 consumes retained jobs,
    // and city/report children consume these full-width results before narrowing.
    // Copy arrays so later city passes cannot mutate an earlier checkpoint.
    private sealed record GeneratedCitySnapshot(CitySlot? SelectedCity, int Happy, int Unhappy,
        OwnedList<TileAvailability> Availability, OwnedList<int> TileYield, OwnedList<int> Totals,
        int Unassigned, int SpecialistCount, bool WorkersOverflow,
        int SupportedSettlers, int SettlerFood, int ShieldSupport,
        bool Processing, bool Reallocating, bool ApplyYield, bool JobFound,
        int JobPriority, MapPoint JobPosition, int FoodRows, int ShieldRows,
        int SupportedUnits, int AggressiveUnits, int HomeAttackUnits,
        CitySlot? CapitalCity, CitySlot? FoodPartner, int CapitalDistance, int CapitalLink,
        int FoodOut, int FoodIn, int PollutionDivisor, int PopulationFactor,
        int Pollution, int ShieldWaste, int TradeCorruption, OwnedList<int> RouteTrade,
        int Luxury, int Science, int Tax, int BuildingContent, int ExcessUnhappy, int MartialLaw,
        OwnedList<byte> HistoryHappy, OwnedList<byte> HistoryUnhappy, OwnedList<byte> HistoryExcess);
    // V04/A08 retain evaluation/meeting inputs; V06 reads the last city mission.
    // V07 retains launched-ship preview fields and V08 consumes the calculated
    // score in later report/rating stages. These are not in the classic save.
    private sealed record GeneratedDiplomacySnapshot((int From, int To)? SelectedPair,
        int Attitude, CivilizationArray<bool> RecentPeace, BorderIntrusionSummary Intrusions,
        bool OpeningEvaluationActive, bool InitialEvaluationDone, bool MeetingActive,
        bool AskedEmissary, bool AiMeetingActive, int EmissaryResponse, bool RaceThreat,
        bool OutranksTarget, bool TargetIsLeader, bool Aggressive, bool InitiallyAggressive,
        bool SuppressedAggression, bool DeclareWar, int Fear, int Demand, int RequestMode,
        int PeaceInclination, int LastContact, int NearbyUnits, int CapturedCities,
        int? WarTarget, int? StrongestEnemy, int? WeakestEnemy, int? BestTechnology,
        int? SecondTechnology, int? WantedTechnology, int GiftsThisMeeting, bool HadCeasefire,
        CityMission? LastMission);
    private sealed record GeneratedSpaceshipSnapshot(int Mass, int Support, int Energy,
        int Fuel, int FlightTime, int Success, int ProjectedArrival);
    private sealed record GeneratedScoreSnapshot(int Citizens, int Wonders, int SpaceshipInFlight,
        int SpaceshipArrived, int Pollution, int Peace, int FutureTechs, int BarbarianBonus,
        int Total, int ConquestBonus, int ScenarioPoints, int TotalObjectives, int ObjectiveCivValue,
        int CivObjectives, ObjectiveOutcome ObjectiveOutcome, int TitleIndex, int Rating);
    // Local guards affect later admission, including after a failed command.
    // Remote-only stack/deletion replies belong to network coverage.
    private sealed record GeneratedLifecycleSnapshot(int Suppression, bool AnimationActive,
        bool DetachActive, bool AttachActive, bool RelocateActive, bool BottomActive,
        bool CargoActive, bool LiftActive, bool DeletionActive, bool CargoDeletionActive,
        bool DestroyActive, bool CityDeletionActive);
    private sealed record GeneratedContinuationSnapshot(OwnedList<byte> ClassicSave,
        GeneratedPathSnapshot Paths, GeneratedProductionSnapshot Production,
        GeneratedCitySnapshot City, Fixed4<int> HumanWonderMinimum, Fixed4<int> HumanWonderMaximum,
        GeneratedDiplomacySnapshot Diplomacy, GeneratedSpaceshipSnapshot Spaceship,
        GeneratedScoreSnapshot Score, GeneratedLifecycleSnapshot Lifecycle,
        CivilizationArray<int> UnitTotals, EndReason PendingEndReason, int SpaceshipWinner,
        bool TurnLoopActive, bool PlayerPhaseActive, bool UnitMovementActive,
        MovementMode MovementMode, uint NextUnit, uint NextCity,
        RandomCheckpoint GameplayRandom, RandomCheckpoint PresentationRandom);

    private static GeneratedContinuationSnapshot CaptureGeneratedContinuation(GeneratedPlayFixture f)
    {
        var paths = f.World.Paths;
        var production = f.World.Production;
        var city = f.World.Calculation;
        var mood = f.World.Mood;
        var diplomacy = f.World.Diplomacy;
        var ship = f.World.Spaceship;
        var score = f.World.Score;
        var stacks = f.World.UnitStacks;
        var deletion = f.World.UnitDeletion;
        return new(new(f.Save()),
            new(paths.CachedGoal, paths.Goal, paths.CoarseStart, paths.GridCenter,
                paths.SelectedUnitType, paths.ResultCost, paths.Owner, paths.UniformCost,
                paths.RoadsOnly, new(paths.Costs)),
            new(production.SavedCategory, production.SavedStock, production.CompletedImprovement,
                production.CivilizationTurnInProgress, production.WonderNotices),
            new(mood.City, mood.Happy, mood.Unhappy, new(city.Availability), new(city.TileYield),
                new(city.Totals), city.Unassigned, city.SpecialistCount, city.WorkersOverflow,
                city.SupportedSettlers, city.SettlerFood, city.ShieldSupport,
                city.Processing, city.Reallocating, city.ApplyYield, city.JobFound,
                city.JobPriority, city.JobPosition, city.FoodRows, city.ShieldRows,
                city.SupportedUnits, city.AggressiveUnits, city.HomeAttackUnits,
                city.CapitalCity, city.FoodPartner, city.CapitalDistance, city.CapitalLink,
                city.FoodOut, city.FoodIn, city.PollutionDivisor, city.PopulationFactor,
                city.Pollution, city.ShieldWaste, city.TradeCorruption, new(city.RouteTrade),
                city.Luxury, city.Science, city.Tax, city.BuildingContent, city.ExcessUnhappy, city.MartialLaw,
                new(city.HistoryHappy), new(city.HistoryUnhappy), new(city.HistoryExcess)),
            f.World.HumanWonders.Minimum, f.World.HumanWonders.Maximum,
            new(diplomacy.SelectedPair, diplomacy.Attitude, diplomacy.RecentPeace, diplomacy.Intrusions,
                diplomacy.OpeningEvaluationActive, diplomacy.InitialEvaluationDone, diplomacy.MeetingActive,
                diplomacy.AskedEmissary, diplomacy.AiMeetingActive, diplomacy.EmissaryResponse, diplomacy.RaceThreat,
                diplomacy.OutranksTarget, diplomacy.TargetIsLeader, diplomacy.Aggressive, diplomacy.InitiallyAggressive,
                diplomacy.SuppressedAggression, diplomacy.DeclareWar, diplomacy.Fear, diplomacy.Demand, diplomacy.RequestMode,
                diplomacy.PeaceInclination, diplomacy.LastContact, diplomacy.NearbyUnits, diplomacy.CapturedCities,
                diplomacy.WarTarget, diplomacy.StrongestEnemy, diplomacy.WeakestEnemy, diplomacy.BestTechnology,
                diplomacy.SecondTechnology, diplomacy.WantedTechnology, diplomacy.GiftsThisMeeting, diplomacy.HadCeasefire,
                f.World.Espionage.LastMission),
            new(ship.Mass, ship.Support, ship.Energy, ship.Fuel, ship.FlightTime, ship.Success, ship.ProjectedArrival),
            new(score.Citizens, score.Wonders, score.SpaceshipInFlight, score.SpaceshipArrived,
                score.Pollution, score.Peace, score.FutureTechs, score.BarbarianBonus,
                score.Total, score.ConquestBonus, score.ScenarioPoints, score.TotalObjectives, score.ObjectiveCivValue,
                score.CivObjectives, score.ObjectiveOutcome, score.TitleIndex, score.Rating),
            new(stacks.Suppression, stacks.AnimationActive, stacks.DetachActive, stacks.AttachActive,
                stacks.RelocateActive, stacks.BottomActive, stacks.CargoActive, stacks.LiftActive,
                deletion.Active, deletion.CargoActive, deletion.DestroyActive, f.World.CityDeletionActive),
            f.World.UnitTotals, f.World.PendingEndReason, f.World.SpaceshipWinner,
            f.World.TurnLoopActive, f.World.PlayerPhaseActive, f.World.UnitMovementActive,
            f.World.MovementMode, f.Runtime.Process.Tokens.NextUnit, f.Runtime.Process.Tokens.NextCity,
            f.Runtime.GameplayRandom.Capture(), f.Runtime.PresentationRandom.Capture());
    }

    private static void GeneratedPlayFailurePrefix()
    {
        using var f = new GeneratedPlayFixture(true);
        f.ReachInput();
        var unit = f.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
        f.Run(SinglePlayerSession.Found, new([new("unit", new CommandValue.Unit(new(unit.Slot, unit.Token)))]));
        bool HasAiCity() => f.World.Entities.Cities.Scanned.ToArray().Any(c => c.Token.Occupied && c.Owner.Value > 1);
        for (int i = 0; i < 12 && !HasAiCity(); ++i)
        { f.Run(SinglePlayerSession.EndTurn); f.ReachInput(); }
        Equal(true, HasAiCity());
        int ai = f.World.Entities.Cities.Scanned.ToArray().First(c => c.Token.Occupied && c.Owner.Value > 1).Owner.Value;
        long rounds = f.Session.CompletedRounds;
        f.FailUpkeep = ai;
        var result = f.Run(new CommandRequest(SinglePlayerSession.EndTurn, new([])), CommandStatus.Failed);
        Equal("operation_exception", result.Code);
        Equal(ai, f.Upkeeps[^1]); Equal(false, f.World.Production.CivilizationTurnInProgress);
        Equal(true, f.Session.Stopped); Equal(rounds, f.Session.CompletedRounds);
        Equal(1, f.Player.OwnCities().Records.Count);
        var stopped = CaptureGeneratedContinuation(f);
        var next = f.Player.Submit(new(SinglePlayerSession.Advance, new([])));
        Equal(CommandStatus.Rejected, next.Status); Equal("session_stopped", next.Code);
        Equal(false, f.Runtime.AdvanceOne()); Equal(stopped, CaptureGeneratedContinuation(f));
        f.Session.Dispose(); f.Runtime.PrepareNewGame();
        Throws<AccessException>(() => f.Player.OwnCities());
        Equal(0, f.Runtime.World.Entities.Cities.End);
    }
}
