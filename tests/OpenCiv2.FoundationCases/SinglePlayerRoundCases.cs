using OpenCiv2.Base;
using OpenCiv2.Base.Randomness;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class RoundFixture : IDisposable, IBarbarianSpawningEffects
    {
        public SessionRuntime Runtime { get; } = new(new(), new(813));
        public CityPassFixture Cities { get; }
        public GameState World => Runtime.World;
        public UnitExecutionFixture Units { get; }
        public SinglePlayerRoundHost Host { get; private set; }
        public Func<SinglePlayerRoundHost> CreateHost { get; }
        public Func<HotseatRoundEffects, byte?, HotseatRoundHost> CreateHotseatHost { get; }
        public OperationContext Context { get; }
        public List<int> Indicators { get; } = [];
        public List<int> Saves { get; } = [];
        public List<string> Events { get; } = [];
        public List<HumanTurnView> Views { get; } = [];
        public List<LocalCasualtyNotice> Casualties { get; } = [];
        public int Entered, TimerStops, ResumeRefreshes;
        public bool FailCasualties, InputHandled;
        private OperationContext? current;
        public RoundFixture((int Round, int Owner)[]? upkeeps = null, bool commands = false, bool presentation = false, bool secondHuman = false,
            Action<SessionRuntime>? register = null)
        {
            var display = presentation ? new SinglePlayerTurnPresentation(
                () => current ?? throw new InvalidOperationException("No turn scope"), () => World.Multiplayer.LocalHuman) : null;
            List<Choice> choices = [];
            foreach (var (round, owner) in upkeeps ?? [(0, 2)])
            {
                string prefix = $"round/{round}/civilization/{owner}/upkeep";
                if (owner != 0)
                {
                    choices.Add(Choice.Create(new("V04.turn-random", prefix + "/politics"), new SamplingLaw.PrimaryModulo(100), ChoiceCode.Primary(42)));
                    choices.Add(Choice.Create(new("V04.turn-senate", prefix + "/politics"), new SamplingLaw.PrimaryModulo(3), ChoiceCode.Primary(1)));
                }
                if (owner == 1)
                {
                    foreach (int city in new[] { 2, 0 })
                    { choices.Add(Choice.Create(new("W05.city-risk", prefix + $"/cities/city/{city}/maintenance"), new SamplingLaw.PrimaryModulo(256), ChoiceCode.Primary(255))); }
                }
                if (owner == 2 && secondHuman)
                { choices.Add(Choice.Create(new("W05.city-risk", prefix + "/cities/city/1/maintenance"), new SamplingLaw.PrimaryModulo(256), ChoiceCode.Primary(255))); }
            }
            Cities = new(maintenance: [], data: new(Runtime.Process, World), additional: choices);
            var game = Cities.Game; var random = game.F.Life.Random; var life = game.Services.Lifecycle;
            var rules = Cities.Data.Rules;
            World.Globals.Multiplayer = GameMode.SinglePlayer;
            World.TurnLoopActive = true; World.MovementMode = MovementMode.MoveUnits;
            World.Multiplayer.ResumeCiv = World.Multiplayer.Saved.ResumeCiv = 1;
            World.Multiplayer.ResumeEvent = 0; World.Multiplayer.Saved.ResumeEvent = -9;
            World.Multiplayer.Saved.TurnTimeLimit = -2500;
            World.Globals.FirstLaunchTurn = -1; World.Globals.NextHistoryTurn = short.MaxValue;
            World.Globals.BarbarianActivity = 0; World.Globals.GameOptions = default;
            World.Globals.Year = -3000;
            rules.Units[UnitTypeIds.Armor] = rules.Units[4] with { Prerequisite = (AdvanceReference)AdvanceIds.MobileWarfare };
            for (int owner = 0; owner < EntityLimits.Civilizations; ++owner)
            {
                World.Civilizations[owner].Government = Government.Monarchy;
                foreach (ref byte policy in World.Civilizations[owner].ContinentPolicy) { policy = 5; }
            }
            Cities.Data.AddUnit(0, 1, 4, new(8, 8));
            Units = new(game);
            void Save(OperationContext _, int owner) { Saves.Add(owner); Events.Add("save:" + owner); }
            var turns = new SinglePlayerCivilizationTurns(World, Runtime.Process, random, game.Services, Cities.Turns,
                GameplayContent.Builtin.Values, display?.Civilization((_, _) => null, Save)
                    ?? new(new UpkeepView(), (_, _) => { }, () => { }, _ => { }, (_, _) => null, Save), new BufferedPreferenceWriter(), new());
            var spawning = new BarbarianSpawning(World, rules, random, life.Units, game.Services.Stacks,
                life.Loss, life.Elimination, life.Incidents, (IBarbarianSpawningEffects?)display ?? this);
            var global = new GlobalTurn(World, rules, random, GameplayContent.Builtin.Values.Calendar, spawning,
                new(World, notice => display?.Notice(notice), point => display?.Redraw(point)), new(World, random), new(World, ScoreFor(Cities.Data)),
                new(World, rules, life.Elimination, life.Incidents));
            if (commands)
            {
                Runtime.RegisterCommand(new(new(1, "test.round", "Drive round", AccessClass.Player, new([]), SinglePlayerRoundHost.ResultSchema),
                    (_, _, _) => new(), _ =>
                    {
                        var segment = Host!.BeginSegment(InputHandled);
                        return new TestContinuation((context, input) =>
                        {
                            current = context;
                            try { return segment.Resume(context, input); }
                            finally { current = null; }
                        }, segment.Dispose);
                    }));
                Runtime.RegisterCommand(new(new(1, "test.fortify", "Fortify", AccessClass.Player, new([]), new([])),
                    (_, _, _) => new(), _ => new CycleFortify(new(0))));
            }
            register?.Invoke(Runtime);
            Runtime.BeginClientSession(random, new(3, "round"));
            void History(LocalCasualtyNotice notice)
            {
                Equal(World.Casualties[notice.Civilization].Count, World.Casualties[notice.Civilization].Reported);
                Casualties.Add(notice); if (FailCasualties) { throw new IOException("History unavailable"); }
            }
            void Indicator(int owner) { Indicators.Add(owner); Events.Add("indicator:" + owner); }
            var roundEffects = display?.Rounds(() => ++Entered, Views.Add, Indicator,
                () => ++ResumeRefreshes, History, () => ++TimerStops)
                ?? new SinglePlayerRoundEffects(() => ++Entered, Views.Add, Indicator,
                    () => ++ResumeRefreshes, History, _ => { }, () => ++TimerStops);
            CreateHost = () => new(Runtime, global, game.Services, turns, Units.Services, random, new(), game.F.F.Inputs,
                new(new BufferedHallStorage()), 0, "round",
                roundEffects,
                () => new(new(8, 8), null), c => new((ulong)c), _ => throw new InvalidOperationException("Unexpected visit"),
                _ => throw new InvalidOperationException("Unexpected intelligence"), _ => throw new InvalidOperationException("Unexpected capture"),
                _ => throw new InvalidOperationException("Unexpected hut"));
            Host = CreateHost();
            CreateHotseatHost = (effects, savedActor) => new(Runtime, global, game.Services, turns, Units.Services, random, new(), game.F.F.Inputs,
                new(new BufferedHallStorage()), "round", effects, () => new(new(8, 8), null), c => new((ulong)c),
                _ => throw new InvalidOperationException("Unexpected visit"), _ => throw new InvalidOperationException("Unexpected intelligence"),
                _ => throw new InvalidOperationException("Unexpected capture"), _ => throw new InvalidOperationException("Unexpected hut"),
                incomingSavedActor: savedActor);
            Context = Cities.Context with { Effect = (name, _) => Events.Add(name) };
        }
        public OperationStep Advance(IContinuation segment, OperationInput? input = null)
        {
            input ??= new();
            for (int step = 0; step < 300; ++step)
            {
                OperationStep result;
                current = Context;
                try { result = segment.Resume(Context, input); }
                finally { current = null; }
                input = new();
                if (result.Status != CommandStatus.Pending) { return result; }
                Equal(true, result.ReadyToContinue);
            }
            throw new InvalidOperationException("Round did not reach a decision or boundary");
        }
        public OperationStep Segment(bool handled = false)
        { using var segment = Host.BeginSegment(handled); return Advance(segment); }
        public void EndPhase()
        {
            UnitPlayerOrders.EndPlayerTurn(World, Cities.Data.Rules);
            World.PlayerPhaseActive = false;
        }
        public void RestoreInput(SinglePlayerRoundInputState saved)
        {
            Host.Dispose();
            Host = CreateHost();
            Host.RestoreInput(saved);
        }
        public IContinuation RestoreEvent(SinglePlayerRoundEventState saved)
        {
            Host.Dispose();
            Host = CreateHost();
            return Host.RestoreEvent(saved);
        }
        public void Consumed() => Cities.Game.F.Consumed();
        public void Notice(BarbarianUprisingNotice notice) => throw new InvalidOperationException("Unexpected uprising");
        public void Redraw(MapPoint point) { }
        public void Dispose() { Host.Dispose(); Runtime.Dispose(); }
    }

    // F04 §3: ordinary mid-turn resume skips only the first eligible upkeep, not human input.
    private static void SinglePlayerRoundResume()
    {
        using var f = new RoundFixture(); var w = f.World;
        w.Globals.HumanPlayers = w.Globals.HumanPlayers.With(7);
        Equal(CommandStatus.Completed, f.Segment().Status); Equal(true, f.Host.NeedsInput);
        Sequence(new[] { 1 }, f.Indicators); Equal(0, f.Saves.Count); Equal((short)10, w.Globals.Turn);
        Equal(new HumanTurnView(1, true, -2), f.Views.Single()); Equal(0, f.ResumeRefreshes);
        Equal(1, w.Multiplayer.ResumeCiv); Equal((short)-9, w.Multiplayer.Saved.ResumeEvent);
        Equal((short)5, w.Entities.Cities.Storage[0].FoodBox); Equal(true, w.Globals.HumanPlayers.Contains(7));
        Throws<InvalidOperationException>(() => f.Runtime.PrepareNewGame());
        Equal(CommandStatus.Completed, f.Segment().Status); Equal(1, f.Indicators.Count); // Unhandled input cannot advance.
        f.Units.Services.Fortification.Apply(new(0));
        var done = f.Segment(true);
        Equal(CommandStatus.Completed, done.Status); Equal(new CommandValue.Boolean(true), done.Result!.Single(v => v.Name == "round_complete").Value);
        Sequence(new[] { 1, 2 }, f.Indicators); Sequence(new[] { 2 }, f.Saves);
        Equal((short)5, w.Entities.Cities.Storage[0].FoodBox); Equal(false, w.Entities.Cities.Storage[1].Flags.Airlifted);
        Equal((byte)42, w.Civilizations[2].DiploRandom);
        Equal(0, w.Multiplayer.ResumeCiv); Equal(0, w.Multiplayer.ResumeEvent);
        Equal((byte)0, w.Multiplayer.Saved.ResumeCiv); Equal((short)0, w.Multiplayer.Saved.ResumeEvent);
        Equal(false, w.Globals.TransientFlags.EndOfTurn); Equal(false, w.Globals.HumanPlayers.Contains(7));
        Equal(1L, f.Host.CompletedRounds); Equal(false, f.Host.Stopped); Equal(0, f.TimerStops);
        f.Consumed(); f.Host.Dispose(); Equal(1, f.TimerStops); f.Runtime.PrepareNewGame();
    }

    // F04 §§3–4: two actual global advances, barbarian-first order and unique round call scopes.
    private static void SinglePlayerRoundGlobalAndRepeat()
    {
        using var f = new RoundFixture([(0, 0), (0, 1), (0, 2), (1, 0), (1, 1), (1, 2)]); var w = f.World;
        w.Multiplayer.ResumeCiv = w.Multiplayer.Saved.ResumeCiv = 0; w.Globals.Turn = 0;
        w.Globals.CivsAlive = w.Globals.CivsAlive.With(0);
        w.HumanWonders.Minimum[0] = 99; w.Civilizations[1].WondersByGroup[0] = 4;
        f.Cities.Data.Unit(0).MovesUsed = 3;
        for (int round = 0; round < 2; ++round)
        {
            Equal(CommandStatus.Completed, f.Segment().Status); Equal(true, f.Host.NeedsInput);
            Equal((short)(round + 1), w.Globals.Turn); Equal((byte)0, f.Cities.Data.Unit(0).MovesUsed);
            if (round == 0) { Equal((short)4, w.HumanWonders.Minimum[0]); }
            f.EndPhase(); Equal(CommandStatus.Completed, f.Segment(true).Status);
            Equal((long)(round + 1), f.Host.CompletedRounds);
        }
        Sequence(new[] { 0, 1, 2, 0, 1, 2 }, f.Indicators); Sequence(f.Indicators, f.Saves);
        Equal(1, f.Entered); Equal(0, f.TimerStops); Equal(2, f.Views.Count);
        Equal(new HumanTurnView(1, false, null), f.Views[0]); f.Consumed();
    }

    // Live eligibility is reread after an admitted player input segment; no round-wide alive snapshot.
    private static void SinglePlayerRoundLiveEligibility()
    {
        using var f = new RoundFixture([]); var w = f.World;
        Equal(CommandStatus.Completed, f.Segment().Status);
        w.Globals.CivsAlive = w.Globals.CivsAlive.With(2, false);
        f.EndPhase(); Equal(CommandStatus.Completed, f.Segment(true).Status);
        Sequence(new[] { 1 }, f.Indicators); Equal(0, f.Saves.Count); Equal(1L, f.Host.CompletedRounds); f.Consumed();

        using var deadResume = new RoundFixture([]); w = deadResume.World;
        w.Globals.CivsAlive = CivilizationSet.Only(2); w.Globals.HumanPlayers = CivilizationSet.Only(2);
        deadResume.Cities.Data.Unit(0).Owner = new(2); w.Multiplayer.Saved.TurnTimeLimit = 1999;
        deadResume.Cities.Game.Selection.ExpectedOwner = 2;
        Equal(CommandStatus.Completed, deadResume.Segment().Status); Equal(true, deadResume.Host.NeedsInput);
        Equal(new HumanTurnView(2, true, 1), deadResume.Views.Single()); Equal((sbyte)2, w.Globals.PlayerCiv);
        Equal(2, w.Multiplayer.LocalHuman); Sequence(new[] { 2 }, deadResume.Indicators); Equal(0, deadResume.Saves.Count);
        deadResume.EndPhase(); Equal(CommandStatus.Completed, deadResume.Segment(true).Status);
        Equal(0, w.Multiplayer.ResumeCiv); Equal(1L, deadResume.Host.CompletedRounds); deadResume.Consumed();
    }

    private static void SinglePlayerRoundEventCheckpoint()
    {
        foreach (bool handled in new[] { false, true })
        {
            using var f = new RoundFixture([]); var w = f.World;
            w.Multiplayer.ResumeEvent = 1; w.Events.Loaded = true;
            var entry = f.Cities.Game.F.Life.Diplomacy.Events.Text("Resumed round event");
            entry.Values.Trigger = EventTrigger.Turn; entry.Values.Turn = -1;
            entry.Values.Actions.JustOnce = entry.Values.Actions.ChangeMoney = true;
            entry.Values.MoneyReceiverCiv = 1; entry.Values.MoneyAmount = 7;
            int gold = w.Civilizations[1].Gold;
            Equal(false, f.Host.CanCaptureEvent); Throws<InvalidOperationException>(() => f.Host.CaptureEvent());
            using var initial = f.Host.BeginSegment(handled);
            var pending = f.Advance(initial); Equal(CommandStatus.AwaitingInteraction, pending.Status);
            var saved = f.Host.CaptureEvent(); Equal(handled, saved.InputHandled); Equal(0L, saved.CompletedRounds);
            Equal(gold + 7, w.Civilizations[1].Gold); Equal(1, f.Entered); Equal(0, f.Indicators.Count);
            Throws<InvalidOperationException>(() => f.Host.RestoreEvent(saved));
            // These gates belong to the already finished admission, not restoration.
            w.Multiplayer.ResumeEvent = 0; w.Events.Loaded = false;
            w.Events.Collection.Restore(w.Events.Collection.Capture());
            initial.Dispose();
            using var unused = f.CreateHost();
            foreach (var bad in new[]
            {
                saved with { CompletedRounds = -1 }, saved with { CompletedRounds = 1 },
                saved with { Civilization = 8 }, saved with { Failure = null! },
                saved with { Entry = saved.Entry! with { AccelerationSelection = 1 } }
            }) { Throws<ArgumentException>(() => unused.RestoreEvent(bad)); }
            using var restored = f.RestoreEvent(saved);
            Equal(1, f.Entered); Equal(0, f.Indicators.Count); Equal(gold + 7, w.Civilizations[1].Gold);
            Equal(pending.Interaction, f.Advance(restored).Interaction);
            Equal(CommandStatus.Completed, f.Advance(restored, AcknowledgeOutcome).Status);
            Equal(true, f.Host.NeedsInput); Equal(false, f.Host.CanCaptureEvent);
            Throws<InvalidOperationException>(() => f.Host.CaptureEvent());
            Equal(gold + 7, w.Civilizations[1].Gold); Equal(1, f.Entered); Equal((short)10, w.Globals.Turn);
            Equal(4, f.Events.Count(e => e == "scenario.trigger.completed"));
            Equal(true, w.Events.Collection.At(0).Values.Actions.Consumed); f.Consumed();
        }
    }

    // Scenario-style resume selects the real turn-event group and first upkeep without global advancement.
    private static void SinglePlayerRoundReprocessEvents()
    {
        foreach (bool reprocess in new[] { false, true })
        {
            using var f = new RoundFixture(reprocess ? [(0, 1), (0, 2)] : [(0, 2)]); var w = f.World;
            w.Multiplayer.ResumeEvent = reprocess ? -7 : 0; w.Events.Loaded = true;
            var entry = f.Cities.Game.F.Life.Diplomacy.Events.Text("Resumed round event");
            entry.Values.Trigger = EventTrigger.Turn; entry.Values.Turn = -1; entry.Values.Actions.JustOnce = true;
            using (var segment = f.Host.BeginSegment(false))
            {
                var result = f.Advance(segment);
                if (reprocess)
                {
                    Equal(CommandStatus.AwaitingInteraction, result.Status); Equal(0, f.Indicators.Count); Equal(0, f.Saves.Count);
                    Equal(false, entry.Values.Actions.Consumed); Equal(result.Interaction, segment.Resume(f.Context, new()).Interaction);
                    result = f.Advance(segment, new(OperationInputKind.Choice, Choice: 0));
                }
                Equal(CommandStatus.Completed, result.Status); Equal(true, f.Host.NeedsInput);
            }
            Equal(reprocess, entry.Values.Actions.Consumed); Equal((short)10, w.Globals.Turn);
            Equal(reprocess ? 1 : 0, f.ResumeRefreshes); Equal(reprocess ? 1 : 0, f.Saves.Count);
            Equal(reprocess ? 4 : 0, f.Events.Count(e => e == "scenario.trigger.completed"));
            f.EndPhase(); Equal(CommandStatus.Completed, f.Segment(true).Status);
            Sequence(reprocess ? new[] { 1, 2 } : [2], f.Saves); Equal(0, w.Multiplayer.ResumeEvent); f.Consumed();
        }
    }

    // F04 keeps the fallback even on inactive entry, but ordinary movement stop returns before it.
    private static void SinglePlayerRoundFallbackAndStop()
    {
        foreach (bool active in new[] { false, true })
        {
            using var f = new RoundFixture([]); var w = f.World;
            w.Globals.CivsAlive = default; w.Entities.Units.SetEnd(0); w.TurnLoopActive = active;
            Equal(CommandStatus.Completed, f.Segment().Status);
            Equal(1, f.Units.Calls.Count(c => c == "focus")); Equal(0, f.Indicators.Count);
            Equal(active, f.Host.NeedsInput); Equal(!active, f.Host.Stopped);
            if (active)
            {
                Equal(true, w.Globals.HumanPlayers.Contains(1)); f.EndPhase();
                Equal(CommandStatus.Completed, f.Segment(true).Status);
                Equal(1L, f.Host.CompletedRounds); Equal(false, w.Globals.HumanPlayers.Contains(1));
            }
            else { Equal(1, f.TimerStops); f.Runtime.PrepareNewGame(); }
            f.Consumed();
        }
        using var stopped = new RoundFixture([]);
        stopped.World.Globals.HumanPlayers = stopped.World.Globals.HumanPlayers.With(7);
        Equal(CommandStatus.Completed, stopped.Segment().Status); stopped.Host.RequestStop();
        Equal(CommandStatus.Completed, stopped.Segment().Status); Equal(true, stopped.Host.Stopped);
        Equal(1, stopped.Units.Calls.Count(c => c == "focus")); Equal(0, stopped.Saves.Count);
        Equal(0, stopped.World.Multiplayer.ResumeCiv); Equal(false, stopped.World.Globals.TransientFlags.EndOfTurn);
        Equal(true, stopped.World.Globals.HumanPlayers.Contains(7)); // Return precedes the final intersection.
        Equal(1, stopped.TimerStops); Throws<InvalidOperationException>(() => stopped.Host.BeginSegment(false));
        stopped.Runtime.PrepareNewGame(); stopped.Consumed();
    }

    // F04 report admission precedes actual AI upkeep; cosmetic failures retain that prefix and later work.
    private static void SinglePlayerRoundFailuresAndDisposal()
    {
        using var f = new RoundFixture(); var w = f.World;
        f.Cities.Data.AddUnit(1, 2, 4, new(18, 8)); f.Cities.Data.Unit(1).Orders = UnitOrder.Sleeping;
        f.Units.FailCursor = true;
        Equal(CommandStatus.Completed, f.Segment().Status); f.EndPhase();
        var done = f.Segment(true);
        Equal(CommandStatus.Failed, done.Status); Equal("ai_unit_pass_presentation_failed", done.Code);
        Sequence(new[] { 2 }, f.Saves); Equal(1L, f.Host.CompletedRounds); Equal(2, f.Units.CursorRedraws); f.Consumed();

        using var report = new RoundFixture(); w = report.World;
        var log = w.Casualties[1]; log.First = 299; log.Count = 2; log.Next = 1; log.Reported = 1;
        log.At(299) = new() { OpponentName = "First", Year = -4000 }; log.At(0) = new() { OpponentName = "Second", Year = -3999 };
        report.FailCasualties = true;
        Equal(CommandStatus.Completed, report.Segment().Status); report.EndPhase();
        done = report.Segment(true); Equal(CommandStatus.Failed, done.Status); Equal("round_presentation_failed", done.Code);
        var notice = report.Casualties.Single(); Equal(1, notice.Civilization); Equal(1, notice.NewCasualties);
        Sequence(new[] { "First", "Second" }, notice.History.Select(c => c.OpponentName));
        log.At(0).OpponentName = "Changed"; Equal("Second", notice.History[1].OpponentName);
        Sequence(new[] { 2 }, report.Saves); report.Consumed();

        using var abandoned = new RoundFixture([(0, 1)]); w = abandoned.World;
        w.Multiplayer.ResumeEvent = 1;
        using var segment = abandoned.Host.BeginSegment(false);
        Equal(CommandStatus.Pending, segment.Resume(abandoned.Context, new()).Status);
        Equal(true, w.Production.CivilizationTurnInProgress); Equal(1, abandoned.ResumeRefreshes);
        Throws<InvalidOperationException>(() => abandoned.Host.BeginSegment(false)); segment.Dispose();
        Equal(false, w.Production.CivilizationTurnInProgress); Equal(0, abandoned.Saves.Count); Equal(1, abandoned.TimerStops);
        Equal(1, w.Multiplayer.ResumeCiv); Throws<ObjectDisposedException>(() => abandoned.Host.BeginSegment(false));
        abandoned.Runtime.PrepareNewGame();
    }

    // Actual resumed tutorial, private recipient routing, player commands between scheduler segments and pin lifetime.
    private static void SinglePlayerRoundSessionCommands()
    {
        using var f = new RoundFixture([], commands: true); var runtime = f.Runtime; var w = f.World;
        w.Globals.Turn = 20; w.Globals.GameOptions.Tutorial = true; w.Globals.CivsAlive = CivilizationSet.Only(1);
        var player = SessionClient(runtime); var initiator = SessionClient(runtime, 3);
        var command = initiator.Submit(new("test.round", new([]))).Correlation.Command;
        Equal(true, runtime.AdvanceOne()); Equal(CommandStatus.AwaitingInteraction, RequiredResult(initiator, command).Status);
        var notice = RequiredInteraction(player, command); Equal(null, RequiredResult(initiator, command).Interaction);
        Equal(false, initiator.Reply(notice, 0).Accepted); Equal(false, runtime.AdvanceOne());
        Equal(true, player.Reply(notice, 0).Accepted);
        for (int i = 0; i < 30 && !RequiredResult(initiator, command).Status.Terminal(); ++i) { Equal(true, runtime.AdvanceOne()); }
        Equal(CommandStatus.Completed, RequiredResult(initiator, command).Status); Equal(true, f.Host.NeedsInput);
        Equal(false, runtime.HasPendingCommands); Throws<InvalidOperationException>(() => runtime.PrepareNewGame());
        var order = player.Submit(new("test.fortify", new([]))).Correlation.Command; Equal(true, runtime.AdvanceOne());
        Equal(CommandStatus.Completed, RequiredResult(player, order).Status); f.InputHandled = true;
        command = initiator.Submit(new("test.round", new([]))).Correlation.Command;
        for (int i = 0; i < 30 && !RequiredResult(initiator, command).Status.Terminal(); ++i) { Equal(true, runtime.AdvanceOne()); }
        Equal(CommandStatus.Completed, RequiredResult(initiator, command).Status); Equal(1L, f.Host.CompletedRounds);
        Equal(0, f.Saves.Count); Equal(0, w.Multiplayer.ResumeCiv); f.Consumed();
        f.Host.Dispose(); runtime.PrepareNewGame();
    }
}
