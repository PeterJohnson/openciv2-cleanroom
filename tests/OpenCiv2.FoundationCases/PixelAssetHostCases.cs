using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static ClassicAssetArchive PixelAssets() => new(InitialRuleAssets().Families.Select(f =>
        new ClassicAssetSnapshot(f.OpenFamily(), f.Palette.ToArray(), SolidAsset(7, 64, 48), SolidAsset(7, 64, 32))));
    private static PixelAssetEdit PixelEdit(RuleAssetInspection selected, ClassicAssetArchive archive)
    {
        var f = archive.Family(ClassicAssetLayout.SheetName(selected.Target.Kind))!;
        var sprite = f.OpenFamily().Sprite(selected.Target.Kind, selected.Target.Cell);
        byte[] pixels = new byte[sprite.Width * sprite.Height]; sprite.CopyPixels(pixels);
        pixels[0] = 9; pixels[1] = 10; pixels[2] = 19; pixels[3] = 201;
        return new(selected.Request, archive.Identity, sprite.Width, sprite.Height, sprite.Key, new(pixels), f.Palette, new(12, 3), true);
    }
    private static void PixelAssetOwners()
    {
        foreach (bool ordinary in new[] { false, true }) WithTerrainRuleOwner(ordinary, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var archive = PixelAssets(); var storage = new RuleExportStorage(); int published = 0;
            var editor = game.PixelAssetEditor(new(_ => archive, next => { archive = next; published++; }, storage));
            foreach (var parent in Enum.GetValues<RuleAssetParent>())
            {
                var (current, close) = AssetExportParent(game, parent); var selected = editor.Inspect(current())!;
                var edit = PixelEdit(selected, archive); string sheet = ClassicAssetLayout.SheetName(selected.Target.Kind);
                string path = AssetExportPath(selected.Files.Scenario, sheet + ".BMP"); storage.Files[path] = SolidAssetSheet(71).EncodeBmp();
                var world = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture(); var presentation = runtime.PresentationRandom.Capture();
                string initial = archive.Identity; int prior = published;
                foreach (var (bad, code) in new[] { (edit with { Confirmed = false }, "cancelled"),
                    (edit with { SourceSha256 = ReplayScript }, "stale_pixels"), (edit with { Pixels = null }, "invalid_pixels"),
                    (edit with { Width = edit.Width + 1 }, "invalid_pixels"), (edit with { Marker = new(64, 0) }, "invalid_pixels") })
                { Equal(code, editor.Apply(bad).Receipt.Code); Equal(initial, archive.Identity); Equal(prior, published); }
                uint[] wrongPalette = edit.Palette!.ToArray(); wrongPalette[202] = 0xffffff;
                Equal("invalid_pixels", editor.Apply(edit with { Palette = new(wrongPalette) }).Receipt.Code);
                Equal(true, editor.Apply(edit).Exported); Equal(prior + 1, published);
                var sprite = archive.Family(sheet)!.OpenFamily().Sprite(selected.Target.Kind, selected.Target.Cell);
                Equal((byte)7, sprite.Key); Equal((byte)7, sprite.Pixel(0, 0)); Equal((byte)10, sprite.Pixel(1, 0)); Equal((byte)19, sprite.Pixel(2, 0)); Equal((byte)201, sprite.Pixel(3, 0));
                Equal(new ArtPoint(12, 3), archive.Family("UNITS")!.OpenFamily().UnitMarker(selected.MarkerRow));
                Equal("stale_target", editor.Apply(edit).Receipt.Code); Equal(prior + 1, published);
                Equal(random, runtime.GameplayRandom.Capture()); Equal(presentation, runtime.PresentationRandom.Capture()); BytesEqual(world, NativeWorldCodec.Encode(runtime.World, runtime.Process));
                storage.FailWrite = true; var previousFile = storage.Files[path];
                var failed = editor.Apply(PixelEdit(editor.Inspect(current())!, archive));
                Equal(true, failed.Receipt.Accepted); Equal(false, failed.Exported); Equal("asset_output_failed", failed.Receipt.Code);
                BytesEqual(previousFile, storage.Files[path]); string retained = archive.Identity; close(); Equal(retained, archive.Identity);
                storage.FailWrite = false;
            }
        });
    }
    private static void PixelAssetGuards()
    {
        WithTerrainRuleOwner(true, (game, _, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var archive = PixelAssets(); var storage = new RuleExportStorage();
            var selected = game.RuleAssets().Inspect(CityAssetRequest(game))!; int phase = 0, publications = 0; IPixelAssetEditor? editor = null;
            editor = game.PixelAssetEditor(new(selection =>
            {
                Equal(null, editor!.Inspect(selection.Request)); Equal(false, game.CanSaveContinuation);
                Equal(false, game.Editor.Apply(new(WorldEditKind.ToggleMode)).Accepted);
                Throws<InvalidOperationException>(() => editor.Apply(PixelEdit(selected, archive)));
                if (phase == 0) throw new IOException(); return archive;
            }, next => { publications++; archive = next; }, storage));
            Equal("asset_source_failed", editor.Apply(PixelEdit(selected, archive)).Receipt.Code); Equal(0, publications); Equal(true, game.Editor.Status.Available);
            phase = 1; Equal("asset_output_failed", editor.Apply(PixelEdit(selected, archive)).Receipt.Code); Equal(1, publications); Equal(true, game.Editor.Status.Available);
            var (current, close) = OpenAssetParent(game, RuleAssetParent.Advance);
            Equal(null, editor.Inspect(current() with { Row = 64 })); close();
        });
    }
    private static void PixelAssetBudget()
    {
        using var fixture = new GeneratedOwnerFixture(); using var game = fixture.Start()!;
        var recorder = game.BeginReplayRecording(ReplayOwnerInitialization, ReplayScript, maximumBytes: 65536);
        OwnedCommand(game, SinglePlayerSession.Advance); game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
        var (current, cancel) = OpenAssetParent(game, RuleAssetParent.Unit);
        var archive = PixelAssets(); var editor = game.PixelAssetEditor(new(_ => archive, next => archive = next, new RuleExportStorage()));
        Equal(true, editor.Apply(PixelEdit(editor.Inspect(current())!, archive)).Receipt.Accepted); cancel();
        Equal((byte)7, archive.Family("UNITS")!.OpenFamily().Sprite(ClassicAssetKind.Unit, 0).Pixel(0, 0));
        Throws<InvalidOperationException>(() => recorder.Capture()); Equal(true, game.Editor.Status.Available);
    }
    private static void PixelAssetBulkExtent()
    {
        WithTerrainRuleOwner(false, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); using var recording = BeginFixtureNativeReplay(game);
            var archive = PixelAssets(); var initial = archive.Family("UNITS")!; var units = initial.OpenFamily();
            units.Replace(ClassicAssetKind.Unit, 0, new(80, 50, 253, Enumerable.Repeat((byte)20, 80 * 50).ToArray())); units.ReplaceUnitMarker(0, new(12, 3));
            archive = archive.With(new(units, initial.Palette.ToArray(), initial.UnitBackdrop, initial.TileBackdrop));
            var (current, close) = OpenAssetParent(game, RuleAssetParent.Unit);
            var draft = new ClassicPixelEditor(ClassicAssetKind.Unit, units.Sprite(ClassicAssetKind.Unit, 0), new(12, 3), new(55), initial.UnitBackdrop);
            draft.SelectTool(ClassicPixelTool.Marker); draft.Press(31, 9, ClassicPaintButtons.Left);
            var bulk = game.UnitAssetImporter(new(_ => archive, next => archive = next)); var request = current();
            Equal(63, bulk.Apply(new(request.Revision, request.Session, 0, "UNITS.BMP", new(SolidAssetSheet(42).EncodeBmp()), true)).Imported);
            draft.RefreshAccepted(archive.Family("UNITS")!.OpenFamily().Sprite(ClassicAssetKind.Unit, 0));
            draft.Press(70, 49, ClassicPaintButtons.Left); draft.Release();
            var sprite = draft.Snapshot(); byte[] pixels = new byte[sprite.Width * sprite.Height]; sprite.CopyPixels(pixels);
            var editor = game.PixelAssetEditor(new(_ => archive, next => archive = next, new RuleExportStorage()));
            var result = editor.Apply(new(current(), archive.Identity, sprite.Width, sprite.Height, sprite.Key, new(pixels), initial.Palette, new(draft.Marker.X, draft.Marker.Y), true));
            Equal(true, result.Receipt.Accepted); var saved = archive.Family("UNITS")!.OpenFamily(); var accepted = saved.Sprite(ClassicAssetKind.Unit, 0);
            Equal((80, 50, (byte)42), (accepted.Width, accepted.Height, accepted.Key)); Equal((byte)55, accepted.Pixel(70, 49));
            Equal(new ArtPoint(31, 9), saved.UnitMarker(0)); draft.Cancel(); close();
            var document = NativeReplayRoundTrip(recording.Capture()); WithReplayedNativeScenario(document, (_, restored) => SameNativeReplayWorld(runtime, restored));
        });
    }
    private static void PixelAssetReplay()
    {
        WithTerrainRuleOwner(false, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); using var recording = BeginFixtureNativeReplay(game);
            var archive = PixelAssets(); var storage = new RuleExportStorage();
            var editor = game.PixelAssetEditor(new(_ => archive, next => archive = next, storage));
            var (current, close) = OpenAssetParent(game, RuleAssetParent.Unit);
            var selected = editor.Inspect(current())!; storage.Files[AssetExportPath(selected.Files.Scenario, "UNITS.BMP")] = SolidAssetSheet(71).EncodeBmp();
            Equal(true, editor.Apply(PixelEdit(selected, archive)).Exported);
            storage.Files.Clear(); Equal(false, editor.Apply(PixelEdit(editor.Inspect(current())!, archive)).Exported); close();
            var document = NativeReplayRoundTrip(recording.Capture()); byte[] encoded = SinglePlayerReplayCodec.Encode(document.Replay);
            Equal(39u, BinaryPrimitives.ReadUInt32LittleEndian(encoded.AsSpan(8)));
            byte[] body = encoded[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 35);
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(body)));
            storage.Files.Clear(); WithReplayedNativeScenario(document, (_, target) => SameNativeReplayWorld(runtime, target));
            var frames = document.Replay.Tape.Frames.ToArray(); int index = Array.FindIndex(frames, f => f.Input is SinglePlayerReplayInput.PixelAsset);
            var original = (SinglePlayerReplayInput.PixelAsset)frames[index].Input;
            foreach (var altered in new[] { original with { Source = null }, original with { Target = null }, original with { PublishedSha256 = ReplayScript },
                original with { Result = new(new(true, ""), false) }, original with { Edit = original.Edit with { Marker = new(13, 3) } },
                original with { DraftSha256 = ReplayScript }, original with { WorldSha256 = ReplayScript },
                original with { Output = original.Output with { AttemptedSha256 = ReplayScript } } })
            {
                frames[index] = frames[index] with { Input = altered };
                var changed = document with { Replay = document.Replay with { Tape = document.Replay.Tape with { Frames = new(frames) } } };
                Throws<InvalidDataException>(() => WithReplayedNativeScenario(changed, (_, _) => { }));
            }
        });
    }
}
