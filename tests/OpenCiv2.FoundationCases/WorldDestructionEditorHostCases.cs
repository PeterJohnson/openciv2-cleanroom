using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static DestructionWorldEdit DestructionDraft(SinglePlayerGame game, MapPoint? position = null, CivilizationSlot? civilization = null) =>
        new(game.Editor.InspectCivilizations()!.Revision, position, civilization);

    private static void DestructionHostAdmission()
    {
        foreach (bool ordinary in new[] { false, true }) WithUnitEditorOwner(ordinary, (game, runtime, point) =>
        {
            var editor = game.Editor;
            Equal("editor_disabled", editor.SubmitDestruction(new(0, point)).Code);
            editor.Apply(new(WorldEditKind.ToggleMode, 1)); var draft = DestructionDraft(game, point);
            byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
            Equal("invalid_edit", editor.SubmitDestruction(draft with { Position = null }).Code);
            Equal("invalid_edit", editor.SubmitDestruction(draft with { Civilization = game.Player.Identity.Observer }).Code);
            foreach (byte invalid in new byte[] { 0, 8, 255 })
                Equal("invalid_choice", editor.SubmitDestruction(draft with { Position = null, Civilization = new(invalid) }).Code);
            Equal("stale_target", editor.SubmitDestruction(draft with { Revision = draft.Revision - 1 }).Code);
            Equal(false, game.Player.Commands().Any(c => c.Name == "editor.destruction"));
            Equal("command_not_available", game.Player.Submit(new("editor.destruction", new([]))).Code);
            var developer = runtime.Bind(game.Player.Identity.Participant, ControllerKind.Scripted, AccessClass.Developer);
            Equal("command_not_available", developer.Submit(new("editor.destruction", new([]))).Code); runtime.Revoke(developer.Identity.Controller);
            if (!ordinary)
            {
                var client = game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All, []));
                Equal("command_not_available", client.Submit(new("editor.destruction", new([]))).Code); game.Revoke(client.Identity);
            }
            var command = editor.SubmitDestruction(draft).Correlation.Command;
            Equal("editor_busy", editor.SubmitDestruction(draft).Code);
            Equal("decision_or_command_pending", game.Player.Submit(new(SinglePlayerSession.EndTurn, new([]))).Code);
            Equal(false, ordinary ? game.CanCaptureNativeOwner : game.CanCaptureNativeScenarioOwner);
            Equal(true, game.Player.Cancel(command).Accepted); Equal(true, game.AdvanceOne());
            Equal(CommandStatus.Cancelled, game.Player.Result(command)!.Status);
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture());
            Equal(true, editor.Status.Available);
        });
    }

    private static void DestructionHostStacks()
    {
        foreach (bool ordinary in new[] { false, true }) WithUnitEditorOwner(ordinary, (game, runtime, point) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            // Actual U01 creation supplies two linked units at an otherwise empty coordinate.
            var empty = new MapPoint(-20, -20);
            for (int i = 0; i < 2; ++i)
            {
                var create = game.Editor.SubmitUnitCreation(UnitEditorDraft(game, empty, 10) with { Owner = new(0) }).Correlation.Command;
                Equal(true, game.AdvanceOne()); Equal(CommandStatus.Completed, game.Player.Result(create)!.Status);
            }
            int original = runtime.World.Entities.Units.Scanned.ToArray().Count(u => u.Token.Occupied);
            var random = runtime.GameplayRandom.Capture(); uint next = runtime.Process.Tokens.NextUnit;
            var command = game.Editor.SubmitDestruction(DestructionDraft(game, empty)).Correlation.Command;
            Equal(true, game.AdvanceOne()); var result = game.Player.Result(command)!; Equal(CommandStatus.Completed, result.Status);
            Equal(original - 2, runtime.World.Entities.Units.Scanned.ToArray().Count(u => u.Token.Occupied));
            Equal(false, runtime.World.Entities.Units.Scanned.ToArray().Any(u => u.Token.Occupied && u.Position == empty));
            Equal(next, runtime.Process.Tokens.NextUnit); Equal(random, runtime.GameplayRandom.Capture());
            Equal(1, result.Committed.Count(e => e.Name == "editor.destruction.completed"));
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var absent = game.Editor.SubmitDestruction(DestructionDraft(game, empty)).Correlation.Command;
            Equal(true, game.AdvanceOne()); Equal(CommandStatus.Completed, game.Player.Result(absent)!.Status);
            BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(false, game.AdvanceOne());
            RestoredDestruction(game, runtime, ordinary, command);
        });
    }

    private static void RestoredDestruction(SinglePlayerGame game, SessionRuntime runtime, bool ordinary, CommandId command)
    {
        var result = game.Player.Result(command)!;
        if (ordinary)
            WithRestoredOrdinaryOwner(RoundTripSingleOwner(game.CaptureNativeOwner()), (restored, target) =>
            { SameNativeReplayWorld(runtime, target); Equal(result, restored.Game.Player.Result(command)); Equal(false, restored.Game.AdvanceOne()); });
        else
            WithRestoredNativeOwnerState(RoundTripNativeOwner(game.CaptureNativeScenarioOwner()), (restored, target) =>
            { SameNativeReplayWorld(runtime, target); Equal(result, restored.Game.Player.Result(command)); Equal(false, restored.Game.AdvanceOne()); });
    }

    private static CivilizationSlot PrepareDestructionCivilization(SinglePlayerGame game, SessionRuntime runtime)
    {
        var w = runtime.World; int human = game.Player.Identity.Observer.Value;
        int foreign = Enumerable.Range(0, w.Entities.Units.End).First(i => w.Entities.Units.Storage[i].Token.Occupied
            && w.Entities.Units.Storage[i].Owner.Value != human && w.Entities.Units.Storage[i].Owner.Value != 0);
        var owner = w.Entities.Units.Storage[foreign].Owner;
        w.Globals.CivsAlive = w.Globals.CivsAlive.With(owner.Value); w.Globals.HumanPlayers = w.Globals.HumanPlayers.With(owner.Value);
        w.Globals.Turn = 20; w.Globals.Difficulty = Difficulty.Chieftain;
        foreach (var leader in runtime.Process.Rules.Leaders) if (leader.Color == owner.Value) leader.Color = 0;
        runtime.Process.Rules.Definitions.Units[10] = runtime.Process.Rules.Definitions.Units[10] with { Role = RuleRole.Attack };
        ref var civ = ref w.Civilizations[owner.Value]; civ.UnitsActive = default; civ.MilitaryCount = 0;
        foreach (ref var unit in w.Entities.Units.Scanned)
            if (unit.Token.Occupied && unit.Owner == owner) { unit.Type = new(10); ++civ.UnitsActive[10]; ++civ.MilitaryCount; }
        var point = w.Entities.Units.Storage[foreign].Position;
        int city = w.Entities.Cities.End;
        new RevelationFixture(runtime.Process, w, initialize: false).AddCity(city, owner.Value, point);
        w.Entities.Cities.Storage[city].Token = runtime.Process.Tokens.AssignCity(); w.Entities.Cities.Storage[city].Name = "Removal target";
        w.Globals.CityEnd = (short)w.Entities.Cities.End; ++civ.CityCount;
        w.Entities.Units.Storage[foreign].Home = new((ushort)city);
        return owner;
    }

    private static void DestructionHostCivilization()
    {
        foreach (bool ordinary in new[] { false, true }) WithUnitEditorOwner(ordinary, (game, runtime, _) =>
        {
            var owner = PrepareDestructionCivilization(game, runtime); game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            var human = game.Player.Identity.Observer; int history = runtime.World.Eliminations.Count;
            var command = game.Editor.SubmitDestruction(DestructionDraft(game, civilization: owner)).Correlation.Command;
            for (int i = 0; i < 30 && !game.Player.Result(command)!.Status.Terminal(); ++i) Equal(true, game.AdvanceOne());
            var result = game.Player.Result(command)!; Equal(CommandStatus.Completed, result.Status);
            Equal(false, runtime.World.Globals.HumanPlayers.Contains(owner.Value)); Equal(false, runtime.World.Globals.CivsAlive.Contains(owner.Value));
            Equal(false, runtime.World.Entities.Cities.Scanned.ToArray().Any(c => c.Token.Occupied && c.Owner == owner));
            Equal(false, runtime.World.Entities.Units.Scanned.ToArray().Any(u => u.Token.Occupied && u.Owner == owner));
            Equal(history + 1, runtime.World.Eliminations.Count); Equal(human.Value, runtime.World.Eliminations.Killers[history]);
            Equal(1, result.Committed.Count(e => e.Name == "editor.destruction.completed"));
            Equal(true, game.Editor.Status.Available); RestoredDestruction(game, runtime, ordinary, command);
        });
    }

    private static void PrepareDestructionPretext(SinglePlayerGame game, SessionRuntime runtime, MapPoint point)
    {
        var w = runtime.World; int human = game.Player.Identity.Observer.Value;
        Equal(false, w.Entities.Cities.Scanned.ToArray().Any(c => c.Token.Occupied && c.Owner.Value == human));
        int spy = Enumerable.Range(0, w.Entities.Units.End).First(i => w.Entities.Units.Storage[i].Token.Occupied
            && w.Entities.Units.Storage[i].Owner.Value != human && w.Entities.Units.Storage[i].Owner.Value != 0);
        int actor = w.Entities.Units.Storage[spy].Owner.Value;
        w.Entities.Units.Storage[spy].Type = new(10); w.Entities.Units.Storage[spy].Flags.SpyMission = true;
        w.Entities.Units.Storage[spy].Counter = (byte)human;
        runtime.Process.Rules.Definitions.Units[10] = runtime.Process.Rules.Definitions.Units[10] with { Role = RuleRole.Attack };
        runtime.Process.Rules.Definitions.Units[0] = runtime.Process.Rules.Definitions.Units[0] with { Role = RuleRole.Settle };
        int selected = new StackOperations(w, new(1_000_000, 64)).FirstAt(point);
        w.Entities.Units.Storage[selected].Type = new(0); w.Civilizations[human].UnitsActive[0] = 1;
        w.Civilizations[human].CityCount = 0; w.Globals.HumanPlayers = CivilizationSet.Only(human);
        w.Civilizations[actor].Government = Government.Despotism;
        w.Civilizations[human].Treaties[actor] = new() { Contact = true, Peace = true };
        w.Civilizations[actor].Treaties[human] = new() { Contact = true, Peace = true };
    }

    private static void DestructionHostPrivate()
    {
        foreach (bool ordinary in new[] { false, true }) foreach (bool cancel in new[] { false, true })
            WithUnitEditorOwner(ordinary, (game, runtime, point) =>
            {
                PrepareDestructionPretext(game, runtime, point);
                using var recording = ordinary ? null : BeginFixtureNativeReplay(game);
                game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
                var command = game.Editor.SubmitDestruction(DestructionDraft(game, point)).Correlation.Command;
                Equal(true, game.AdvanceOne()); var pending = game.Player.Result(command)!;
                Equal(CommandStatus.AwaitingInteraction, pending.Status); Equal(game.Player.Identity.Participant, pending.Interaction!.Recipient);
                Equal(false, ordinary ? game.CanCaptureNativeOwner : game.CanCaptureNativeScenarioOwner);
                Equal(false, game.Player.Reply(pending.Interaction.Id, 999).Accepted);
                Equal(true, cancel ? game.Player.Cancel(command).Accepted : game.Player.Reply(pending.Interaction.Id, 1).Accepted);
                for (int i = 0; i < 30 && !game.Player.Result(command)!.Status.Terminal(); ++i) Equal(true, game.AdvanceOne());
                Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
                Equal(false, game.Player.Reply(pending.Interaction.Id, 1).Accepted);
                Equal(EndReason.Defeat, runtime.World.PendingEndReason);
                RestoredDestruction(game, runtime, ordinary, command);
                if (recording is not null)
                    WithReplayedNativeScenario(NativeReplayRoundTrip(recording.Capture()), (_, target) => SameNativeReplayWorld(runtime, target));
            });
    }

    private static void DestructionHostRevalidation()
    {
        foreach (bool disable in new[] { false, true }) WithUnitEditorOwner(true, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var human = game.Player.Identity.Observer;
            var command = game.Editor.SubmitDestruction(DestructionDraft(game, civilization: human)).Correlation.Command;
            if (disable) runtime.World.Globals.GameOptions.CheatMode = false;
            else runtime.World.Globals.CivsAlive = runtime.World.Globals.CivsAlive.With(human.Value, false);
            byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
            Equal(true, game.AdvanceOne()); var result = game.Player.Result(command)!;
            Equal(CommandStatus.Failed, result.Status); Equal(disable ? "editor_disabled" : "edit_unavailable", result.Code);
            Equal(0, result.Committed.Count); BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process)); Equal(random, runtime.GameplayRandom.Capture());
        });
    }

    private static void DestructionHostReplay()
    {
        WithScenarioCreationOwner((game, runtime, _) =>
        {
            var owner = PrepareDestructionCivilization(game, runtime);
            using var recording = BeginFixtureNativeReplay(game);
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var draft = DestructionDraft(game, civilization: owner);
            Equal("invalid_edit", game.Editor.SubmitDestruction(draft with { Position = new(0, 0) }).Code);
            var command = game.Editor.SubmitDestruction(draft).Correlation.Command;
            for (int i = 0; i < 30 && !game.Player.Result(command)!.Status.Terminal(); ++i) Equal(true, game.AdvanceOne());
            Equal(CommandStatus.Completed, game.Player.Result(command)!.Status);
            Equal("stale_target", game.Editor.SubmitDestruction(draft).Code);
            game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, game.Editor.InspectCivilizations()!.Revision, game.Player.Identity.Observer, 123));
            var document = NativeReplayRoundTrip(recording.Capture()); WithReplayedNativeScenario(document, (_, target) => SameNativeReplayWorld(runtime, target));
            int index = Enumerable.Range(0, document.Replay.Tape.Frames.Count).First(i => document.Replay.Tape.Frames[i].Input is SinglePlayerReplayInput.DestructionEditor { Status: CommandStatus.Pending });
            var original = (SinglePlayerReplayInput.DestructionEditor)document.Replay.Tape.Frames[index].Input;
            foreach (var changed in new[] { original with { Id = new(original.Id.Value + 1) }, original with { Status = CommandStatus.Rejected },
                original with { Code = "changed" }, original with { Edit = original.Edit with { Civilization = null, Position = new(-1, -1) } } })
            {
                var tape = document.Replay.Tape with { Frames = new(document.Replay.Tape.Frames.Select((frame, i) => i == index ? frame with { Input = changed } : frame)) };
                Throws<InvalidDataException>(() => WithReplayedNativeScenario(document with { Replay = document.Replay with { Tape = tape } }, (_, _) => { }));
            }
        });
        foreach (var edit in new[] { new DestructionWorldEdit(ulong.MaxValue), new(1, new(int.MinValue, int.MaxValue)), new(2, Civilization: new(255)), new(3, new(0, 0), new(0)) })
        {
            var input = new SinglePlayerReplayInput.DestructionEditor(edit, new(123), CommandStatus.Rejected, "invalid_edit");
            var doc = CodecDocument(input); doc = doc with { Tape = doc.Tape with { RulesSha256 = ReplayScript } };
            byte[] bytes = SinglePlayerReplayCodec.Encode(doc); Equal(19u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8))); Equal(doc, SinglePlayerReplayCodec.Decode(bytes));
            foreach (uint version in Enumerable.Range(7, 12).Select(i => (uint)i))
            { var body = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), version); Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(body))); }
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Encode(doc with { Tape = doc.Tape with { RulesSha256 = null } }));
        }
    }
}
