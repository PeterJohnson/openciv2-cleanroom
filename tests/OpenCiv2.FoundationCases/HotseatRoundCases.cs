using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class HotseatRoundFixture : IDisposable
    {
        public RoundFixture Shared { get; }
        public HotseatRoundHost Host { get; }
        public GameState World => Shared.World;
        public int Conceals, Starts, Stops, Resets;
        public bool FailConceal;
        public Action? Revoke;
        public List<HotseatHandoffResult> Applied { get; } = [];
        public HotseatRoundFixture((int Round, int Owner)[]? upkeeps = null, bool twoHumans = false, bool commands = false)
        {
            Shared = new(upkeeps, secondHuman: twoHumans, register: commands ? runtime =>
                runtime.RegisterCommand(new(new(1, "test.hotseat-round", "Round", AccessClass.Player, new([]), HotseatRoundHost.ResultSchema),
                    (_, _, _) => new(), _ => Host!.BeginSegment(false))) : null);
            Shared.Host.Dispose();
            World.Globals.Multiplayer = GameMode.Hotseat;
            if (twoHumans) { World.Globals.HumanPlayers = World.Globals.HumanPlayers.With(2); }
            for (int c = 0; c < EntityLimits.Civilizations; ++c) { World.Multiplayer.Saved.Introduced[c] = 1; }
            var common = new SinglePlayerRoundEffects(() => ++Shared.Entered, Shared.Views.Add,
                Shared.Indicators.Add, () => ++Shared.ResumeRefreshes, Shared.Casualties.Add, _ => { }, () => ++Shared.TimerStops);
            Host = Shared.CreateHotseatHost(new(common, () =>
            {
                ++Conceals;
                if (FailConceal) { throw new IOException("Unable to conceal outgoing view"); }
                Revoke?.Invoke();
            }, Applied.Add, () => ++Starts, () => ++Stops, () => ++Resets), null);
        }
        public OperationStep Segment(bool handled = false)
        { using var segment = Host.BeginSegment(handled); return Shared.Advance(segment); }
        public void Handoff()
        {
            var pending = Host.PendingHandoff!;
            Equal(false, pending.ReadyForReply);
            pending = Host.ResumeHandoff(pending)!;
            Equal(true, pending.ReadyForReply);
            for (int i = 0; i < 4 && pending is not null; ++i)
            { pending = Host.ResumeHandoff(pending, new(true))!; }
            Equal(null, Host.PendingHandoff);
        }
        public void Dispose() { Host.Dispose(); Shared.Dispose(); }
    }

    private static void HotseatRoundResume()
    {
        using var f = new HotseatRoundFixture(); var w = f.World;
        var step = f.Segment(); Equal(CommandStatus.Completed, step.Status);
        Equal(new HotseatRoundHandoff(1, true, false, null), f.Host.PendingHandoff);
        Equal(0, f.Conceals); Equal(0, f.Shared.Saves.Count); Equal(false, f.Host.NeedsInput);
        Equal((sbyte)1, w.Globals.TurnCiv); Equal(1, w.Multiplayer.NetworkTurnCiv);
        Equal(CivilizationSet.Only(1), w.Multiplayer.HotseatParticipants);
        Throws<InvalidOperationException>(() => f.Host.BeginSegment(false));
        f.Handoff(); Equal(1, f.Conceals); Equal(1, f.Applied.Count);
        Equal(CommandStatus.Completed, f.Segment().Status); Equal(true, f.Host.NeedsInput);
        Equal(CivilizationSet.Only(1), w.Globals.HumanPlayers); Equal(1, f.Starts); Equal(0, f.Stops);
        Equal(0, f.Shared.Saves.Count); Equal((short)5, w.Entities.Cities.Storage[0].FoodBox);
        f.Shared.EndPhase(); step = f.Segment(true);
        Equal(CommandStatus.Completed, step.Status); Equal(new HotseatRoundHandoff(2, false, false, null), f.Host.PendingHandoff);
        Equal(1, f.Stops); Equal(0, w.Multiplayer.ResumeCiv); Equal(0, w.Multiplayer.ResumeEvent);
        w.Casualties[7].Count = 19; w.Casualties[7].Reported = 11;
        f.Handoff(); step = f.Segment();
        Equal(CommandStatus.Completed, step.Status); Equal(1L, f.Host.CompletedRounds);
        Equal(1, w.Multiplayer.LocalHuman); Equal(CivilizationSet.Only(1), w.Globals.HumanPlayers);
        Equal((byte)42, w.Civilizations[2].DiploRandom); Equal(1, f.Resets);
        Sequence(new[] { 2 }, f.Shared.Saves); Sequence(new[] { 1, 2 }, f.Shared.Indicators);
        Equal(19, w.Casualties[7].Count); Equal(11, w.Casualties[7].Reported); Equal(0, f.Shared.Casualties.Count);
        f.Shared.Consumed(); f.Host.Dispose(); Equal(1, f.Shared.TimerStops);
        f.Shared.Runtime.PrepareNewGame();
    }

    private static void HotseatRoundTwoHumans()
    {
        using var f = new HotseatRoundFixture(twoHumans: true); var w = f.World;
        f.Shared.Cities.Data.AddUnit(1, 2, 4, new(18, 8));
        Equal(CommandStatus.Completed, f.Segment().Status); f.Handoff();
        Equal(CommandStatus.Completed, f.Segment().Status); Equal(true, f.Host.NeedsInput);
        Equal(CivilizationSet.Only(1), w.Globals.HumanPlayers);
        Equal(CivilizationSet.Only(1).With(2), w.Multiplayer.HotseatParticipants);
        f.Shared.EndPhase(); Equal(CommandStatus.Completed, f.Segment(true).Status);
        Equal(CivilizationSet.Only(1).With(2), w.Globals.HumanPlayers);
        Equal(2, f.Host.PendingHandoff!.Civilization); Equal(true, f.Host.PendingHandoff.Human);
        f.Handoff(); f.Shared.Cities.Game.Selection.ExpectedOwner = 2;
        Equal(CommandStatus.Completed, f.Segment().Status); Equal(true, f.Host.NeedsInput);
        Equal(2, w.Multiplayer.LocalHuman); Equal((sbyte)2, w.Globals.PlayerCiv);
        Equal(CivilizationSet.Only(2), w.Globals.HumanPlayers);
        Equal(CivilizationSet.Only(1).With(2), w.Multiplayer.HotseatParticipants);
        Equal(2, f.Conceals); Equal(2, f.Applied.Count); Equal(2, f.Starts); Equal(1, f.Stops);
        // The selected timer tail remains necessary even after its live limit changes.
        w.Multiplayer.Saved.TurnTimeLimit = 0;
        f.Shared.EndPhase(); Equal(CommandStatus.Completed, f.Segment(true).Status);
        Equal(2, f.Stops); Equal(0, f.Resets); Equal(1L, f.Host.CompletedRounds);
        Equal(CivilizationSet.Only(1).With(2), w.Globals.HumanPlayers);
        Sequence(new[] { 2 }, f.Shared.Saves); f.Shared.Consumed();
    }

    private static void HotseatRoundCancelledHandoff()
    {
        using var f = new HotseatRoundFixture([]); var w = f.World;
        w.Multiplayer.Passwords.Pending[1] = true;
        w.Multiplayer.Saved.Passwords = new(Enumerable.Repeat("secret", 8));
        f.Segment(); var initial = f.Host.PendingHandoff!;
        var password = f.Host.ResumeHandoff(initial)!;
        Equal(HotseatHandoffPhase.Password, password.Decision!.Phase);
        Throws<InvalidOperationException>(() => f.Host.ResumeHandoff(initial, new(true)));
        Throws<ArgumentException>(() => f.Host.ResumeHandoff(password, new(true)));
        Equal(password, f.Host.PendingHandoff);
        var retry = f.Host.ResumeHandoff(password, new(true, "wrong"))!;
        Equal(true, retry.Decision!.IncorrectPassword);
        Throws<InvalidOperationException>(() => f.Host.ResumeHandoff(password, new(true, "secret")));
        var pass = f.Host.ResumeHandoff(retry, new(false))!;
        Equal(false, w.TurnLoopActive); Equal(HotseatHandoffPhase.PassComputer, pass.Decision!.Phase);
        Equal(null, f.Host.ResumeHandoff(pass, new(false)));
        Equal(false, f.Applied.Single().PasswordAccepted); Equal(1, w.Multiplayer.LocalHuman);
        Equal(CommandStatus.Completed, f.Segment().Status); Equal(true, f.Host.Stopped);
        Equal(CivilizationSet.Only(1), w.Globals.HumanPlayers);
        Equal(0, w.Multiplayer.ResumeCiv); Equal((short)0, w.Multiplayer.Saved.ResumeEvent);
        Equal(1, f.Starts); Equal(1, f.Stops); Equal(1, f.Shared.TimerStops);
        Equal(true, w.Multiplayer.Passwords.Pending[1]); f.Shared.Consumed();
    }

    private static void HotseatRoundAuthorityBoundary()
    {
        using var f = new HotseatRoundFixture([], commands: true);
        var runtime = f.Shared.Runtime; var outgoing = SessionClient(runtime, 1);
        var outgoingSeat = outgoing.Identity.Participant;
        var command = outgoing.Submit(new("test.hotseat-round", new([]))).Correlation.Command;
        runtime.AdvanceOne(); Equal(CommandStatus.Completed, RequiredResult(outgoing, command).Status);
        Equal(false, runtime.HasPendingCommands); Equal(0, f.Conceals);
        // Queue an old binding's second command before revocation; it must not enter the next phase.
        var queued = outgoing.Submit(new("test.hotseat-round", new([]))).Correlation.Command;
        f.Revoke = () => runtime.PrepareHotseatHandoff(outgoingSeat);
        f.Handoff(); CheckRevoked(outgoing, AccessFailure.Revoked);
        var rebound = runtime.Bind(outgoingSeat, ControllerKind.Frontend);
        Equal(CommandStatus.Completed, RequiredResult(rebound, command).Status);
        Equal(CommandStatus.Cancelled, RequiredResult(rebound, queued).Status);
        Equal("hotseat_handoff", RequiredResult(rebound, queued).Code);
        Equal(0, RequiredResult(rebound, queued).Committed.Count);
        runtime.AdvanceOne(); Equal(false, runtime.HasPendingCommands);
        Equal(0, f.Shared.Indicators.Count); Equal(false, f.Host.NeedsInput);
        Equal(CommandStatus.Completed, f.Segment().Status); Equal(true, f.Host.NeedsInput);
        f.Shared.Consumed();

        using var failure = new HotseatRoundFixture([]); failure.FailConceal = true;
        failure.Segment(); var pending = failure.Host.PendingHandoff!;
        Throws<IOException>(() => failure.Host.ResumeHandoff(pending));
        Equal(0, failure.Applied.Count); Equal(0, failure.Shared.Indicators.Count); Equal(0, failure.Shared.Saves.Count);
        Throws<ObjectDisposedException>(() => failure.Host.BeginSegment(false));
        Equal(1, failure.Shared.TimerStops); failure.Shared.Runtime.PrepareNewGame(); failure.Shared.Consumed();
    }

    private static void HotseatRoundScanAndActors()
    {
        using (var skipped = new HotseatRoundFixture([]))
        {
            skipped.World.Multiplayer.ResumeCiv = -1;
            Equal(CommandStatus.Completed, skipped.Segment().Status);
            Equal(null, skipped.Host.PendingHandoff); Equal(false, skipped.Host.NeedsInput);
            Equal(1L, skipped.Host.CompletedRounds); Equal(0, skipped.Conceals); skipped.Shared.Consumed();
        }
        using (var ai = new HotseatRoundFixture([]))
        {
            ai.World.Globals.HumanPlayers = CivilizationSet.Only(7);
            ai.World.Globals.CivsAlive = CivilizationSet.Only(2);
            ai.World.Multiplayer.ResumeCiv = 2; ai.World.Multiplayer.LocalHuman = -1;
            Equal(CommandStatus.Completed, ai.Segment().Status); ai.Handoff();
            Equal(CommandStatus.Completed, ai.Segment().Status);
            Equal(255, ai.World.Multiplayer.LocalHuman); Equal(1, ai.Resets);
            Equal(0, ai.World.Globals.HumanPlayers.Count); Equal(1L, ai.Host.CompletedRounds);
            Equal(false, ai.Host.NeedsInput); ai.Shared.Consumed();
        }
    }

    private static void HotseatBarrierPendingChoices()
    {
        using var runtime = new SessionRuntime(new(), new(853)); ParticipantId recipient = default;
        runtime.RegisterCommand(CommandDefinitionFor(_ => DecisionContinuation(recipient)));
        runtime.BeginClientSession(new()); runtime.World.Globals.Multiplayer = GameMode.Hotseat;
        var actor = SessionClient(runtime, 2); var outgoing = SessionClient(runtime, 1);
        var automation = runtime.Bind(outgoing.Identity.Participant, ControllerKind.Automation);
        recipient = outgoing.Identity.Participant;
        var command = actor.Submit(CommandRequestFor()).Correlation.Command; runtime.AdvanceOne();
        var prompt = RequiredInteraction(outgoing, command);
        Throws<InvalidOperationException>(() => runtime.PrepareHotseatHandoff(actor.Identity.Participant));
        Equal(CommandStatus.AwaitingInteraction, RequiredResult(actor, command).Status);
        Equal(-5, runtime.World.Civilizations[1].Gold);
        runtime.PrepareHotseatHandoff(recipient);
        CheckRevoked(outgoing, AccessFailure.Revoked); CheckRevoked(automation, AccessFailure.Revoked);
        Equal(CommandStatus.AwaitingInteraction, RequiredResult(actor, command).Status);
        var restored = runtime.Bind(recipient, ControllerKind.Frontend);
        Equal(prompt, RequiredInteraction(restored, command));
        Equal(true, restored.Reply(prompt, 4).Accepted);
        Throws<InvalidOperationException>(() => runtime.PrepareHotseatHandoff(recipient));
        Equal(1, restored.OwnUnits().Observation.Observer.Value);
        runtime.AdvanceOne(); Equal(CommandStatus.Completed, RequiredResult(actor, command).Status);
        Equal(2, RequiredResult(actor, command).Committed.Count); Equal(-1, runtime.World.Civilizations[1].Gold);
        runtime.PrepareHotseatHandoff(recipient); CheckRevoked(restored, AccessFailure.Revoked);

        using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, []));
        var scenarioRuntime = f.Candidate!;
        var seat = scenarioRuntime.AddParticipant(new(2)); var player = scenarioRuntime.Bind(seat, ControllerKind.Frontend);
        var scenario = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All,
            [SessionRuntime.ScenarioDialog], new ScenarioRecipient(seat, new(2))));
        var request = scenario.Submit(ScenarioChoiceRequest(seat)); scenarioRuntime.AdvanceOne();
        var privatePrompt = RequiredInteraction(player, request.Correlation.Command);
        // Exercise only the trusted authority barrier; this does not convert the SP owner to a hotseat game.
        scenarioRuntime.World.Globals.Multiplayer = GameMode.Hotseat;
        scenarioRuntime.PrepareHotseatHandoff(seat); CheckRevoked(player, AccessFailure.Revoked);
        Equal(CommandStatus.AwaitingInteraction, scenario.Result(request.Correlation.Command)!.Status);
        Equal(null, game.Player.Result(request.Correlation.Command));
        var returning = scenarioRuntime.Bind(seat, ControllerKind.Frontend);
        Equal(privatePrompt, RequiredInteraction(returning, request.Correlation.Command));
        Equal(true, returning.Reply(privatePrompt, 0).Accepted); scenarioRuntime.AdvanceOne();
        Equal(CommandStatus.Completed, scenario.Result(request.Correlation.Command)!.Status);
    }
}
