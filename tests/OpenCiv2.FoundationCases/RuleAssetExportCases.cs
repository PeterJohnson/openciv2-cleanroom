using System.Buffers.Binary;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static string AssetExportPath(string directory, string file) => directory.EndsWith('/') || directory.EndsWith('\\') ? directory + file : directory + "\\" + file;
    private static (Func<RuleAssetRequest> Current, Action Close) AssetExportParent(SinglePlayerGame game, RuleAssetParent parent)
        => parent == RuleAssetParent.City ? (() => CityAssetRequest(game), () => { }
    ) : OpenAssetParent(game, parent);
    // S04 §11: actual host export, scoped ICONS writers and accepted-image retention.
    private static void RuleAssetExportOwners()
    {
        foreach (bool ordinary in new[] { false, true }) WithTerrainRuleOwner(ordinary, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1));
            var archive = InitialRuleAssets(); int reads = 0;
            var storage = new RuleExportStorage();
            var exporter = game.RuleAssetExporter(new(_ => { reads++; return archive; }, storage));
            foreach (var parent in Enum.GetValues<RuleAssetParent>())
            {
                var (current, close) = AssetExportParent(game, parent);
                var request = current(); var selected = exporter.Inspect(request)!; var kind = selected.Target.Kind;
                string sheet = ClassicAssetLayout.SheetName(kind), path = AssetExportPath(selected.Files.Scenario, sheet + ".BMP");
                storage.Files[path] = SolidAssetSheet(71).EncodeBmp(); storage.Files[AssetExportPath(selected.Files.Home, "EDITORPT.GIF")] = AssetInputGif();
                var family = archive.Family(sheet)!.OpenFamily(); family.Replace(kind, selected.Target.Cell, SolidAsset(42));
                archive = archive.With(new(family, new uint[256])); var identity = archive.Identity;
                int priorReads = reads; int calls = storage.Calls.Count;
                foreach (var (edit, code) in new[] {
                    (new RuleAssetExportEdit(request, false), "cancelled"),
                    (new RuleAssetExportEdit(request with { Revision = request.Revision - 1 }, true), "stale_target"),
                    (new RuleAssetExportEdit(request with { Session = request.Session + 1 }, true), "stale_editor") })
                { Equal(code, exporter.Export(edit).Receipt.Code); Equal(priorReads, reads); Equal(calls, storage.Calls.Count); }
                var before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
                Equal(true, exporter.Export(new(request, true)).Exported);
                var result = ClassicAssetSheet.Decode(storage.Files[path], new uint[256]); var cell = ClassicAssetLayout.Cell(kind, selected.Target.Cell);
                Equal((byte)42, result.Pixel(cell.X, cell.Y)); Equal((byte)71, result.Pixel(0, 0));
                if (parent == RuleAssetParent.Advance) Equal((byte)71, result.Pixel(343, 1));
                if (parent == RuleAssetParent.Improvement) Equal((byte)71, result.Pixel(343, 211));
                Equal(identity, archive.Identity); BytesEqual(before, NativeWorldCodec.Encode(runtime.World, runtime.Process));
                Equal(random, runtime.GameplayRandom.Capture()); Equal(cosmetic, runtime.PresentationRandom.Capture());
                Equal("stale_target", exporter.Export(new(request, true)).Receipt.Code);
                storage.FailWrite = true; byte[] prior = storage.Files[path];
                var failed = exporter.Export(new(current(), true)); Equal(true, failed.Receipt.Accepted); Equal(false, failed.Exported);
                Equal("asset_output_failed", failed.Receipt.Code); BytesEqual(prior, storage.Files[path]); Equal(identity, archive.Identity);
                storage.FailWrite = false; close(); Equal(identity, archive.Identity); Equal(true, game.Editor.Status.Available);
            }
            Equal(false, storage.Calls.Any(c => c.StartsWith("backup:", StringComparison.Ordinal)));
        });
    }
    private static void RuleAssetExportFailures()
    {
        WithTerrainRuleOwner(true, (game, _, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); var storage = new RuleExportStorage();
            var archive = InitialRuleAssets(); int phase = 0; IRuleAssetExporter? exporter = null;
            exporter = game.RuleAssetExporter(new(selected =>
            {
                Equal(null, exporter!.Inspect(selected.Request)); Equal(false, game.CanSaveContinuation);
                Equal(false, game.Editor.Apply(new(WorldEditKind.ToggleMode)).Accepted);
                Throws<InvalidOperationException>(() => exporter.Export(new(selected.Request, true)));
                Throws<InvalidOperationException>(() => game.RuleAssetImporter(new(_ => archive, _ => { })).Apply(new(selected.Request, "CITIES.BMP", null, true)));
                if (phase == 0) throw new IOException("source failed");
                if (phase == 1) return ClassicAssetArchive.Empty;
                return archive;
            }, storage));
            var request = CityAssetRequest(game);
            Equal("asset_source_failed", exporter.Export(new(request, true)).Receipt.Code); Equal(true, game.Editor.Status.Available);
            phase = 1; Equal("asset_source_failed", exporter.Export(new(request, true)).Receipt.Code); Equal(true, game.Editor.Status.Available);
            phase = 2; Equal("asset_output_failed", exporter.Export(new(request, true)).Receipt.Code); Equal(true, game.Editor.Status.Available);
            var selected = exporter.Inspect(CityAssetRequest(game))!;
            storage.Files[AssetExportPath(selected.Files.Home, "EDITORPT.GIF")] = AssetInputGif();
            storage.Files[AssetExportPath(selected.Files.Scenario, "CITIES.BMP")] = SolidAssetSheet(71).EncodeBmp();
            Equal(true, exporter.Export(new(CityAssetRequest(game), true)).Exported); Equal(true, game.Editor.Status.Available);
        });
    }
    private static void RuleAssetExportBackdrops()
    {
        var storage = new RuleExportStorage(); var palette = new uint[256];
        Throws<InvalidDataException>(() => ClassicAssetFile.LoadEditorBackdrops(storage, "HOME", palette));
        storage.Files["HOME\\EDITORPT.GIF"] = AssetInputBmp();
        Throws<InvalidDataException>(() => ClassicAssetFile.LoadEditorBackdrops(storage, "HOME", palette));
        storage.Files["HOME\\EDITORPT.GIF"] = AssetInputGif();
        var loaded = ClassicAssetFile.LoadEditorBackdrops(storage, "HOME", palette);
        Equal(64, loaded.Unit.Width); Equal(48, loaded.Unit.Height); Equal(32, loaded.Tile.Height);
        Equal((byte)11, loaded.Unit.Pixel(0, 0)); Equal((byte)11, loaded.Tile.Pixel(0, 0));
        storage.FailRead = true; Throws<IOException>(() => ClassicAssetFile.LoadEditorBackdrops(storage, "HOME", palette));
    }
    private static void RuleAssetExportReplay()
    {
        WithTerrainRuleOwner(false, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); using var recording = BeginFixtureNativeReplay(game);
            var archive = InitialRuleAssets(); var storage = new RuleExportStorage();
            var exporter = game.RuleAssetExporter(new(_ => archive, storage));
            foreach (var parent in Enum.GetValues<RuleAssetParent>())
            {
                var (current, close) = AssetExportParent(game, parent); var selected = exporter.Inspect(current())!;
                storage.Files[AssetExportPath(selected.Files.Scenario, ClassicAssetLayout.SheetName(selected.Target.Kind) + ".BMP")] = SolidAssetSheet(71).EncodeBmp();
                storage.Files[AssetExportPath(selected.Files.Home, "EDITORPT.GIF")] = AssetInputGif();
                Equal(true, exporter.Export(new(current(), true)).Exported);
                storage.FailWrite = true; Equal(false, exporter.Export(new(current(), true)).Exported); storage.FailWrite = false;
                close();
            }
            var document = NativeReplayRoundTrip(recording.Capture()); var encoded = SinglePlayerReplayCodec.Encode(document.Replay);
            Equal(32u, BinaryPrimitives.ReadUInt32LittleEndian(encoded.AsSpan(8)));
            var body = encoded[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 31);
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(body)));
            storage.Files.Clear();
            WithReplayedNativeScenario(document, (_, target) => SameNativeReplayWorld(runtime, target));
            var frames = document.Replay.Tape.Frames.ToArray();
            int index = Array.FindIndex(frames, f => f.Input is SinglePlayerReplayInput.RuleAssetExport { Result.Exported: true });
            var original = (SinglePlayerReplayInput.RuleAssetExport)frames[index].Input;
            foreach (var export in frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.RuleAssetExport>())
                Equal(1, ClassicAssetArchiveCodec.Decode(export.Source!.Archive!.ToArray()).Families.Count);
            foreach (var altered in new[] { original with { WorldSha256 = ReplayScript }, original with { DraftSha256 = ReplayScript },
                original with { Source = null }, original with { Target = null }, original with { Result = new(new(true, ""), false) },
                original with { Output = original.Output with { AttemptedSha256 = ReplayScript } } })
            {
                frames[index] = frames[index] with { Input = altered };
                var changed = document with { Replay = document.Replay with { Tape = document.Replay.Tape with { Frames = new(frames) } } };
                Throws<InvalidDataException>(() => WithReplayedNativeScenario(changed, (_, _) => { }));
            }
        });
    }
    private static void RuleAssetExportFallbackReplay()
    {
        foreach (bool capturedBackdrop in new[] { false, true }) WithTerrainRuleOwner(false, (game, runtime, _) =>
        {
            game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)); using var recording = BeginFixtureNativeReplay(game);
            var source = InitialRuleAssets().Family("UNITS")!;
            var archive = new ClassicAssetArchive([new(source.OpenFamily(), source.Palette.ToArray(), capturedBackdrop ? SolidAsset(7, 64, 48) : null)]);
            var storage = new RuleExportStorage(); var exporter = game.RuleAssetExporter(new(_ => archive, storage));
            var (current, close) = AssetExportParent(game, RuleAssetParent.Unit); var selected = exporter.Inspect(current())!;
            storage.Files[AssetExportPath(selected.Files.Home, "EDITORPT.GIF")] = AssetInputGif();
            var failed = exporter.Export(new(current(), true)); Equal(true, failed.Receipt.Accepted); Equal(false, failed.Exported); close();
            var document = NativeReplayRoundTrip(recording.Capture());
            var frame = document.Replay.Tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.RuleAssetExport>().Single();
            Equal(capturedBackdrop ? 3 : 4, frame.Output.Reads.Count);
            var bytes = SinglePlayerReplayCodec.Encode(document.Replay); Equal(37u, BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8)));
            byte[] body = bytes[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 36);
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(body)));
            var tooMany = frame with { Output = frame.Output with { Reads = new(frame.Output.Reads.Concat(Enumerable.Repeat(frame.Output.Reads[0], 5 - frame.Output.Reads.Count))) } };
            Throws<ArgumentException>(() => SinglePlayerReplayCodec.RuleAssetExportInputCost(tooMany));
            storage.Files.Clear(); WithReplayedNativeScenario(document, (_, target) => SameNativeReplayWorld(runtime, target));
        });
    }

}
