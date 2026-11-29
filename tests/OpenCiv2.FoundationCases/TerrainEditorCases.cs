using System.Buffers.Binary;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Session;
namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    // S03 §4 / W01 feature combinations / W03 remembered features, including signed pollution wrap.
    private static void TerrainEditorFeatures()
    {
        var f = new RevelationFixture(); var world = f.World; MapPoint p = new(8, 8);
        f.Rules.Terrain[0] = f.Rules.Terrain[0] with { Work = new(new((TerrainResult)1), new()) };
        f.Rules.Terrain[1] = f.Rules.Terrain[1] with { Work = new(new((TerrainResult)2), new()) };
        f.Rules.Terrain[2] = f.Rules.Terrain[2] with { Work = new(new(TerrainResult.ImproveInPlace), new()) };
        var editor = new TerrainEditor(world, f.Rules);
        foreach (bool polluted in new[] { false, true })
            foreach (int mask in Enumerable.Range(0, 128))
            {
                world.Map.TileAt(p) = new()
                {
                    Terrain = Terrain.Desert,
                    River = true,
                    ResourceSuppressed = true,
                    Features = MapFeatures.Unit | MapFeatures.Road | (polluted ? MapFeatures.Pollution : 0),
                    Region = 5,
                    Owner = 1,
                    RevealedTo = CivilizationSet.Only(1).With(3).With(7)
                };
                world.Globals.PollutedTiles = polluted ? short.MinValue : short.MaxValue;
                for (int c = 1; c < 8; ++c) world.Map.Remembered(c, p) = MapFeatures.Mine;
                Sequence(new[] { 0, 1, 2 }, editor.Inspect(p)!.Chain.Select(t => t.Value));
                Equal(ObjectEditResult.Applied, editor.Apply(new(TerrainWorldEditKind.Features, 0, p, null, mask)));
                MapFeatures expected = MapFeatures.Unit;
                if ((mask & 1) != 0) expected |= MapFeatures.Irrigation;
                if ((mask & 2) != 0) expected |= MapFeatures.Mine;
                if ((mask & 4) != 0) expected |= MapFeatures.Road;
                if ((mask & 8) != 0) expected |= MapFeatures.Road | MapFeatures.Railroad;
                if ((mask & 16) != 0) expected |= MapFeatures.Fortification;
                if ((mask & 32) != 0) expected |= MapFeatures.CitySite | MapFeatures.Fortification;
                if ((mask & 64) != 0) expected |= MapFeatures.Pollution;
                var tile = world.Map.TileAt(p); Equal(expected, tile.Features); Equal(Terrain.Grassland, tile.Terrain);
                Equal(true, tile.River); Equal(false, tile.ResourceSuppressed); Equal((byte)5, tile.Region);
                Equal(unchecked((short)((polluted ? short.MinValue : short.MaxValue) - (polluted ? 1 : 0) + ((mask & 64) != 0 ? 1 : 0))), world.Globals.PollutedTiles);
                for (int c = 1; c < 8; ++c) Equal(c is 1 or 3 or 7 ? expected : MapFeatures.Mine, world.Map.Remembered(c, p));
            }
        world.Map.TileAt(p) = new() { Terrain = Terrain.Desert, Features = MapFeatures.Pollution, River = true, ResourceSuppressed = true };
        var before = world.Map.TileAt(p);
        Equal(ObjectEditResult.Applied, editor.Apply(new(TerrainWorldEditKind.Prepare, 0, p, 1)));
        Equal(before with { Terrain = Terrain.Plains, ResourceSuppressed = false }, world.Map.TileAt(p));
        // The full-terrain choice equal to the original does not undo the accepted chain choice.
        world.Map.TileAt(p) = before;
        Equal(ObjectEditResult.Applied, editor.Apply(new(TerrainWorldEditKind.Terrain, 0, p, 1, 0)));
        Equal(Terrain.Plains, world.Map.TileAt(p).Terrain);
        Equal(0, f.Meetings.Count);
    }
    private static void TerrainEditorReplacement()
    {
        var f = new RevelationFixture(); var world = f.World; MapPoint p = new(0, 0);
        foreach (ref var t in world.Map.Tiles) { t.Terrain = Terrain.Ocean; t.Region = 12; }
        world.Map.TileAt(new(2, 0)) = new() { Terrain = Terrain.Grassland, Region = 9 };
        world.Map.TileAt(new(1, 1)) = new() { Terrain = Terrain.Plains, Region = 3 };
        world.Map.TileAt(new(0, 2)) = new() { Terrain = Terrain.Ocean, Region = 7 };
        var editor = new TerrainEditor(world, f.Rules);
        foreach (int original in Enumerable.Range(0, 11))
            foreach (int target in Enumerable.Range(0, 11))
            {
                var before = new Tile
                {
                    Terrain = (Terrain)original,
                    River = true,
                    ResourceSuppressed = true,
                    Region = 22,
                    Features = MapFeatures.Unit | MapFeatures.Pollution | MapFeatures.Railroad,
                    Owner = 2,
                    Fertility = 11,
                    Claimant = 4
                };
                world.Map.TileAt(p) = before; world.Globals.PollutedTiles = 5;
                world.Map.Remembered(2, p) = MapFeatures.Mine;
                Equal(ObjectEditResult.Applied, editor.Apply(new(TerrainWorldEditKind.Terrain, 0, p, original == 10 ? null : original, target)));
                var expected = before;
                if (original != 10) expected.ResourceSuppressed = false;
                if (target != original)
                {
                    expected.Terrain = (Terrain)target; expected.ResourceSuppressed = false;
                    if (target == 10) { expected.River = false; expected.Region = 7; }
                    else if (original == 10) expected.Region = 3;
                }
                Equal(expected, world.Map.TileAt(p)); Equal((short)5, world.Globals.PollutedTiles);
                Equal(MapFeatures.Mine, world.Map.Remembered(2, p));
            }
        foreach (ref var t in world.Map.Tiles) t.Terrain = Terrain.Grassland;
        Equal(ObjectEditResult.Applied, editor.Apply(new(TerrainWorldEditKind.Terrain, 0, p, 2, 10))); Equal((byte)63, world.Map.TileAt(p).Region);
        world.Map.TileAt(p).Terrain = Terrain.Grassland;
        byte[] saved = NativeWorldRecordCodec.Encode(world);
        foreach (var edit in new[] { new TerrainWorldEdit((TerrainWorldEditKind)99, 0, p), new(TerrainWorldEditKind.Features, 0, p, Value: 128),
            new(TerrainWorldEditKind.Prepare, 0, p, 1), new(TerrainWorldEditKind.Terrain, 0, p, Value: -1) })
            Equal(ObjectEditResult.InvalidChoice, editor.Apply(edit));
        BytesEqual(saved, NativeWorldRecordCodec.Encode(world));
        f.Rules.Terrain[2] = f.Rules.Terrain[2] with { Work = new(new((TerrainResult)2), new()) };
        Equal(null, editor.Inspect(p)); BytesEqual(saved, NativeWorldRecordCodec.Encode(world));
        f.Rules.Terrain[2] = f.Rules.Terrain[2] with { Work = null }; f.AddCity(0, 1, p);
        Equal(null, editor.Inspect(p)); Equal(null, editor.Inspect(new(-1, 0)));
        world.Map.TileAt(p).Features = MapFeatures.CitySite | MapFeatures.Fortification; Equal(true, editor.Inspect(p) is not null);
    }
    public static MapPoint EditorTerrainPoint(SessionRuntime runtime) => Enumerable.Range(0, runtime.World.Map.Tiles.Length)
        .Select(runtime.World.Map.Geometry.Coordinates).First(p => runtime.World.Map.CityOwner(p) is null && !runtime.World.Map.TileAt(p).Ocean);
    private static void TerrainEditorOwner()
    {
        foreach (bool ordinary in new[] { false, true }) WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
        {
            var point = EditorTerrainPoint(runtime); var editor = game.Editor;
            Equal(null, editor.InspectTerrain(point)); Equal("editor_disabled", editor.ApplyTerrain(new(TerrainWorldEditKind.Prepare, 0, point)).Code);
            editor.Apply(new(WorldEditKind.ToggleMode, 1)); var initial = editor.InspectTerrain(point)!;
            var rng = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
            byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process); Equal(initial, editor.InspectTerrain(point)); BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
            var opaque = RecordCompatibility.Find(runtime.World.Lifetime)!.Map!;
            runtime.World.Map.ApplyClassic(new(ClassicTileField.Terrain, point, 0x30 | (int)runtime.World.Map.TileAt(point).Terrain), compatibility: opaque);
            var edit = new TerrainWorldEdit(TerrainWorldEditKind.Features, initial.Revision, point, initial.OriginalTerrain, (int)(EditorTerrainFeatures.Railroad | EditorTerrainFeatures.Airbase));
            Equal(true, editor.ApplyTerrain(edit).Accepted); Equal("stale_target", editor.ApplyTerrain(edit).Code);
            Equal(0, opaque.Export(runtime.World.Map, runtime.World.Map.Geometry.TileIndex(point)!.Value).TerrainFlags & 0x30);
            Equal(rng, runtime.GameplayRandom.Capture()); Equal(presentation, runtime.PresentationRandom.Capture());
            if (ordinary)
            {
                var saved = RoundTripSingleOwner(game.CaptureNativeOwner());
                WithRestoredOrdinaryOwner(saved, (restored, target) => { SameNativeReplayWorld(runtime, target); Equal(editor.InspectTerrain(point), restored.Game.Editor.InspectTerrain(point)); });
                var output = new List<byte>();
                Equal(CoreSaveStatus.Success, game.ExportScenario("terrain.SCN", new CallbackStorage
                { ReplaceFile = _ => new CallbackOutput(bytes => { output.AddRange(bytes.ToArray()); return true; }, () => true) }));
                var stored = ClassicFiles.DecodeStoredSave(output.ToArray());
                var exported = stored.Map.Tiles[runtime.World.Map.Geometry.TileIndex(point)!.Value];
                Equal(StateConversion.ToStored(runtime.World.Map.TileAt(point)).TerrainFlags, exported.TerrainFlags);
                Equal(runtime.World.Map.TileAt(point), StateConversion.ToLive(exported));
                BytesEqual(output.ToArray(), ClassicFiles.EncodeStoredSave(stored));
            }
            else
            {
                var saved = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
                WithRestoredNativeOwnerState(saved, (restored, target) => { SameNativeReplayWorld(runtime, target); Equal(editor.InspectTerrain(point), restored.Game.Editor.InspectTerrain(point)); });
            }
            var pending = game.Player.Submit(new(LocalGameplaySession.EditRates, new([]))).Correlation.Command;
            Equal(null, editor.InspectTerrain(point)); Equal("editor_busy", editor.ApplyTerrain(edit).Code);
            game.Player.Cancel(pending); game.AdvanceOne();
            Equal("command_not_available", game.Player.Submit(new("editor.terrain", new([]))).Code);
        });
    }
    private static void TerrainEditorReplay()
    {
        WithGovernmentOwner(false, false, (game, runtime, _) =>
        {
            var sourcePoint = EditorTerrainPoint(runtime);
            runtime.World.Map.ApplyClassic(new(ClassicTileField.Terrain, sourcePoint, 0x30 | (int)runtime.World.Map.TileAt(sourcePoint).Terrain), compatibility: RecordCompatibility.Find(runtime.World.Lifetime)!.Map!);
            using var recorder = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var point = EditorTerrainPoint(runtime);
            var initial = game.Editor.InspectTerrain(point)!;
            var edit = new TerrainWorldEdit(TerrainWorldEditKind.Features, initial.Revision, point, initial.OriginalTerrain, 127);
            Equal(true, game.Editor.ApplyTerrain(edit).Accepted); Equal(false, game.Editor.ApplyTerrain(edit).Accepted);
            Equal(false, game.Editor.ApplyTerrain(edit with { Kind = (TerrainWorldEditKind)int.MinValue, Revision = game.Editor.InspectTerrain(point)!.Revision }).Accepted);
            Equal(true, game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, game.Editor.InspectCivilizations()!.Revision, game.Player.Identity.Observer, 111)).Accepted);
            var document = recorder.Capture(); byte[] bytes = SinglePlayerReplayCodec.Encode(document.Replay);
            Equal(17u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8))); Equal(document.Replay, SinglePlayerReplayCodec.Decode(bytes));
            WithReplayedNativeScenario(document, (restored, target) => { SameNativeReplayWorld(runtime, target); Equal(game.Editor.InspectTerrain(point), restored.Editor.InspectTerrain(point)); });
            foreach (uint version in Enumerable.Range(7, 10).Select(v => (uint)v))
            { var bad = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(bad.AsSpan(8), version); Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(bad))); }
            int index = Enumerable.Range(0, document.Replay.Tape.Frames.Count).First(i => document.Replay.Tape.Frames[i].Input is SinglePlayerReplayInput.TerrainEditor);
            var original = (SinglePlayerReplayInput.TerrainEditor)document.Replay.Tape.Frames[index].Input;
            foreach (var changed in new[] { original with { WorldSha256 = ReplayScript }, original with { FilesSha256 = ReplayScript }, original with { Receipt = new(false, "") }, original with { Edit = edit with { Value = 0 } } })
            {
                var tape = document.Replay.Tape with { Frames = new(document.Replay.Tape.Frames.Select((frame, i) => i == index ? frame with { Input = changed } : frame)) };
                Throws<InvalidDataException>(() => WithReplayedNativeScenario(document with { Replay = document.Replay with { Tape = tape } }, (_, _) => { }));
            }
        });
    }
}
