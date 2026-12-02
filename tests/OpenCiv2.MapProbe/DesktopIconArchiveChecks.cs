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
    // S04 §11 live explosion publication and P03 map presentation, through the actual owner/view.
    private static void IconArchivePresentation(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        string root = Path.GetFullPath(Path.Combine(output, "icon-archive"));
        string home = Path.Combine(root, "home"), saves = Path.Combine(root, "saves");
        Directory.CreateDirectory(home); Directory.CreateDirectory(saves);
        uint[] palette = ClassicAssetPalette.Create(); palette[13] = 0xa125d7;
        var family = ClassicAssetFamily.Load(ClassicAssetKind.Explosion, AssetSheet(13));
        for (int frame = 0; frame < 8; frame++)
        {
            palette[13 + frame] = 0xa125d7u + (uint)frame;
            family.Replace(ClassicAssetKind.Explosion, frame, new(32, 32, 7, Enumerable.Repeat((byte)(13 + frame), 1024).ToArray()));
        }
        var initial = new ClassicAssetArchive([new(family, palette)]);
        var resources = ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", new(), home, home).WithGraphics(initial);
        FoundationSuite.WithScenarioModeOwner(home, (game, _) =>
        {
            Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "enable explosion image editor owner");
            var position = game.Player.OwnUnits().Records.First().Position;
            var presentation = new SinglePlayerDesktopPresentation { Cursor = position };
            using var content = new DesktopClassicGameplayContent(resources);
            using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation)
            {
                ImprovementEditor = DesktopImprovementRuleEditor.Bind(game),
                RuleAssetImporter = DesktopRuleAssetImporter.Bind(game, content)
            };
            DesktopSinglePlayerPersistence.Attach(owner, presentation, content, false, Path.Combine(saves, "explosion.oc2save"), new ClassicStorage(saves), primary: true);
            var baseline = MapArtSelection.Load();
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false, baselineArt: baseline);
            var map = view.GetLogicalDescendants().OfType<MapControl>().Single(); view.Activate();
            for (int frame = 0; frame < 8; frame++)
            { Require(Count(painter, map, new(0xa1, 0x25, (byte)(0xd7 + frame)), frame) > 1000, "accepted ICONS explosion frame reaches actual map drawing"); }
            Require(Count(painter, map, new(0xa1, 0x25, 0xd7), -1) == 0, "accepted explosion art does not appear without an effect");
            var (current, cancel) = OpenAssetRules(owner, RuleAssetParent.Improvement);
            palette[13] = 0x21d759;
            var source = new ClassicAssetSheet(Enumerable.Repeat((byte)13, 640 * 480).ToArray(), palette);
            var imported = owner.RuleAssetImporter!.Apply(new(current() with { Action = RuleAssetAction.Miscellaneous, Choice = 1 }, "ICONS.BMP", new(source.EncodeBmp()), true));
            Require(imported.Receipt.Accepted && imported.Imported == 8, "explosion presentation import uses the trusted staged parent");
            string accepted = owner.Graphics!.Identity; cancel(); view.Tick(resume: false);
            Require(Count(painter, map, new(0x21, 0xd7, 0x59)) > 1000, "accepted explosion import invalidates cached effect art after parent Cancel");
            painter.SelectArt(baseline); view.Activate();
            Require(Count(painter, map, new(0x21, 0xd7, 0x59)) > 1000, "canceled candidate restores current explosion archive");
            Directory.Delete(home, true);
            Require(owner.Save() == CoreSaveStatus.Success, "explosion archive owner saves without source files");
            byte[] saved = File.ReadAllBytes(owner.SavePath);
            content.PublishResources(content.Resources.WithGraphics(ClassicAssetArchive.Empty)); view.Tick(resume: false);
            Require(Count(painter, map, new(0x21, 0xd7, 0x59)) == 0, "removing ICONS restores baseline without stale effect pixels");
            using var restored = DesktopSinglePlayerPersistence.Load(saved, saves, new(), null, null, CancellationToken.None, null, null)!;
            using var restoredPainter = new MapPainter(atlas, fonts);
            var restoredView = new SinglePlayerView(restored, new(), restoredPainter, false);
            var restoredMap = restoredView.GetLogicalDescendants().OfType<MapControl>().Single(); restoredView.Activate();
            Require(Count(restoredPainter, restoredMap, new(0x21, 0xd7, 0x59)) > 1000, "cold native save restores accepted explosion pixels without reopening sources");
            Require(restored.Save() == CoreSaveStatus.Success && DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(restored.SavePath)).Resources.Graphics.Identity == accepted,
                "cold explosion resave retains accepted resources");
            Require(!Directory.Exists(home), "explosion restoration does not recreate source directories");

            int Count(MapPainter target, MapControl control, SKColor color, int frame = 0)
            {
                var scene = control.Scene ?? throw new InvalidOperationException("Missing explosion map scene");
                var camera = new MapCamera(160 - position.X * 64, 100 - position.Y * 32, 2);
                using var surface = SKSurface.Create(new SKImageInfo(320, 240));
                var effect = new MapEffect(1, MapEffectKind.Explosion, position, position, 800);
                var visual = frame < 0 ? VisualFrame.Empty : new VisualFrame(new([new EffectFrame(effect, frame / 8d, position.X)]), new([]), new([]), false);
                var draw = target.Draw(surface.Canvas, target.SetScene(scene), camera, 320, 240, 1, null, visual: visual);
                if (draw.Error is not null) { throw new InvalidOperationException(draw.Error); }
                using var image = surface.Snapshot(); using var bitmap = SKBitmap.FromImage(image);
                return bitmap.Pixels.Count(pixel => pixel == color);
            }
        });
        void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } checks.Add(message); }
    }
}
