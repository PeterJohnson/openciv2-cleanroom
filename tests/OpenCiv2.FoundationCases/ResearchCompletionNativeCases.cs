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
    // S03 §3 / V03 §§5–6,9–11: real completion graph and exact native owner at each decision.
    public static void WithCompletionOwner(bool ordinary, bool initial, Action<SinglePlayerGame, SessionRuntime, CivilizationSlot> run)
    {
        WithResearchOwner(ordinary, false, (game, runtime, selected) =>
        {
            PrepareCompletionEditor(runtime, selected, initial ? -1 : 54);
            // V03 §5: the exhaustive navigation route needs all enabled ordinary choices offered.
            runtime.World.Globals.Difficulty = Difficulty.Chieftain;
            run(game, runtime, selected);
        });
    }
    private static CommandId SubmitCompletion(SinglePlayerGame game, CivilizationSlot selected)
    {
        var update = game.Editor.SubmitResearchCompletion(new(game.Editor.InspectCivilizations()!.Revision, selected));
        Equal(CommandStatus.Pending, update.Status);
        return update.Correlation.Command;
    }
    private static void RestoreCompletionOwner(SinglePlayerGame game, bool ordinary, OwnedList<ClientIdentity> players,
        Action<SinglePlayerGame, SessionRuntime, OwnedList<IPlayerClient>> run)
    {
        if (ordinary)
        {
            Equal(true, game.CanCaptureNativeOwnerWithPlayers(players));
            var saved = game.CaptureNativeOwner(players); Equal(true, saved.PendingPlayerCommand is not null);
            byte[] bytes = NativeSinglePlayerOwnerStateCodec.Encode(saved);
            Equal("OC2ONE05", Encoding.ASCII.GetString(bytes, 0, 8));
            var decoded = NativeSinglePlayerOwnerStateCodec.Decode(bytes);
            BytesEqual(bytes, NativeSinglePlayerOwnerStateCodec.Encode(decoded));
            var updates = game.Player.Updates();
            WithRestoredOrdinaryOwner(decoded, (restored, target) =>
            { Equal(updates, restored.Game.Player.Updates()); run(restored.Game, target, restored.Players); });
        }
        else
        {
            Equal(true, game.CanCaptureNativeScenarioOwnerWithPlayers(players));
            var saved = game.CaptureNativeScenarioOwner(players); Equal(true, saved.PendingPlayerCommand is not null);
            byte[] bytes = NativeScenarioOwnerStateCodec.Encode(saved);
            Equal("OC2OWN08", Encoding.ASCII.GetString(bytes, 0, 8));
            var decoded = NativeScenarioOwnerStateCodec.Decode(bytes);
            BytesEqual(bytes, NativeScenarioOwnerStateCodec.Encode(decoded));
            var updates = game.Player.Updates();
            WithRestoredNativeOwnerState(decoded, (restored, target) =>
            { Equal(updates, restored.Game.Player.Updates()); run(restored.Game, target, restored.Players); }, players);
        }
    }
    private static void SameCompletionOwners(SinglePlayerGame game, SessionRuntime runtime, SinglePlayerGame restored, SessionRuntime target, CommandId command)
    {
        Equal(game.Player.SubmissionCursor, restored.Player.SubmissionCursor);
        Equal(game.Player.Result(command), restored.Player.Result(command));
        Equal(game.Player.ObserveNotices(), restored.Player.ObserveNotices());
        SameNativeReplayWorld(runtime, target);
        Equal(false, restored.Player.Commands().Any(c => c.Name == "editor.research-completion"));
    }

    private static void FinishCompletion(SinglePlayerGame game, CommandId command)
    {
        for (int i = 0; i < 8 && !game.Player.Result(command)!.Status.Terminal(); ++i)
        {
            var prompt = game.Player.Result(command)!.Interaction;
            if (prompt is null) Equal(true, game.AdvanceOne());
            else ResearchReply(game, command, prompt.Spec.Prompt.StartsWith("Receive an emissary", StringComparison.Ordinal)
                ? 1 : prompt.Spec.Choices.First(c => c < 100));
        }
        Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
    }
    private static void ResearchCompletionNativeQueued()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool cancel in new[] { false, true })
                foreach (bool automation in new[] { false, true })
                    WithCompletionOwner(ordinary, false, (game, runtime, selected) =>
                    {
                        var task = automation ? game.Bind(ControllerKind.Automation) : null;
                        OwnedList<ClientIdentity> players = task is null ? new([]) : new([task.Identity]);
                        var command = SubmitCompletion(game, selected);
                        Equal("editor_busy", game.Editor.SubmitResearchCompletion(new(0, selected)).Code);
                        if (cancel) Equal(true, game.Player.Cancel(command).Accepted);
                        var random = runtime.GameplayRandom.Capture();
                        RestoreCompletionOwner(game, ordinary, players, (restored, target, tasks) =>
                        {
                            if (task is not null) Equal(task.Updates(), tasks.Single().Updates());
                            SameCompletionOwners(game, runtime, restored, target, command); Equal(random, target.GameplayRandom.Capture());
                            Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                            SameCompletionOwners(game, runtime, restored, target, command);
                            if (cancel)
                            {
                                Equal(CommandStatus.Cancelled, restored.Player.Result(command)!.Status);
                                Equal(random, target.GameplayRandom.Capture()); Equal((short)54, target.World.Civilizations[selected.Value].Researching);
                                Equal((short)123, target.World.Civilizations[selected.Value].ResearchProgress);
                            }
                            else { FinishCompletion(game, command); FinishCompletion(restored, command); SameCompletionOwners(game, runtime, restored, target, command); }
                            Equal(true, restored.Editor.Status.Available);
                        });
                    });
    }
    private static readonly int[] CompletionNavigation = [100, 200, 1002, 1, 0, 2, 0, 1001, 0, 1, 0];
    private static void ResearchCompletionNativeDecisions()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool initial in new[] { false, true })
                foreach (bool accepted in new[] { false, true })
                    for (int boundary = 0; boundary < CompletionNavigation.Length; ++boundary)
                        WithCompletionOwner(ordinary, initial, (game, runtime, selected) =>
                        {
                            var task = game.Bind(ControllerKind.Automation);
                            var command = SubmitCompletion(game, selected); Equal(true, game.AdvanceOne());
                            foreach (int answer in CompletionNavigation.Take(boundary)) ResearchReply(game, command, answer);
                            var prompt = game.Player.Result(command)!.Interaction!;
                            if (boundary == 3)
                            {
                                var rules = runtime.Process.Rules.Definitions;
                                rules.Units[2] = rules.Units[2] with { Prerequisite = (AdvanceReference)2 };
                            }
                            if (boundary == 8)
                            {
                                var rules = runtime.Process.Rules.Definitions;
                                rules.Advances[1] = rules.Advances[1] with { Identity = new("changed", "Changed after page preparation") };
                            }
                            if (accepted) Equal(true, task.Reply(prompt.Id, CompletionNavigation[boundary]).Accepted);
                            RestoreCompletionOwner(game, ordinary, new([task.Identity]), (restored, target, tasks) =>
                            {
                                Equal(task.Updates(), tasks.Single().Updates()); SameCompletionOwners(game, runtime, restored, target, command);
                                if (!accepted)
                                {
                                    Equal(false, restored.AdvanceOne()); Equal(prompt, restored.Player.Result(command)!.Interaction);
                                    Equal(true, task.Reply(prompt.Id, CompletionNavigation[boundary]).Accepted);
                                    Equal(true, tasks.Single().Reply(prompt.Id, CompletionNavigation[boundary]).Accepted);
                                }
                                Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                                SameCompletionOwners(game, runtime, restored, target, command);
                                foreach (int answer in CompletionNavigation.Skip(boundary + 1))
                                {
                                    ResearchReply(game, command, answer); ResearchReply(restored, command, answer);
                                    SameCompletionOwners(game, runtime, restored, target, command);
                                }
                                var result = restored.Player.Result(command)!; Equal(CommandStatus.Completed, result.Status);
                                Equal(new CommandValue.Integer(initial ? 1 : 54), result.Result[0].Value);
                                Equal((short)(initial ? 0 : 1), target.World.Civilizations[selected.Value].Researching);
                                Equal((short)0, target.World.Civilizations[selected.Value].ResearchProgress);
                                Equal((byte)1, target.World.Civilizations[selected.Value].NumAdvances);
                                Equal(true, target.World.Civilizations[selected.Value].Advances.Contains(initial ? 1 : 54));
                                Equal(true, restored.Editor.Status.Available);
                            });
                        });
        WithCompletionOwner(true, false, (game, runtime, selected) =>
        {
            runtime.World.Globals.Difficulty = Difficulty.Prince;
            var command = SubmitCompletion(game, selected); Equal(true, game.AdvanceOne());
            var prompt = game.Player.Result(command)!.Interaction!;
            Equal(true, prompt.Spec.Choices.Contains(0)); Equal(false, prompt.Spec.Choices.Contains(1));
            Equal(false, prompt.Spec.Choices.Contains(1001)); Equal(false, game.Player.Reply(prompt.Id, 1).Accepted);
            // Accepted offered identities are retained, without a new availability check after a rule change.
            var rules = runtime.Process.Rules.Definitions;
            rules.Advances[0] = rules.Advances[0] with { Enabled = false };
            RestoreCompletionOwner(game, true, new([]), (restored, target, _) =>
            {
                SameCompletionOwners(game, runtime, restored, target, command);
                Equal(prompt, restored.Player.Result(command)!.Interaction);
                FinishCompletion(game, command); FinishCompletion(restored, command);
                SameCompletionOwners(game, runtime, restored, target, command);
                Equal((short)0, target.World.Civilizations[selected.Value].Researching);
            });
        });
    }
    private static void ResearchCompletionNativeGrants()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool library in new[] { false, true })
                foreach (bool accepted in new[] { false, true })
                    foreach (int answer in new[] { -1, 0, 1 })
                        WithTechnologyOwner(ordinary, library, (game, runtime, other) =>
                        {
                            var selected = new CivilizationSlot((byte)other); PrepareCompletionEditor(runtime, selected, 54);
                            var task = game.Bind(ControllerKind.Automation); var command = SubmitCompletion(game, selected);
                            Equal(true, game.AdvanceOne()); var prompt = game.Player.Result(command)!.Interaction!;
                            Equal(true, prompt.Spec.Prompt.StartsWith(library ? "Begin a revolution" : "Receive an emissary", StringComparison.Ordinal));
                            Equal(true, runtime.World.Civilizations[other].Advances.Contains(54));
                            if (library) runtime.World.Globals.WonderCity[WonderIds.GreatLibrary] = -1;
                            if (accepted) Answer(task, prompt.Id);
                            RestoreCompletionOwner(game, ordinary, new([task.Identity]), (restored, target, tasks) =>
                            {
                                SameCompletionOwners(game, runtime, restored, target, command); Equal(task.Updates(), tasks.Single().Updates());
                                if (!accepted) { Equal(false, restored.AdvanceOne()); Answer(task, prompt.Id); Answer(tasks.Single(), prompt.Id); }
                                Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                                SameCompletionOwners(game, runtime, restored, target, command);
                                Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status);
                                Equal((byte)1, target.World.Civilizations[other].NumAdvances);
                                Equal((short)-1, target.World.Civilizations[other].Researching);
                            });
                            void Answer(IPlayerClient client, InteractionId id) => Equal(true, answer < 0 ? client.Cancel(command).Accepted : client.Reply(id, answer).Accepted);
                        });
    }
    private static void ResearchCompletionNativeCancellation()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (int boundary in new[] { 1, 3, 4, 6, 8, 10 })
                WithCompletionOwner(ordinary, false, (game, runtime, selected) =>
                {
                    var command = SubmitCompletion(game, selected); Equal(true, game.AdvanceOne());
                    foreach (int answer in CompletionNavigation.Take(boundary)) ResearchReply(game, command, answer);
                    Equal(true, game.Player.Cancel(command).Accepted);
                    RestoreCompletionOwner(game, ordinary, new([]), (restored, target, _) =>
                    {
                        SameCompletionOwners(game, runtime, restored, target, command);
                        Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                        SameCompletionOwners(game, runtime, restored, target, command);
                        if (boundary != 10)
                        {
                            for (int i = 0; i < 3 && restored.Player.Result(command)!.Interaction!.Spec.Cancellable; ++i)
                            {
                                Equal(true, game.Player.Cancel(command).Accepted); Equal(true, restored.Player.Cancel(command).Accepted);
                                Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                            }
                            Equal(false, restored.Player.Result(command)!.Interaction!.Spec.Cancellable);
                            FinishCompletion(game, command); FinishCompletion(restored, command);
                        }
                        SameCompletionOwners(game, runtime, restored, target, command);
                        Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status);
                        Equal(true, target.World.Civilizations[selected.Value].Advances.Contains(54));
                        Equal(Government.Despotism, target.World.Civilizations[selected.Value].Government);
                    });
                });
    }
    private static void ResearchCompletionNativeCorruption()
    {
        foreach (bool ordinary in new[] { false, true })
            WithCompletionOwner(ordinary, false, (game, _, selected) =>
            {
                var command = SubmitCompletion(game, selected); Equal(true, game.AdvanceOne());
                byte[] image = ordinary ? NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner())
                    : NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                string call = $"editor-research-completion/{game.Player.Identity.Session.Value}/{command.Value}";
                int text = image.AsSpan().IndexOf(Encoding.Unicode.GetBytes(call)); Equal(true, text > 13);
                int phase = text + call.Length * 2;
                foreach (int corruption in Enumerable.Range(0, 10))
                {
                    var bytes = image[..^32].ToArray();
                    if (corruption == 0) bytes[7] = (byte)(ordinary ? '4' : '7');
                    if (corruption == 1) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(text - 12), 0);
                    if (corruption == 2) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(text - 8), 1); // source must remain zero
                    if (corruption == 3) bytes[text] = (byte)'X';
                    if (corruption == 4) bytes[phase] = (byte)ResearchCompletionPhase.Begin;
                    if (corruption == 5) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(phase + 1), 100);
                    if (corruption == 6) bytes[phase + 5] = 1; // finished
                    if (corruption == 7) bytes[phase + 6] = 1; // unexpected result
                    if (corruption == 8) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(phase + 8), 0); // selection civilization
                    if (corruption == 9) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(phase + 12), 1); // completion uses ordinary choice
                    var sealedBytes = NativeRecordSeal(bytes);
                    if (ordinary) Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(sealedBytes));
                    else Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(sealedBytes));
                }
                Equal(CommandStatus.AwaitingInteraction, game.Player.Result(command)!.Status);
            });
    }
    private static void ResearchCompletionNativeReplay()
    {
        foreach (bool initial in new[] { false, true })
            foreach (int boundary in new[] { -1, 0, 3, 8, 10 })
                foreach (bool accepted in new[] { false, true })
                    WithCompletionOwner(false, initial, (game, runtime, selected) =>
                    {
                        var command = SubmitCompletion(game, selected);
                        if (boundary >= 0)
                        {
                            Equal(true, game.AdvanceOne());
                            foreach (int answer in CompletionNavigation.Take(boundary)) ResearchReply(game, command, answer);
                            if (accepted) Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, CompletionNavigation[boundary]).Accepted);
                        }
                        else if (accepted) Equal(true, game.Player.Cancel(command).Accepted);
                        using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
                        if (boundary < 0 || accepted) Equal(true, game.AdvanceOne());
                        if (boundary >= 0 || !accepted)
                            foreach (int answer in CompletionNavigation.Skip(Math.Max(0, boundary + (accepted ? 1 : 0)))) ResearchReply(game, command, answer);
                        Equal(accepted && boundary < 0 ? CommandStatus.Cancelled : CommandStatus.Completed, game.Player.Result(command)!.Status);
                        var document = recording.Capture(); Equal("OC2OWN08", Encoding.ASCII.GetString(document.Owner.ToArray(), 0, 8));
                        WithReplayedNativeScenario(document, (restored, target) => SameCompletionOwners(game, runtime, restored, target, command));
                    });
        foreach (bool library in new[] { false, true })
            foreach (bool accepted in new[] { false, true })
                WithTechnologyOwner(false, library, (game, runtime, other) =>
                {
                    var selected = new CivilizationSlot((byte)other); PrepareCompletionEditor(runtime, selected, 54);
                    var command = SubmitCompletion(game, selected); Equal(true, game.AdvanceOne());
                    if (accepted) Equal(true, game.Player.Cancel(command).Accepted);
                    using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
                    if (!accepted) Equal(true, game.Player.Cancel(command).Accepted);
                    Equal(true, game.AdvanceOne()); Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
                    WithReplayedNativeScenario(recording.Capture(), (restored, target) => SameCompletionOwners(game, runtime, restored, target, command));
                });
    }
}
