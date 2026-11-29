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
    private static void WithUnitEditorOwner(bool ordinary, Action<SinglePlayerGame, SessionRuntime, MapPoint> run)
    {
        if (!ordinary) { WithScenarioCreationOwner(run); return; }
        using var fixture = new GeneratedOwnerFixture(); using var game = fixture.Start()!;
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        var runtime = fixture.Loaded!;
        for (int a = 0; a < 8; ++a)
            for (int b = 0; b < 8; ++b)
            {
                runtime.World.Civilizations[a].Treaties[b] = new() { Contact = true, Peace = true };
                runtime.World.Civilizations[a].LastContactTurn[b] = runtime.World.Globals.Turn;
            }
        run(game, runtime, game.Player.OwnUnits().Records.First(u => runtime.World.Map.Geometry.InBounds(u.Position)).Position);
    }
    private static UnitCreationWorldEdit UnitEditorDraft(SinglePlayerGame game, MapPoint point, int type = 0) =>
        new(game.Editor.InspectUnitCreation(game.Player.Identity.Observer)!.Revision, game.Player.Identity.Observer, type, point, true, true, true);

    // S03 §4 trusted production admission, kept separate from player and scenario authority.
    private static void UnitEditorHostAdmission()
    {
        foreach (bool ordinary in new[] { false, true })
            WithUnitEditorOwner(ordinary, (game, runtime, point) =>
            {
                var editor = game.Editor; var human = game.Player.Identity.Observer;
                Equal(null, editor.InspectUnitCreation(human));
                Equal("editor_disabled", editor.SubmitUnitCreation(new(0, human, 0, point, false)).Code);
                Equal(true, editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
                var view = editor.InspectUnitCreation(human, true, true)!;
                Equal(view, editor.InspectUnitCreation(human, true, true)); Equal(62, view.Types.Count);
                Equal(runtime.World.Multiplayer.LocalHuman, view.LocalHuman);
                Sequence(Enumerable.Range(0, 8).Where(c => c == 0 || runtime.World.Globals.CivsAlive.Contains(c)), view.Owners.Select(c => (int)c.Slot.Value));
                Equal(null, editor.InspectUnitCreation(new(255)));
                var draft = UnitEditorDraft(game, point);
                foreach (var bad in new[] { draft with { Owner = new(255) }, draft with { Type = -1 }, draft with { Type = 62 } })
                    Equal("invalid_choice", editor.SubmitUnitCreation(bad).Code);
                Equal("stale_target", editor.SubmitUnitCreation(draft with { Revision = draft.Revision - 1 }).Code);
                Equal(false, game.Player.Commands().Any(c => c.Name == "editor.unit-creation"));
                Equal("command_not_available", game.Player.Submit(new("editor.unit-creation", new([]))).Code);
                var developer = runtime.Bind(game.Player.Identity.Participant, ControllerKind.Scripted, AccessClass.Developer);
                Equal("command_not_available", developer.Submit(new("editor.unit-creation", new([]))).Code); runtime.Revoke(developer.Identity.Controller);
                if (!ordinary)
                {
                    var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All, []));
                    Equal("command_not_available", client.Submit(new("editor.unit-creation", new([]))).Code); game.Revoke(client.Identity);
                }
                var command = editor.SubmitUnitCreation(draft).Correlation.Command;
                Equal("editor_busy", editor.SubmitUnitCreation(draft).Code); Equal(null, editor.InspectUnitCreation(human));
                Equal("decision_or_command_pending", game.Player.Submit(new(SinglePlayerSession.EndTurn, new([]))).Code);
                // Pending native-owner support is a separate integration; never silently lose the command.
                Equal(false, ordinary ? game.CanCaptureNativeOwner : game.CanCaptureNativeScenarioOwner);
                Equal(true, game.Player.Cancel(command).Accepted); Equal(true, game.AdvanceOne());
                Equal(CommandStatus.Cancelled, game.Player.Result(command)!.Status);
                BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture());
                Equal(true, editor.Status.Available);
            });
    }
    private static void UnitEditorHostCreation()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (int mode in Enumerable.Range(0, 4))
                WithUnitEditorOwner(ordinary, (game, runtime, point) =>
                {
                    var owner = game.Player.Identity.Observer;
                    if (mode == 0) runtime.World.Map.TileAt(point).Terrain = Terrain.Ocean; // No S02 land gate.
                    if (mode == 1) runtime.World.Globals.CivsAlive = runtime.World.Globals.CivsAlive.With(owner.Value, false); // Retained owner.
                    if (mode == 2) point = new(-1, -1);
                    if (mode == 3) runtime.World.Civilizations[owner.Value].MilitaryCount = 1949;
                    Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                    if (mode == 3)
                    {
                        // F02 reuses holes before consulting the military threshold for extension.
                        while (Enumerable.Range(0, runtime.World.Entities.Units.End).Any(i => !runtime.World.Entities.Units.Storage[i].Token.Occupied))
                        {
                            var fill = game.Editor.SubmitUnitCreation(UnitEditorDraft(game, point, 10)).Correlation.Command;
                            Equal(true, game.AdvanceOne()); Equal(CommandStatus.Completed, game.Player.Result(fill)!.Status);
                            Equal(new CommandValue.Boolean(true), CommandDescriptor.Value(game.Player.Result(fill)!.Result, "created"));
                        }
                    }
                    uint next = runtime.Process.Tokens.NextUnit;
                    var command = game.Editor.SubmitUnitCreation(UnitEditorDraft(game, point, 10)).Correlation.Command;
                    Equal(true, game.AdvanceOne()); var result = game.Player.Result(command)!;
                    Equal(CommandStatus.Completed, result.Status); Equal(mode == 3 ? "unit_capacity" : "", result.Code);
                    Equal(new CommandValue.Boolean(mode != 3), CommandDescriptor.Value(result.Result, "created"));
                    Equal(next + (mode == 3 ? 0u : 1u), runtime.Process.Tokens.NextUnit);
                    if (mode != 3)
                    {
                        var target = ((CommandValue.Unit)CommandDescriptor.Value(result.Result, "unit")).Value;
                        var unit = runtime.World.Entities.Units.At(target.Slot);
                        Equal(next, target.Token.Value); Equal(owner, unit.Owner); Equal(point, unit.Position); Equal(true, unit.Flags.Veteran);
                    }
                    Equal(1, result.Committed.Count(e => e.Name == "editor.unit_creation.completed"));
                    Equal(false, game.AdvanceOne()); Equal(true, game.Editor.Status.Available);
                    if (ordinary)
                        WithRestoredOrdinaryOwner(RoundTripSingleOwner(game.CaptureNativeOwner()), (restored, target) =>
                        { SameNativeReplayWorld(runtime, target); Equal(result, restored.Game.Player.Result(command)); });
                    else
                        WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
                        { SameNativeReplayWorld(runtime, target); Equal(result, restored.Game.Player.Result(command)); });
                });
    }
    private static void UnitEditorHostContact()
    {
        foreach (bool cancel in new[] { false, true })
            WithScenarioCreationOwner((game, runtime, point) =>
            {
                using var recording = BeginFixtureNativeReplay(game);
                Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                uint next = runtime.Process.Tokens.NextUnit;
                var command = game.Editor.SubmitUnitCreation(UnitEditorDraft(game, point)).Correlation.Command;
                Equal(true, game.AdvanceOne()); var pending = game.Player.Result(command)!;
                Equal(CommandStatus.AwaitingInteraction, pending.Status); Equal(game.Player.Identity.Participant, pending.Interaction!.Recipient);
                int slot = Enumerable.Range(0, runtime.World.Entities.Units.End).Single(i => runtime.World.Entities.Units.Storage[i].Token.Value == next);
                Equal(false, runtime.World.Entities.Units.Storage[slot].Flags.Veteran);
                Equal(false, game.CanCaptureNativeScenarioOwner);
                Equal(false, game.Player.Reply(pending.Interaction.Id, 999).Accepted);
                Equal(true, cancel ? game.Player.Cancel(command).Accepted : game.Player.Reply(pending.Interaction.Id, 1).Accepted);
                for (int i = 0; i < 30 && !game.Player.Result(command)!.Status.Terminal(); ++i) Equal(true, game.AdvanceOne());
                var result = game.Player.Result(command)!; Equal(CommandStatus.Completed, result.Status);
                Equal(true, runtime.World.Entities.Units.Storage[slot].Flags.Veteran); Equal(next + 1, runtime.Process.Tokens.NextUnit);
                Equal(false, game.Player.Reply(pending.Interaction.Id, 1).Accepted);
                WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
                { SameNativeReplayWorld(runtime, target); Equal(result, restored.Game.Player.Result(command)); });
                WithReplayedNativeScenario(NativeReplayRoundTrip(recording.Capture()), (_, target) => SameNativeReplayWorld(runtime, target));
            }, contact: true);
    }
    private static void UnitEditorHostRevalidation()
    {
        foreach (bool disable in new[] { false, true })
            WithUnitEditorOwner(true, (game, runtime, point) =>
            {
                game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
                var draft = UnitEditorDraft(game, point) with { IgnorePrerequisites = false };
                runtime.Process.Rules.Definitions.Units[0] = runtime.Process.Rules.Definitions.Units[0] with { Prerequisite = AdvanceReference.None };
                var command = game.Editor.SubmitUnitCreation(draft).Correlation.Command;
                if (disable) runtime.World.Globals.GameOptions.CheatMode = false;
                else runtime.Process.Rules.Definitions.Units[0] = runtime.Process.Rules.Definitions.Units[0] with { Prerequisite = AdvanceReference.Never };
                var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
                Equal(true, game.AdvanceOne()); var result = game.Player.Result(command)!;
                Equal(CommandStatus.Failed, result.Status); Equal(disable ? "editor_disabled" : "invalid_choice", result.Code);
                Equal(0, result.Committed.Count); BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture());
            });
    }
    private static void UnitEditorHostReplay()
    {
        WithScenarioCreationOwner((game, runtime, point) =>
        {
            using var recording = BeginFixtureNativeReplay(game);
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var draft = UnitEditorDraft(game, point);
            Equal("invalid_choice", game.Editor.SubmitUnitCreation(draft with { Type = 62 }).Code);
            var command = game.Editor.SubmitUnitCreation(draft).Correlation.Command; game.AdvanceOne();
            Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
            Equal("stale_target", game.Editor.SubmitUnitCreation(draft).Code);
            Equal(true, game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, game.Editor.InspectCivilizations()!.Revision, draft.Owner, 123)).Accepted);
            var document = NativeReplayRoundTrip(recording.Capture());
            WithReplayedNativeScenario(document, (_, target) => SameNativeReplayWorld(runtime, target));
            int index = Enumerable.Range(0, document.Replay.Tape.Frames.Count).First(i => document.Replay.Tape.Frames[i].Input is SinglePlayerReplayInput.UnitCreationEditor { Status: CommandStatus.Pending });
            var original = (SinglePlayerReplayInput.UnitCreationEditor)document.Replay.Tape.Frames[index].Input;
            foreach (var changed in new[] { original with { Id = new(original.Id.Value + 1) }, original with { Status = CommandStatus.Rejected },
                original with { Code = "changed" }, original with { Edit = original.Edit with { Veteran = false } } })
            {
                var tape = document.Replay.Tape with { Frames = new(document.Replay.Tape.Frames.Select((frame, i) => i == index ? frame with { Input = changed } : frame)) };
                Throws<InvalidDataException>(() => WithReplayedNativeScenario(document with { Replay = document.Replay with { Tape = tape } }, (_, _) => { }));
            }
        });
        var input = new SinglePlayerReplayInput.UnitCreationEditor(new(ulong.MaxValue, new(255), int.MinValue, new(int.MinValue, int.MaxValue), true, true, true),
            new(123), CommandStatus.Rejected, "invalid_choice");
        var doc = CodecDocument(input); doc = doc with { Tape = doc.Tape with { RulesSha256 = ReplayScript } };
        byte[] bytes = SinglePlayerReplayCodec.Encode(doc); Equal(18u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8))); Equal(doc, SinglePlayerReplayCodec.Decode(bytes));
        foreach (uint version in Enumerable.Range(7, 11).Select(i => (uint)i))
        { var body = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), version); Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(body))); }
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(doc with { Tape = doc.Tape with { RulesSha256 = null } }));
    }
}
