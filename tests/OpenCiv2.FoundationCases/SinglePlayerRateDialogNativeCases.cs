using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // V02 §1 and §§6–7: retain the actual player action, draft, shared holds and accepted input.
    private static readonly int[] SinglePlayerRateNavigation = [5, 2, 2, 2, 3, 4, 4, 0, 1];
    public static void WithSinglePlayerRateDialog(int boundary, bool accepted, Action<NativeSinglePlayerOwnerState> run)
        => WithGovernmentOwner(true, false, (game, _, _) =>
        {
            var command = game.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
            Equal(true, game.AdvanceOne());
            foreach (int choice in SinglePlayerRateNavigation.Take(boundary)) ResearchReply(game, command, choice);
            if (accepted) Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, SinglePlayerRateNavigation[boundary]).Accepted);
            run(game.CaptureNativeOwner());
        });
    private static void RestoreSinglePlayerRates(SinglePlayerGame game, bool ordinary, OwnedList<ClientIdentity> players,
        Action<SinglePlayerGame, SessionRuntime, OwnedList<IPlayerClient>> run)
    {
        using var fixture = new LoadedOwnerFixture();
        var services = NativeOwnerRestoreServices(fixture);
        var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch);
        if (ordinary)
        {
            Equal(true, game.CanCaptureNativeOwnerWithPlayers(players));
            byte[] bytes = NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner(players));
            Equal("OC2ONE07", Encoding.ASCII.GetString(bytes, 0, 8));
            var saved = NativeSinglePlayerOwnerStateCodec.Decode(bytes);
            BytesEqual(bytes, NativeSinglePlayerOwnerStateCodec.Encode(saved));
            var restored = SinglePlayerGame.RestoreNativeOwner(saved, services, clock, players);
            using var candidate = restored.Game;
            run(candidate, fixture.Candidate!, restored.Players);
        }
        else
        {
            Equal(true, game.CanCaptureNativeScenarioOwnerWithPlayers(players));
            byte[] bytes = NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner(players));
            Equal("OC2OWN10", Encoding.ASCII.GetString(bytes, 0, 8));
            var saved = NativeScenarioOwnerStateCodec.Decode(bytes);
            BytesEqual(bytes, NativeScenarioOwnerStateCodec.Encode(saved));
            var restored = SinglePlayerGame.RestoreNativeScenarioOwner(saved, services, _ => { }, _ => { }, saved.Authorizations, clock, authorizedPlayers: players);
            using var candidate = restored.Game;
            run(candidate, fixture.Candidate!, restored.Players);
        }
    }
    private static void SinglePlayerRateNativeChoices()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool automation in new[] { false, true })
                foreach (bool accepted in new[] { false, true })
                    for (int boundary = 0; boundary < SinglePlayerRateNavigation.Length; ++boundary)
                        WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
                        {
                            if (!ordinary) TechnologyClient(game);
                            var task = automation ? game.Bind(ControllerKind.Automation) : null;
                            var actor = task ?? game.Player;
                            OwnedList<ClientIdentity> players = task is null ? new([]) : new([task.Identity]);
                            var command = actor.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                            Equal(true, game.AdvanceOne());
                            foreach (int choice in SinglePlayerRateNavigation.Take(boundary)) ResearchReply(game, command, choice);
                            var prompt = game.Player.Result(command)!.Interaction!;
                            Equal(false, actor.Reply(prompt.Id, 99).Accepted);
                            if (accepted) Equal(true, actor.Reply(prompt.Id, SinglePlayerRateNavigation[boundary]).Accepted);
                            RestoreSinglePlayerRates(game, ordinary, players, (restored, target, tasks) =>
                            {
                                SameGovernmentOwners(game, runtime, restored, target, command);
                                Equal(game.Player.Updates(), restored.Player.Updates());
                                if (task is not null)
                                {
                                    Equal(task.Updates(), tasks.Single().Updates());
                                    Equal(task.SubmissionCursor, tasks.Single().SubmissionCursor);
                                }
                                if (accepted) { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                                else { Equal(false, restored.AdvanceOne()); Equal(prompt, restored.Player.Result(command)!.Interaction); }
                                foreach (int choice in SinglePlayerRateNavigation.Skip(boundary + (accepted ? 1 : 0)))
                                {
                                    ResearchReply(game, command, choice); ResearchReply(restored, command, choice);
                                    SameGovernmentOwners(game, runtime, restored, target, command);
                                }
                                Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status);
                                Equal(true, ordinary ? restored.CanCaptureNativeOwnerWithPlayers(players) : restored.CanCaptureNativeScenarioOwnerWithPlayers(players));
                                // Restored PlayerActionTail releases the input pin for the next player action.
                                var originalNext = game.Player.Submit(new(LocalGameplaySession.EditRates, new([])));
                                var restoredNext = restored.Player.Submit(new(LocalGameplaySession.EditRates, new([])));
                                Equal(originalNext, restoredNext); Equal(CommandStatus.Pending, restoredNext.Status);
                                Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                                SameGovernmentOwners(game, runtime, restored, target, originalNext.Correlation.Command);
                            });
                        });
    }
    private static void SinglePlayerRateNativeQueuedAndCancellation()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool automation in new[] { false, true })
                foreach (int boundary in new[] { -1, 0, 2, 4, 6, 8 })
                    foreach (int cancellation in new[] { 0, 1, 2 })
                        WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
                        {
                            var task = automation ? game.Bind(ControllerKind.Automation) : null;
                            OwnedList<ClientIdentity> players = task is null ? new([]) : new([task.Identity]);
                            var command = (task ?? game.Player).Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                            if (boundary >= 0)
                            {
                                Equal(true, game.AdvanceOne());
                                foreach (int choice in SinglePlayerRateNavigation.Take(boundary)) ResearchReply(game, command, choice);
                            }
                            if (cancellation == 1) Equal(true, game.Player.Cancel(command).Accepted);
                            RestoreSinglePlayerRates(game, ordinary, players, (restored, target, _) =>
                            {
                                SameGovernmentOwners(game, runtime, restored, target, command);
                                if (cancellation == 2)
                                { Equal(true, game.Player.Cancel(command).Accepted); Equal(true, restored.Player.Cancel(command).Accepted); }
                                if (boundary < 0 || cancellation != 0)
                                { Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne()); }
                                if (cancellation == 0)
                                    foreach (int choice in SinglePlayerRateNavigation.Skip(Math.Max(0, boundary)))
                                    { ResearchReply(game, command, choice); ResearchReply(restored, command, choice); }
                                Equal(cancellation == 0 ? CommandStatus.Completed : CommandStatus.Cancelled, restored.Player.Result(command)!.Status);
                                SameGovernmentOwners(game, runtime, restored, target, command);
                                // Cancelled drafts still retain their shared hold preferences on the next dialog.
                                var next = game.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                                Equal(next, restored.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command);
                                Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                                SameGovernmentOwners(game, runtime, restored, target, next);
                                if (boundary >= 2)
                                    Equal(true, restored.Player.Result(next)!.Interaction!.Spec.Prompt.Contains("Hold: Science", StringComparison.Ordinal));
                            });
                        });
    }
    private static void SinglePlayerRateNativeLiveChanges()
    {
        foreach (bool ordinary in new[] { false, true })
            WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
            {
                var command = game.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                Equal(true, game.AdvanceOne());
                runtime.World.Civilizations[game.Player.Identity.Observer.Value].TaxRate = 3;
                RestoreSinglePlayerRates(game, ordinary, new([]), (restored, target, _) =>
                {
                    ResearchReply(game, command, 1); ResearchReply(restored, command, 1);
                    Equal("rates_changed", restored.Player.Result(command)!.Code);
                    SameGovernmentOwners(game, runtime, restored, target, command);
                });
            });
    }
    private static void SinglePlayerRateNativeOutcomeBoundary()
    {
        foreach (bool ordinary in new[] { false, true })
            WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
            {
                var command = game.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                Equal(true, game.AdvanceOne());
                runtime.World.PendingEndReason = EndReason.Conquest;
                RestoreSinglePlayerRates(game, ordinary, new([]), (restored, target, _) =>
                {
                    ResearchReply(game, command, 1); ResearchReply(restored, command, 1);
                    SameGovernmentOwners(game, runtime, restored, target, command);
                    Equal(CommandStatus.AwaitingInteraction, restored.Player.Result(command)!.Status);
                    // The completed rate child now owns an outcome tail, which has its own persistence contract.
                    Equal(false, ordinary ? restored.CanCaptureNativeOwner : restored.CanCaptureNativeScenarioOwner);
                    for (int i = 0; i < 30 && !restored.Player.Result(command)!.Status.Terminal(); ++i)
                    {
                        var prompt = restored.Player.Result(command)!.Interaction!;
                        int choice = prompt.Spec.Prompt == "Keep playing?" ? 1 : prompt.Spec.Choices[0];
                        ResearchReply(game, command, choice); ResearchReply(restored, command, choice);
                    }
                    Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status);
                    SameGovernmentOwners(game, runtime, restored, target, command);
                    Equal(1, restored.Player.Result(command)!.Committed.Count(e => e.Name == "game.outcome.handled"));
                });
            });
    }
    private static void SinglePlayerRateNativeValidation()
    {
        foreach (bool ordinary in new[] { false, true })
            WithGovernmentOwner(ordinary, false, (game, _, _) =>
            {
                var command = game.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                Equal(true, game.AdvanceOne()); ResearchReply(game, command, 5); ResearchReply(game, command, 2);
                byte[] image = ordinary ? NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner())
                    : NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                int prompt = image.AsSpan().LastIndexOf(Encoding.Unicode.GetBytes("Hold: Science")); Equal(true, prompt > 0);
                Reject(b => b[prompt] = (byte)'X');
                foreach (string version in ordinary ? new[] { "01", "02", "03", "04", "05", "06" }
                    : new[] { "01", "02", "03", "04", "05", "06", "07", "08", "09" })
                    Reject(b => Encoding.ASCII.GetBytes(version).CopyTo(b, 6));
                DecodeRejected(NativeRecordSeal(image[..^33]));
                DecodeRejected(NativeRecordSeal(image[..^32].Concat(new byte[1]).ToArray()));
                Equal(true, game.Player.Cancel(command).Accepted); Equal(true, game.AdvanceOne());
                Equal(CommandStatus.Cancelled, game.Player.Result(command)!.Status);
                void Reject(Action<byte[]> change)
                { var bytes = image[..^32]; change(bytes); DecodeRejected(NativeRecordSeal(bytes)); }
                void DecodeRejected(byte[] bytes)
                {
                    if (ordinary) Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(bytes));
                    else Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(bytes));
                }
            });
    }
    private static void SinglePlayerRateNativeReplay()
    {
        foreach (int boundary in new[] { -1, 0, 1, 3, 5, 7, 8 })
            foreach (bool accepted in new[] { false, true })
                WithGovernmentOwner(false, false, (game, runtime, _) =>
                {
                    var command = game.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
                    if (boundary >= 0)
                    {
                        Equal(true, game.AdvanceOne());
                        foreach (int choice in SinglePlayerRateNavigation.Take(boundary)) ResearchReply(game, command, choice);
                        if (accepted) Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, SinglePlayerRateNavigation[boundary]).Accepted);
                    }
                    else if (accepted) Equal(true, game.Player.Cancel(command).Accepted);
                    using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
                    if (boundary < 0 || accepted) Equal(true, game.AdvanceOne());
                    if (boundary >= 0 || !accepted)
                        foreach (int choice in SinglePlayerRateNavigation.Skip(Math.Max(0, boundary + (accepted ? 1 : 0)))) ResearchReply(game, command, choice);
                    Equal(accepted && boundary < 0 ? CommandStatus.Cancelled : CommandStatus.Completed, game.Player.Result(command)!.Status);
                    var document = recording.Capture(); Equal("OC2OWN10", Encoding.ASCII.GetString(document.Owner.ToArray(), 0, 8));
                    WithReplayedNativeScenario(document, (restored, target) => SameGovernmentOwners(game, runtime, restored, target, command));
                });
    }
}
