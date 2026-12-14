using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 §2/§5, X01: explicit host authority, serialized acceptance and owned observations.
    private static void EditorHostAdmission()
    {
        using var f = new GeneratedOwnerFixture(); using var game = f.Start()!;
        var editor = game.Editor;
        Equal(false, editor.Status.Available);
        Equal(new InputReceipt(false, "editor_busy"), editor.Apply(new(WorldEditKind.ToggleMode, 1)));
        OwnedCommand(game, SinglePlayerSession.Advance);
        var world = f.Loaded!.World;
        var unit = game.Player.OwnUnits().Records[0];
        var position = world.Entities.Units.At(unit.Slot).Position;
        Equal(null, editor.Inspect(position));
        Equal(new InputReceipt(false, "editor_confirmation_required"), editor.Apply(new(WorldEditKind.ToggleMode)));
        Equal(false, editor.Status.EverCheated); Equal(false, editor.Status.Enabled);
        world.Multiplayer.Passwords.Present[0] = true;
        Equal(1, editor.Status.PasswordCount);
        Equal(new InputReceipt(false, "editor_passwords"), editor.Apply(new(WorldEditKind.ToggleMode, 1)));
        world.Multiplayer.Passwords.Present[0] = false;
        Equal(true, editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        Equal(true, editor.Status.EverCheated); Equal(true, editor.Status.Enabled);
        var selected = editor.Inspect(position)!.Units.Single(u => u.Target.Slot == unit.Slot);
        var draft = new WorldEdit(WorldEditKind.UnitDamage, 37, selected.Target, Owner: selected.Owner);
        var before = world.Entities.Units.At(unit.Slot);
        Equal(new InputReceipt(false, "invalid_edit"), editor.Apply(draft with { City = new(new(0), new(1)) }));
        Equal(before, world.Entities.Units.At(unit.Slot));
        Equal(new InputReceipt(false, "stale_target"), editor.Apply(draft with { Owner = new(7) }));
        Equal(before, world.Entities.Units.At(unit.Slot));
        // An admitted player command blocks editor commits until its real continuation settles.
        var pending = game.Player.Submit(new(SinglePlayerSession.ViewScore, new([])));
        Equal(false, editor.Status.Available);
        Equal(new InputReceipt(false, "editor_busy"), editor.Apply(draft));
        while (!RequiredResult(game.Player, pending.Correlation.Command).Status.Terminal())
        {
            var update = RequiredResult(game.Player, pending.Correlation.Command);
            if (update.Interaction is { } ask) { game.Player.Reply(ask.Id, ask.Spec.DefaultChoice ?? ask.Spec.Choices[0]); }
            Equal(true, game.AdvanceOne());
        }
        Equal(true, editor.Apply(draft).Accepted);
        Equal((byte)37, world.Entities.Units.At(unit.Slot).Damage);
        Equal(0, selected.Damage); // Inspection is an owned value, not a live record.
        Equal(CommandStatus.Rejected, game.Player.Submit(new("editor.unit.damage", new([]))).Status);
        Equal(true, editor.Apply(new(WorldEditKind.ToggleMode)).Accepted);
        Equal(true, editor.Status.EverCheated); Equal(false, editor.Status.Enabled);
        Equal(new InputReceipt(false, "editor_disabled"), editor.Apply(draft));
        Equal(true, editor.Apply(new(WorldEditKind.ToggleMode)).Accepted); // No repeat warning.
        var retained = game.Editor;
        game.Dispose();
        Throws<ObjectDisposedException>(() => retained.Apply(draft));
        Throws<ObjectDisposedException>(() => retained.Inspect(position));
    }

    private static void EditorHostObjects()
    {
        using var f = new GeneratedOwnerFixture(); using var game = f.Start()!;
        OwnedCommand(game, SinglePlayerSession.Advance);
        var settler = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
        DriveOwnedGame(game, game.Player, new(SinglePlayerSession.Found,
            new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))])));
        var world = f.Loaded!.World;
        var city = game.Player.OwnCities().Records[0];
        var position = world.Entities.Cities.At(city.Slot).Position;
        var editor = game.Editor;
        Equal(true, editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var view = editor.Inspect(position)!;
        var selected = view.Cities.Single();
        foreach (var edit in new[] { new WorldEdit(WorldEditKind.CitySize, 260), new(WorldEditKind.CityShields, 65535),
            new(WorldEditKind.CityObjective), new(WorldEditKind.CityClearUnrest), new(WorldEditKind.CityRemoveWonders) })
        { Equal(true, editor.Apply(edit with { City = selected.Target, Owner = selected.Owner }).Accepted); }
        Equal((sbyte)4, world.Entities.Cities.At(city.Slot).Size);
        Equal((short)-1, world.Entities.Cities.At(city.Slot).ShieldBox);
        Equal(true, editor.Inspect(position)!.Cities.Single().Objective);
        Equal(false, selected.Objective);
        Equal(new InputReceipt(false, "invalid_choice"), editor.Apply(new(WorldEditKind.CityCopyImprovements,
            City: selected.Target, Source: selected.Target, Owner: selected.Owner)));
        OwnedCommand(game, SinglePlayerSession.ViewScore);
        DriveOwnedGame(game, game.Player, new(SinglePlayerSession.PrepareAdvisor,
            new([new("kind", new CommandValue.Integer((int)AdvisorKind.Military))])));
        Equal(true, game.Player.ObserveAdvisor(AdvisorKind.Military) is not null);
        Equal(true, editor.Apply(new(WorldEditKind.CityShields, 19, City: selected.Target, Owner: selected.Owner)).Accepted);
        Equal(null, game.Player.ObserveAdvisor(AdvisorKind.Military));
        world.Entities.Cities.At(city.Slot).Owner = new(2);
        Equal(new InputReceipt(false, "stale_target"), editor.Apply(new(WorldEditKind.CitySize, 9, City: selected.Target, Owner: selected.Owner)));
    }

    private static void EditorHostNativeResume()
    {
        using var f = new LoadedOwnerFixture(); var game = f.Active;
        if (!game.NeedsInput) { OwnedCommand(game, SinglePlayerSession.Advance); }
        var world = f.Source.Loaded!.World;
        var unit = game.Player.OwnUnits().Records[0]; var position = world.Entities.Units.At(unit.Slot).Position;
        var editor = game.Editor;
        Equal(true, editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var selected = editor.Inspect(position)!.Units.First(u => u.Target.Slot == unit.Slot);
        Equal(true, editor.Apply(new(WorldEditKind.UnitDamage, 271, selected.Target, Owner: selected.Owner)).Accepted);
        int first = game.ThroneEditorChoices().First();
        Equal(true, editor.Apply(new(WorldEditKind.ThroneUpgrade, first, Owner: game.Player.Identity.Observer)).Accepted);
        var saved = RoundTripSingleOwner(game.CaptureNativeOwner());
        using var target = new LoadedOwnerFixture();
        using var restored = SinglePlayerGame.RestoreNativeOwner(saved, NativeOwnerRestoreServices(target),
            new ManualPlatformClock(DateTimeOffset.UnixEpoch)).Game;
        Equal(true, restored.Editor.Status.Enabled); Equal(true, restored.Editor.Status.EverCheated);
        Equal(15, restored.Editor.Inspect(position)!.Units.First(u => u.Target == selected.Target).Damage);
        BytesEqual(NativeWorldRecordCodec.Encode(world), NativeWorldRecordCodec.Encode(target.Candidate!.World));
        Equal(AccessClass.Player, restored.Player.Identity.Access);
        Equal(true, restored.Editor.Apply(new(WorldEditKind.UnitMovement, Unit: selected.Target, Owner: selected.Owner)).Accepted);
    }

    private static void EditorHostReplay()
    {
        using var f = new GeneratedOwnerFixture(); using var game = f.Start()!;
        var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        OwnedCommand(game, SinglePlayerSession.Advance);
        var world = f.Loaded!.World; var unit = game.Player.OwnUnits().Records[0];
        var editor = game.Editor;
        Equal(false, editor.Apply(new(WorldEditKind.ToggleMode)).Accepted);
        Equal(true, editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var selected = editor.Inspect(world.Entities.Units.At(unit.Slot).Position)!.Units.First(u => u.Target.Slot == unit.Slot);
        Equal(true, editor.Apply(new(WorldEditKind.UnitDamage, 271, selected.Target, Owner: selected.Owner)).Accepted);
        Equal(true, editor.Apply(new(WorldEditKind.UnitVeteran, Unit: selected.Target, Owner: selected.Owner)).Accepted);
        var room = game.ReadThrone()!.Room;
        int offer = game.ThroneEditorChoices().First();
        var choice = new WorldEdit(WorldEditKind.ThroneUpgrade, offer, Owner: game.Player.Identity.Observer);
        Equal(false, editor.Apply(choice with { Owner = null }).Accepted);
        Equal(false, editor.Apply(choice with { Value = 99 }).Accepted);
        Equal(room, game.ReadThrone()!.Room);
        Equal(true, editor.Apply(choice).Accepted);
        Equal(room.Progress, game.ReadThrone()!.Room.Progress);
        Equal((byte)(room.Pieces[offer] + 1), game.ReadThrone()!.Room.Pieces[offer]);
        var tape = RoundTripOwnerTape(recording.Capture());
        using (var target = new GeneratedOwnerFixture())
        using (var replayed = target.Start(999)!)
        {
            SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => target.Storage);
            BytesEqual(NativeWorldRecordCodec.Encode(world), NativeWorldRecordCodec.Encode(target.Loaded!.World));
        }
        int index = Enumerable.Range(0, tape.Frames.Count).First(i => tape.Frames[i].Input is SinglePlayerReplayInput.Editor);
        var original = (SinglePlayerReplayInput.Editor)tape.Frames[index].Input;
        foreach (var change in new[] { original with { WorldSha256 = ReplayScript }, original with { Receipt = new(true, "") } })
        {
            using var target = new GeneratedOwnerFixture(); using var replayed = target.Start(999)!;
            var tampered = tape with { Frames = new(tape.Frames.Select((frame, i) => i == index ? frame with { Input = change } : frame)) };
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tampered, replayed, ReplayOwnerInitialization, _ => target.Storage));
        }
        var doc = CodecDocument(original);
        doc = doc with { Tape = doc.Tape with { RulesSha256 = ReplayScript } };
        byte[] encoded = SinglePlayerReplayCodec.Encode(doc);
        Equal(7u, BinaryPrimitives.ReadUInt32LittleEndian(encoded.AsSpan(8)));
        Equal(doc, SinglePlayerReplayCodec.Decode(encoded));
        var scenario = doc.Tape.Initial with { ScenarioSha256 = ReplayScript };
        doc = doc with { Tape = doc.Tape with { Initial = scenario, Frames = new(doc.Tape.Frames.Select(frame => frame with { After = scenario })) } };
        Equal(doc, SinglePlayerReplayCodec.Decode(SinglePlayerReplayCodec.Encode(doc)));
    }
}
