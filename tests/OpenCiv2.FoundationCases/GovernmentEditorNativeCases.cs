using System.Buffers.Binary;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 §3 / V02 §5: actual government/rate children, retained private inputs and owner holds.
    private static readonly int[] GovernmentNavigation = [5, 5, 3, 2, 6, 3, 4, 4, 0, 1];
    private static CommandId SubmitGovernment(SinglePlayerGame game)
    {
        Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var update = game.Editor.SubmitGovernmentSelection(new(game.Editor.InspectCivilizations()!.Revision, game.Player.Identity.Observer));
        Equal(CommandStatus.Pending, update.Status); return update.Correlation.Command;
    }
    private static void RestoreGovernmentOwner(SinglePlayerGame game, bool ordinary, OwnedList<ClientIdentity> players,
        Action<SinglePlayerGame, SessionRuntime, OwnedList<IPlayerClient>> run, bool failPreferences = false)
    {
        using var f = new LoadedOwnerFixture();
        if (failPreferences) f.Services = f.Services with { Preferences = new FailedRatePreferences() };
        var services = NativeOwnerRestoreServices(f);
        var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch);
        if (ordinary)
        {
            Equal(true, game.CanCaptureNativeOwnerWithPlayers(players));
            var bytes = NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner(players));
            Equal("OC2ONE06", Encoding.ASCII.GetString(bytes, 0, 8));
            var decoded = NativeSinglePlayerOwnerStateCodec.Decode(bytes);
            BytesEqual(bytes, NativeSinglePlayerOwnerStateCodec.Encode(decoded));
            var updates = game.Player.Updates();
            var restored = SinglePlayerGame.RestoreNativeOwner(decoded, services, clock, players);
            using var candidate = restored.Game;
            Equal(updates, candidate.Player.Updates()); run(candidate, f.Candidate!, restored.Players);
        }
        else
        {
            Equal(true, game.CanCaptureNativeScenarioOwnerWithPlayers(players));
            var bytes = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner(players));
            Equal("OC2OWN09", Encoding.ASCII.GetString(bytes, 0, 8));
            var decoded = NativeScenarioOwnerStateCodec.Decode(bytes);
            BytesEqual(bytes, NativeScenarioOwnerStateCodec.Encode(decoded));
            var updates = game.Player.Updates();
            var restored = SinglePlayerGame.RestoreNativeScenarioOwner(decoded, services, _ => { }, _ => { }, decoded.Authorizations, clock, authorizedPlayers: players);
            using var candidate = restored.Game;
            Equal(updates, candidate.Player.Updates()); run(candidate, f.Candidate!, restored.Players);
        }
    }
    private static void SameGovernmentOwners(SinglePlayerGame game, SessionRuntime runtime, SinglePlayerGame restored, SessionRuntime target, CommandId command)
    {
        Equal(game.Player.SubmissionCursor, restored.Player.SubmissionCursor);
        Equal(game.Player.Result(command), restored.Player.Result(command));
        Equal(game.Player.ObserveNotices(), restored.Player.ObserveNotices());
        SameNativeReplayWorld(runtime, target);
        Equal(false, restored.Player.Commands().Any(c => c.Name == "editor.government-selection"));
    }
    private static void GovernmentNativeQueued()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool cancel in new[] { false, true })
                foreach (bool automation in new[] { false, true })
                    WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
                    {
                        if (!ordinary) TechnologyClient(game);
                        var task = automation ? game.Bind(ControllerKind.Automation) : null;
                        OwnedList<ClientIdentity> players = task is null ? new([]) : new([task.Identity]);
                        var command = SubmitGovernment(game);
                        if (cancel) Equal(true, game.Player.Cancel(command).Accepted);
                        RestoreGovernmentOwner(game, ordinary, players, (restored, target, tasks) =>
                        {
                            if (task is not null) Equal(task.Updates(), tasks.Single().Updates());
                            SameGovernmentOwners(game, runtime, restored, target, command);
                            Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                            SameGovernmentOwners(game, runtime, restored, target, command);
                            if (!cancel)
                            {
                                foreach (int reply in GovernmentNavigation)
                                { ResearchReply(game, command, reply); ResearchReply(restored, command, reply); }
                                SameGovernmentOwners(game, runtime, restored, target, command);
                            }
                            Equal(cancel ? CommandStatus.Cancelled : CommandStatus.Completed, restored.Player.Result(command)!.Status);
                        });
                    });
    }
    private static void GovernmentNativeDecisions()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool accepted in new[] { false, true })
                for (int boundary = 0; boundary < GovernmentNavigation.Length; ++boundary)
                    WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
                    {
                        var task = game.Bind(ControllerKind.Automation);
                        var command = SubmitGovernment(game); Equal(true, game.AdvanceOne());
                        foreach (int reply in GovernmentNavigation.Take(boundary)) ResearchReply(game, command, reply);
                        var prompt = game.Player.Result(command)!.Interaction!;
                        Equal("editor_busy", game.Editor.SubmitGovernmentSelection(new(0, game.Player.Identity.Observer)).Code);
                        // Retained options/report are not rebuilt from changed definitions during restoration.
                        var rules = runtime.Process.Rules.Definitions;
                        rules.Governments[5] = rules.Governments[5] with { Identity = new("new-name", "Changed after preparation") };
                        if (accepted) Equal(true, task.Reply(prompt.Id, GovernmentNavigation[boundary]).Accepted);
                        RestoreGovernmentOwner(game, ordinary, new([task.Identity]), (restored, target, tasks) =>
                        {
                            Equal(task.Updates(), tasks.Single().Updates());
                            SameGovernmentOwners(game, runtime, restored, target, command);
                            if (!accepted)
                            {
                                Equal(false, restored.AdvanceOne()); Equal(prompt, restored.Player.Result(command)!.Interaction);
                                Equal(true, task.Reply(prompt.Id, GovernmentNavigation[boundary]).Accepted);
                                Equal(true, tasks.Single().Reply(prompt.Id, GovernmentNavigation[boundary]).Accepted);
                            }
                            Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                            SameGovernmentOwners(game, runtime, restored, target, command);
                            foreach (int reply in GovernmentNavigation.Skip(boundary + 1))
                            {
                                ResearchReply(game, command, reply); ResearchReply(restored, command, reply);
                                SameGovernmentOwners(game, runtime, restored, target, command);
                            }
                            Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status);
                            Equal(true, restored.Editor.Status.Available);
                        });
                    });
    }
    private static void GovernmentNativeCancellationAndFailure()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (int boundary in new[] { 0, 1, 2, 4, 6, 8 })
                WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
                {
                    var command = SubmitGovernment(game); Equal(true, game.AdvanceOne());
                    foreach (int reply in GovernmentNavigation.Take(boundary)) ResearchReply(game, command, reply);
                    Equal(true, game.Player.Cancel(command).Accepted);
                    RestoreGovernmentOwner(game, ordinary, new([]), (restored, target, _) =>
                    {
                        SameGovernmentOwners(game, runtime, restored, target, command);
                        Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                        SameGovernmentOwners(game, runtime, restored, target, command);
                        Equal(boundary == 0 ? CommandStatus.Cancelled : CommandStatus.Completed, restored.Player.Result(command)!.Status);
                        Equal(boundary == 0 ? Government.Fundamentalism : Government.Republic, target.World.Civilizations[game.Player.Identity.Observer.Value].Government);
                    });
                });
        foreach (bool ordinary in new[] { false, true })
            WithGovernmentOwner(ordinary, true, (game, runtime, _) =>
            {
                runtime.World.Globals.Turn = 4;
                var command = SubmitGovernment(game); Equal(true, game.AdvanceOne());
                foreach (int reply in new[] { 1 }.Concat(GovernmentNavigation.Skip(1).SkipLast(1))) ResearchReply(game, command, reply);
                RestoreGovernmentOwner(game, ordinary, new([]), (restored, target, _) =>
                {
                    ResearchReply(game, command, 1); ResearchReply(restored, command, 1);
                    SameGovernmentOwners(game, runtime, restored, target, command);
                    Equal("preferences_output_failed", restored.Player.Result(command)!.Code);
                    Equal(CommandStatus.Failed, restored.Player.Result(command)!.Status);
                }, failPreferences: true);
            });
    }
    private static void GovernmentNativeHolds()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (int next in Enumerable.Range(0, 4))
                WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
                {
                    // An ordinary rate action establishes the shared preference, even when cancelled.
                    var rates = game.Player.Submit(new(SinglePlayerSession.EditRates, new([]))).Correlation.Command;
                    Equal(true, game.AdvanceOne()); ResearchReply(game, rates, 5); ResearchReply(game, rates, 2);
                    Equal(true, game.Player.Cancel(rates).Accepted); Equal(true, game.AdvanceOne());
                    Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                    CommandId? pending = next switch
                    {
                        1 => game.Editor.SubmitTechnology(new(game.Editor.InspectCivilizations()!.Revision, game.Player.Identity.Observer, 54)).Correlation.Command,
                        2 => game.Editor.SubmitResearchChoice(new(game.Editor.InspectCivilizations()!.Revision, game.Player.Identity.Observer)).Correlation.Command,
                        3 => game.Editor.SubmitResearchCompletion(new(game.Editor.InspectCivilizations()!.Revision, game.Player.Identity.Observer)).Correlation.Command,
                        _ => null
                    };
                    RestoreGovernmentOwner(game, ordinary, new([]), (restored, target, _) =>
                    {
                        SameNativeReplayWorld(runtime, target);
                        if (pending is { } command)
                        {
                            Equal(true, game.Player.Cancel(command).Accepted); Equal(true, restored.Player.Cancel(command).Accepted);
                            Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                            SameGovernmentOwners(game, runtime, restored, target, command);
                        }
                        var originalRates = game.Player.Submit(new(SinglePlayerSession.EditRates, new([]))).Correlation.Command;
                        var restoredRates = restored.Player.Submit(new(SinglePlayerSession.EditRates, new([]))).Correlation.Command;
                        Equal(originalRates, restoredRates); Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                        Equal(true, restored.Player.Result(restoredRates)!.Interaction!.Spec.Prompt.Contains("Hold: Science", StringComparison.Ordinal));
                        SameGovernmentOwners(game, runtime, restored, target, originalRates);
                        ResearchReply(game, originalRates, 2); ResearchReply(restored, restoredRates, 2);
                        ResearchReply(game, originalRates, 2); ResearchReply(restored, restoredRates, 2);
                        ResearchReply(game, originalRates, 1); ResearchReply(restored, restoredRates, 1);
                        SameGovernmentOwners(game, runtime, restored, target, originalRates);
                    });
                });
    }
    private static void GovernmentNativeValidation()
    {
        foreach (bool ordinary in new[] { false, true })
            WithGovernmentOwner(ordinary, false, (game, _, _) =>
            {
                var command = SubmitGovernment(game); Equal(true, game.AdvanceOne());
                var image = ordinary ? NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner())
                    : NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                int prompt = image.AsSpan().LastIndexOf(Encoding.Unicode.GetBytes("Choose a new government."));
                // The child prefix is civ i32, recipient u64, all flag, holds i32*3, then a prepared spec flag/string.
                int child = prompt - 5 - 12 - 1 - 8 - 4; Equal(true, child > 0);
                foreach (int corruption in Enumerable.Range(0, 6))
                {
                    var bytes = image[..^32].ToArray();
                    if (corruption == 0) bytes[7] = (byte)(ordinary ? '5' : '8');
                    if (corruption == 1) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(child), 0);
                    if (corruption == 2) BinaryPrimitives.WriteUInt64LittleEndian(bytes.AsSpan(child + 4), 0);
                    if (corruption == 3) bytes[child + 12] = 0; // restricted selection cannot be restored as this editor
                    if (corruption == 4) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(child + 13), 1); // shared holds mismatch
                    if (corruption == 5) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(bytes.Length - 5), 5); // selected without a rate child
                    var sealedBytes = NativeRecordSeal(bytes);
                    if (ordinary) Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(sealedBytes));
                    else Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(sealedBytes));
                }
                foreach (int reply in GovernmentNavigation.Take(4)) ResearchReply(game, command, reply);
                image = ordinary ? NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner())
                    : NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                string ratePrompt = game.Player.Result(command)!.Interaction!.Spec.Prompt;
                int report = image.AsSpan().LastIndexOf(Encoding.Unicode.GetBytes(ratePrompt)) - 5 - 32;
                Equal(true, report > 41);
                foreach (int field in new[] { -41, 8, 16, 20, 24 })
                {
                    var bytes = image[..^32].ToArray();
                    int invalid = field == -41 ? 9 : field == 16 ? 1 : field == 20 ? 4 : 0;
                    BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(report + field), invalid);
                    var sealedBytes = NativeRecordSeal(bytes);
                    if (ordinary) Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(sealedBytes));
                    else Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(sealedBytes));
                }
                Equal(CommandStatus.AwaitingInteraction, game.Player.Result(command)!.Status);
            });
    }
    private static void GovernmentNativeReplay()
    {
        foreach (int boundary in new[] { -1, 0, 2, 4, 6, 8 })
            foreach (bool accepted in new[] { false, true })
                WithGovernmentOwner(false, false, (game, runtime, _) =>
                {
                    var command = SubmitGovernment(game);
                    if (boundary >= 0)
                    {
                        Equal(true, game.AdvanceOne());
                        foreach (int reply in GovernmentNavigation.Take(boundary)) ResearchReply(game, command, reply);
                        if (accepted) Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, GovernmentNavigation[boundary]).Accepted);
                    }
                    else if (accepted) Equal(true, game.Player.Cancel(command).Accepted);
                    using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
                    if (boundary < 0 || accepted) Equal(true, game.AdvanceOne());
                    if (boundary >= 0 || !accepted)
                        foreach (int reply in GovernmentNavigation.Skip(Math.Max(0, boundary + (accepted ? 1 : 0)))) ResearchReply(game, command, reply);
                    Equal(accepted && boundary < 0 ? CommandStatus.Cancelled : CommandStatus.Completed, game.Player.Result(command)!.Status);
                    var document = recording.Capture(); Equal("OC2OWN09", Encoding.ASCII.GetString(document.Owner.ToArray(), 0, 8));
                    WithReplayedNativeScenario(document, (restored, target) => SameGovernmentOwners(game, runtime, restored, target, command));
                });
    }
}
