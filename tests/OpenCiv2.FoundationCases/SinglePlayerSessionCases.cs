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
    private sealed class PlaySessionFixture : IDisposable
    {
        public SessionRuntime Runtime { get; } = new(new(), new(814));
        public CityPassFixture F { get; }
        public LocalGameplaySession Session { get; }
        public IPlayerClient Player { get; set; } = null!;
        public IPlayerClient Other { get; } = null!;
        public ParticipantId FirstSeat { get; }
        public ParticipantId SecondSeat { get; }
        public List<int> Saved { get; } = [];
        public List<HumanTurnView> Views { get; } = [];
        public List<CityTarget> CompletedCities { get; } = [];
        public SinglePlayerGameplayPresentation Presentation { get; private set; } = null!;
        public int TimerStops;
        public List<CaptureCityVisit> CityVisits { get; } = [];
        public bool FailSave;
        public bool UnrestrictedReports;
        public BufferedPreferenceWriter Preferences { get; } = new();
        public RateDecisionPreferences RateChoices { get; } = new();
        public GameState World => Runtime.World;
        public PlaySessionFixture((int Round, int Owner)[]? upkeeps = null, Action<CityPassFixture>? prepare = null,
            GameplayValues? values = null, IPreferenceWriter? preferences = null,
            Action<SessionRuntime>? register = null, Func<SinglePlayerRoundEffects, HotseatRoundEffects>? hotseat = null,
            bool secondHuman = false, HallOfFame? hall = null, Action<SessionRuntime>? beforeSession = null,
            HotseatInputState? restoredHotseatInput = null, Func<OpenCiv2.Formats.Content.NativeCouncilCatalog?>? councilContent = null, Func<IProductionAdviceText?>? adviceContent = null, Func<ProductionTextKind, ProductionTextValues, string>? productionText = null, Func<SpaceshipTextKind, SpaceshipTextValues, string>? spaceshipText = null)
        {
            List<Choice> choices = [];
            foreach (var (round, owner) in upkeeps ?? [(0, 2)])
            {
                string prefix = $"play/round/{round}/civilization/{owner}/upkeep";
                choices.Add(Choice.Create(new("V04.turn-random", prefix + "/politics"), new SamplingLaw.PrimaryModulo(100), ChoiceCode.Primary(42)));
                choices.Add(Choice.Create(new("V04.turn-senate", prefix + "/politics"), new SamplingLaw.PrimaryModulo(3), ChoiceCode.Primary(1)));
                if (owner == 2 && secondHuman)
                { choices.Add(Choice.Create(new("W05.city-risk", prefix + "/cities/city/1/maintenance"), new SamplingLaw.PrimaryModulo(256), ChoiceCode.Primary(255))); }
                if (owner == 1)
                {
                    foreach (int city in new[] { 2, 0 })
                    { choices.Add(Choice.Create(new("W05.city-risk", prefix + $"/cities/city/{city}/maintenance"), new SamplingLaw.PrimaryModulo(256), ChoiceCode.Primary(255))); }
                }
            }
            F = new(maintenance: [], data: new(Runtime.Process, World), additional: choices);
            var w = World; var rules = F.Data.Rules;
            w.Globals.Multiplayer = hotseat is null ? GameMode.SinglePlayer : GameMode.Hotseat; w.TurnLoopActive = true; w.MovementMode = MovementMode.MoveUnits;
            w.Multiplayer.ResumeCiv = w.Multiplayer.Saved.ResumeCiv = 1;
            w.Multiplayer.ResumeEvent = 0; w.Multiplayer.Saved.ResumeEvent = -9;
            w.Multiplayer.Saved.TurnTimeLimit = 1999;
            w.Globals.FirstLaunchTurn = -1; w.Globals.NextHistoryTurn = short.MaxValue;
            w.Globals.BarbarianActivity = 0; w.Globals.GameOptions = default; w.Globals.Year = -3000;
            rules.Units[4] = rules.Units[4] with { Movement = 9 };
            rules.Units[UnitTypeIds.Armor] = rules.Units[4] with { Prerequisite = (AdvanceReference)AdvanceIds.MobileWarfare };
            for (int owner = 0; owner < EntityLimits.Civilizations; ++owner)
            {
                w.Civilizations[owner].Government = Government.Monarchy;
                foreach (ref byte policy in w.Civilizations[owner].ContinentPolicy) { policy = 5; }
            }
            F.Data.AddUnit(0, 1, 4, new(8, 8));
            w.UnitTotals[1] = 1; w.Civilizations[1].UnitsActive[4] = 1; w.Civilizations[1].MilitaryCount = 1;
            if (secondHuman) { w.Globals.HumanPlayers = w.Globals.HumanPlayers.With(2); }
            prepare?.Invoke(F);
            var text = new ClassicTextInput(); text.Files["scenario/CITY.TXT"] = "@BARBARIANS\n1\nPay the ransom\n";
            register?.Invoke(Runtime);
            SinglePlayerSessionPresentation Present(Func<OperationContext> current)
            {
                Presentation = new(current, () => w.Multiplayer.LocalHuman, _ => 197,
                    _ => throw new InvalidOperationException("Unexpected targeting"), () => { });
                var city = Presentation.Cities(() => false, (target, _) => CompletedCities.Add(target), _ => { }, _ => { });
                var units = new SinglePlayerUnitExecutionPresentation(current, () => w.Multiplayer.LocalHuman, () => null, () => { }, _ => { });
                return new(Presentation, city, units,
                    Presentation.Turns.Civilization((_, _) => null, (_, owner) =>
                    { Saved.Add(owner); if (FailSave) { throw new IOException("Storage unavailable"); } }),
                    Presentation.Turns.Rounds(() => { }, Views.Add, _ => { }, () => { }, _ => { }, () => ++TimerStops),
                    () => new(new(8, 8), null), _ => throw new InvalidOperationException("Unexpected visit"),
                    _ => throw new InvalidOperationException("Unexpected intelligence"),
                    visit =>
                    {
                        CityVisits.Add(visit);
                        return new("City: " + visit.Name, new((ulong)visit.Owner), new CommandValue.City(visit.City), new([0]))
                        { Options = new([new(0, "Close city")]) };
                    }, _ => throw new InvalidOperationException("Unexpected hut"))
                { UnrestrictedReports = () => UnrestrictedReports };
            }
            var content = F.Game.Content with { Values = values ?? F.Game.Content.Values, Council = councilContent ?? (() => null), ProductionAdvice = adviceContent ?? (() => null), ProductionText = productionText, SpaceshipText = spaceshipText };
            var ransom = new ClassicRansomText(text.Reader());
            beforeSession?.Invoke(Runtime);
            Session = hotseat is null
                ? new SinglePlayerSession(Runtime, F.Game.F.Life.Random, new(3, "play"), content, F.Game.F.F.Inputs,
                    ransom, Present, c => new((ulong)c), preferences ?? Preferences, RateChoices, hall ?? new(new BufferedHallStorage()), 0, "play")
                : new HotseatSession(Runtime, F.Game.F.Life.Random, new(3, "play"), content, F.Game.F.F.Inputs,
                    ransom, Present, hotseat, c => new((ulong)c), preferences ?? Preferences, RateChoices, hall ?? new(new BufferedHallStorage()), "play",
                    restoredInput: restoredHotseatInput);
            if (hotseat is null)
            {
                Player = SessionClient(Runtime); Other = SessionClient(Runtime, 2);
                FirstSeat = Player.Identity.Participant; SecondSeat = Other.Identity.Participant;
            }
            else
            {
                FirstSeat = Runtime.AddParticipant(new(1)); SecondSeat = Runtime.AddParticipant(new(2));
            }
        }
        public CommandRequest UnitRequest(string name, int slot = 0, int? direction = null) => new(name,
            new([new("unit", new CommandValue.Unit(new(new((ushort)slot), F.Data.Unit(slot).Token))),
                .. direction is { } d ? new[] { new NamedValue("direction", new CommandValue.Integer(d)) } : []]));
        public CommandUpdate Run(string name) => Run(new CommandRequest(name, new([])));
        public CommandUpdate Run(CommandRequest request)
        {
            var admitted = Player.Submit(request);
            if (admitted.Status == CommandStatus.Rejected) { return admitted; }
            return Drive(admitted.Correlation.Command);
        }
        public CommandUpdate Drive(CommandId command)
        {
            for (int i = 0; i < 300; ++i)
            {
                var update = RequiredResult(Player, command);
                if (update.Status.Terminal() || update.Status == CommandStatus.AwaitingInteraction) { return update; }
                Equal(true, Runtime.AdvanceOne());
            }
            throw new InvalidOperationException("Session did not reach a decision or boundary");
        }
        public void Done() { F.Game.F.Consumed(); Throws<InvalidOperationException>(Presentation.Turns.Publish); }
        public void Dispose() { Session.Dispose(); Runtime.Dispose(); }
    }

    // Complete service construction, real commands at the retained input boundary, AI upkeep, then a fresh full round.
    private static void SinglePlayerSessionCommandsAndRounds()
    {
        using var f = new PlaySessionFixture([(0, 2), (1, 1), (1, 2)]); var w = f.World;
        Equal(null, f.Player.ObserveLocalPlay()); // The authored Alder Valley projection cannot describe this world.
        Equal(2, f.Player.OwnCities().Records.Count); Equal(1, f.Other.OwnCities().Records.Count);
        Equal("player_input_required", f.Run(f.UnitRequest(SinglePlayerSession.Select)).Code);
        Equal("local_player_required", f.Other.Submit(new(SinglePlayerSession.Advance, new([]))).Code);
        Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Advance).Status); Equal(true, f.Session.NeedsInput);
        Equal(new HumanTurnView(1, true, 1), f.Views.Single()); Equal((short)10, w.Globals.Turn); Equal(0, f.Saved.Count);
        Throws<InvalidOperationException>(() => f.Runtime.PrepareNewGame());
        Equal(CommandStatus.Completed, f.Run(f.UnitRequest(SinglePlayerSession.Select)).Status);
        Equal(CommandStatus.Completed, f.Run(f.UnitRequest(PlayerMovementCommands.Move, direction: 1)).Status);
        Equal(new MapPoint(10, 8), f.F.Data.Unit(0).Position);
        Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Advance).Status); Equal(true, f.Session.NeedsInput);
        Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.EndTurn).Status); Equal(1L, f.Session.CompletedRounds);
        Sequence(new[] { 2 }, f.Saved); Equal(0, w.Multiplayer.ResumeCiv); Equal((short)0, w.Multiplayer.Saved.ResumeEvent);
        Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Advance).Status); Equal((short)11, w.Globals.Turn);
        Equal(true, f.Session.NeedsInput); Sequence(new[] { 2, 1 }, f.Saved);
        Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.EndTurn).Status); Equal(2L, f.Session.CompletedRounds);
        Sequence(new[] { 2, 1, 2 }, f.Saved); Equal(2, f.CompletedCities.Count); f.Done();
        f.Session.Dispose(); Equal(1, f.TimerStops); f.Runtime.PrepareNewGame();
    }

    // Execution-time admission rejects stale unit tokens and local-seat changes without admitting gameplay.
    private static void SinglePlayerSessionAdmissionRecheck()
    {
        using var f = new PlaySessionFixture([]); Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Advance).Status);
        var move = f.UnitRequest(PlayerMovementCommands.Move, direction: 1);
        var id = f.Player.Submit(move).Correlation.Command;
        f.F.Data.Unit(0).Token = new(9999);
        Equal("unit_not_available", f.Drive(id).Code); Equal(new MapPoint(8, 8), f.F.Data.Unit(0).Position);
        Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Advance).Status); Equal(true, f.Session.NeedsInput);
        id = f.Player.Submit(new(SinglePlayerSession.EndTurn, new([]))).Correlation.Command;
        f.World.Multiplayer.LocalHuman = 2;
        Equal("local_player_required", f.Drive(id).Code); Equal((byte)0, f.F.Data.Unit(0).MovesUsed);
        f.World.Multiplayer.LocalHuman = 1; f.Session.RequestStop();
        Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Advance).Status); Equal(true, f.Session.Stopped);
        Equal("session_stopped", f.Run(SinglePlayerSession.Advance).Code); f.Runtime.PrepareNewGame(); f.Done();
    }

    // Retained actual F04 tutorial replies remain private and do not expose the borrowed context between resumes.
    // F04 cooperative session ownership / U01 host traversal guard. Ordinary work
    // across commands and retained replies must not consume a lifetime game allowance.
    private static void SinglePlayerSessionStackSlices()
    {
        using var f = new PlaySessionFixture([]);
        Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Advance).Status);
        f.World.Entities.Units.SetEnd(EntityLimits.Units);
        f.World.UnitStacks.AnimationActive = false;
        void Scan()
        {
            // A full sparse pool makes each absent-tile query consume 2048 steps.
            for (int i = 0; i < 1800; ++i)
            { Equal(-1, f.Session.Gameplay.Stacks.FirstAt(new(0, 0))); }
        }
        for (int i = 0; i < 3; ++i)
        {
            Scan();
            Equal(CommandStatus.Completed, f.Run(f.UnitRequest(SinglePlayerSession.Select)).Status);
        }
        var score = f.Run(SinglePlayerSession.ViewScore);
        Equal(CommandStatus.AwaitingInteraction, score.Status);
        Scan();
        Equal(true, f.Player.Reply(RequiredInteraction(f.Player, score.Correlation.Command), 0).Accepted);
        Equal(CommandStatus.Completed, f.Drive(score.Correlation.Command).Status);
        Scan();
        // Replenishment does not make one uninterrupted traversal unlimited.
        Throws<StackResourceStop>(Scan);
    }

    private static void SinglePlayerSessionRetainedNotices()
    {
        using var f = new PlaySessionFixture([]); var w = f.World;
        w.Globals.GameOptions.Tutorial = true; w.Globals.Turn = 20; w.Globals.CivsAlive = CivilizationSet.Only(1);
        var result = f.Run(SinglePlayerSession.Advance); Equal(CommandStatus.AwaitingInteraction, result.Status);
        var interaction = RequiredInteraction(f.Player, result.Correlation.Command);
        Equal(false, f.Other.Reply(interaction, 0).Accepted); Equal(false, f.Runtime.AdvanceOne());
        Throws<InvalidOperationException>(f.Presentation.Turns.Publish);
        Throws<InvalidOperationException>(() => f.Runtime.PrepareNewGame());
        Equal(true, f.Player.Reply(interaction, 0).Accepted);
        Equal(CommandStatus.Completed, f.Drive(result.Correlation.Command).Status); Equal(true, f.Session.NeedsInput);
        Equal(false, f.Player.Reply(interaction, 0).Accepted); f.Done();
    }

    // Storage failure preserves the completed civilization prefix and releases the failed round's pin on disposal.
    private static void SinglePlayerSessionFailureAndStop()
    {
        using var f = new PlaySessionFixture(); Equal(CommandStatus.Completed, f.Run(SinglePlayerSession.Advance).Status);
        f.FailSave = true;
        Equal(CommandStatus.Failed, f.Run(SinglePlayerSession.EndTurn).Status);
        Sequence(new[] { 2 }, f.Saved); Equal((byte)42, f.World.Civilizations[2].DiploRandom);
        Equal(false, f.World.Production.CivilizationTurnInProgress); Equal(0L, f.Session.CompletedRounds); f.Done();
        Equal(true, f.Session.Stopped); Equal("session_stopped", f.Run(SinglePlayerSession.Advance).Code);
        f.Session.Dispose(); Equal(1, f.TimerStops); f.Runtime.PrepareNewGame();
    }
}
