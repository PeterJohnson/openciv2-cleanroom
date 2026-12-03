using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private sealed class HotseatRoundFixture : IDisposable
    {
        public RoundFixture Shared { get; }
        public HotseatRoundHost Host { get; private set; }
        private readonly HotseatRoundEffects effects;
        public GameState World => Shared.World;
        public int Conceals, Starts, Stops, Resets;
        public bool FailConceal;
        public Action? Revoke;
        public List<HotseatHandoffResult> Applied { get; } = [];
        public HotseatRoundFixture((int Round, int Owner)[]? upkeeps = null, bool twoHumans = false, bool commands = false, byte? incomingSavedActor = null)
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
            effects = new(common, () =>
            {
                ++Conceals;
                if (FailConceal) { throw new IOException("Unable to conceal outgoing view"); }
                Revoke?.Invoke();
            }, Applied.Add, () => ++Starts, () => ++Stops, () => ++Resets);
            Host = Shared.CreateHotseatHost(effects, incomingSavedActor);
        }
        public IContinuation RestoreEvent(HotseatRoundEventState saved)
        {
            Host.Dispose();
            Host = Shared.CreateHotseatHost(effects, null);
            return Host.RestoreEvent(saved);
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

    private static void HotseatRoundEventCheckpoint()
    {
        foreach (bool handled in new[] { false, true })
        {
            using var f = new HotseatRoundFixture([], incomingSavedActor: handled ? (byte)7 : null); var w = f.World;
            w.Multiplayer.ResumeEvent = 1; w.Events.Loaded = true;
            var entry = f.Shared.Cities.Game.F.Life.Diplomacy.Events.Text("Hotseat round event");
            entry.Values.Trigger = EventTrigger.Turn; entry.Values.Turn = -1;
            entry.Values.Actions.JustOnce = entry.Values.Actions.ChangeMoney = true;
            entry.Values.MoneyReceiverCiv = 1; entry.Values.MoneyAmount = 7;
            int gold = w.Civilizations[1].Gold;
            Equal(false, f.Host.CanCaptureEvent); Throws<InvalidOperationException>(() => f.Host.CaptureEvent());
            using var initial = f.Host.BeginSegment(handled);
            var pending = f.Shared.Advance(initial); Equal(CommandStatus.AwaitingInteraction, pending.Status);
            var saved = f.Host.CaptureEvent(); Equal(handled, saved.InputHandled); Equal(0L, saved.CompletedRounds); Equal(handled ? (byte?)7 : null, saved.SavedActor);
            Equal(gold + 7, w.Civilizations[1].Gold); Equal(1, f.Shared.Entered); Equal(0, f.Conceals); Equal(0, f.Starts);
            Throws<InvalidOperationException>(() => f.Host.RestoreEvent(saved));
            w.Multiplayer.ResumeEvent = 0; w.Events.Loaded = false;
            w.Events.Collection.Restore(w.Events.Collection.Capture());
            initial.Dispose();
            var before = NativeWorldCodec.Encode(w, f.Shared.Runtime.Process);
            var effects = new HotseatRoundEffects(new(() => { }, _ => { }, _ => { }, () => { }, _ => { }, _ => { }, () => { }),
                () => { }, _ => { }, () => { }, () => { }, () => { });
            using var unused = f.Shared.CreateHotseatHost(effects, null);
            foreach (var bad in new[]
            {
                saved with { CompletedRounds = -1 }, saved with { CompletedRounds = 1 },
                saved with { Civilization = 8 }, saved with { Failure = null! },
                saved with { Entry = saved.Entry! with { Call = "different" } }
            }) { Throws<ArgumentException>(() => unused.RestoreEvent(bad)); }
            using var restored = f.RestoreEvent(saved);
            Sequence(before, NativeWorldCodec.Encode(w, f.Shared.Runtime.Process));
            Equal(saved, f.Host.CaptureEvent());
            Equal(1, f.Shared.Entered); Equal(0, f.Conceals); Equal(0, f.Starts); Equal(0, f.Applied.Count);
            Equal(pending.Interaction, f.Shared.Advance(restored).Interaction);
            Equal(CommandStatus.Completed, f.Shared.Advance(restored, AcknowledgeOutcome).Status);
            Equal(new HotseatRoundHandoff(1, true, false, null), f.Host.PendingHandoff);
            Equal(false, f.Host.CanCaptureEvent); Throws<InvalidOperationException>(() => f.Host.CaptureEvent());
            Equal(gold + 7, w.Civilizations[1].Gold); Equal(1, f.Shared.Entered); Equal((short)10, w.Globals.Turn);
            Equal(4, f.Shared.Events.Count(e => e == "scenario.trigger.completed"));
            Equal(true, w.Events.Collection.At(0).Values.Actions.Consumed);
            restored.Dispose(); f.Handoff(); Equal(1, f.Conceals); Equal(1, f.Applied.Count);
            Equal(CommandStatus.Completed, f.Segment().Status); Equal(true, f.Host.NeedsInput); Equal(1, f.Starts);
            f.Shared.Consumed();
        }
    }

    private static CommandUpdate PumpHotseat(HotseatRoundFixture fixture, CommandId command)
    {
        for (int i = 0; i < 300; ++i)
        {
            var result = fixture.Host.SegmentResult(command)!;
            if (result.Status != CommandStatus.Pending) { return result; }
            Equal(true, fixture.Shared.Runtime.AdvanceOne());
        }
        throw new Exception("Hotseat segment did not yield");
    }

    // N04 owner execution has no player actor, even across the AI's local-human sentinel.
    private static void HotseatHostExecution()
    {
        using var f = new HotseatRoundFixture(); var runtime = f.Shared.Runtime;
        var seat = runtime.AddParticipant(new(1));
        var first = f.Host.SubmitSegment(seat).Correlation.Command;
        Equal(0, f.Shared.Entered); Equal(0, f.Conceals);
        Throws<InvalidOperationException>(() => f.Host.SubmitSegment(seat));
        Throws<InvalidOperationException>(() => f.Host.BeginSegment(false));
        Equal(CommandStatus.Completed, PumpHotseat(f, first).Status);
        f.Handoff();
        var human = f.Host.SubmitSegment(seat).Correlation.Command;
        Equal(CommandStatus.Completed, PumpHotseat(f, human).Status); Equal(true, f.Host.NeedsInput);
        // No controller existed during entry or upkeep. A later frontend acquires only
        // its observations and addressed choices, never the round's result/effect stream.
        var player = runtime.Bind(seat, ControllerKind.Frontend);
        Equal(null, player.Result(first)); Equal(null, player.Result(human)); Equal(0, player.Updates().Count);
        Equal(false, player.Cancel(human).Accepted);
        Equal("command_not_available", player.Submit(new("host.hotseat-round", new([]))).Code);
        f.Shared.EndPhase();
        var ending = f.Host.SubmitSegment(seat, true).Correlation.Command;
        Equal(CommandStatus.Completed, PumpHotseat(f, ending).Status);
        f.Revoke = () => runtime.PrepareHotseatHandoff(seat);
        f.Handoff(); CheckRevoked(player, AccessFailure.Revoked);
        var ai = f.Host.SubmitSegment(seat).Correlation.Command;
        Equal(CommandStatus.Completed, PumpHotseat(f, ai).Status);
        Equal(1L, f.Host.CompletedRounds); Equal(1, f.World.Multiplayer.LocalHuman);
        Equal((byte)42, f.World.Civilizations[2].DiploRandom); Equal(1, f.Resets);
        Equal(true, runtime.RetireCommand(first)); Equal(null, f.Host.SegmentResult(first));
        f.Shared.Consumed();
    }

    private static void HotseatHostPrivateNotice()
    {
        using var f = new HotseatRoundFixture([], commands: true); var runtime = f.Shared.Runtime;
        f.World.Globals.Year = checked((short)GameplayContent.Builtin.Values.Calendar.WarningYear);
        var seat = runtime.AddParticipant(new(1)); var otherSeat = runtime.AddParticipant(new(2));
        var other = runtime.Bind(otherSeat, ControllerKind.Frontend);
        var command = f.Host.SubmitSegment(seat).Correlation.Command;
        var pending = PumpHotseat(f, command);
        Equal(CommandStatus.AwaitingInteraction, pending.Status); Equal(seat, pending.Interaction!.Recipient);
        Equal(1, pending.Committed.Count); Equal("game.retirement.warning", pending.Committed[0].Name);
        Equal(null, other.Result(command)); Equal(0, other.Updates().Count);
        Equal(false, other.Reply(pending.Interaction.Id, 0).Accepted);
        Equal("decision_or_command_pending", other.Submit(new("test.hotseat-round", new([]))).Code);
        var player = runtime.Bind(seat, ControllerKind.Frontend);
        var visible = RequiredResult(player, command);
        Equal(pending.Interaction, visible.Interaction); Equal(0, visible.Committed.Count); Equal(0, visible.Result.Count);
        Equal(false, player.Cancel(command).Accepted);
        runtime.PrepareHotseatHandoff(seat); CheckRevoked(player, AccessFailure.Revoked);
        Equal(CommandStatus.AwaitingInteraction, f.Host.SegmentResult(command)!.Status);
        var returning = runtime.Bind(seat, ControllerKind.Frontend);
        Equal(pending.Interaction.Id, RequiredInteraction(returning, command));
        Equal(true, returning.Reply(pending.Interaction.Id, 0).Accepted);
        Throws<InvalidOperationException>(() => runtime.PrepareHotseatHandoff(seat));
        Equal(CommandStatus.Completed, PumpHotseat(f, command).Status);
        Equal(null, returning.Result(command)); Equal(1, f.Host.SegmentResult(command)!.Committed.Count);
        Equal(true, returning.Updates().All(update => update.Committed.Count == 0 && update.Result.Count == 0));
        Equal(0, other.Updates().Count); Equal(1, f.Host.PendingHandoff!.Civilization);
        f.Shared.Consumed();
    }

    private static void HotseatHostRecipientLifetime()
    {
        foreach (bool beforePrompt in new[] { true, false })
        {
            using var f = new HotseatRoundFixture([]); var runtime = f.Shared.Runtime;
            f.World.Globals.Year = checked((short)GameplayContent.Builtin.Values.Calendar.WarningYear);
            var seat = runtime.AddParticipant(new(1));
            Throws<ArgumentException>(() => f.Host.SubmitSegment(new(999)));
            var command = f.Host.SubmitSegment(seat).Correlation.Command;
            if (!beforePrompt) { Equal(CommandStatus.AwaitingInteraction, PumpHotseat(f, command).Status); }
            runtime.ReassignParticipant(seat, new(2));
            var replacement = runtime.Bind(seat, ControllerKind.Frontend);
            Equal(null, replacement.Result(command)); Equal(0, replacement.Updates().Count);
            var result = PumpHotseat(f, command);
            Equal(beforePrompt ? CommandStatus.Failed : CommandStatus.Completed, result.Status);
            Equal(beforePrompt ? "invalid_operation_step" : "", result.Code);
            Equal(null, replacement.Result(command)); Equal(0, replacement.Updates().Count);
            Equal(1, result.Committed.Count); Equal(1, f.Shared.TimerStops);
            if (beforePrompt) { Throws<ObjectDisposedException>(() => f.Host.BeginSegment(false)); }
            else { Equal(true, f.Host.Stopped); }
            f.Shared.Consumed();
        }
    }

    private static void HotseatHostScenarioChoice()
    {
        using var f = new HotseatRoundFixture([]); var runtime = f.Shared.Runtime; var world = f.World;
        var first = runtime.AddParticipant(new(1)); var second = runtime.AddParticipant(new(2));
        world.Multiplayer.ResumeEvent = 1; world.Events.Loaded = true;
        var entry = f.Shared.Cities.Game.F.Life.Diplomacy.Events.Text("Private turn event");
        entry.Values.Trigger = EventTrigger.Turn; entry.Values.Turn = -1;
        entry.Values.Actions.JustOnce = entry.Values.Actions.ChangeMoney = true;
        entry.Values.MoneyReceiverCiv = 1; entry.Values.MoneyAmount = 7;
        int gold = world.Civilizations[1].Gold;
        // S02's explicit local recipient overrides the default round notice seat.
        var command = f.Host.SubmitSegment(second).Correlation.Command;
        var pending = PumpHotseat(f, command);
        Equal(CommandStatus.AwaitingInteraction, pending.Status); Equal(first, pending.Interaction!.Recipient);
        Equal(gold + 7, world.Civilizations[1].Gold); Equal(false, entry.Values.Actions.Consumed);
        var other = runtime.Bind(second, ControllerKind.Frontend);
        Equal(null, other.Result(command)); Equal(false, other.Reply(pending.Interaction.Id, 0).Accepted);
        var player = runtime.Bind(first, ControllerKind.Frontend);
        Equal(0, RequiredResult(player, command).Committed.Count);
        Equal(true, player.Reply(pending.Interaction.Id, 0).Accepted);
        Equal(CommandStatus.Completed, PumpHotseat(f, command).Status);
        Equal(true, entry.Values.Actions.Consumed); Equal(gold + 7, world.Civilizations[1].Gold);
        Equal(4, f.Host.SegmentResult(command)!.Committed.Count(effect => effect.Name == "scenario.trigger.completed"));
        Equal(null, player.Result(command)); Equal(null, other.Result(command));
        Equal(1, f.Host.PendingHandoff!.Civilization); f.Shared.Consumed();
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
