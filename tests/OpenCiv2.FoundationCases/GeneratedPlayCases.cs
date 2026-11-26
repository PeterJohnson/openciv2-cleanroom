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
            var rules = Entry.Input.Definitions;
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
            Entry.Input = Entry.Input with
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
            Entry.Players.CustomRules(new(FlatWorld: flat, NoRestart: true));
            Entry.Players.Barbarians = _ => new SetupNumericChoice.Selected(0);
            var random = new GameplayRandom(seed, "generated-play");
            var names = NamingCatalog(["First", "Second"], Enumerable.Range(0, 100).Select(i => "Town " + i).ToArray());
            Entry.Services = Entry.Services with
            {
                GenerateWorld = null,
                Generation = new(91),
                Initialize = null,
                Accelerate = null,
                Acceleration = new(names)
            };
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
        using var first = new GeneratedPlayFixture(false);
        var checkpoints = new List<byte[]>();
        void Capture() => checkpoints.Add(first.Save());
        first.ReachInput(); Capture();
        var unit = first.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
        first.Run(SinglePlayerSession.Found, new([new("unit", new CommandValue.Unit(new(unit.Slot, unit.Token)))])); Capture();
        for (int i = 0; i < 4; ++i)
        {
            first.Run(SinglePlayerSession.EndTurn); Capture();
            first.Run(SinglePlayerSession.Advance); Capture();
        }
        first.Run(SinglePlayerSession.Retire); Capture();
        Equal(first.Requests.Count, checkpoints.Count);
        Equal(true, first.Replies.Count > 0);
        // Replay exact emitted commands/replies with additional complete observation
        // reads between steps. No human policy runs in this second driver.
        using var replay = new GeneratedPlayFixture(false) { ObserveBetweenSteps = true };
        replay.ReplayReplies = new(first.Replies);
        for (int i = 0; i < first.Requests.Count; ++i)
        {
            replay.Run(first.Requests[i]);
            BytesEqual(checkpoints[i], replay.Save());
        }
        Equal(0, replay.ReplayReplies.Count);
        Equal(first.Runtime.GameplayRandom.Capture(), replay.Runtime.GameplayRandom.Capture());
        Equal(first.Runtime.PresentationRandom.Capture(), replay.Runtime.PresentationRandom.Capture());
        Sequence(first.Upkeeps, replay.Upkeeps);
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
        var saved = f.Save(); var random = f.Runtime.GameplayRandom.Capture();
        var next = f.Player.Submit(new(SinglePlayerSession.Advance, new([])));
        Equal(CommandStatus.Rejected, next.Status); Equal("session_stopped", next.Code);
        Equal(false, f.Runtime.AdvanceOne()); BytesEqual(saved, f.Save());
        Equal(random, f.Runtime.GameplayRandom.Capture());
        f.Session.Dispose(); f.Runtime.PrepareNewGame();
        Throws<AccessException>(() => f.Player.OwnCities());
        Equal(0, f.Runtime.World.Entities.Cities.End);
    }
}
