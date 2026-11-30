using System.Buffers.Binary;
using System.Text;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Query;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 direct control commands may pause at a completed F04 round without manufacturing human input.
    private static void ControlHostRoundBoundary()
    {
        foreach (bool ordinary in new[] { false, true })
            WithUnitEditorOwner(ordinary, (game, runtime, _) =>
            {
                Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                var incoming = OtherControlHuman(game);
                Equal(true, game.Editor.ApplyControl(ControlDraft(game, ControlWorldEditKind.NoHuman)).Accepted);
                Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode)).Accepted);
                Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
                Equal(false, game.NeedsInput); Equal(false, game.Editor.Status.Available);
                Equal(true, game.Editor.Status.ControlAvailable); Equal(null, game.Editor.InspectControl());
                Equal("editor_busy", game.Editor.Apply(new(WorldEditKind.CityShields, 1)).Code);
                Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode)).Accepted);
                var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                var random = runtime.GameplayRandom.Capture(); var old = game.Player;
                Equal(true, game.Editor.InspectControl() is not null);
                BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
                Equal(random, runtime.GameplayRandom.Capture());
                Equal(true, game.Editor.ApplyControl(ControlDraft(game, ControlWorldEditKind.SetHuman, incoming)).Accepted);
                Equal(incoming, game.Player.Identity.Observer); Throws<AccessException>(() => old.OwnUnits());
                Equal(false, game.NeedsInput); Equal(true, game.Editor.Status.ControlAvailable);
                Equal(false, ordinary ? game.CanCaptureNativeOwner : game.CanCaptureNativeScenarioOwner);
                Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
                Equal(true, game.NeedsInput); Equal(true, game.Editor.Status.Available);
                Equal(true, game.Player.ObserveSinglePlayer()!.CanAct);
                RestoreControlOwner(game, ordinary, (restored, target) =>
                { Equal(incoming, restored.Player.Identity.Observer); SameNativeReplayWorld(runtime, target); });
            });
    }
    private static ControlWorldEdit ControlDraft(SinglePlayerGame game, ControlWorldEditKind kind, CivilizationSlot? civilization = null)
        => new(kind, game.Editor.InspectControl()!.Revision, civilization);
    private static CivilizationSlot OtherControlHuman(SinglePlayerGame game) => game.Editor.InspectControl()!.Civilizations
        .First(c => c.Alive && c.Slot.Value != 0 && c.Slot != game.Player.Identity.Observer).Slot;

    // S03 §§2–3/X01: the trusted port admits explicit choices only at settled boundaries.
    private static void ControlHostAdmission()
    {
        foreach (bool ordinary in new[] { false, true })
            WithUnitEditorOwner(ordinary, (game, runtime, _) =>
            {
                var editor = game.Editor;
                Equal(null, editor.InspectControl());
                Equal("editor_disabled", editor.ApplyControl(new(ControlWorldEditKind.NoHuman, 0)).Code);
                Equal(true, editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                var view = editor.InspectControl()!;
                Sequence(Enumerable.Range(0, 8).Select(i => (byte)i), view.Civilizations.Select(c => c.Slot.Value));
                Equal(runtime.World.Multiplayer.LocalHuman, view.LocalHuman);
                var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                var input = runtime.CaptureSinglePlayerInput(); var identity = game.Player.Identity;
                foreach (var edit in new[] {
                    new ControlWorldEdit((ControlWorldEditKind)999, view.Revision),
                    new(ControlWorldEditKind.SetHuman, view.Revision),
                    new(ControlWorldEditKind.SetHuman, view.Revision, new(0)),
                    new(ControlWorldEditKind.CivilizationView, view.Revision, new(8)),
                    new(ControlWorldEditKind.NoHuman, view.Revision, new(1)),
                    new(ControlWorldEditKind.RevealAll, view.Revision, new(1)),
                    new(ControlWorldEditKind.NormalView, view.Revision, new(1)),
                    new(ControlWorldEditKind.ToggleReveal, view.Revision, new(1)) })
                    Equal("invalid_edit", editor.ApplyControl(edit).Code);
                Equal("stale_target", editor.ApplyControl(new(ControlWorldEditKind.NoHuman, view.Revision - 1)).Code);
                BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
                Equal(input, runtime.CaptureSinglePlayerInput()); Equal(identity, game.Player.Identity);
                Equal("command_not_available", game.Player.Submit(new("editor.control", new([]))).Code);
                var auxiliary = game.Bind(ControllerKind.Automation);
                Equal("command_not_available", auxiliary.Submit(new("editor.control", new([]))).Code);
                game.Revoke(auxiliary.Identity);
                var pending = editor.SubmitGovernmentSelection(new(editor.InspectCivilizations()!.Revision, game.Player.Identity.Observer));
                Equal("editor_busy", editor.ApplyControl(new(ControlWorldEditKind.NoHuman, view.Revision)).Code);
                Equal(null, editor.InspectControl());
                Equal(true, game.Player.Cancel(pending.Correlation.Command).Accepted); game.AdvanceOne();
                var draft = ControlDraft(game, ControlWorldEditKind.SetHuman, OtherControlHuman(game));
                runtime.World.Globals.CivsAlive = runtime.World.Globals.CivsAlive.Except(CivilizationSet.Only(draft.Civilization!.Value.Value));
                Equal("edit_unavailable", editor.ApplyControl(draft).Code);
                Equal(identity, game.Player.Identity);
            });
    }

    private static void ControlHostAuthority()
    {
        foreach (bool ordinary in new[] { false, true })
            WithUnitEditorOwner(ordinary, (game, runtime, _) =>
            {
                Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                var outgoing = game.Player; var identity = outgoing.Identity;
                var auxiliary = game.Bind(ControllerKind.Automation);
                var auxiliaryController = auxiliary.Identity.Controller;
                IScenarioClient? scenario = ordinary ? null : game.BindScenario(ReplayScript, 1, ScenarioAccess(ScenarioReadScope.All, []));
                var round = runtime.CaptureSinglePlayerInput().Round;
                var random = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
                var other = OtherControlHuman(game);
                Equal(true, game.Editor.ApplyControl(ControlDraft(game, ControlWorldEditKind.SetHuman, other)).Accepted);
                Throws<AccessException>(() => outgoing.OwnUnits()); Throws<AccessException>(() => auxiliary.Commands());
                Equal(identity.Participant, game.Player.Identity.Participant); Equal(other, game.Player.Identity.Observer);
                Equal(true, game.Player.Identity.Controller.Value > auxiliaryController.Value);
                Equal(round, runtime.CaptureSinglePlayerInput().Round); Equal(true, runtime.CaptureSinglePlayerInput().InputHandled);
                Equal(random, runtime.GameplayRandom.Capture()); Equal(presentation, runtime.PresentationRandom.Capture());
                Equal((sbyte)other.Value, runtime.World.Globals.TurnCiv); Equal((sbyte)other.Value, runtime.World.Globals.PlayerCiv);
                if (scenario is not null)
                {
                    RestoreControlOwner(game, false, (_, target) => SameNativeReplayWorld(runtime, target));
                    game.Revoke(scenario.Identity);
                }
                // View-only choices retain the binding; No Human replaces control while retaining local identity.
                var player = game.Player;
                foreach (var kind in new[] { ControlWorldEditKind.RevealAll, ControlWorldEditKind.NormalView, ControlWorldEditKind.ToggleReveal })
                {
                    Equal(true, game.Editor.ApplyControl(ControlDraft(game, kind)).Accepted);
                    Equal(player, game.Player); Equal(round, runtime.CaptureSinglePlayerInput().Round);
                }
                Equal(true, game.Editor.ApplyControl(ControlDraft(game, ControlWorldEditKind.NoHuman)).Accepted);
                Throws<AccessException>(() => player.Commands()); Equal(other, game.Player.Identity.Observer);
                Equal(false, runtime.World.PlayerPhaseActive); Equal(0, runtime.World.Globals.HumanPlayers.Count);
                Equal(round, runtime.CaptureSinglePlayerInput().Round);
            });
    }

    private static void RestoreControlOwner(SinglePlayerGame game, bool ordinary, Action<SinglePlayerGame, SessionRuntime> run)
    {
        using var f = new LoadedOwnerFixture(); var services = NativeOwnerRestoreServices(f);
        var clock = new ManualPlatformClock(DateTimeOffset.UnixEpoch);
        if (ordinary)
        {
            Equal(true, game.CanCaptureNativeOwner);
            var saved = game.CaptureNativeOwner(); var bytes = NativeSinglePlayerOwnerStateCodec.Encode(saved);
            var decoded = NativeSinglePlayerOwnerStateCodec.Decode(bytes); BytesEqual(bytes, NativeSinglePlayerOwnerStateCodec.Encode(decoded));
            using var restored = SinglePlayerGame.RestoreNativeOwner(decoded, services, clock).Game;
            run(restored, f.Candidate!);
        }
        else
        {
            Equal(true, game.CanCaptureNativeScenarioOwner);
            var saved = game.CaptureNativeScenarioOwner(); var bytes = NativeScenarioOwnerStateCodec.Encode(saved);
            var decoded = NativeScenarioOwnerStateCodec.Decode(bytes); BytesEqual(bytes, NativeScenarioOwnerStateCodec.Encode(decoded));
            using var restored = SinglePlayerGame.RestoreNativeScenarioOwner(decoded, services, _ => { }, _ => { }, decoded.Authorizations, clock).Game;
            run(restored, f.Candidate!);
        }
    }

    private static void ControlHostNative()
    {
        foreach (bool ordinary in new[] { false, true })
            foreach (var kind in new[] { ControlWorldEditKind.SetHuman, ControlWorldEditKind.CivilizationView, ControlWorldEditKind.NoHuman })
                WithUnitEditorOwner(ordinary, (game, runtime, _) =>
                {
                    Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                    CivilizationSlot? selected = kind == ControlWorldEditKind.SetHuman ? OtherControlHuman(game)
                        : kind == ControlWorldEditKind.CivilizationView ? new(0) : null;
                    Equal(true, game.Editor.ApplyControl(ControlDraft(game, kind, selected)).Accepted);
                    RestoreControlOwner(game, ordinary, (restored, target) =>
                    {
                        Equal(game.Player.Identity, restored.Player.Identity); SameNativeReplayWorld(runtime, target);
                        Equal(runtime.CaptureSinglePlayerInput(), target.CaptureSinglePlayerInput());
                        // Consume the accepted edit at the existing movement boundary, without a fresh turn entry.
                        Equal(OwnedCommand(game, SinglePlayerSession.Advance).Status, OwnedCommand(restored, SinglePlayerSession.Advance).Status);
                        SameNativeReplayWorld(runtime, target);
                        Equal(game.CompletedRounds, restored.CompletedRounds); Equal(game.NeedsInput, restored.NeedsInput);
                        if (kind == ControlWorldEditKind.NoHuman) { Equal(false, game.NeedsInput); }
                    });
                });
    }

    private static void ControlHostPrivate()
    {
        foreach (bool ordinary in new[] { false, true })
            WithUnitEditorOwner(ordinary, (game, runtime, _) =>
            {
                Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                var other = OtherControlHuman(game);
                Equal(true, game.Editor.ApplyControl(ControlDraft(game, ControlWorldEditKind.SetHuman, other)).Accepted);
                var command = game.Editor.SubmitGovernmentSelection(new(game.Editor.InspectCivilizations()!.Revision, other)).Correlation.Command;
                game.AdvanceOne(); var pending = game.Player.Result(command)!;
                Equal(CommandStatus.AwaitingInteraction, pending.Status); Equal(other, pending.Interaction!.Observer);
                Equal(game.Player.Identity.Participant, pending.Interaction.Recipient);
                RestoreControlOwner(game, ordinary, (restored, target) =>
                {
                    Equal(pending, restored.Player.Result(command));
                    Equal(true, game.Player.Reply(pending.Interaction.Id, 0).Accepted);
                    Equal(true, restored.Player.Reply(pending.Interaction.Id, 0).Accepted);
                    game.AdvanceOne(); restored.AdvanceOne();
                    var left = game.Player.Result(command)!; var right = restored.Player.Result(command)!;
                    Equal(CommandStatus.Completed, left.Status); Equal(left, right); SameNativeReplayWorld(runtime, target);
                });
            });
    }

    private static void ControlHostReplay()
    {
        using var f = new GeneratedOwnerFixture(); using var game = f.Start()!;
        var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        OwnedCommand(game, SinglePlayerSession.Advance);
        Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        _ = game.Bind(ControllerKind.Automation);
        var draft = ControlDraft(game, ControlWorldEditKind.SetHuman, OtherControlHuman(game));
        Equal(true, game.Editor.ApplyControl(draft).Accepted); Equal("stale_target", game.Editor.ApplyControl(draft).Code);
        Equal(true, game.Editor.ApplyControl(ControlDraft(game, ControlWorldEditKind.CivilizationView, new(0))).Accepted);
        Equal(true, game.Editor.ApplyControl(ControlDraft(game, ControlWorldEditKind.RevealAll)).Accepted);
        Equal(true, game.Editor.ApplyControl(ControlDraft(game, ControlWorldEditKind.NoHuman)).Accepted);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(false, game.NeedsInput); Equal(true, game.Editor.Status.ControlAvailable);
        Equal(true, game.Editor.ApplyControl(ControlDraft(game, ControlWorldEditKind.SetHuman, OtherControlHuman(game))).Accepted);
        Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.Advance).Status);
        Equal(true, game.NeedsInput);
        var tape = RoundTripOwnerTape(recording.Capture());
        using (var target = new GeneratedOwnerFixture())
        using (var restored = target.Start(999)!)
        {
            SinglePlayerReplay.Run(tape, restored, ReplayOwnerInitialization, _ => target.Storage);
            SameNativeReplayWorld(f.Loaded!, target.Loaded!); Equal(game.Player.Identity.Observer, restored.Player.Identity.Observer);
        }
        int index = Enumerable.Range(0, tape.Frames.Count).First(i => tape.Frames[i].Input is SinglePlayerReplayInput.ControlEditor);
        var original = (SinglePlayerReplayInput.ControlEditor)tape.Frames[index].Input;
        foreach (var changed in new[] { original with { Receipt = new(false, "") }, original with { WorldSha256 = ReplayScript },
            original with { Edit = original.Edit with { Civilization = new(0) } } })
        {
            var frames = tape.Frames.ToArray(); frames[index] = frames[index] with { Input = changed };
            using var target = new GeneratedOwnerFixture(); using var restored = target.Start(999)!;
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tape with { Frames = new(frames) }, restored, ReplayOwnerInitialization, _ => target.Storage));
        }
        WithUnitEditorOwner(false, (scenarioGame, runtime, _) =>
        {
            using var nativeRecording = BeginFixtureNativeReplay(scenarioGame);
            Equal(true, scenarioGame.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
            Equal(true, scenarioGame.Editor.ApplyControl(ControlDraft(scenarioGame, ControlWorldEditKind.SetHuman, OtherControlHuman(scenarioGame))).Accepted);
            Equal(true, scenarioGame.Editor.ApplyControl(ControlDraft(scenarioGame, ControlWorldEditKind.NoHuman)).Accepted);
            Equal(CommandStatus.Completed, OwnedCommand(scenarioGame, SinglePlayerSession.Advance).Status);
            Equal(false, scenarioGame.NeedsInput); Equal(true, scenarioGame.Editor.Status.ControlAvailable);
            Equal(true, scenarioGame.Editor.ApplyControl(ControlDraft(scenarioGame, ControlWorldEditKind.SetHuman, OtherControlHuman(scenarioGame))).Accepted);
            Equal(CommandStatus.Completed, OwnedCommand(scenarioGame, SinglePlayerSession.Advance).Status);
            Equal(true, scenarioGame.NeedsInput);
            var document = NativeReplayRoundTrip(nativeRecording.Capture());
            WithReplayedNativeScenario(document, (_, target) => SameNativeReplayWorld(runtime, target));
        });
        foreach (var edit in new[] { new ControlWorldEdit((ControlWorldEditKind)999, ulong.MaxValue, new(255)), new(ControlWorldEditKind.NoHuman, 1) })
        {
            var document = CodecDocument(new SinglePlayerReplayInput.ControlEditor(edit, new(false, "invalid_edit"), ReplayScript));
            document = document with { Tape = document.Tape with { RulesSha256 = ReplayScript } };
            byte[] bytes = SinglePlayerReplayCodec.Encode(document);
            Equal(20u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8))); Equal(document, SinglePlayerReplayCodec.Decode(bytes));
            var body = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 19);
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(body)));
        }
    }

    private static void ControlHostNativeValidation()
    {
        foreach (bool ordinary in new[] { false, true })
            WithUnitEditorOwner(ordinary, (game, _, _) =>
            {
                Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                Equal(true, game.Editor.ApplyControl(ControlDraft(game, ControlWorldEditKind.SetHuman, OtherControlHuman(game))).Accepted);
                byte[] bytes = ordinary ? NativeSinglePlayerOwnerStateCodec.Encode(game.CaptureNativeOwner())
                    : NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner());
                Equal(ordinary ? "OC2ONE10" : "OC2OWN13", Encoding.ASCII.GetString(bytes, 0, 8));
                void Decode(byte[] value)
                { if (ordinary) NativeSinglePlayerOwnerStateCodec.Decode(value); else NativeScenarioOwnerStateCodec.Decode(value); }
                Decode(bytes);
                // Removing the control envelope cannot reinterpret a changed seat as an older profile.
                Throws<InvalidDataException>(() => Decode(NativeRecordSeal(bytes[8..^32])));
                var wrong = bytes[..^32]; "INVALID!"u8.CopyTo(wrong.AsSpan(8));
                Throws<InvalidDataException>(() => Decode(NativeRecordSeal(wrong)));
                Throws<InvalidDataException>(() => Decode(bytes[..^1]));
                Throws<InvalidDataException>(() => Decode(NativeRecordSeal(bytes[..^32].Concat(new byte[] { 0 }).ToArray())));
            });
    }

    private static void ControlHostViewingInput()
    {
        foreach (bool ordinary in new[] { false, true })
            WithUnitEditorOwner(ordinary, (game, runtime, _) =>
            {
                Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                var other = OtherControlHuman(game); var world = runtime.World;
                sbyte turn = world.Globals.TurnCiv, player = world.Globals.PlayerCiv;
                Equal(true, game.Editor.ApplyControl(ControlDraft(game, ControlWorldEditKind.CivilizationView, other)).Accepted);
                Equal(turn, world.Globals.TurnCiv); Equal(player, world.Globals.PlayerCiv);
                Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.ViewScore).Status);
                Equal(turn, world.Globals.TurnCiv); Equal(player, world.Globals.PlayerCiv);
                // The selected local human can finish the existing phase; the editor has
                // not fabricated an upkeep/turn entry for that civilization.
                Equal(CommandStatus.Completed, OwnedCommand(game, SinglePlayerSession.EndTurn).Status);
            });
    }

    private static void ControlHostMap()
    {
        // P02 §§2–6: full-map display uses actual features and disclosed entities, without
        // granting foreign unit targets or writing exploration/remembered layers.
        var f = new RevelationFixture(); var w = f.World;
        f.AddUnit(0, 2, 0, new(8, 8)); f.AddUnit(1, 2, 0, new(8, 8));
        f.Unit(0).Flags.Veteran = true;
        f.AddCity(0, 2, new(12, 8), 6); w.Entities.Cities.Storage[0].Name = "Hidden city";
        var barbarianPoint = new MapPoint(6, 8);
        w.Map.TileAt(barbarianPoint).RevealedTo = CivilizationSet.Only(0);
        w.Map.TileAt(barbarianPoint).Features = MapFeatures.Road;
        var identity = new ClientIdentity(new(1), new(1), new(1), new(1), new(1));
        var before = NativeWorldCodec.Encode(w, f.Process);
        var normal = MapProjection.Observe(w, identity, 1, f.Process.Rules)!;
        Equal(0, normal.Units.Count); Equal(0, normal.Cities.Count);
        var barbarian = MapProjection.Observe(w, identity with { Observer = new(0) }, 1, f.Process.Rules)!;
        Equal(MapFeatures.Road, barbarian.Tiles[w.Map.Geometry.TileIndex(barbarianPoint)!.Value].Improvements);
        var revealed = MapProjection.ObserveRevealed(w, identity, 1, f.Process.Rules)!;
        Equal(true, revealed.Tiles.All(t => t.Terrain is not null)); Equal(2, revealed.Units.Count);
        Equal(true, revealed.Units.All(u => u.Target is null));
        Equal(MapFact<MapPresence>.Known(MapPresence.Absent), revealed.Units[0].Details.Veteran);
        Equal(MapFact<MapPresence>.Known(MapPresence.Present), revealed.Units[1].Details.Veteran);
        Equal("Hidden city", revealed.Cities.Single().Name); Equal((sbyte)6, revealed.Cities.Single().Size);
        Equal(CityKnowledge.AuthorizedReveal, revealed.Cities.Single().Details!.Knowledge);
        Equal(MapFact<MapPresence>.Known(MapPresence.Absent), revealed.Cities.Single().Details!.Garrison);
        BytesEqual(before, NativeWorldCodec.Encode(w, f.Process));
        foreach (bool ordinary in new[] { false, true })
            WithUnitEditorOwner(ordinary, (game, runtime, _) =>
            {
                Equal(true, game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
                var map = runtime.World.Map;
                var point = Enumerable.Range(0, map.Geometry.Area).Select(map.Geometry.Coordinates)
                    .First(p => !runtime.World.Entities.Units.Scanned.ToArray().Any(u => u.Token.Occupied && u.Position == p)
                        && !runtime.World.Entities.Cities.Scanned.ToArray().Any(c => c.Token.Occupied && c.Position == p));
                int index = map.Geometry.TileIndex(point)!.Value;
                map.TileAt(point).RevealedTo = default; map.TileAt(point).Features = MapFeatures.Road | MapFeatures.Mine;
                map.Remembered(game.Player.Identity.Observer.Value, point) = MapFeatures.Irrigation;
                var auxiliary = game.Bind(ControllerKind.Automation);
                Equal(game.Player.ObserveMap(), game.Editor.ObserveMap());
                Equal(true, game.Editor.ApplyControl(ControlDraft(game, ControlWorldEditKind.RevealAll)).Accepted);
                var applied = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                var full = game.Editor.ObserveMap()!;
                Equal(MapFeatures.Road | MapFeatures.Mine, full.Tiles[index].Improvements);
                Equal(true, full.Tiles.All(t => t.Terrain is not null));
                Equal(null, game.Player.ObserveMap()!.Tiles[index].Terrain); Equal(null, auxiliary.ObserveMap()!.Tiles[index].Terrain);
                BytesEqual(applied, NativeWorldCodec.Encode(runtime.World, runtime.Process));
                game.Revoke(auxiliary.Identity);
                RestoreControlOwner(game, ordinary, (restored, _) => Equal(game.Editor.ObserveMap(), restored.Editor.ObserveMap()));
                Equal(true, game.Editor.ApplyControl(ControlDraft(game, ControlWorldEditKind.NormalView)).Accepted);
                Equal(null, game.Editor.ObserveMap()!.Tiles[index].Terrain);
                Equal(MapFeatures.Irrigation, map.Remembered(game.Player.Identity.Observer.Value, point));
            });
    }
}
