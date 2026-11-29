using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 §3 / V03 §9: trusted revision-bound admission to the actual gameplay owner.
    private static void ResearchCompletionHostAdmission()
    {
        using var f = new GeneratedOwnerFixture(); using var game = f.Start()!;
        var editor = game.Editor; var human = game.Player.Identity.Observer;
        Equal("editor_busy", editor.SubmitResearchCompletion(new(0, human)).Code);
        OwnedCommand(game, SinglePlayerSession.Advance);
        Equal("editor_disabled", editor.SubmitResearchCompletion(new(0, human)).Code);
        Equal(true, editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var before = NativeWorldRecordCodec.Encode(f.Loaded!.World); var random = f.Loaded.GameplayRandom.Capture();
        var draft = new ResearchCompletionWorldEdit(editor.InspectCivilizations()!.Revision, human);
        Equal("stale_target", editor.SubmitResearchCompletion(draft with { Revision = draft.Revision - 1 }).Code);
        Equal("edit_unavailable", editor.SubmitResearchCompletion(draft with { Civilization = new(0) }).Code);
        Equal("edit_unavailable", editor.SubmitResearchCompletion(draft with { Civilization = new(255) }).Code);
        Equal(false, game.Player.Commands().Any(c => c.Name == "editor.research-completion"));
        Equal("command_not_available", game.Player.Submit(new("editor.research-completion", new([]))).Code);
        var developer = f.Loaded.Bind(game.Player.Identity.Participant, ControllerKind.Scripted, AccessClass.Developer);
        Equal("command_not_available", developer.Submit(new("editor.research-completion", new([]))).Code);
        f.Loaded.Revoke(developer.Identity.Controller);
        var command = editor.SubmitResearchCompletion(draft).Correlation.Command;
        Equal("editor_busy", editor.SubmitResearchCompletion(draft).Code);
        Equal("editor_busy", editor.SubmitTechnology(new(draft.Revision, human, 0)).Code);
        Equal("decision_or_command_pending", game.Player.Submit(new(SinglePlayerSession.EndTurn, new([]))).Code);
        Equal(true, game.Player.Cancel(command).Accepted); Equal(true, game.AdvanceOne());
        Equal(CommandStatus.Cancelled, game.Player.Result(command)!.Status);
        BytesEqual(before, NativeWorldRecordCodec.Encode(f.Loaded.World)); Equal(random, f.Loaded.GameplayRandom.Capture());
        Equal(true, editor.Status.Available);
        Equal(true, editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, editor.InspectCivilizations()!.Revision, human, 123)).Accepted);
        Equal("stale_target", editor.SubmitResearchCompletion(draft).Code);
        game.Dispose(); Throws<ObjectDisposedException>(() => editor.SubmitResearchCompletion(draft));
    }
    private static void PrepareCompletionEditor(SessionRuntime runtime, CivilizationSlot selected, int advance)
    {
        PrepareResearchEditor(runtime, selected);
        var world = runtime.World; var rules = runtime.Process.Rules.Definitions;
        world.Globals.Turn = 10; world.Multiplayer.Saved.AutoplayActive = false;
        world.Civilizations[selected.Value].Researching = (short)advance;
        world.Civilizations[selected.Value].NumAdvances = 0;
        world.Civilizations[selected.Value].Government = Government.Despotism;
        rules.Advances[54] = rules.Advances[54] with { Enabled = true };
    }
    private static void ResearchCompletionHostHuman()
    {
        foreach (bool initial in new[] { false, true })
            foreach (bool revolution in new[] { false, true })
                WithScenarioTechnologyOwner((game, runtime, _) =>
                {
                    var human = game.Player.Identity.Observer; PrepareCompletionEditor(runtime, human, initial ? -1 : 54);
                    using var recording = BeginFixtureNativeReplay(game);
                    Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                    var draft = new ResearchCompletionWorldEdit(game.Editor.InspectCivilizations()!.Revision, human);
                    Equal("edit_unavailable", game.Editor.SubmitResearchCompletion(draft with { Civilization = new(255) }).Code);
                    var command = game.Editor.SubmitResearchCompletion(draft).Correlation.Command;
                    Equal(true, game.AdvanceOne()); var pending = game.Player.Result(command)!;
                    Equal(CommandStatus.AwaitingInteraction, pending.Status);
                    Equal(game.Player.Identity.Participant, pending.Interaction!.Recipient);
                    Equal(false, pending.Interaction.Spec.Choices.Contains(-1));
                    Equal(false, game.Player.Cancel(command).Accepted);
                    Equal((short)(initial ? 123 : 0), runtime.World.Civilizations[human.Value].ResearchProgress);
                    Equal(!initial, runtime.World.Civilizations[human.Value].Advances.Contains(54));
                    var old = pending.Interaction.Id;
                    Reply(1001); Reply(0); Reply(100);
                    Equal(true, game.Player.Cancel(command).Accepted); game.AdvanceOne();
                    Equal(false, game.Player.Reply(old, 0).Accepted);
                    Reply(0);
                    if (initial) Reply(1);
                    else
                    {
                        Equal(true, game.Player.Result(command)!.Interaction!.Spec.Prompt.StartsWith("Begin a revolution", StringComparison.Ordinal));
                        if (revolution) Reply(1);
                        else { Equal(true, game.Player.Cancel(command).Accepted); game.AdvanceOne(); }
                    }
                    var result = game.Player.Result(command)!; Equal(CommandStatus.Completed, result.Status);
                    Equal(new CommandValue.Integer(initial ? 0 : 54), result.Result[0].Value);
                    Equal("editor.research.completed", result.Committed.Last().Name);
                    Equal(1, result.Committed.Count(e => e.Name == "editor.research.completed"));
                    Equal((short)(initial ? 1 : 0), runtime.World.Civilizations[human.Value].Researching);
                    Equal((short)0, runtime.World.Civilizations[human.Value].ResearchProgress);
                    Equal((byte)1, runtime.World.Civilizations[human.Value].NumAdvances);
                    Equal(!initial && revolution ? Government.Anarchy : Government.Despotism, runtime.World.Civilizations[human.Value].Government);
                    Equal(true, game.Editor.Status.Available);
                    WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
                    {
                        SameNativeReplayWorld(runtime, target); Equal(result, restored.Game.Player.Result(command));
                        Equal(false, restored.Game.Player.Commands().Any(c => c.Name == "editor.research-completion"));
                    });
                    var document = recording.Capture();
                    WithReplayedNativeScenario(document, (_, target) => SameNativeReplayWorld(runtime, target));
                    if (!initial && !revolution)
                    {
                        int index = Enumerable.Range(0, document.Replay.Tape.Frames.Count).First(i =>
                            document.Replay.Tape.Frames[i].Input is SinglePlayerReplayInput.ResearchCompletionEditor { Status: CommandStatus.Pending });
                        var input = (SinglePlayerReplayInput.ResearchCompletionEditor)document.Replay.Tape.Frames[index].Input;
                        foreach (var changed in new[] { input with { Id = new(input.Id.Value + 1) }, input with { Status = CommandStatus.Rejected },
                            input with { Code = "changed" }, input with { Edit = input.Edit with { Revision = 0 } } })
                        {
                            var tampered = document with
                            {
                                Replay = document.Replay with
                                {
                                    Tape = document.Replay.Tape with
                                    {
                                        Frames = new(document.Replay.Tape.Frames.Select((frame, i) => i == index ? frame with { Input = changed } : frame))
                                    }
                                }
                            };
                            using var next = new LoadedOwnerFixture();
                            Throws<InvalidDataException>(() => { using var rejected = RunNativeReplay(tampered, next); });
                        }
                    }
                    void Reply(int answer)
                    {
                        Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, answer).Accepted);
                        Equal(true, game.AdvanceOne());
                    }
                }, false);
    }
    private static void ResearchCompletionHostGrants()
    {
        foreach (bool library in new[] { false, true })
            foreach (int answer in new[] { -1, 0, 1 })
                WithScenarioTechnologyOwner((game, runtime, other) =>
                {
                    var selected = new CivilizationSlot((byte)other);
                    PrepareCompletionEditor(runtime, selected, 54);
                    using var recording = BeginFixtureNativeReplay(game);
                    Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                    var command = game.Editor.SubmitResearchCompletion(new(game.Editor.InspectCivilizations()!.Revision, selected)).Correlation.Command;
                    Equal(true, game.AdvanceOne()); var pending = game.Player.Result(command)!;
                    Equal(CommandStatus.AwaitingInteraction, pending.Status); Equal(game.Player.Identity.Participant, pending.Interaction!.Recipient);
                    Equal(true, pending.Interaction.Spec.Prompt.StartsWith(library ? "Begin a revolution" : "Receive an emissary", StringComparison.Ordinal));
                    Equal(true, runtime.World.Civilizations[other].Advances.Contains(54));
                    Equal((short)-1, runtime.World.Civilizations[other].Researching); Equal((short)0, runtime.World.Civilizations[other].ResearchProgress);
                    Equal(true, answer < 0 ? game.Player.Cancel(command).Accepted : game.Player.Reply(pending.Interaction.Id, answer).Accepted);
                    Equal(true, game.AdvanceOne()); var result = game.Player.Result(command)!;
                    Equal(CommandStatus.Completed, result.Status); Equal(new CommandValue.Integer(54), result.Result[0].Value);
                    Equal((byte)1, runtime.World.Civilizations[other].NumAdvances); Equal(true, game.Editor.Status.Available);
                    WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
                    { SameNativeReplayWorld(runtime, target); Equal(result, restored.Game.Player.Result(command)); });
                    WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
                }, library);
    }
    private static void ResearchCompletionOrdinaryTerminal()
    {
        foreach (int advance in new[] { -1, 54, 89 })
            foreach (bool cancelled in new[] { false, true })
                WithOrdinaryOwner((game, runtime) =>
                {
                    if (!game.NeedsInput) OwnedCommand(game, SinglePlayerSession.Advance);
                    var human = game.Player.Identity.Observer; PrepareCompletionEditor(runtime, human, advance);
                    runtime.World.Globals.Turn = 0; runtime.World.Civilizations[human.Value].FutureTechs = 255;
                    Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                    var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
                    var command = game.Editor.SubmitResearchCompletion(new(game.Editor.InspectCivilizations()!.Revision, human)).Correlation.Command;
                    if (cancelled) Equal(true, game.Player.Cancel(command).Accepted);
                    Equal(true, game.AdvanceOne()); var result = game.Player.Result(command)!;
                    Equal(cancelled ? CommandStatus.Cancelled : CommandStatus.Completed, result.Status);
                    if (cancelled)
                    { BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture()); }
                    else
                    {
                        int completed = ((CommandValue.Integer)result.Result[0].Value).Value;
                        if (advance >= 0) Equal(advance, completed);
                        else Equal(true, completed is >= 0 and < 100);
                        Equal((short)-1, runtime.World.Civilizations[human.Value].Researching);
                        Equal((short)0, runtime.World.Civilizations[human.Value].ResearchProgress);
                        Equal((byte)0, runtime.World.Civilizations[human.Value].NumAdvances); // V03 §10 turn-zero early return.
                        if (advance == 89) Equal((byte)0, runtime.World.Civilizations[human.Value].FutureTechs);
                    }
                    var saved = NativeSinglePlayerOwnerStateCodec.Decode(NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner()));
                    WithRestoredOrdinaryOwner(saved, (restored, target) =>
                    {
                        SameNativeReplayWorld(runtime, target); Equal(result, restored.Game.Player.Result(command));
                        Equal("command_not_available", restored.Game.Player.Submit(new("editor.research-completion", new([]))).Code);
                        Equal(true, restored.Game.Editor.Status.Available);
                    });
                });
    }
    private static void ResearchCompletionHostRevalidation()
    {
        foreach (int operation in new[] { 0, 1, 2 })
            foreach (bool remove in new[] { false, true })
                WithOrdinaryOwner((game, runtime) =>
                {
                    if (!game.NeedsInput) OwnedCommand(game, SinglePlayerSession.Advance);
                    var human = game.Player.Identity.Observer; PrepareCompletionEditor(runtime, human, 54);
                    Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                    ulong revision = game.Editor.InspectCivilizations()!.Revision;
                    var command = (operation switch
                    {
                        0 => game.Editor.SubmitResearchCompletion(new(revision, human)),
                        1 => game.Editor.SubmitResearchChoice(new(revision, human)),
                        _ => game.Editor.SubmitTechnology(new(revision, human, 54))
                    }).Correlation.Command;
                    if (remove) runtime.World.Globals.CivsAlive = runtime.World.Globals.CivsAlive.With(human.Value, false);
                    else runtime.World.Globals.GameOptions.CheatMode = false;
                    var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
                    Equal(true, game.AdvanceOne()); var result = game.Player.Result(command)!;
                    Equal(CommandStatus.Failed, result.Status); Equal(remove ? "edit_unavailable" : "editor_disabled", result.Code);
                    BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture());
                });
    }
    private static void ResearchCompletionReplayCodec()
    {
        var input = new SinglePlayerReplayInput.ResearchCompletionEditor(new(ulong.MaxValue, new(255)), new(123), CommandStatus.Rejected, "edit_unavailable");
        var document = CodecDocument(input); document = document with { Tape = document.Tape with { RulesSha256 = ReplayScript } };
        byte[] bytes = SinglePlayerReplayCodec.Encode(document); Equal(12u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        Equal(document, SinglePlayerReplayCodec.Decode(bytes));
        foreach (uint version in new uint[] { 9, 10, 11 })
        {
            var older = bytes.ToArray(); BinaryPrimitives.WriteUInt32LittleEndian(older.AsSpan(8), version);
            SHA256.HashData(older.AsSpan(0, older.Length - 32)).CopyTo(older, older.Length - 32);
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(older));
        }
        var scenario = document.Tape.Initial with { ScenarioSha256 = ReplayScript };
        document = document with { Tape = document.Tape with { Initial = scenario, Frames = new(document.Tape.Frames.Select(frame => frame with { After = scenario })) } };
        Equal(document, SinglePlayerReplayCodec.Decode(SinglePlayerReplayCodec.Encode(document)));
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(document with { Tape = document.Tape with { RulesSha256 = null } }));
        // V12 must retain the optional name-field byte for earlier civilization edits even when none sets names.
        var earlier = new SinglePlayerReplayInput.CivilizationEditor(new(CivilizationWorldEditKind.Treasury, 0, new(1), 123),
            new(true, ""), ReplayScript, ReplayScript);
        document = document with { Tape = document.Tape with { Frames = new(document.Tape.Frames.Append(new(earlier, scenario))) } };
        Equal(document, SinglePlayerReplayCodec.Decode(SinglePlayerReplayCodec.Encode(document)));
    }
}
