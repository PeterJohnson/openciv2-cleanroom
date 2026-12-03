using System.Buffers.Binary;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.IO;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 §6 / V03 §§5–6: retain the actual forced selector in ordinary/scenario owners.
    public static void WithResearchOwner(bool ordinary, bool foreign, Action<SinglePlayerGame, SessionRuntime, CivilizationSlot> run,
        bool encyclopedia = false)
    {
        if (!ordinary && encyclopedia)
        {
            WithNativeEncyclopediaOwner((game, runtime) =>
            {
                if (!game.NeedsInput) Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
                int other = PrepareNativeGrant(runtime, game.Player, false);
                Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                _ = TechnologyClient(game);
                Prepare(game, runtime, other);
            });
        }
        else WithTechnologyOwner(ordinary, false, Prepare);
        void Prepare(SinglePlayerGame game, SessionRuntime runtime, int other)
        {
            var selected = foreign ? new CivilizationSlot((byte)other) : game.Player.Identity.Observer;
            PrepareResearchEditor(runtime, selected);
            var rules = runtime.Process.Rules.Definitions;
            for (int i = 0; i < RuleLimits.UnitTypes; ++i)
            { rules.Units[i] = rules.Units[i] with { Prerequisite = AdvanceReference.Never }; }
            for (int i = 0; i < RuleLimits.Improvements; ++i)
            { rules.Improvements[i] = rules.Improvements[i] with { Prerequisite = AdvanceReference.Never }; }
            rules.Units[2] = rules.Units[2] with { Prerequisite = (AdvanceReference)1 };
            rules.Improvements[1] = rules.Improvements[1] with { Prerequisite = (AdvanceReference)2 };
            run(game, runtime, selected);
        }
    }
    private static CommandId SubmitResearch(SinglePlayerGame game, CivilizationSlot selected)
    {
        var update = game.Editor.SubmitResearchChoice(new(game.Editor.InspectCivilizations()!.Revision, selected));
        Equal(CommandStatus.Pending, update.Status);
        return update.Correlation.Command;
    }
    private static void RestoreResearchOwner(SinglePlayerGame game, bool ordinary, OwnedList<ClientIdentity> players,
        Action<SinglePlayerGame, SessionRuntime, OwnedList<IPlayerClient>> run)
    {
        if (ordinary)
        {
            Equal(true, game.CanCaptureNativeOwnerWithPlayers(players));
            var saved = game.CaptureNativeOwner(players); Equal(true, saved.PendingPlayerCommand is not null);
            byte[] bytes = NativeSinglePlayerOwnerStateCodec.Encode(saved);
            Equal("OC2ONE04", Encoding.ASCII.GetString(bytes, 0, 8));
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
            Equal("OC2OWN07", Encoding.ASCII.GetString(bytes, 0, 8));
            var decoded = NativeScenarioOwnerStateCodec.Decode(bytes);
            BytesEqual(bytes, NativeScenarioOwnerStateCodec.Encode(decoded));
            var updates = game.Player.Updates();
            WithRestoredNativeOwnerState(decoded, (restored, target) =>
            { Equal(updates, restored.Game.Player.Updates()); run(restored.Game, target, restored.Players); }, players);
        }
    }
    private static void SameResearchOwners(SinglePlayerGame game, SessionRuntime runtime, SinglePlayerGame restored, SessionRuntime target, CommandId command)
    {
        Equal(game.Player.SubmissionCursor, restored.Player.SubmissionCursor);
        Equal(game.Player.Result(command), restored.Player.Result(command));
        Equal(game.Player.ObserveNotices(), restored.Player.ObserveNotices());
        SameNativeReplayWorld(runtime, target);
        Equal(false, restored.Player.Commands().Any(c => c.Name == "editor.research-choice"));
    }
    private static void ResearchReply(SinglePlayerGame game, CommandId command, int answer)
    {
        Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, answer).Accepted);
        Equal(true, game.AdvanceOne());
    }
    private static void ResearchEditorNativeQueued()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool cancel in new[] { false, true })
                foreach (bool automation in new[] { false, true })
                    WithResearchOwner(ordinary, automation, (game, runtime, selected) =>
                    {
                        var task = automation ? game.Bind(ControllerKind.Automation) : null;
                        OwnedList<ClientIdentity> players = task is null ? new([]) : new([task.Identity]);
                        var command = SubmitResearch(game, selected);
                        // Rejected later submissions still advance the exact frontend cursor.
                        Equal("editor_busy", game.Editor.SubmitResearchChoice(new(0, selected)).Code);
                        if (cancel) Equal(true, game.Player.Cancel(command).Accepted);
                        var random = runtime.GameplayRandom.Capture();
                        RestoreResearchOwner(game, ordinary, players, (restored, target, tasks) =>
                        {
                            if (task is not null) Equal(task.Updates(), tasks.Single().Updates());
                            SameResearchOwners(game, runtime, restored, target, command);
                            Equal(random, target.GameplayRandom.Capture());
                            Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                            SameResearchOwners(game, runtime, restored, target, command);
                            if (cancel)
                            {
                                Equal(CommandStatus.Cancelled, restored.Player.Result(command)!.Status);
                                Equal(random, target.GameplayRandom.Capture());
                                Equal((short)73, target.World.Civilizations[selected.Value].Researching);
                            }
                            else
                            {
                                ResearchReply(game, command, -1); ResearchReply(restored, command, -1);
                                SameResearchOwners(game, runtime, restored, target, command);
                                Equal((short)-1, target.World.Civilizations[selected.Value].Researching);
                            }
                            Equal(true, restored.Editor.Status.Available);
                        });
                    });
    }
    private static readonly int[] ResearchNavigation = [100, 200, 1002, 1, 0, 2, 0, 1001, 0, 1];
    private static void ResearchEditorNativeDecisions()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (bool accepted in new[] { false, true })
                for (int boundary = 0; boundary < ResearchNavigation.Length; ++boundary)
                    WithResearchOwner(ordinary, boundary % 2 != 0, (game, runtime, selected) =>
                    {
                        var task = game.Bind(ControllerKind.Automation);
                        var command = SubmitResearch(game, selected); Equal(true, game.AdvanceOne());
                        ulong draws = runtime.GameplayRandom.Draws;
                        foreach (int answer in ResearchNavigation.Take(boundary)) ResearchReply(game, command, answer);
                        var prompt = game.Player.Result(command)!.Interaction!;
                        Equal(boundary is 4 or 8 ? new EncyclopediaSubject(EncyclopediaSubjectKind.Advance, 1) : null,
                            EncyclopediaSubject.FromTarget(prompt.Spec.Target));
                        // An already offered help operand and already prepared page survive live rule edits.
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
                        if (accepted) Equal(true, task.Reply(prompt.Id, ResearchNavigation[boundary]).Accepted);
                        RestoreResearchOwner(game, ordinary, new([task.Identity]), (restored, target, tasks) =>
                        {
                            Equal(task.Updates(), tasks.Single().Updates());
                            SameResearchOwners(game, runtime, restored, target, command);
                            if (!accepted)
                            {
                                Equal(false, restored.AdvanceOne()); Equal(prompt, restored.Player.Result(command)!.Interaction);
                                Equal(true, task.Reply(prompt.Id, ResearchNavigation[boundary]).Accepted);
                                Equal(true, tasks.Single().Reply(prompt.Id, ResearchNavigation[boundary]).Accepted);
                            }
                            Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                            SameResearchOwners(game, runtime, restored, target, command);
                            foreach (int answer in ResearchNavigation.Skip(boundary + 1))
                            {
                                ResearchReply(game, command, answer); ResearchReply(restored, command, answer);
                                SameResearchOwners(game, runtime, restored, target, command);
                            }
                            Equal(CommandStatus.Completed, restored.Player.Result(command)!.Status);
                            Equal((short)1, target.World.Civilizations[selected.Value].Researching);
                            Equal((short)123, target.World.Civilizations[selected.Value].ResearchProgress);
                            Equal(default(AdvanceSet), target.World.Civilizations[selected.Value].Advances);
                            Equal(draws, target.GameplayRandom.Draws);
                            Equal(true, restored.Editor.Status.Available);
                        });
                    });
    }
    private static void ResearchEditorNativeCancellation()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (int boundary in new[] { 1, 3, 4, 6, 8 })
                WithResearchOwner(ordinary, true, (game, runtime, selected) =>
                {
                    var command = SubmitResearch(game, selected); Equal(true, game.AdvanceOne());
                    foreach (int answer in ResearchNavigation.Take(boundary)) ResearchReply(game, command, answer);
                    Equal(true, game.Player.Cancel(command).Accepted);
                    RestoreResearchOwner(game, ordinary, new([]), (restored, target, _) =>
                    {
                        SameResearchOwners(game, runtime, restored, target, command);
                        Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                        SameResearchOwners(game, runtime, restored, target, command);
                        Equal((short)73, target.World.Civilizations[selected.Value].Researching);
                        // Nested goal cancellation can rebuild its list; cancel until the outer chooser returns.
                        for (int i = 0; i < 3 && restored.Player.Result(command)!.Interaction!.Spec.Cancellable; ++i)
                        {
                            Equal(true, game.Player.Cancel(command).Accepted); Equal(true, restored.Player.Cancel(command).Accepted);
                            Equal(true, game.AdvanceOne()); Equal(true, restored.AdvanceOne());
                        }
                        Equal(false, restored.Player.Result(command)!.Interaction!.Spec.Cancellable);
                        ResearchReply(game, command, -1); ResearchReply(restored, command, -1);
                        SameResearchOwners(game, runtime, restored, target, command);
                        Equal((short)-1, target.World.Civilizations[selected.Value].Researching);
                    });
                });
    }
    private static void ResearchEditorNativeCorruption()
    {
        foreach (bool ordinary in new[] { false, true })
            WithResearchOwner(ordinary, true, (game, _, selected) =>
            {
                var command = SubmitResearch(game, selected); Equal(true, game.AdvanceOne());
                byte[] image = ordinary ? NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner())
                    : NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                var illustratedOptions = game.Player.Result(command)!.Interaction!.Spec.Options.Where(o => o.Illustration is not null).ToArray();
                Equal(true, illustratedOptions.Length > 0);
                int metadataOffset = 8;
                for (int i = 0; i < (ordinary ? 4 : 5); ++i)
                { metadataOffset += 4 + BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(metadataOffset)); }
                byte[] metadata = image[(metadataOffset + 4)..^32];
                foreach (var option in illustratedOptions)
                {
                    // Independently encode the v2 option record to locate only this
                    // authored fixture's option copies, not arbitrary game bytes.
                    var record = new ByteWriter(); record.U8(2); record.I32(option.Value);
                    record.I32(option.Label.Length); record.Append(Encoding.Unicode.GetBytes(option.Label));
                    record.I32(option.Detail.Length); record.Append(Encoding.Unicode.GetBytes(option.Detail));
                    record.I32((int)option.Illustration!.Kind); record.I32(option.Illustration.Index);
                    byte[] signature = record.ToArray();
                    int index = metadata.AsSpan().IndexOf(signature); Equal(true, index >= 0);
                    foreach (int field in new[] { 0, signature.Length - 8, signature.Length - 4 })
                    {
                        byte[] bad = image[..^32].ToArray(); int offset = metadataOffset + 4 + index + field;
                        if (field == 0) bad[offset] = 3;
                        else BinaryPrimitives.WriteInt32LittleEndian(bad.AsSpan(offset), -1);
                        var sealedBad = NativeRecordSeal(bad);
                        if (ordinary) Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(sealedBad));
                        else Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(sealedBad));
                    }
                }
                // Downgrade every exact option copy to the legacy v1 record. The
                // reader must retain absent metadata, not recompute it from rules.
                foreach (var option in illustratedOptions)
                {
                    var record = new ByteWriter(); record.U8(2); record.I32(option.Value);
                    record.I32(option.Label.Length); record.Append(Encoding.Unicode.GetBytes(option.Label));
                    record.I32(option.Detail.Length); record.Append(Encoding.Unicode.GetBytes(option.Detail));
                    record.I32((int)option.Illustration!.Kind); record.I32(option.Illustration.Index);
                    byte[] signature = record.ToArray(), legacy = signature[..^8]; legacy[0] = 1;
                    int count = 0, index;
                    while ((index = metadata.AsSpan().IndexOf(signature)) >= 0)
                    { metadata = [.. metadata.AsSpan(0, index), .. legacy, .. metadata.AsSpan(index + signature.Length)]; ++count; }
                    Equal(true, count >= 2);
                }
                var oldBody = new ByteWriter(); oldBody.Append(image.AsSpan(0, metadataOffset)); oldBody.I32(metadata.Length); oldBody.Append(metadata);
                byte[] oldImage = NativeRecordSeal(oldBody.ToArray());
                if (ordinary)
                {
                    var old = NativeSinglePlayerOwnerStateCodec.Decode(oldImage);
                    WithRestoredOrdinaryOwner(old, (restored, _) =>
                    {
                        Equal(true, restored.Game.Player.Result(command)!.Interaction!.Spec.Options.All(o => o.Illustration is null));
                        ResearchReply(restored.Game, command, -1);
                        Equal(CommandStatus.Completed, restored.Game.Player.Result(command)!.Status);
                    });
                    BytesEqual(oldImage, NativeSinglePlayerOwnerStateCodec.Encode(old));
                }
                else
                {
                    var old = NativeScenarioOwnerStateCodec.Decode(oldImage);
                    WithRestoredNativeOwnerState(old, (restored, _) =>
                    {
                        Equal(true, restored.Game.Player.Result(command)!.Interaction!.Spec.Options.All(o => o.Illustration is null));
                        ResearchReply(restored.Game, command, -1);
                        Equal(CommandStatus.Completed, restored.Game.Player.Result(command)!.Status);
                    });
                    BytesEqual(oldImage, NativeScenarioOwnerStateCodec.Encode(old));
                }
                string call = $"editor-research/{game.Player.Identity.Session.Value}/{command.Value}";
                int text = image.AsSpan().IndexOf(Encoding.Unicode.GetBytes(call)); Equal(true, text > 13);
                int phase = text + call.Length * 2;
                foreach (int corruption in Enumerable.Range(0, 10))
                {
                    var bytes = image[..^32].ToArray();
                    if (corruption == 0) bytes[7] = (byte)(ordinary ? '3' : '6');
                    if (corruption == 1) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(text - 12), 0); // selected civilization
                    if (corruption == 2) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(text - 8), 2); // forced must be exactly 1
                    if (corruption == 3) bytes[text] = (byte)'X';
                    if (corruption == 4) bytes[phase] = 0; // started
                    if (corruption == 5) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(phase + 1), 100); // recommendation
                    if (corruption == 6) bytes[phase + 5] = 1; // finished
                    if (corruption == 7) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(phase + 6), 0); // result must remain absent
                    if (corruption == 8) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(phase + 21), -1); // required options list
                    if (corruption == 9) BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(phase + 21), 101); // bounded options allocation
                    var sealedBytes = NativeRecordSeal(bytes);
                    if (ordinary) Throws<InvalidDataException>(() => NativeSinglePlayerOwnerStateCodec.Decode(sealedBytes));
                    else Throws<InvalidDataException>(() => NativeScenarioOwnerStateCodec.Decode(sealedBytes));
                }
                Equal(CommandStatus.AwaitingInteraction, game.Player.Result(command)!.Status);
            });
    }
    private static void ResearchEditorNativeReplay()
    {
        foreach (int boundary in new[] { -1, 0, 3, 8 })
            foreach (bool accepted in new[] { false, true })
                WithResearchOwner(false, true, (game, runtime, selected) =>
                {
                    var command = SubmitResearch(game, selected);
                    if (boundary >= 0)
                    {
                        Equal(true, game.AdvanceOne());
                        foreach (int answer in ResearchNavigation.Take(boundary)) ResearchReply(game, command, answer);
                        if (accepted) Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, ResearchNavigation[boundary]).Accepted);
                    }
                    else if (accepted) Equal(true, game.Player.Cancel(command).Accepted);
                    using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
                    if (boundary < 0 || accepted) Equal(true, game.AdvanceOne());
                    if (boundary >= 0 || !accepted)
                        foreach (int answer in ResearchNavigation.Skip(Math.Max(0, boundary + (accepted ? 1 : 0)))) ResearchReply(game, command, answer);
                    Equal(accepted && boundary < 0 ? CommandStatus.Cancelled : CommandStatus.Completed, game.Player.Result(command)!.Status);
                    var document = recording.Capture(); Equal("OC2OWN07", Encoding.ASCII.GetString(document.Owner.ToArray(), 0, 8));
                    WithReplayedNativeScenario(document, (restored, target) => SameResearchOwners(game, runtime, restored, target, command));
                });
    }
}
