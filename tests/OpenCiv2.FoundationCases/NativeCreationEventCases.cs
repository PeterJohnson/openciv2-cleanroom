using System.Security.Cryptography;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.State;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S02 action order, U01/W03 retained contact and native owner authority/replay.
    private static void ScenarioCreationPreparedInteraction()
    {
        foreach (bool trigger in new[] { false, true })
        {
            var f = new EventFixture(); var entry = CreationDispatchEvent(f);
            entry.Values.Trigger = EventTrigger.ScenarioLoaded;
            int prepared = 0;
            InteractionSpec Intelligence(EmissaryIntelligence _)
            { ++prepared; f.World.Diplomacy.Attitude = 71; return new("Creation intelligence", new(1), null, new([0])); }
            IContinuation adapter = trigger
                ? new ScenarioTriggerOperation(f.Triggers.BeginLoaded("prepared"), c => new((ulong)c), Intelligence)
                : new ScenarioEventOperation(f.Dispatcher.Begin(entry, "prepared"), c => new((ulong)c), Intelligence);
            Equal(CommandStatus.AwaitingInteraction, adapter.Resume(f.Context(), new()).Status);
            // The core supports reply 2 independently of Session's offered-choice admission.
            var prompt = adapter.Resume(f.Context(), new(OperationInputKind.Choice, 2)).Interaction!;
            Equal(1, prepared); Equal("Creation intelligence", prompt.Prompt);
            InteractionSpec NoPreparation(EmissaryIntelligence _) => throw new InvalidOperationException("Restored intelligence was prepared again");
            IContinuation restored;
            if (adapter is ScenarioTriggerOperation scan)
            {
                var saved = scan.Capture(); adapter.Dispose();
                restored = ScenarioTriggerOperation.Restore(f.Triggers, saved, c => new((ulong)c), NoPreparation);
                Throws<ArgumentException>(() => ScenarioTriggerOperation.ValidateState(saved with
                { PreparedInteraction = prompt with { Choices = new([99]) } }));
            }
            else
            {
                var saved = ((ScenarioEventOperation)adapter).Capture(); adapter.Dispose();
                restored = ScenarioEventOperation.Restore(f.Dispatcher, saved, c => new((ulong)c), NoPreparation);
                Throws<ArgumentException>(() => ScenarioEventOperation.ValidateState(saved with
                { PreparedInteraction = prompt with { Choices = new([99]) } }));
            }
            using (restored)
            {
                Equal(prompt, restored.Resume(f.Context(), new()).Interaction);
                Equal(1, prepared); Equal(71, f.World.Diplomacy.Attitude);
                Equal(CommandStatus.AwaitingInteraction, restored.Resume(f.Context(), new(OperationInputKind.Choice, 0)).Status);
                Equal("after creation", restored.Resume(f.Context(), new(OperationInputKind.Choice, 1)).Interaction!.Prompt);
                Equal(CommandStatus.Completed, restored.Resume(f.Context(), new(OperationInputKind.Choice, 0)).Status);
                Equal(true, entry.Values.Actions.Consumed);
            }
            f.Consumed();
        }
    }

    private static void NativeOwnerCreationCheckpoints() => CreationEventOwners(false);
    private static void NativeSingleOwnerCreationCheckpoints() => CreationEventOwners(true);
    private static void CreationEventOwners(bool ordinary)
    {
        foreach (bool accepted in new[] { false, true })
            foreach (bool automation in new[] { false, true })
                foreach (int reply in new[] { -1, 1 })
                {
                    using var f = new LoadedOwnerFixture();
                    if (ordinary) f.Scenario();
                    using var game = ordinary ? f.Load().Game! : StartNativeOwner(f, NativeOwnerSelection(f, []));
                    if (ordinary) OwnedCommand(game, SinglePlayerSession.Advance);
                    var runtime = f.Candidate!; var world = runtime.World; int human = game.Player.Identity.Observer.Value;
                    for (int a = 0; a < EntityLimits.Civilizations; ++a)
                        for (int b = 0; b < EntityLimits.Civilizations; ++b)
                        {
                            world.Civilizations[a].Treaties[b] = new() { Contact = true, Peace = true };
                            world.Civilizations[a].LastContactTurn[b] = world.Globals.Turn;
                        }
                    var point = game.Player.OwnUnits().Records.First(u => world.Map.Geometry.InBounds(u.Position)
                        && !world.Map.TileAt(u.Position).Ocean).Position;
                    PrepareScenarioCreationContact(world, human, point);
                    var entry = world.Events.Collection.At(0);
                    entry.Values.Actions.CreateUnit = entry.Values.Actions.ChangeMoney = entry.Values.Actions.Text = true;
                    entry.Values.CreateOwnerCiv = human; entry.Values.CreateUnitType = 0;
                    entry.Values.CreateLocationCount = 1; entry.Values.CreateLocations[0] = point;
                    entry.Values.CreateVeteran = true;
                    OwnedList<ClientIdentity> players = automation ? new([game.Bind(ControllerKind.Automation).Identity]) : new([]);
                    int gold = world.Civilizations[human].Gold; uint token = runtime.Process.Tokens.NextUnit;
                    // Ordinary scenarios still autosave through the classic CP1252 event format.
                    var command = SuspendNativeRoundEvent(f, game, EventTrigger.Turn, ordinary ? "Checkpoint event classic" : "Checkpoint event 世界");
                    var prompt = game.Player.Result(command)!.Interaction!;
                    Equal(true, prompt.Spec.Prompt.StartsWith("Receive an emissary", StringComparison.Ordinal));
                    Equal(token + 1, runtime.Process.Tokens.NextUnit); Equal(gold, world.Civilizations[human].Gold);
                    Equal(false, entry.Values.Actions.Consumed);
                    void Answer(SinglePlayerGame owner) => Equal(true, reply < 0
                        ? owner.Player.Cancel(command).Accepted : owner.Player.Reply(prompt.Id, reply).Accepted);
                    if (accepted) Answer(game);
                    using var recording = !ordinary && !automation
                        ? game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true) : null;
                    if (ordinary)
                    {
                        byte[] bytes = NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner(players));
                        Equal("OC2ONE02", Encoding.ASCII.GetString(bytes, 0, 8));
                        var saved = NativeSinglePlayerOwnerStateCodec.Decode(bytes);
                        Sequence(bytes, NativeSinglePlayerOwnerStateCodec.Encode(saved));
                        RejectVersions(bytes, [(byte)'1'], b => NativeSinglePlayerOwnerStateCodec.Decode(b));
                        WithRestoredOrdinaryOwner(saved, (restored, target) => CheckRestored(restored.Game, target));
                    }
                    else
                    {
                        byte[] bytes = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner(players));
                        Equal("OC2OWN05", Encoding.ASCII.GetString(bytes, 0, 8));
                        var saved = RoundTripNativeOwner(NativeScenarioOwnerStateCodec.Decode(bytes));
                        RejectVersions(bytes, [(byte)'1', (byte)'2', (byte)'3', (byte)'4'], b => NativeScenarioOwnerStateCodec.Decode(b));
                        WithRestoredNativeOwnerState(saved, (restored, target) => CheckRestored(restored.Game, target), players);
                    }
                    if (recording is not null)
                        WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));

                    void CheckRestored(SinglePlayerGame restored, SessionRuntime target)
                    {
                        SameNativeReplayWorld(runtime, target);
                        Equal(game.Player.Result(command), restored.Player.Result(command));
                        if (!accepted) { Equal(false, restored.AdvanceOne()); Answer(game); Answer(restored); }
                        int texts = 0;
                        for (int step = 0; step < 1000 && !game.Player.Result(command)!.Status.Terminal(); ++step)
                        {
                            Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                            Equal(game.Player.Result(command), restored.Player.Result(command));
                            if (game.Player.Result(command)!.Interaction is { } text)
                            {
                                if (text.Spec.Prompt.Contains("Checkpoint event", StringComparison.Ordinal))
                                {
                                    ++texts; Equal(gold + 7, target.World.Civilizations[human].Gold);
                                    Equal(token + 1, target.Process.Tokens.NextUnit);
                                    Equal(false, target.World.Events.Collection.At(0).Values.Actions.Consumed);
                                    if (ordinary) NativeSinglePlayerOwnerStateCodec.Encode(restored.CaptureNativeOwner(players));
                                    else RoundTripNativeOwner(restored.CaptureNativeScenarioOwner(players));
                                }
                                Equal(true, game.Player.Reply(text.Id, text.Spec.Choices[0]).Accepted);
                                Equal(true, restored.Player.Reply(text.Id, text.Spec.Choices[0]).Accepted);
                            }
                        }
                        Equal(1, texts);
                        Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status);
                        Equal(true, target.World.Events.Collection.At(0).Values.Actions.Consumed);
                        Equal(reply < 0, restored.Stopped); SameNativeReplayWorld(runtime, target);
                    }
                }
    }
    private static void RejectVersions(byte[] bytes, byte[] versions, Func<byte[], object> decode)
    {
        foreach (byte version in versions)
        {
            var bad = (byte[])bytes.Clone(); bad[7] = version;
            SHA256.HashData(bad.AsSpan(0, bad.Length - 32)).CopyTo(bad, bad.Length - 32);
            Throws<InvalidDataException>(() => decode(bad));
        }
        var corrupt = (byte[])bytes.Clone(); int contact = corrupt.AsSpan().IndexOf("OC2CON01"u8);
        Equal(true, contact > 0); corrupt[contact + 10] ^= 1;
        SHA256.HashData(corrupt.AsSpan(0, corrupt.Length - 32)).CopyTo(corrupt, corrupt.Length - 32);
        Throws<InvalidDataException>(() => decode(corrupt));
    }
}
