using Avalonia.LogicalTree;
using OpenCiv2.App;
using OpenCiv2.App.Map;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO.Native;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;
using SkiaSharp;

internal static partial class DesktopEditorChecks
{
    // S04 §11 live terrain publication and P03 map presentation, through the actual owner/view.
    private static void TerrainArchivePresentation(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        string root = Path.GetFullPath(Path.Combine(output, "terrain-archive"));
        string home = Path.Combine(root, "home"), saves = Path.Combine(root, "saves");
        Directory.CreateDirectory(home); Directory.CreateDirectory(saves);
        uint[] palette = ClassicAssetPalette.Create(); palette[13] = 0xa125d7;
        var family = ClassicAssetFamily.Load(ClassicAssetKind.Terrain, AssetSheet(13));
        var initial = new ClassicAssetArchive([new(family, palette), new(ClassicAssetFamily.Load(ClassicAssetKind.TerrainOverlay, AssetSheet(7)), palette)]);
        var resources = ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", new(), home, home).WithGraphics(initial);
        FoundationSuite.WithScenarioModeOwner(home, (game, _) =>
        {
            Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "enable terrain image editor owner");
            var position = game.Player.OwnUnits().Records.First().Position;
            var presentation = new SinglePlayerDesktopPresentation { Cursor = position };
            using var content = new DesktopClassicGameplayContent(resources);
            using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation)
            {
                TerrainRuleEditor = DesktopTerrainRuleEditor.Bind(game),
                RuleAssetImporter = DesktopRuleAssetImporter.Bind(game, content)
            };
            DesktopSinglePlayerPersistence.Attach(owner, presentation, content, false, Path.Combine(saves, "terrain.oc2save"), new ClassicStorage(saves), primary: true);
            var baseline = MapArtSelection.Load();
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false, baselineArt: baseline);
            var map = view.GetLogicalDescendants().OfType<MapControl>().Single(); view.Activate();
            Require(Count(painter, map, new(0xa1, 0x25, 0xd7)) > 1000, "accepted TERRAIN1 pixels reach actual map drawing");
            var (current, cancel) = OpenAssetRules(owner, RuleAssetParent.Terrain);
            palette[13] = 0x21d759;
            var source = new ClassicAssetSheet(Enumerable.Repeat((byte)13, 640 * 480).ToArray(), palette);
            var imported = owner.RuleAssetImporter!.Apply(new(current(), "TERRAIN1.BMP", new(source.EncodeBmp()), true));
            Require(imported.Receipt.Accepted && imported.Imported == 33, "terrain presentation import uses the trusted staged parent");
            string accepted = owner.Graphics!.Identity; cancel(); view.Tick(resume: false);
            Require(Count(painter, map, new(0x21, 0xd7, 0x59)) > 1000, "accepted terrain import invalidates cached ground after parent Cancel");
            painter.SelectArt(baseline); view.Activate();
            Require(Count(painter, map, new(0x21, 0xd7, 0x59)) > 1000, "canceled candidate restores current terrain archive");
            // S04 accepted connected banks must reach actual relief drawing, not only queries.
            byte[] overlayPixels = Enumerable.Repeat((byte)7, 640 * 480).ToArray();
            palette[22] = 0xe75a19; palette[23] = 0x197be7;
            foreach (var (start, color) in new[] { (265, (byte)22), (199, (byte)23) })
                for (int i = 0; i < 16; i++) for (int y = 0; y < 32; y++)
                    overlayPixels.AsSpan((start + 33 * (i / 8) + y) * 640 + 1 + 65 * (i % 8), 64).Fill(color);
            (current, cancel) = OpenAssetRules(owner, RuleAssetParent.Terrain);
            var connected = owner.RuleAssetImporter.Apply(new(current() with { Row = 4, Choice = 1 }, "TERRAIN2.BMP",
                new(new ClassicAssetSheet(overlayPixels, palette).EncodeBmp()), true));
            Require(connected.Receipt.Accepted && connected.Imported == 68, "connected terrain import enters through Hills target");
            cancel();
            foreach (int type in new[] { 4, 5 })
            {
                var selected = game.Editor.InspectTerrain(position)!;
                Require(game.Editor.ApplyTerrain(new(TerrainWorldEditKind.Terrain, selected.Revision, position, selected.OriginalTerrain, type)).Accepted,
                    "set terrain for connected map presentation");
                view.Tick(resume: false);
                var color = type == 4 ? new SKColor(0xe7, 0x5a, 0x19) : new SKColor(0x19, 0x7b, 0xe7);
                Require(Count(painter, map, color, "connected-map-" + type) > 10, $"accepted connected terrain {type} reaches actual map drawing after parent Cancel");
            }
            accepted = owner.Graphics!.Identity;
            Directory.Delete(home, true);
            Require(owner.Save() == CoreSaveStatus.Success, "terrain archive owner saves without source files");
            byte[] saved = File.ReadAllBytes(owner.SavePath);
            content.PublishResources(content.Resources.WithGraphics(ClassicAssetArchive.Empty)); view.Tick(resume: false);
            Require(Count(painter, map, new(0x21, 0xd7, 0x59)) == 0, "removing TERRAIN1 restores baseline without stale ground pixels");
            using var restored = DesktopSinglePlayerPersistence.Load(saved, saves, new(), null, null, CancellationToken.None, null, null)!;
            using var restoredPainter = new MapPainter(atlas, fonts);
            var restoredView = new SinglePlayerView(restored, new(), restoredPainter, false);
            var restoredMap = restoredView.GetLogicalDescendants().OfType<MapControl>().Single(); restoredView.Activate();
            Require(Count(restoredPainter, restoredMap, new(0x21, 0xd7, 0x59)) > 1000, "cold native save restores accepted terrain pixels without reopening sources");
            Require(Count(restoredPainter, restoredMap, new(0x19, 0x7b, 0xe7), "connected-map-restored") > 10,
                "source-free native restore retains connected Mountain map art");
            Require(restored.Save() == CoreSaveStatus.Success && DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(restored.SavePath)).Resources.Graphics.Identity == accepted,
                "cold terrain resave retains accepted resources");
            Require(!Directory.Exists(home), "terrain restoration does not recreate source directories");

            int Count(MapPainter target, MapControl control, SKColor color, string? capture = null)
            {
                var scene = control.Scene ?? throw new InvalidOperationException("Missing terrain map scene");
                var camera = new MapCamera(160 - position.X * 64, 100 - position.Y * 32, 2);
                using var surface = SKSurface.Create(new SKImageInfo(320, 240));
                var draw = target.Draw(surface.Canvas, target.SetScene(scene), camera, 320, 240, 1, null);
                if (draw.Error is not null) { throw new InvalidOperationException(draw.Error); }
                using var image = surface.Snapshot(); using var bitmap = SKBitmap.FromImage(image);
                if (capture is not null)
                {
                    using var encoded = image.Encode(SKEncodedImageFormat.Png, 100);
                    File.WriteAllBytes(Path.Combine(root, capture + ".png"), encoded.ToArray());
                }
                return bitmap.Pixels.Count(pixel => pixel == color);
            }
        });
        void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } checks.Add(message); }
    }
}
