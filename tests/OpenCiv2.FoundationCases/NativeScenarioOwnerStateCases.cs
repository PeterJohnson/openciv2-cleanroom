using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    public static void WithRestoredNativeOwnerState(NativeScenarioOwnerState saved,
        Action<NativeScenarioOwnerRestoration, SessionRuntime> run, OwnedList<ClientIdentity>? authorizedPlayers = null)
    {
        using var fixture = new LoadedOwnerFixture();
        var restored = SinglePlayerGame.RestoreNativeScenarioOwner(saved, NativeOwnerRestoreServices(fixture), _ => { }, _ => { },
            saved.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch), authorizedPlayers: authorizedPlayers);
        using var game = restored.Game; run(restored, fixture.Candidate!);
    }
    private static NativeScenarioOwnerState RoundTripNativeOwner(NativeScenarioOwnerState saved)
    {
        byte[] bytes = NativeScenarioOwnerStateCodec.Encode(saved);
        var decoded = NativeScenarioOwnerStateCodec.Decode(bytes);
        Sequence(bytes, NativeScenarioOwnerStateCodec.Encode(decoded));
        Array.Fill(bytes, (byte)0); // Decode retains no caller-owned byte storage.
        return decoded;
    }
    private static LoadedSinglePlayerServices NativeOwnerRestoreServices(LoadedOwnerFixture fixture,
        Action<ClassicFileState>? captureFiles = null)
    {
        var load = fixture.Services.LoadGameplay;
        return fixture.Services with
        {
            Input = (_, _) => throw new InvalidOperationException("Exact owner restoration must not run F06 loading"),
            LoadGameplay = (runtime, files) => { fixture.Candidate = runtime; captureFiles?.Invoke(files); return load(runtime, files); }
        };
    }
    private static LoadedSinglePlayerServices NativeOwnerNoticeServices(LoadedSinglePlayerServices services)
    {
        var present = services.Present;
        return services with
        {
            Present = (runtime, current, recipient, gameplay) =>
        {
            runtime.RegisterCommand(new(new(1, "test.native-notice", "Emit a private fixture notice", AccessClass.Player, new([]), new([])),
                (_, _, _) => new(), _ => new TestContinuation((context, _) =>
                { context.Notify!(context.Actor.Civilization, "Retained 世界 notice"); return new(); })));
            return present(runtime, current, recipient, gameplay);
        }
        };
    }
    private static void SameNativeOwners(SessionRuntime source, SessionRuntime restored)
    {
        Sequence(NativeWorldCodec.Encode(source.World, source.Process), NativeWorldCodec.Encode(restored.World, restored.Process));
        Equal(source.GameplayRandom.Capture(), restored.GameplayRandom.Capture());
        Equal(source.PresentationRandom.Capture(), restored.PresentationRandom.Capture());
        Equal(source.CaptureSinglePlayerInput(), restored.CaptureSinglePlayerInput());
    }

    private static void NativeScenarioOwnerDecisions()
    {
        foreach (bool accepted in new[] { false, true })
        {
            using var f = new LoadedOwnerFixture(); f.Services = NativeOwnerNoticeServices(f.Services);
            List<ResolvedResource> sounds = []; using var game = StartNativeOwner(f, NativeOwnerSelection(f, sounds)); var runtime = f.Candidate!;
            Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
            Equal(CommandStatus.Completed, OwnedCommand(game, "test.native-notice").Status);
            var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All,
                [SessionRuntime.ScenarioMoney, SessionRuntime.ScenarioDialog], new ScenarioRecipient(game.Player.Identity.Participant, game.Player.Identity.Observer)));
            var money = client.Submit(ScenarioMoneyRequest(19)); Equal(true, game.AdvanceOne());
            var choice = client.Submit(ScenarioChoiceRequest(game.Player.Identity.Participant)); Equal(true, game.AdvanceOne());
            if (accepted) { Equal(true, game.Player.Reply(client.Result(choice.Correlation.Command)!.Interaction!.Id, 0).Accepted); }
            var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner()); var before = game.Player.ObserveSinglePlayer();
            var updates = game.Player.Updates(); var notices = game.Player.ObserveNotices();
            int originalSounds = sounds.Count;
            using var next = new LoadedOwnerFixture(); next.Services = NativeOwnerNoticeServices(next.Services); next.Source.Views.Clear();
            List<ResolvedResource> restoredSounds = [];
            var result = SinglePlayerGame.RestoreNativeScenarioOwner(saved, NativeOwnerRestoreServices(next), restoredSounds.Add, _ => { },
                saved.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch));
            using var restored = result.Game; var target = next.Candidate!; var scenario = result.Scenarios.Single();
            Equal(0, restoredSounds.Count); Equal(0, next.Source.Views.Count); Equal(originalSounds, sounds.Count);
            Equal(game.Player.Identity, restored.Player.Identity); Equal(client.Identity, scenario.Identity);
            Equal(before, restored.Player.ObserveSinglePlayer()); Equal(notices, restored.Player.ObserveNotices());
            Equal(updates, restored.Player.Updates()); Equal(client.Result(money.Correlation.Command), scenario.Result(money.Correlation.Command));
            SameNativeOwners(runtime, target);
            if (!accepted)
            {
                Equal(true, game.Player.Reply(client.Result(choice.Correlation.Command)!.Interaction!.Id, 0).Accepted);
                Equal(true, restored.Player.Reply(scenario.Result(choice.Correlation.Command)!.Interaction!.Id, 0).Accepted);
            }
            Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
            Equal(false, game.AdvanceOne()); Equal(false, restored.AdvanceOne());
            Equal(client.Result(choice.Correlation.Command), scenario.Result(choice.Correlation.Command));
            var sourceNext = client.Submit(ScenarioMoneyRequest(7)); var targetNext = scenario.Submit(ScenarioMoneyRequest(7));
            Equal(sourceNext, targetNext); Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
            SameNativeOwners(runtime, target);
            foreach (var owner in new[] { game, restored })
            {
                Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.EndTurn).Status);
                Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status);
            }
            Equal(game.CompletedRounds, restored.CompletedRounds); SameNativeOwners(runtime, target);
            Equal(game.Player.ObserveSinglePlayer(), restored.Player.ObserveSinglePlayer());
            Equal(false, restored.CanSaveContinuation);
        }
    }

    private static CommandId SuspendNativeRoundEvent(LoadedOwnerFixture fixture, SinglePlayerGame game, EventTrigger trigger, string text = "Checkpoint event 世界")
    {
        var world = fixture.Candidate!.World; int human = game.Player.Identity.Observer.Value;
        var entry = world.Events.Collection.At(0);
        entry.Values.Trigger = trigger; entry.Values.Turn = trigger == EventTrigger.Turn ? -1 : 0;
        entry.Values.Denominator = 1; entry.Values.Technology = -1; entry.Values.WhomCiv = human;
        entry.Values.Actions.Consumed = false; entry.Values.Actions.JustOnce = true;
        entry.Values.MoneyReceiverCiv = human; entry.Values.MoneyAmount = 7;
        entry.Strings[Event.TextBegin].Value = text;
        world.Multiplayer.ResumeEvent = 1;
        var receipt = game.Player.Submit(new(SinglePlayerSession.Advance, new([]))); Equal(CommandStatus.Pending, receipt.Status);
        for (int i = 0; i < 1000 && game.Player.Result(receipt.Correlation.Command)!.Status == CommandStatus.Pending; ++i)
        { Equal(true, game.AdvanceOne()); }
        Equal(CommandStatus.AwaitingInteraction, game.Player.Result(receipt.Correlation.Command)!.Status);
        return receipt.Correlation.Command;
    }
    private static void NativeOwnerPendingRoundEvents()
    {
        foreach (var trigger in EntryTriggers)
            foreach (bool accepted in new[] { false, true })
            {
                using var f = new LoadedOwnerFixture(); List<ResolvedResource> sounds = [];
                using var game = StartNativeOwner(f, NativeOwnerSelection(f, sounds)); var runtime = f.Candidate!;
                var scenario = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All,
                    [SessionRuntime.ScenarioMoney], new ScenarioRecipient(game.Player.Identity.Participant, game.Player.Identity.Observer)));
                var earlier = scenario.Submit(ScenarioMoneyRequest(3)); Equal(true, game.AdvanceOne());
                int gold = runtime.World.Civilizations[game.Player.Identity.Observer.Value].Gold;
                var command = SuspendNativeRoundEvent(f, game, trigger);
                var original = game.Player.Result(command)!; var prompt = original.Interaction!;
                Equal(gold + 7, runtime.World.Civilizations[game.Player.Identity.Observer.Value].Gold);
                // The supported native-owner join is distinct from standalone scenario-command capture.
                Throws<InvalidOperationException>(() => runtime.CaptureScenarioCommands());
                if (accepted) { Equal(true, game.Player.Reply(prompt.Id, 0).Accepted); }
                Equal(true, game.CanCaptureNativeScenarioOwner);
                byte[] bytes = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                Equal("OC2OWN02", System.Text.Encoding.ASCII.GetString(bytes.AsSpan(0, 8)));
                var saved = NativeScenarioOwnerStateCodec.Decode(bytes); Sequence(bytes, NativeScenarioOwnerStateCodec.Encode(saved));
                var updates = game.Player.Updates(); var before = game.Player.ObserveSinglePlayer(); int played = sounds.Count;
                using var next = new LoadedOwnerFixture(); List<ResolvedResource> restoredSounds = [];
                var result = SinglePlayerGame.RestoreNativeScenarioOwner(saved, NativeOwnerRestoreServices(next), restoredSounds.Add, _ => { },
                    saved.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch));
                using var restored = result.Game; var target = next.Candidate!;
                Equal(0, restoredSounds.Count); Equal(played, sounds.Count); Equal(true, restored.Busy); Equal(false, restored.NeedsInput);
                Equal(before, restored.Player.ObserveSinglePlayer()); Equal(game.Player.Identity, restored.Player.Identity);
                Equal(game.Player.Result(command), restored.Player.Result(command)); Equal(updates, restored.Player.Updates());
                Equal(scenario.Result(earlier.Correlation.Command), result.Scenarios.Single().Result(earlier.Correlation.Command));
                Sequence(NativeWorldCodec.Encode(runtime.World, runtime.Process), NativeWorldCodec.Encode(target.World, target.Process));
                Equal(runtime.GameplayRandom.Capture(), target.GameplayRandom.Capture());
                // Re-saving the suspended or accepted state must remain an exact continuation.
                var sourceAgain = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                var targetAgain = NativeScenarioOwnerStateCodec.Encode(RoundTripNativeOwner(restored.CaptureNativeScenarioOwner()));
                // Scenario clock origin is intentionally rebased. All owner metadata must match.
                Equal(true, NativeOwnerBlock(sourceAgain, 5).AsSpan().SequenceEqual(NativeOwnerBlock(targetAgain, 5)));
                // The desktop follows the retained command even after update delivery was drained.
                Equal(command, saved.PendingPlayerCommand!.Value);
                var panel = new SessionPanel(); panel.Bind(restored.Player); panel.Follow(saved.PendingPlayerCommand.Value);
                Equal(restored.Player.Result(command), panel.View.Command);
                if (!accepted)
                {
                    Equal(prompt, restored.Player.Result(command)!.Interaction); Equal(false, restored.AdvanceOne());
                    Equal(true, game.Player.Reply(prompt.Id, 0).Accepted); Equal(true, panel.Reply(0));
                }
                Equal(false, restored.Player.Reply(prompt.Id, 0).Accepted);
                for (int i = 0; i < 1000 && !game.Player.Result(command)!.Status.Terminal(); ++i)
                { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status);
                Equal(game.Player.Result(command), restored.Player.Result(command)); SameNativeOwners(runtime, target);
                Equal(gold + 7, target.World.Civilizations[restored.Player.Identity.Observer.Value].Gold);
                Equal(0, restoredSounds.Count); Equal(played, sounds.Count);
                Equal(4, restored.Player.Result(command)!.Committed.Count(e => e.Name == "scenario.trigger.completed"));
                byte[] settled = NativeScenarioOwnerStateCodec.Encode(restored.CaptureNativeScenarioOwner());
                Equal("OC2OWN01", System.Text.Encoding.ASCII.GetString(settled.AsSpan(0, 8)));
                Equal(null, NativeScenarioOwnerStateCodec.Decode(settled).PendingPlayerCommand);
            }
    }
    private static void NativeOwnerRoundCancellation()
    {
        foreach (bool acceptedCancel in new[] { false, true })
        {
            using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, []));
            var runtime = f.Candidate!; var command = SuspendNativeRoundEvent(f, game, EventTrigger.Turn);
            var interaction = game.Player.Result(command)!.Interaction!.Id;
            if (acceptedCancel) { Equal(true, game.Player.Cancel(command).Accepted); }
            else { game.RequestStop(); }
            var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
            using var next = new LoadedOwnerFixture();
            var result = SinglePlayerGame.RestoreNativeScenarioOwner(saved, NativeOwnerRestoreServices(next), _ => { }, _ => { },
                saved.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch));
            using var restored = result.Game;
            Equal(runtime.World.TurnLoopActive, next.Candidate!.World.TurnLoopActive);
            if (!acceptedCancel)
            { game.Player.Reply(interaction, 0); restored.Player.Reply(interaction, 0); }
            for (int i = 0; i < 1000 && !game.Player.Result(command)!.Status.Terminal(); ++i)
            { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
            Equal(game.Player.Result(command), restored.Player.Result(command)); Equal(true, game.Stopped); Equal(true, restored.Stopped);
            Sequence(NativeWorldCodec.Encode(runtime.World, runtime.Process), NativeWorldCodec.Encode(next.Candidate!.World, next.Candidate.Process));
            Equal(false, restored.Player.Reply(interaction, 0).Accepted);
        }
    }
    private static void NativeScenarioOwnerFilesAndInput()
    {
        using var f = new LoadedOwnerFixture(); ClassicFileState? sourceFiles = null;
        var load = f.Services.LoadGameplay;
        f.Services = f.Services with { LoadGameplay = (runtime, files) => { sourceFiles = files; return load(runtime, files); } };
        using var game = StartNativeOwner(f, NativeOwnerSelection(f, [])); var runtime = f.Candidate!;
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        // This scenario reaches idle human input without an active unit. A real
        // rates command must still retain its accepted-input latch across restore.
        Equal(CommandStatus.Completed, DriveOwnedGame(game, game.Player, new(SinglePlayerSession.Rates,
            new([new("tax", new CommandValue.Integer(5)), new("science", new CommandValue.Integer(5))]))).Status);
        Equal(true, runtime.CaptureSinglePlayerInput().InputHandled);
        var opaque = RecordCompatibility.Find(runtime.World.Lifetime)!;
        opaque.Globals = opaque.Globals with { Retained0e = 0xbeef };
        opaque.Civilizations[4] = opaque.Civilizations[4] with { Retained1b = 0xa5 };
        opaque.Map = new(runtime.World.Map, runtime.World.Map.Tiles.ToArray().Select(t => StateConversion.ToStored(t) with { TerrainFlags = 0x30 }),
            runtime.World.Map.Regions.ToArray().Select(r => StateConversion.ToStored(r) with { Retained = new([0xa1, 0xb2]) }));
        var entry = runtime.World.Events.Collection.At(0);
        entry.SetString(5, entry.Strings[4]);
        sourceFiles!.EventBytes[entry.Identity] = new(entry, new(Enumerable.Repeat((byte)0x5a, 40)));
        sourceFiles.RememberedSubdirectory = "retained-scenario\ud800"; sourceFiles.Cursor = new(6, 8);
        var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        using var next = new LoadedOwnerFixture(); ClassicFileState? targetFiles = null;
        var result = SinglePlayerGame.RestoreNativeScenarioOwner(saved, NativeOwnerRestoreServices(next, files => targetFiles = files),
            _ => { }, _ => { }, saved.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch));
        using var restored = result.Game; var target = next.Candidate!;
        Equal(0, result.Scenarios.Count); SameNativeOwners(runtime, target);
        Equal(game.Preferences, restored.Preferences); Equal(sourceFiles.RememberedSubdirectory, targetFiles!.RememberedSubdirectory);
        Equal(sourceFiles.Cursor, targetFiles.Cursor); Equal(sourceFiles.Starts, targetFiles.Starts);
        var rebound = RecordCompatibility.Find(target.World.Lifetime)!;
        Equal((ushort)0xbeef, rebound.Globals.Retained0e); Equal((byte)0xa5, rebound.Civilizations[4].Retained1b);
        Equal(null, rebound.For(runtime.World.Lifetime)); Equal(true, rebound.Map!.BelongsTo(target.World.Map));
        Equal(false, rebound.Map.BelongsTo(runtime.World.Map));
        Equal(opaque.Map.Export(runtime.World.Map, 0), rebound.Map.Export(target.World.Map, 0));
        Equal(opaque.Map.ExportRegion(runtime.World.Map, 0), rebound.Map.ExportRegion(target.World.Map, 0));
        var targetEntry = target.World.Events.Collection.At(0);
        Equal(entry.Identity, targetEntry.Identity); Equal(true, targetEntry.Strings[4] == targetEntry.Strings[5]);
        Equal(true, targetFiles.EventBytes[targetEntry.Identity].BelongsTo(targetEntry));
        Equal(false, targetFiles.EventBytes[targetEntry.Identity].BelongsTo(entry));
        targetEntry.Strings[4].Value = "Native greeting";
        Equal("Native greeting", targetEntry.Strings[5].Value); Equal(false, entry.Strings[4].Value == "Native greeting");
        entry.Strings[4].Value = "Native greeting";
        Equal(CoreSaveStatus.Success, game.SaveClassic("source.SAV", f.Source.Storage));
        Equal(CoreSaveStatus.Success, restored.SaveClassic("restored.SAV", next.Source.Storage));
        Sequence(f.Source.Files["source.SAV"], next.Source.Files["restored.SAV"]);
        foreach (var owner in new[] { game, restored }) { Equal(CommandStatus.Completed, OwnedCommand(owner, SinglePlayerSession.Advance).Status); }
        SameNativeOwners(runtime, target);
        // Captured adapter collections do not share their source's mutable arrays/dictionaries.
        opaque.Civilizations[4] = opaque.Civilizations[4] with { Retained1b = 1 };
        sourceFiles.EventBytes.Clear(); Equal((byte)0xa5, rebound.Civilizations[4].Retained1b); Equal(1, targetFiles.EventBytes.Count);
    }

    private static void NativeScenarioOwnerAdmission()
    {
        using var f = new LoadedOwnerFixture(); using var game = StartNativeOwner(f, NativeOwnerSelection(f, [])); var runtime = f.Candidate!;
        Equal(false, game.CanCaptureNativeScenarioOwner);
        Throws<InvalidOperationException>(() => game.CaptureNativeScenarioOwner());
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(true, game.CanCaptureNativeScenarioOwner);
        var extra = game.Bind(ControllerKind.Automation);
        Equal(false, game.CanCaptureNativeScenarioOwner);
        Throws<InvalidOperationException>(() => game.CaptureNativeScenarioOwner()); game.Revoke(extra.Identity);
        using (runtime.PinWorld()) { Equal(false, game.CanCaptureNativeScenarioOwner); Throws<InvalidOperationException>(() => game.CaptureNativeScenarioOwner()); }
        var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.None,
            [SessionRuntime.ScenarioDialog], new ScenarioRecipient(game.Player.Identity.Participant, game.Player.Identity.Observer)));
        var request = ScenarioChoiceRequest(game.Player.Identity.Participant, timeout: true);
        request = request with
        {
            Arguments = new(request.Arguments.Select(v => v.Name == "spec"
            ? v with { Value = new CommandValue.Text(((CommandValue.Text)v.Value).Value.Replace("100", "60000", StringComparison.Ordinal)) } : v))
        };
        var choice = client.Submit(request); Equal(true, game.AdvanceOne()); var saved = RoundTripNativeOwner(game.CaptureNativeScenarioOwner());
        Equal(true, game.CanCaptureNativeScenarioOwner);
        byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
        using var next = new LoadedOwnerFixture(); var services = NativeOwnerRestoreServices(next); int factories = 0;
        var original = services.LoadGameplay;
        services = services with { LoadGameplay = (r, files) => { ++factories; return original(r, files); } };
        Throws<InvalidDataException>(() => SinglePlayerGame.RestoreNativeScenarioOwner(saved, services, _ => { }, _ => { }, new([]), new ManualPlatformClock(DateTimeOffset.UnixEpoch)));
        Equal(0, factories);
        next.Source.FailPresentation = true;
        Throws<IOException>(() => SinglePlayerGame.RestoreNativeScenarioOwner(saved, services, _ => { }, _ => { }, saved.Authorizations, new ManualPlatformClock(DateTimeOffset.UnixEpoch)));
        Equal(false, next.Candidate!.Active); next.Source.FailPresentation = false;
        Sequence(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture());
        Equal(CommandStatus.AwaitingInteraction, client.Result(choice.Correlation.Command)!.Status);
        var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch); clock.Advance(1000);
        var result = SinglePlayerGame.RestoreNativeScenarioOwner(saved, services, _ => { }, _ => { }, saved.Authorizations, clock);
        using var restored = result.Game; var active = result.Scenarios.Single();
        var interaction = active.Result(choice.Correlation.Command)!.Interaction!;
        Equal(true, interaction.Spec.Deadline > 1000 && interaction.Spec.Deadline <= 61000);
        var delivered = restored.Player.Updates().Last(u => u.Interaction?.Id == interaction.Id).Interaction!;
        Equal(interaction.Spec.Deadline, delivered.Spec.Deadline);
        Equal(1, next.Candidate!.ExpireInteractions(interaction.Spec.Deadline!.Value)); Equal(true, restored.AdvanceOne());
        Equal(new CommandValue.Text("TimedOut"), CommandDescriptor.Value(active.Result(choice.Correlation.Command)!.Result, "outcome"));
        Equal(false, restored.AdvanceOne());
    }
}
