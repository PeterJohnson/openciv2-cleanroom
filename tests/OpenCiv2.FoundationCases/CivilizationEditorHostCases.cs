using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 §§2,3,6/X01: owned observations and explicit accepted drafts at the host boundary.
    private static void EditorCivilizationHostAdmission()
    {
        using var f = new GeneratedOwnerFixture(); using var game = f.Start()!;
        var editor = game.Editor;
        Equal(null, editor.InspectCivilizations());
        Equal(new InputReceipt(false, "editor_busy"), editor.ApplyCivilization(new(CivilizationWorldEditKind.Turn, 0, Value: 10)));
        OwnedCommand(game, SinglePlayerSession.Advance);
        Equal(null, editor.InspectCivilizations());
        Equal(new InputReceipt(false, "editor_disabled"), editor.ApplyCivilization(new(CivilizationWorldEditKind.Turn, 0, Value: 10)));
        Equal(true, editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var world = f.Loaded!.World; var process = f.Loaded.Process;
        var before = NativeWorldRecordCodec.Encode(world); var oldProcess = NativeProcessCodec.Encode(process);
        var view = editor.InspectCivilizations()!;
        Sequence(Enumerable.Range(1, 7).Where(world.Globals.CivsAlive.Contains).Select(i => (byte)i), view.Civilizations.Select(c => c.Slot.Value));
        Equal(view, editor.InspectCivilizations());
        BytesEqual(before, NativeWorldRecordCodec.Encode(world)); BytesEqual(oldProcess, NativeProcessCodec.Encode(process));
        var selected = view.Civilizations[0]; var other = view.Civilizations[1];
        var draft = new CivilizationWorldEdit(CivilizationWorldEditKind.Treasury, view.Revision, selected.Slot, 1234);
        foreach (var invalid in new[] { draft with { Other = other.Slot }, draft with { Civilization = null },
            draft with { Treaties = new(false, false, false, false, false, false, false) }, draft with { Kind = (CivilizationWorldEditKind)999 },
            draft with { Kind = CivilizationWorldEditKind.Gender }, draft with { Kind = CivilizationWorldEditKind.Turn } })
        { Equal(new InputReceipt(false, "invalid_edit"), editor.ApplyCivilization(invalid)); }
        Equal(new InputReceipt(false, "edit_unavailable"), editor.ApplyCivilization(draft with { Civilization = new(0) }));
        Equal(new InputReceipt(false, "edit_unavailable"), editor.ApplyCivilization(draft with { Civilization = new(255) }));
        BytesEqual(before, NativeWorldRecordCodec.Encode(world));
        Equal(true, editor.ApplyCivilization(draft).Accepted);
        Equal(1234, world.Civilizations[selected.Slot.Value].Gold); Equal(selected.Treasury, view.Civilizations[0].Treasury);
        Equal(new InputReceipt(false, "stale_target"), editor.ApplyCivilization(draft with { Value = 2345 }));
        var fresh = editor.InspectCivilizations()!;
        Equal(view.Revision + 1, fresh.Revision); Equal(1234, fresh.Civilizations[0].Treasury);
        OwnedCommand(game, SinglePlayerSession.ViewScore);
        Equal(new InputReceipt(false, "stale_target"), editor.ApplyCivilization(draft with { Revision = fresh.Revision }));
        var revision = editor.InspectCivilizations()!.Revision;
        var unit = game.Player.OwnUnits().Records[0];
        Equal(true, editor.Apply(new(WorldEditKind.UnitVeteran, Unit: new(unit.Slot, unit.Token), Owner: game.Player.Identity.Observer)).Accepted);
        Equal(new InputReceipt(false, "stale_target"), editor.ApplyCivilization(draft with { Revision = revision }));
        InputReceipt Apply(CivilizationWorldEditKind kind, int value = 0, CivilizationSlot? target = null, EditorTreatyChoices? treaties = null)
            => editor.ApplyCivilization(new(kind, editor.InspectCivilizations()!.Revision, selected.Slot, value, target, treaties));
        Equal(true, Apply(CivilizationWorldEditKind.Treaties, target: other.Slot, treaties: new(true, false, false, true, false, true, false)).Accepted);
        Equal(true, world.Civilizations[selected.Slot.Value].Treaties[other.Slot.Value].Alliance);
        Equal(true, world.Civilizations[other.Slot.Value].Treaties[selected.Slot.Value].Peace);
        Equal(true, Apply(CivilizationWorldEditKind.LastContact, 65535, other.Slot).Accepted);
        Equal(true, Apply(CivilizationWorldEditKind.Attitude, 511, other.Slot).Accepted);
        Equal(true, Apply(CivilizationWorldEditKind.Reputation, 257).Accepted);
        Equal(true, Apply(CivilizationWorldEditKind.ClearAudienceRequests).Accepted);
        Equal(true, Apply(CivilizationWorldEditKind.ResearchProgress, 65535).Accepted);
        Equal(true, Apply(CivilizationWorldEditKind.ClearResearch).Accepted);
        Equal(true, Apply(CivilizationWorldEditKind.CopyKnowledge, target: other.Slot).Accepted);
        var observation = editor.InspectCivilizations()!.Civilizations.First(c => c.Slot == selected.Slot);
        Equal((int)-1, observation.ResearchProgress); Equal(1, observation.Reputation); Equal("None", observation.Research);
        Equal(255, observation.Relations.First(r => r.Other == other.Slot).Attitude);
        Equal(-1, observation.Relations.First(r => r.Other == other.Slot).LastContact);
        Equal(true, Apply(CivilizationWorldEditKind.ResetContactClocks).Accepted);
        for (int from = 0; from < 8; ++from)
            for (int to = 0; to < 8; ++to)
                Equal(world.Globals.Turn, world.Civilizations[from].LastContactTurn[to]);
        Equal(true, editor.ApplyCivilization(new(CivilizationWorldEditKind.Turn, editor.InspectCivilizations()!.Revision, Value: 65540)).Accepted);
        Equal((short)4, world.Globals.Turn);
        Equal(true, editor.Apply(new(WorldEditKind.ToggleMode)).Accepted); Equal(null, editor.InspectCivilizations());
        game.Dispose();
        Throws<ObjectDisposedException>(() => editor.InspectCivilizations());
        Throws<ObjectDisposedException>(() => editor.ApplyCivilization(draft));
    }

    private static void EditorCivilizationHostResume()
    {
        using var f = new LoadedOwnerFixture(); var game = f.Active;
        if (!game.NeedsInput) { OwnedCommand(game, SinglePlayerSession.Advance); }
        var editor = game.Editor; var source = f.Source.Loaded!;
        Equal(true, editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var view = editor.InspectCivilizations()!; var selected = view.Civilizations[0];
        int tribe = source.World.Civilizations[selected.Slot.Value].Tribe;
        Equal(true, editor.ApplyCivilization(new(CivilizationWorldEditKind.Gender, view.Revision, selected.Slot)).Accepted);
        Equal(!selected.Female, source.Process.Rules.Leaders[tribe].Female);
        var saved = RoundTripSingleOwner(game.CaptureNativeOwner());
        using var target = new LoadedOwnerFixture();
        using var restored = SinglePlayerGame.RestoreNativeOwner(saved, NativeOwnerRestoreServices(target),
            new ManualPlatformClock(DateTimeOffset.UnixEpoch)).Game;
        Equal(!selected.Female, restored.Editor.InspectCivilizations()!.Civilizations.First(c => c.Slot == selected.Slot).Female);
        Equal(!selected.Female, target.Candidate!.Process.Rules.Leaders[tribe].Female);
        BytesEqual(NativeWorldRecordCodec.Encode(source.World), NativeWorldRecordCodec.Encode(target.Candidate.World));
        BytesEqual(NativeProcessCodec.Encode(source.Process), NativeProcessCodec.Encode(target.Candidate.Process));
        var current = restored.Editor.InspectCivilizations()!;
        Equal(true, restored.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Gender, current.Revision, selected.Slot)).Accepted);
        Equal(selected.Female, target.Candidate.Process.Rules.Leaders[tribe].Female);
    }

    private static void EditorCivilizationHostReplay()
    {
        using var f = new GeneratedOwnerFixture(); using var game = f.Start()!;
        var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        OwnedCommand(game, SinglePlayerSession.Advance);
        var editor = game.Editor;
        Equal(true, editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var view = editor.InspectCivilizations()!; var selected = view.Civilizations[0].Slot;
        var gender = new CivilizationWorldEdit(CivilizationWorldEditKind.Gender, view.Revision, selected);
        Equal(true, editor.ApplyCivilization(gender).Accepted);
        Equal(false, editor.ApplyCivilization(gender).Accepted);
        Equal(true, editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, editor.InspectCivilizations()!.Revision, selected, 321)).Accepted);
        Equal(true, editor.ApplyCivilization(new(CivilizationWorldEditKind.Turn, editor.InspectCivilizations()!.Revision, Value: 6)).Accepted);
        var tape = RoundTripOwnerTape(recording.Capture());
        using (var target = new GeneratedOwnerFixture())
        using (var replayed = target.Start(999)!)
        {
            SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => target.Storage);
            BytesEqual(NativeWorldRecordCodec.Encode(f.Loaded!.World), NativeWorldRecordCodec.Encode(target.Loaded!.World));
            BytesEqual(NativeProcessCodec.Encode(f.Loaded.Process), NativeProcessCodec.Encode(target.Loaded.Process));
        }
        int index = Enumerable.Range(0, tape.Frames.Count).First(i => tape.Frames[i].Input is SinglePlayerReplayInput.CivilizationEditor);
        var original = (SinglePlayerReplayInput.CivilizationEditor)tape.Frames[index].Input;
        foreach (var change in new[] { original with { ProcessSha256 = ReplayScript }, original with { WorldSha256 = ReplayScript },
            original with { Receipt = new(false, "") }, original with { Edit = gender with { Revision = 0 } } })
        {
            using var target = new GeneratedOwnerFixture(); using var replayed = target.Start(999)!;
            var tampered = tape with { Frames = new(tape.Frames.Select((frame, i) => i == index ? frame with { Input = change } : frame)) };
            Throws<InvalidDataException>(() => SinglePlayerReplay.Run(tampered, replayed, ReplayOwnerInitialization, _ => target.Storage));
        }
        foreach (var edit in new[] { gender, gender with { Kind = (CivilizationWorldEditKind)int.MinValue, Civilization = new(255), Other = new(0), Value = int.MaxValue,
            Treaties = new(true, false, true, false, true, false, true) } })
        {
            var doc = CodecDocument(original with { Edit = edit });
            doc = doc with { Tape = doc.Tape with { RulesSha256 = ReplayScript } };
            byte[] encoded = SinglePlayerReplayCodec.Encode(doc);
            Equal(8u, BinaryPrimitives.ReadUInt32LittleEndian(encoded.AsSpan(8)));
            Equal(doc, SinglePlayerReplayCodec.Decode(encoded));
            var scenario = doc.Tape.Initial with { ScenarioSha256 = ReplayScript };
            doc = doc with { Tape = doc.Tape with { Initial = scenario, Frames = new(doc.Tape.Frames.Select(frame => frame with { After = scenario })) } };
            Equal(doc, SinglePlayerReplayCodec.Decode(SinglePlayerReplayCodec.Encode(doc)));
        }
    }
}
