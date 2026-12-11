using System.Buffers.Binary;
using System.IO.Compression;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.Session;

namespace OpenCiv2.FoundationCases;

public static partial class FoundationSuite
{
    private static void ClassicConnectedTerrainArt()
    {
        // P03 §5, resolved by the independent original 2026-12-11 observation.
        // Distinct cells and edge pixels detect swaps, row/column errors and key handling.
        byte[] pixels = Enumerable.Repeat((byte)7, 640 * 480).ToArray();
        uint[] palette = Enumerable.Range(0, 256).Select(i => 0x100000u + (uint)i).ToArray();
        foreach (var (start, color) in new[] { (133, 20), (265, 40), (199, 60) })
            for (int i = 0; i < 16; i++)
            {
                int x = 1 + 65 * (i % 8), y = start + 33 * (i / 8);
                for (int row = 0; row < 32; row++) pixels.AsSpan((y + row) * 640 + x, 64).Fill((byte)(color + i));
                pixels[y * 640 + x] = 9; pixels[y * 640 + x + 1] = 7;
            }
        byte[] bmp = new ClassicAssetSheet(pixels, palette).EncodeBmp();
        var initial = MapArtSelection.Load(scenario: name => name == "TERRAIN2.BMP" ? new MemoryStream(bmp) : null);
        var archive = new ClassicAssetArchive([new(ClassicAssetFamily.Load(ClassicAssetKind.TerrainOverlay, new(pixels, palette)), palette)]);
        var accepted = MapArtSelection.ApplyAccepted(null, ClassicAssetArchiveCodec.Decode(ClassicAssetArchiveCodec.Encode(archive)))!;
        foreach (var (type, color) in new[] { (3, 20), (4, 40), (5, 60) })
            for (int i = 0; i < 16; i++)
            {
                string key = MapArtCatalog.Stock.Relief[type][i];
                var image = initial.Image(key)!.Pixels;
                Equal((64, 32), (image.Width, image.Height));
                Equal((byte)0, image.Pixels[3]); Equal((byte)0, image.Pixels[7]);
                for (int at = 8; at < image.Pixels.Length; at += 4)
                    BytesEqual(new byte[] { 16, 0, (byte)(color + i), 255 }, image.Pixels.Slice(at, 4).ToArray());
                var restored = accepted.Image(key)!.Pixels;
                Equal((64, 32), (restored.Width, restored.Height));
                Equal((byte)0, restored.Pixels[3]); Equal((byte)0, restored.Pixels[7]);
                // Transparent RGB payload is not visible; compare the opaque pixels exactly.
                BytesEqual(image.Pixels[8..].ToArray(), restored.Pixels[8..].ToArray());
            }
    }

    private static void ConnectedTerrainLegacyReplay()
    {
        using var resource = typeof(FoundationSuite).Assembly.GetManifestResourceStream("OpenCiv2.FoundationCases.Fixtures.connected-targets-v38.oc2replay.gz")!;
        using var gzip = new GZipStream(resource, CompressionMode.Decompress);
        using var buffer = new MemoryStream(); gzip.CopyTo(buffer);
        byte[] bytes = buffer.ToArray();
        Equal("893c7c349ed9bb126d4a6109c6ab021579b6d408adb0cac67ed58730b4ec14dc", ContentIdentity.Sha256(bytes));
        var legacy = NativeScenarioReplayCodec.Decode(bytes);
        BytesEqual(bytes, NativeScenarioReplayCodec.Encode(legacy));
        Equal(38u, BinaryPrimitives.ReadUInt32LittleEndian(SinglePlayerReplayCodec.Encode(legacy.Replay).AsSpan(8)));
        Equal(4, legacy.Replay.Tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.RuleAssetImport>().Count(p => !p.ConnectedTerrain && p.Result.Receipt.Code == "stale_editor"));
        Equal(4, legacy.Replay.Tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.RuleAssetExport>().Count(p => !p.ConnectedTerrain && p.Result.Receipt.Code == "stale_editor"));
        Equal(4, legacy.Replay.Tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.PixelAsset>().Count(p => !p.ConnectedTerrain && p.SampledKey && p.Result.Receipt.Code == "stale_editor"));
        using var fixture = new LoadedOwnerFixture(); using var game = RunNativeReplay(legacy, fixture);
        using var recording = game.BeginNativeReplayRecording(ReplayInitialization, ReplayScript, ReplayScript, compactAdvances: true);
        var (current, close) = OpenAssetParent(game, RuleAssetParent.Terrain);
        var archive = PixelAssets(); var storage = new RuleExportStorage();
        var import = game.RuleAssetImporter(new(_ => archive, next => archive = next));
        var export = game.RuleAssetExporter(new(_ => archive, storage));
        var pixel = game.PixelAssetEditor(new(_ => archive, next => archive = next, storage));
        var request = current() with { Row = 4, Choice = 1 };
        Equal(true, import.Apply(RuleAssetEdit(import, request)).Receipt.Accepted);
        request = current() with { Row = 5, Choice = 16 };
        var selected = pixel.Inspect(request)!;
        storage.Files[AssetExportPath(selected.Files.Scenario, "TERRAIN2.BMP")] = SolidAssetSheet(71).EncodeBmp();
        Equal(true, export.Export(new(request, true)).Exported);
        selected = pixel.Inspect(current() with { Row = 5, Choice = 16 })!;
        Equal(true, pixel.Apply(PixelEdit(selected, archive)).Exported); close();
        Equal((byte)7, archive.Family("TERRAIN2")!.OpenFamily().Sprite(ClassicAssetKind.TerrainOverlay, 47).Key);
        var appended = recording.Capture();
        var mixed = NativeReplayRoundTrip(legacy with
        {
            Replay = legacy.Replay with
            {
                Tape = legacy.Replay.Tape with
                { Frames = new(legacy.Replay.Tape.Frames.Concat(appended.Replay.Tape.Frames)) }
            }
        });
        byte[] wire = SinglePlayerReplayCodec.Encode(mixed.Replay);
        Equal(39u, BinaryPrimitives.ReadUInt32LittleEndian(wire.AsSpan(8)));
        WithReplayedNativeScenario(mixed, (_, restored) => SameNativeReplayWorld(fixture.Candidate!, restored));
        byte[] body = wire[..^32]; BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(8), 38);
        Throws<ArgumentException>(() => SinglePlayerReplayCodec.Decode(NativeRecordSeal(body)));
        // Do not infer old admission from a claimed rejection: the input tag determines it,
        // then the normal host re-evaluates authority, source/output access and result audits.
        foreach (int kind in new[] { 0, 1, 2 })
        {
            var altered = legacy.Replay.Tape.Frames.Select(f => f with
            {
                Input = (kind, f.Input) switch
                {
                    (0, SinglePlayerReplayInput.RuleAssetImport p) => p with { ConnectedTerrain = true },
                    (1, SinglePlayerReplayInput.RuleAssetExport p) => p with { ConnectedTerrain = true },
                    (2, SinglePlayerReplayInput.PixelAsset p) => p with { ConnectedTerrain = true },
                    _ => f.Input
                }
            });
            var changed = legacy with { Replay = legacy.Replay with { Tape = legacy.Replay.Tape with { Frames = new(altered) } } };
            Throws<InvalidDataException>(() => WithReplayedNativeScenario(changed, (_, _) => { }));
        }
        var sample = legacy.Replay.Tape.Frames.Select(f => f.Input).OfType<SinglePlayerReplayInput.PixelAsset>().First();
        foreach (bool sampled in new[] { false, true }) foreach (bool connected in new[] { false, true })
        {
            var input = sample with { SampledKey = sampled, ConnectedTerrain = connected };
            var document = CodecDocument(input); document = document with { Tape = document.Tape with { RulesSha256 = ReplayScript } };
            Equal(document, SinglePlayerReplayCodec.Decode(SinglePlayerReplayCodec.Encode(document)));
            Equal(SinglePlayerReplayCodec.PixelAssetInputCost(sample), SinglePlayerReplayCodec.PixelAssetInputCost(input));
        }
    }
}
