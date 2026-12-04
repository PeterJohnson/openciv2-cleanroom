using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // P09 selection and F04 old-turn prefix: a checkpoint starts after earned progress.
    private static void ThroneCheckpointCore()
    {
        foreach (bool decline in new[] { false, true })
        {
            var f = new GlobalTurnFixture(); f.Palace(); f.FailPresentation = true;
            f.World.Globals.WarmingCounter = 11; f.World.Globals.PollutedTiles = 10; f.World.Civilizations[1].FutureTechs = 100;
            using var original = f.Begin(); Equal(false, original.CanCaptureThrone);
            Equal(true, original.Resume() is GlobalTurnDecision.Throne);
            var saved = original.CaptureThrone(); var world = NativeWorldCodec.Encode(f.World, f.Data.Process); var random = f.Random.Capture();
            foreach (var bad in new[] { saved with { Turn = 9 }, saved with { Upgrade = saved.Upgrade with { Progress = 9 } },
                saved with { Upgrade = saved.Upgrade with { Civilization = 2 } } })
                Throws<InvalidDataException>(() => f.Turn.RestoreThrone(bad));
            Throws<ArgumentException>(() => f.Turn.RestoreThrone(saved with { Upgrade = saved.Upgrade with { Room = new([]) } }));
            using var restored = f.Turn.RestoreThrone(saved); original.Dispose();
            Equal(saved, restored.CaptureThrone()); Equal(true, restored.Resume() is GlobalTurnDecision.Throne);
            Equal(1, restored.PresentationFailures.Count); Equal("Notice unavailable", restored.PresentationFailures[0].Message); Equal(1, f.Warnings.Count);
            Equal(true, restored.Resume(new GlobalTurnReply.Throne(new(ThroneUpgradeKind.Piece, 99))) is GlobalTurnDecision.Throne);
            BytesEqual(world, NativeWorldCodec.Encode(f.World, f.Data.Process)); Equal(random, f.Random.Capture());
            restored.Resume(new GlobalTurnReply.Throne(decline ? null : new(ThroneUpgradeKind.Piece, 0))); f.Complete(restored);
            Equal((short)3, f.World.Globals.Turn); Equal(saved.Upgrade.Progress, f.World.Civilizations[1].ThroneRoomUpgrades);
            Equal((byte)(decline ? 0 : 1), f.World.Civilizations[1].ThroneRoom[0]); Equal(false, restored.CanCaptureThrone);
            Throws<InvalidOperationException>(() => restored.CaptureThrone()); Equal(1, f.Warnings.Count);
        }
        var overlay = new ThroneFixture();
        for (int i = 0; i < 8; ++i) overlay.World.Civilizations[1].ThroneRoom[i] = 4;
        using var selection = overlay.Throne.BeginUpgrade(1)!;
        overlay.World.Civilizations[1].ThroneRoom[0] = 0;
        var state = selection.Capture(); using var retained = ThroneUpgrade.Restore(overlay.World, state);
        Equal(true, retained.Overlays); Equal(true, retained.Choices().All(c => c.Kind == ThroneUpgradeKind.Overlay));
    }

    private static void ThroneCheckpointSession()
    {
        foreach (bool decline in new[] { false, true })
        {
            var f = new GlobalTurnFixture(); f.Palace(); int reads = 0; var effects = new List<string>();
            var context = OutcomeContext(f.Data, effects);
            using var original = new GlobalTurnOperation(f.Begin(), _ => new(1), throneContent: () => { ++reads; return new("Retained intro", "Retained selection"); });
            var first = original.Resume(context, new()); var state = original.Capture();
            byte[] bytes = NativeScenarioOwnerStateCodec.EncodeThrone(state);
            var saved = NativeScenarioOwnerStateCodec.DecodeThrone(bytes); BytesEqual(bytes, NativeScenarioOwnerStateCodec.EncodeThrone(saved));
            Throws<ArgumentException>(() => NativeScenarioOwnerStateCodec.EncodeThrone(saved with { Prompt = saved.Prompt with { Prompt = "Changed" } }));
            Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.DecodeThrone(bytes.Concat(new byte[] { 0 }).ToArray()));
            using var restored = GlobalTurnOperation.Restore(f.Turn, _ => new(1), saved, throneContent: () => throw new InvalidOperationException("Must not reread"));
            original.Dispose(); effects.Clear(); var random = f.Random.Capture(); var world = NativeWorldCodec.Encode(f.World, f.Data.Process);
            Equal(first, restored.Resume(context, new())); Equal(first, restored.Resume(context, new(OperationInputKind.Choice, 99)));
            Equal(1, reads); Equal(0, effects.Count); Equal(random, f.Random.Capture()); BytesEqual(world, NativeWorldCodec.Encode(f.World, f.Data.Process));
            var done = restored.Resume(context, new(OperationInputKind.Choice, decline ? -1 : 0));
            for (int i = 0; i < 100 && !done.Status.Terminal(); ++i) done = restored.Resume(context, new());
            Equal(CommandStatus.Completed, done.Status); Equal(0, effects.Count(e => e == "throne.progress"));
            Equal(decline ? 0 : 1, effects.Count(e => e == "throne.upgraded")); Equal((short)3, f.World.Globals.Turn);
            bytes[^1] ^= 1; Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.DecodeThrone(bytes));
        }
    }

    private static CommandId OpenThroneUpgrade(SinglePlayerGame game)
    {
        var command = game.Player.Submit(new(LocalGameplaySession.EndTurn, new([]))).Correlation.Command;
        for (int i = 0; i < 2000; ++i)
        {
            var update = game.Player.Result(command)!;
            if (update.Interaction is { } prompt)
            {
                if (prompt.Spec.Prompt.StartsWith("Throne room", StringComparison.Ordinal)) return command;
                Equal(true, game.Player.Reply(prompt.Id, prompt.Spec.Choices[0]).Accepted);
            }
            else if (update.Status.Terminal()) command = game.Player.Submit(new(LocalGameplaySession.Advance, new([]))).Correlation.Command;
            game.AdvanceOne();
        }
        throw new InvalidOperationException("Throne upgrade did not arrive");
    }

    private static void ThroneCheckpointOwners()
    {
        foreach (bool native in new[] { false, true })
            foreach (bool accepted in new[] { false, true })
                foreach (int choice in new[] { -1, 0 })
                {
                    void Run(SinglePlayerGame game, SessionRuntime runtime)
                    {
                        PrepareThroneOwner(game, runtime); runtime.World.Globals.Status.Scenario = false;
                        if (native)
                        {
                            runtime.World.Globals.Status.ScenarioExport = true;
                            // Legacy classic autosaves clear ScenarioExport; this case exercises exact native owner saves.
                            runtime.World.Globals.GameOptions.Autosave = false;
                        }
                        int actor = game.Player.Identity.Observer.Value; byte piece = runtime.World.Civilizations[actor].ThroneRoom[0];
                        var id = OpenThroneUpgrade(game); var prompt = game.Player.Result(id)!.Interaction!;
                        if (accepted) Equal(true, game.Player.Reply(prompt.Id, choice).Accepted);
                        using var f = new LoadedOwnerFixture(); var services = NativeOwnerRestoreServices(f); var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch);
                        SinglePlayerGame restored;
                        if (native)
                        {
                            Equal(true, game.CanCaptureNativeScenarioOwner);
                            var bytes = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                            Equal("OC2OWN18", System.Text.Encoding.ASCII.GetString(bytes, 0, 8));
                            var saved = NativeScenarioOwnerStateCodec.Decode(bytes); BytesEqual(bytes, NativeScenarioOwnerStateCodec.Encode(saved));
                            restored = SinglePlayerGame.RestoreNativeScenarioOwner(saved, services, _ => { }, _ => { }, saved.Authorizations, clock).Game;
                        }
                        else
                        {
                            Equal(true, game.CanCaptureNativeOwner);
                            var bytes = NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner());
                            Equal("OC2ONE14", System.Text.Encoding.ASCII.GetString(bytes, 0, 8));
                            var saved = NativeSinglePlayerOwnerStateCodec.Decode(bytes); BytesEqual(bytes, NativeSinglePlayerOwnerStateCodec.Encode(saved));
                            restored = SinglePlayerGame.RestoreNativeOwner(saved, services, clock).Game;
                        }
                        using (restored)
                        {
                            SameGovernmentOwners(game, runtime, restored, f.Candidate!, id);
                            if (!accepted)
                            {
                                Equal(prompt, restored.Player.Result(id)!.Interaction);
                                Equal(true, game.Player.Reply(prompt.Id, choice).Accepted);
                                Equal(true, restored.Player.Reply(prompt.Id, choice).Accepted);
                            }
                            for (int i = 0; i < 2000 && !game.Player.Result(id)!.Status.Terminal(); ++i)
                            {
                                Equal(game.AdvanceOne(), restored.AdvanceOne());
                                if (game.Player.Result(id)!.Interaction is { } next)
                                {
                                    Equal(next, restored.Player.Result(id)!.Interaction);
                                    Equal(true, game.Player.Reply(next.Id, next.Spec.Choices[0]).Accepted);
                                    Equal(true, restored.Player.Reply(next.Id, next.Spec.Choices[0]).Accepted);
                                }
                            }
                            if (restored.Player.Result(id)!.Status != CommandStatus.Completed)
                                throw new InvalidOperationException($"Throne owner native={native}, accepted={accepted}, choice={choice}: {restored.Player.Result(id)}; source={game.Player.Result(id)}");
                            SameGovernmentOwners(game, runtime, restored, f.Candidate!, id);
                            Equal((short)1, runtime.World.Civilizations[actor].ThroneRoomUpgrades);
                            Equal((byte)(piece + (choice < 0 ? 0 : 1)), runtime.World.Civilizations[actor].ThroneRoom[0]);
                        }
                    }
                    if (native) WithNativeCouncilOwner(Run); else WithOrdinaryOwner(Run);
                }
    }
}
