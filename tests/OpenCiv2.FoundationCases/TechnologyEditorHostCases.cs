using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 §3 / V03: trusted admission to the actual owner graph, not a player command.
    private static void TechnologyEditorHostAdmission()
    {
        using var fixture = new GeneratedOwnerFixture(); using var game = fixture.Start()!;
        var editor = game.Editor; var human = game.Player.Identity.Observer;
        Equal("editor_busy", editor.SubmitTechnology(new(0, human, AdvanceIds.Monarchy)).Code);
        OwnedCommand(game, SinglePlayerSession.Advance);
        Equal(null, editor.InspectTechnologies(human));
        Equal("editor_disabled", editor.SubmitTechnology(new(0, human, AdvanceIds.Monarchy)).Code);
        Equal(true, editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var view = editor.InspectTechnologies(human)!;
        var before = NativeWorldRecordCodec.Encode(fixture.Loaded!.World);
        Equal(view, editor.InspectTechnologies(human));
        Equal(null, editor.InspectTechnologies(new(0))); Equal(null, editor.InspectTechnologies(new(255)));
        Sequence(view.Advances.Select(a => a.Advance).Order(), view.Advances.Select(a => a.Advance));
        var draft = new TechnologyWorldEdit(view.Revision, human, view.Advances[0].Advance);
        Equal("edit_unavailable", editor.SubmitTechnology(draft with { Civilization = new(255) }).Code);
        Equal("invalid_choice", editor.SubmitTechnology(draft with { Advance = -1 }).Code);
        Equal("invalid_choice", editor.SubmitTechnology(draft with { Advance = 100, All = true }).Code);
        Equal("stale_target", editor.SubmitTechnology(draft with { Revision = view.Revision - 1 }).Code);
        Equal(false, game.Player.Commands().Any(c => c.Name == "editor.technology"));
        Equal("command_not_available", game.Player.Submit(new("editor.technology", new([]))).Code);
        var developer = fixture.Loaded.Bind(game.Player.Identity.Participant, ControllerKind.Scripted, AccessClass.Developer);
        Equal("command_not_available", developer.Submit(new("editor.technology", new([]))).Code);
        fixture.Loaded.Revoke(developer.Identity.Controller);
        BytesEqual(before, NativeWorldRecordCodec.Encode(fixture.Loaded.World));
        var command = editor.SubmitTechnology(draft).Correlation.Command;
        Equal("editor_busy", editor.SubmitTechnology(draft).Code);
        Equal(null, editor.InspectTechnologies(human));
        Equal("decision_or_command_pending", game.Player.Submit(new(SinglePlayerSession.EndTurn, new([]))).Code);
        Equal(true, game.Player.Cancel(command).Accepted);
        Equal(true, game.AdvanceOne()); Equal(CommandStatus.Cancelled, game.Player.Result(command)!.Status);
        BytesEqual(before, NativeWorldRecordCodec.Encode(fixture.Loaded.World));
        Equal(true, editor.Status.Available);
    }

    private static void TechnologyEditorHostDecisions()
    {
        foreach (bool library in new[] { false, true })
            foreach (int answer in new[] { -1, 0, 1 })
                WithScenarioTechnologyOwner((game, runtime, other) =>
                {
                    runtime.Process.Rules.Definitions.Advances[AdvanceIds.Monarchy] =
                        runtime.Process.Rules.Definitions.Advances[AdvanceIds.Monarchy] with { Enabled = true };
                    using var recording = BeginFixtureNativeReplay(game);
                    Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                    var slot = new CivilizationSlot((byte)other);
                    int previousKnowledge = Enumerable.Range(0, RuleLimits.Advances)
                        .Count(a => CivilizationKnowledge.KnowsAdvance(runtime.World.Civilizations, other, a));
                    var draft = new TechnologyWorldEdit(game.Editor.InspectTechnologies(slot)!.Revision, slot, AdvanceIds.Monarchy);
                    var command = game.Editor.SubmitTechnology(draft).Correlation.Command;
                    Equal(false, game.CanCaptureNativeScenarioOwner);
                    Equal(true, game.AdvanceOne());
                    var pending = game.Player.Result(command)!;
                    Equal(CommandStatus.AwaitingInteraction, pending.Status);
                    Equal(game.Player.Identity.Participant, pending.Interaction!.Recipient);
                    Equal(true, pending.Interaction.Spec.Prompt.StartsWith(library ? "Begin a revolution" : "Receive an emissary", StringComparison.Ordinal));
                    Equal(true, runtime.World.Civilizations[other].Advances.Contains(AdvanceIds.Monarchy));
                    Equal("editor_busy", game.Editor.SubmitTechnology(draft).Code);
                    Equal(false, game.CanCaptureNativeScenarioOwner);
                    Equal(true, answer < 0 ? game.Player.Cancel(command).Accepted : game.Player.Reply(pending.Interaction.Id, answer).Accepted);
                    for (int i = 0; i < 20 && !game.Player.Result(command)!.Status.Terminal(); ++i)
                    { Equal(true, game.AdvanceOne()); }
                    Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
                    Equal(true, game.Editor.Status.Available);
                    Equal((byte)(previousKnowledge + 1), runtime.World.Civilizations[other].NumAdvances);
                    Equal(game.Player.Result(command)!.Committed.Last().Name, "editor.technology.completed");
                    WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
                    {
                        SameNativeReplayWorld(runtime, target);
                        Equal(game.Player.Result(command), restored.Game.Player.Result(command));
                        Equal(false, restored.Game.Player.Commands().Any(c => c.Name == "editor.technology"));
                    });
                    WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
                }, library);
    }

    private static void TechnologyEditorHostBulk()
    {
        WithScenarioTechnologyOwner((game, runtime, _) =>
        {
            var world = runtime.World; var human = game.Player.Identity.Observer;
            world.Globals.Turn = 0; world.Civilizations[human.Value].FutureTechs = 0;
            world.Globals.WonderCity[WonderIds.GreatLibrary] = -1;
            using var recording = BeginFixtureNativeReplay(game);
            Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
            var view = game.Editor.InspectTechnologies(human)!;
            var command = game.Editor.SubmitTechnology(new(view.Revision, human, view.Advances[0].Advance, true)).Correlation.Command;
            for (int i = 0; i < 100; ++i)
            {
                Equal(true, game.AdvanceOne());
                Equal(i == 99 ? CommandStatus.Completed : CommandStatus.Pending, game.Player.Result(command)!.Status);
            }
            Equal(false, game.AdvanceOne()); Equal((byte)1, world.Civilizations[human.Value].FutureTechs);
            Equal(true, game.Editor.InspectTechnologies(human)!.Advances.Where(a => a.Advance != 89).All(a => a.Known));
            var take = game.Editor.InspectTechnologies(human)!;
            command = game.Editor.SubmitTechnology(new(take.Revision, human, take.Advances[0].Advance, true)).Correlation.Command;
            Equal(true, game.AdvanceOne()); Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
            Equal((byte)0, world.Civilizations[human.Value].FutureTechs); Equal((byte)1, world.Civilizations[human.Value].NumAdvances);
            Equal(true, game.Editor.InspectTechnologies(human)!.Advances.All(a => !a.Known));
            WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
            { SameNativeReplayWorld(runtime, target); Equal(false, restored.Game.AdvanceOne()); });
            WithReplayedNativeScenario(recording.Capture(), (_, target) => SameNativeReplayWorld(runtime, target));
        }, false);
    }

    private static void TechnologyEditorReplayCodec()
    {
        var input = new SinglePlayerReplayInput.TechnologyEditor(new(ulong.MaxValue, new(255), int.MinValue, true),
            new(123), CommandStatus.Rejected, "invalid_choice");
        var document = CodecDocument(input);
        document = document with { Tape = document.Tape with { RulesSha256 = ReplayScript } };
        byte[] bytes = SinglePlayerReplayCodec.Encode(document);
        Equal(10u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
        Equal(document, SinglePlayerReplayCodec.Decode(bytes));
        var older = bytes.ToArray(); BinaryPrimitives.WriteUInt32LittleEndian(older.AsSpan(8), 9);
        System.Security.Cryptography.SHA256.HashData(older.AsSpan(0, older.Length - 32)).CopyTo(older, older.Length - 32);
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(older));
    }
}
