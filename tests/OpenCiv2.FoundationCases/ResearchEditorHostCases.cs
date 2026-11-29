using System.Buffers.Binary;
using System.Security.Cryptography;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 §6 / V03 §5: trusted revision-bound admission to the actual gameplay owner.
    private static void ResearchEditorHostAdmission()
    {
        using var f = new GeneratedOwnerFixture(); using var game = f.Start()!;
        var editor = game.Editor; var human = game.Player.Identity.Observer;
        Equal("editor_busy", editor.SubmitResearchChoice(new(0, human)).Code);
        OwnedCommand(game, SinglePlayerSession.Advance);
        Equal("editor_disabled", editor.SubmitResearchChoice(new(0, human)).Code);
        Equal(true, editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var before = NativeWorldRecordCodec.Encode(f.Loaded!.World); var random = f.Loaded.GameplayRandom.Capture();
        var draft = new ResearchChoiceWorldEdit(editor.InspectCivilizations()!.Revision, human);
        Equal("stale_target", editor.SubmitResearchChoice(draft with { Revision = draft.Revision - 1 }).Code);
        Equal("edit_unavailable", editor.SubmitResearchChoice(draft with { Civilization = new(0) }).Code);
        Equal("edit_unavailable", editor.SubmitResearchChoice(draft with { Civilization = new(255) }).Code);
        Equal(false, game.Player.Commands().Any(c => c.Name == "editor.research-choice"));
        Equal("command_not_available", game.Player.Submit(new("editor.research-choice", new([]))).Code);
        var developer = f.Loaded.Bind(game.Player.Identity.Participant, ControllerKind.Scripted, AccessClass.Developer);
        Equal("command_not_available", developer.Submit(new("editor.research-choice", new([]))).Code);
        f.Loaded.Revoke(developer.Identity.Controller);
        var command = editor.SubmitResearchChoice(draft).Correlation.Command;
        Equal("editor_busy", editor.SubmitResearchChoice(draft).Code);
        Equal("editor_busy", editor.SubmitTechnology(new(draft.Revision, human, 0)).Code);
        Equal("decision_or_command_pending", game.Player.Submit(new(SinglePlayerSession.EndTurn, new([]))).Code);
        Equal(true, game.Player.Cancel(command).Accepted); Equal(true, game.AdvanceOne());
        Equal(CommandStatus.Cancelled, game.Player.Result(command)!.Status);
        BytesEqual(before, NativeWorldRecordCodec.Encode(f.Loaded.World)); Equal(random, f.Loaded.GameplayRandom.Capture());
        Equal(true, editor.Status.Available);
        Equal(true, editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, editor.InspectCivilizations()!.Revision, human, 123)).Accepted);
        Equal("stale_target", editor.SubmitResearchChoice(draft).Code);
        game.Dispose(); Throws<ObjectDisposedException>(() => editor.SubmitResearchChoice(draft));
    }
    private static void PrepareResearchEditor(SessionRuntime runtime, CivilizationSlot selected)
    {
        var world = runtime.World; var rules = runtime.Process.Rules.Definitions;
        world.Globals.Turn = 0; world.Multiplayer.Saved.AutoplayActive = true;
        world.Globals.GameOptions.Advice = true;
        world.Civilizations[selected.Value].Advances = default;
        world.Civilizations[selected.Value].Researching = 73;
        world.Civilizations[selected.Value].ResearchProgress = 123;
        for (int a = 0; a < RuleLimits.Advances; ++a)
        { rules.Advances[a] = rules.Advances[a] with { Enabled = a < 3, AiValue = 10, Prerequisites = new([AdvanceReference.None, AdvanceReference.None]) }; }
    }
    private static void ResearchEditorHostChoices()
    {
        foreach (bool foreign in new[] { false, true })
            foreach (int answer in new[] { -1, 1 })
                WithScenarioTechnologyOwner((game, runtime, other) =>
                {
                    var selected = foreign ? new CivilizationSlot((byte)other) : game.Player.Identity.Observer;
                    PrepareResearchEditor(runtime, selected);
                    using var recording = BeginFixtureNativeReplay(game);
                    Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                    var draft = new ResearchChoiceWorldEdit(game.Editor.InspectCivilizations()!.Revision, selected);
                    Equal("edit_unavailable", game.Editor.SubmitResearchChoice(draft with { Civilization = new(255) }).Code);
                    var command = game.Editor.SubmitResearchChoice(draft).Correlation.Command;
                    Equal(true, game.AdvanceOne()); var pending = game.Player.Result(command)!;
                    Equal(CommandStatus.AwaitingInteraction, pending.Status);
                    Equal(game.Player.Identity.Participant, pending.Interaction!.Recipient);
                    Equal(game.Player.Identity.Observer, pending.Interaction.Observer);
                    Sequence(new[] { 0, 1, 2, 100, 1000, 1001, 1002, -1 }, pending.Interaction.Spec.Choices);
                    Equal((short)73, runtime.World.Civilizations[selected.Value].Researching);
                    Equal(false, game.Player.Cancel(command).Accepted);
                    ulong draws = runtime.GameplayRandom.Draws;
                    var originalPrompt = pending.Interaction.Id;
                    Equal(true, game.Player.Reply(originalPrompt, 1001).Accepted); game.AdvanceOne();
                    Equal(true, game.Player.Result(command)!.Interaction!.Spec.Prompt.Contains(RuleText.Display(runtime.Process.Rules.Definitions.Advances[1].Identity.Name), StringComparison.Ordinal));
                    Reply(0);
                    Reply(100);
                    Equal(true, game.Player.Cancel(command).Accepted); game.AdvanceOne();
                    Equal((short)73, runtime.World.Civilizations[selected.Value].Researching);
                    Equal(false, game.Player.Reply(originalPrompt, answer).Accepted);
                    Reply(answer);
                    var result = game.Player.Result(command)!;
                    Equal(CommandStatus.Completed, result.Status);
                    Equal("editor.research.selected", result.Committed.Last().Name);
                    Equal((short)answer, runtime.World.Civilizations[selected.Value].Researching);
                    Equal((short)123, runtime.World.Civilizations[selected.Value].ResearchProgress);
                    Equal(default(AdvanceSet), runtime.World.Civilizations[selected.Value].Advances);
                    Equal(draws, runtime.GameplayRandom.Draws); Equal(true, game.Editor.Status.Available);
                    WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
                    {
                        SameNativeReplayWorld(runtime, target); Equal(result, restored.Game.Player.Result(command));
                        Equal(false, restored.Game.Player.Commands().Any(c => c.Name == "editor.research-choice"));
                    });
                    WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
                    void Reply(int choice)
                    {
                        Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, choice).Accepted);
                        Equal(true, game.AdvanceOne());
                    }
                }, false);
    }
    private static void ResearchEditorOrdinaryTerminalSave()
    {
        WithOrdinaryOwner((game, runtime) =>
        {
            if (!game.NeedsInput) OwnedCommand(game, SinglePlayerSession.Advance);
            var human = game.Player.Identity.Observer; PrepareResearchEditor(runtime, human);
            Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
            var command = game.Editor.SubmitResearchChoice(new(game.Editor.InspectCivilizations()!.Revision, human)).Correlation.Command;
            Equal(true, game.AdvanceOne());
            Equal(true, game.Player.Reply(game.Player.Result(command)!.Interaction!.Id, 2).Accepted); game.AdvanceOne();
            Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
            var saved = NativeSinglePlayerOwnerStateCodec.Decode(NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner()));
            WithRestoredOrdinaryOwner(saved, (restored, target) =>
            {
                SameNativeReplayWorld(runtime, target); Equal(game.Player.Result(command), restored.Game.Player.Result(command));
                Equal("command_not_available", restored.Game.Player.Submit(new("editor.research-choice", new([]))).Code);
                Equal(true, restored.Game.Editor.Status.Available);
            });
        });
    }
    private static void ResearchEditorReplayCodec()
    {
        var input = new SinglePlayerReplayInput.ResearchChoiceEditor(new(ulong.MaxValue, new(255)), new(123), CommandStatus.Rejected, "edit_unavailable");
        var document = CodecDocument(input); document = document with { Tape = document.Tape with { RulesSha256 = ReplayScript } };
        byte[] bytes = SinglePlayerReplayCodec.Encode(document); Equal(11u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        Equal(document, SinglePlayerReplayCodec.Decode(bytes));
        foreach (uint version in new uint[] { 9, 10 })
        {
            var older = bytes.ToArray(); BinaryPrimitives.WriteUInt32LittleEndian(older.AsSpan(8), version);
            SHA256.HashData(older.AsSpan(0, older.Length - 32)).CopyTo(older, older.Length - 32);
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(older));
        }
    }
}
