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
    // S03 §6 / architecture logical text: preparation is an accepted, retained prefix.
    private static void EditorNamePreparation()
    {
        for (int custom = 0; custom < 8; ++custom)
        {
            var f = new RevelationFixture(); var w = f.World; var rules = f.Process.Rules;
            w.Globals.CivsAlive = CivilizationSet.Only(1).With(3);
            w.Civilizations[1].Tribe = w.Civilizations[3].Tribe = 2;
            var leader = rules.Leaders[2];
            leader.LeaderName = new("Default leader", (custom & 1) != 0);
            leader.Plural = new("Default plural", (custom & 2) != 0);
            leader.Adjective = new("Default adjective", (custom & 4) != 0);
            leader.Names[0] = new("Male"); leader.Names[1] = new("Female");
            w.Names[1].Leader = "Local leader"; w.Names[1].Tribe = "Local plural"; w.Names[1].Adjective = "Local adjective";
            w.Names[3].Leader = "Other leader"; w.Names[3].Tribe = "Other plural"; w.Names[3].Adjective = "Other adjective";
            w.Names[1].Titles = new(Enumerable.Repeat("Local title", 7));
            for (int government = 0; government < 7; ++government)
            {
                rules.Definitions.Governments[government] = rules.Definitions.Governments[government] with { Titles = new("Male " + government, "Female " + government) };
                leader.Titles[government][0] = new("Old title", true); leader.Titles[government][1] = new("Old title", false);
            }
            var editor = new CivilizationEditor(w, rules);
            Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.PrepareNames()));
            Equal((custom & 1) == 0 ? "Default leader" : "Local leader", w.Names[1].Leader);
            Equal((custom & 2) == 0 ? "Default plural" : "Local plural", w.Names[1].Tribe);
            Equal((custom & 4) == 0 ? "Default adjective" : "Local adjective", w.Names[1].Adjective);
            Equal(true, leader.LeaderName.Custom); Equal(true, leader.Plural.Custom); Equal(true, leader.Adjective.Custom);
            Equal("Other leader", w.Names[3].Leader); Equal("Other plural", w.Names[3].Tribe); Equal("Other adjective", w.Names[3].Adjective);
            Equal("Other plural", CivilizationText.Plural(w, rules, 3)); // Shared tribe flag, separate local names.
            Equal(new LeaderText("Male"), leader.Names[0]); Equal(new LeaderText("Female"), leader.Names[1]);
            for (int government = 0; government < 7; ++government)
            {
                Equal(new LeaderText("Male " + government), leader.Titles[government][0]);
                Equal(new LeaderText("Female " + government), leader.Titles[government][1]);
                Equal("Local title", w.Names[1].Titles[government]);
            }
            // Cancelling the subsequent draft is no further command, so all this prefix remains.
            w.Names[1].Leader = "Accepted earlier";
            rules.Definitions.Governments[0] = rules.Definitions.Governments[0] with { Titles = new("Changed", "") };
            Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.PrepareNames()));
            Equal("Accepted earlier", w.Names[1].Leader);
            Equal(new LeaderText("Changed"), leader.Titles[0][0]); Equal(new LeaderText(RuleText.Nil), leader.Titles[0][1]);
        }
    }

    private static void EditorNameAdmission()
    {
        var f = new RevelationFixture(); var w = f.World; var rules = f.Process.Rules;
        w.Globals.CivsAlive = CivilizationSet.Only(1); w.Civilizations[1].Tribe = 2;
        var editor = new CivilizationEditor(w, rules); var leader = rules.Leaders[2];
        leader.LeaderName = new("Inherited"); leader.Plural = new("Plural"); leader.Adjective = new("Adjective");
        var before = NativeWorldRecordCodec.Encode(w); var process = NativeProcessCodec.Encode(f.Process);
        foreach (var invalid in new[] { new CivilizationEdit.Names(new string('a', 24), "Valid", "Valid"),
            new("Valid", "NUL\0", "Valid"), new("Valid", "Valid", null!) })
        {
            Equal(ObjectEditResult.InvalidChoice, editor.Apply(new(1), invalid));
            BytesEqual(before, NativeWorldRecordCodec.Encode(w)); BytesEqual(process, NativeProcessCodec.Encode(f.Process));
        }
        string unicode = string.Concat(Enumerable.Repeat("𐐀", 23));
        Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.Names(unicode, "世界", "")));
        Equal(unicode, CivilizationText.Leader(w, rules, 1)); Equal("世界", CivilizationText.Plural(w, rules, 1)); Equal("", CivilizationText.Adjective(w, rules, 1));
        Equal(ObjectEditResult.Unavailable, editor.Apply(new(0), new CivilizationEdit.PrepareNames()));
        Equal(ObjectEditResult.Unavailable, editor.Apply(new(3), new CivilizationEdit.PrepareNames()));
        w.Civilizations[1].Tribe = -1;
        Equal(ObjectEditResult.Unavailable, editor.Apply(new(1), new CivilizationEdit.PrepareNames()));
        w.Civilizations[1].Tribe = 2; leader.Adjective = new(new string('b', 24));
        process = NativeProcessCodec.Encode(f.Process); before = NativeWorldRecordCodec.Encode(w);
        Equal(ObjectEditResult.Unavailable, editor.Apply(new(1), new CivilizationEdit.PrepareNames()));
        BytesEqual(before, NativeWorldRecordCodec.Encode(w)); BytesEqual(process, NativeProcessCodec.Encode(f.Process));
        leader.Adjective = LeaderText.Empty;
        Equal(ObjectEditResult.Applied, editor.Apply(new(1), new CivilizationEdit.PrepareNames()));
        Equal(RuleText.Nil, w.Names[1].Adjective); Equal(true, leader.Adjective.Custom);
    }

    private static void EditorNamesHostContinuation()
    {
        using var f = new LoadedOwnerFixture(); var game = f.Active;
        if (!game.NeedsInput) { OwnedCommand(game, SinglePlayerSession.Advance); }
        var editor = game.Editor;
        Equal(true, editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var view = editor.InspectCivilizations()!; var selected = view.Civilizations[0].Slot;
        Equal(new InputReceipt(false, "invalid_edit"), editor.ApplyCivilization(new(CivilizationWorldEditKind.Names, view.Revision, selected)));
        Equal(new InputReceipt(false, "invalid_edit"), editor.ApplyCivilization(new(CivilizationWorldEditKind.PrepareNames, view.Revision, selected, Names: new("x", "y", "z"))));
        Equal(true, editor.ApplyCivilization(new(CivilizationWorldEditKind.PrepareNames, view.Revision, selected)).Accepted);
        var prepared = editor.InspectCivilizations()!;
        var savedPrefix = RoundTripSingleOwner(game.CaptureNativeOwner());
        using (var target = new LoadedOwnerFixture())
        using (var restored = SinglePlayerGame.RestoreNativeOwner(savedPrefix, NativeOwnerRestoreServices(target), new ManualPlatformClock(DateTimeOffset.UnixEpoch)).Game)
        {
            Equal(prepared.Civilizations[0].Names, restored.Editor.InspectCivilizations()!.Civilizations[0].Names);
            BytesEqual(NativeProcessCodec.Encode(f.Source.Loaded!.Process), NativeProcessCodec.Encode(target.Candidate!.Process));
        }
        var edit = new CivilizationWorldEdit(CivilizationWorldEditKind.Names, prepared.Revision, selected, Names: new("Renamed 世界", "People", "Adjective"));
        Equal(new InputReceipt(false, "stale_target"), editor.ApplyCivilization(edit with { Revision = view.Revision }));
        Equal(new InputReceipt(false, "invalid_choice"), editor.ApplyCivilization(edit with { Names = new("Too long " + new string('a', 23), "", "") }));
        Equal(true, editor.ApplyCivilization(edit).Accepted);
        Equal("Renamed 世界", editor.InspectCivilizations()!.Civilizations[0].Leader);
        var saved = RoundTripSingleOwner(game.CaptureNativeOwner());
        using var next = new LoadedOwnerFixture();
        using var resumed = SinglePlayerGame.RestoreNativeOwner(saved, NativeOwnerRestoreServices(next), new ManualPlatformClock(DateTimeOffset.UnixEpoch)).Game;
        Equal(edit.Names, resumed.Editor.InspectCivilizations()!.Civilizations[0].Names);
        BytesEqual(NativeWorldRecordCodec.Encode(f.Source.Loaded!.World), NativeWorldRecordCodec.Encode(next.Candidate!.World));
        BytesEqual(NativeProcessCodec.Encode(f.Source.Loaded.Process), NativeProcessCodec.Encode(next.Candidate.Process));
    }

    private static void EditorNamesReplay()
    {
        using var f = new GeneratedOwnerFixture(); using var game = f.Start()!;
        var recording = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, compactAdvances: true);
        OwnedCommand(game, SinglePlayerSession.Advance);
        var editor = game.Editor; Equal(true, editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted);
        var view = editor.InspectCivilizations()!; var selected = view.Civilizations[0].Slot;
        Equal(true, editor.ApplyCivilization(new(CivilizationWorldEditKind.PrepareNames, view.Revision, selected)).Accepted);
        var names = new CivilizationNameValues("Leader 世界", "Plural", "Adjective");
        Equal(false, editor.ApplyCivilization(new(CivilizationWorldEditKind.Names, view.Revision, selected, Names: names)).Accepted);
        Equal(true, editor.ApplyCivilization(new(CivilizationWorldEditKind.Names, editor.InspectCivilizations()!.Revision, selected, Names: names)).Accepted);
        var tape = RoundTripOwnerTape(recording.Capture());
        using (var target = new GeneratedOwnerFixture())
        using (var replayed = target.Start(999)!)
        {
            SinglePlayerReplay.Run(tape, replayed, ReplayOwnerInitialization, _ => target.Storage);
            BytesEqual(NativeWorldRecordCodec.Encode(f.Loaded!.World), NativeWorldRecordCodec.Encode(target.Loaded!.World));
            BytesEqual(NativeProcessCodec.Encode(f.Loaded.Process), NativeProcessCodec.Encode(target.Loaded.Process));
        }
        var inputs = tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.CivilizationEditor>().ToArray();
        foreach (var input in inputs)
        {
            var doc = CodecDocument(input); doc = doc with { Tape = doc.Tape with { RulesSha256 = ReplayScript } };
            var encoded = SinglePlayerReplayCodec.Encode(doc);
            Equal(9u, BinaryPrimitives.ReadUInt32LittleEndian(encoded.AsSpan(8)));
            Equal(doc, SinglePlayerReplayCodec.Decode(encoded));
            var boundary = doc.Tape.Initial with { ScenarioSha256 = ReplayScript };
            doc = doc with { Tape = doc.Tape with { Initial = boundary, Frames = new(doc.Tape.Frames.Select(frame => frame with { After = boundary })) } };
            Equal(doc, SinglePlayerReplayCodec.Decode(SinglePlayerReplayCodec.Encode(doc)));
        }
        int index = Enumerable.Range(0, tape.Frames.Count).Last(i => tape.Frames[i].Input is SinglePlayerReplayInput.CivilizationEditor);
        var original = (SinglePlayerReplayInput.CivilizationEditor)tape.Frames[index].Input;
        var changed = original with { Edit = original.Edit with { Names = names with { Plural = "Changed" } } };
        using var tamper = new GeneratedOwnerFixture(); using var replay = tamper.Start(999)!;
        var bad = tape with { Frames = new(tape.Frames.Select((frame, i) => i == index ? frame with { Input = changed } : frame)) };
        Throws<InvalidDataException>(() => SinglePlayerReplay.Run(bad, replay, ReplayOwnerInitialization, _ => tamper.Storage));
    }
}
