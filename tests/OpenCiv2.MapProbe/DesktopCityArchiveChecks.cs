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
    private static void CityArchivePresentation(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        string root = Path.GetFullPath(Path.Combine(output, "city-archive"));
        string home = Path.Combine(root, "home"), saves = Path.Combine(root, "saves");
        Directory.CreateDirectory(home); Directory.CreateDirectory(saves);
        uint[] palette = new uint[256]; palette[13] = 0xa125d7;
        var family = ClassicAssetFamily.Load(ClassicAssetKind.City, AssetSheet(13));
        var initial = new ClassicAssetArchive([new(family, palette)]);
        var resources = ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", new(), home, home).WithGraphics(initial);
        Directory.Delete(home, true);
        FoundationSuite.WithOrdinaryOwner((game, _) =>
        {
            var settler = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
            var result = game.Player.Submit(new(SinglePlayerSession.Found, new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))])));
            for (int i = 0; i < 100000 && !result.Status.Terminal(); ++i)
            {
                if (result.Interaction is { } ask)
                {
                    int reply = ask.Spec.TextInput?.SubmitChoice ?? ask.Spec.DefaultChoice ?? ask.Spec.Choices[0];
                    if (ask.Spec.TextInput is { } text) { game.Player.Reply(ask.Id, reply, text.InitialText); }
                    else { game.Player.Reply(ask.Id, reply); }
                }
                game.AdvanceOne(); result = game.Player.Result(result.Correlation.Command)!;
            }
            Require(result.Status == CommandStatus.Completed, "found city through its actual owner command");
            var city = game.Player.OwnCities().Records.Single();
            var presentation = new SinglePlayerDesktopPresentation { Cursor = city.Position };
            using var content = new DesktopClassicGameplayContent(resources);
            using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", presentation);
            DesktopSinglePlayerPersistence.Attach(owner, presentation, content, false, Path.Combine(saves, "city.oc2save"), new ClassicStorage(saves), primary: true);
            var baseline = MapArtSelection.Load();
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false, baselineArt: baseline);
            var map = view.GetLogicalDescendants().OfType<MapControl>().Single(); view.Activate();
            Require(Count(painter, map, new(0xa1, 0x25, 0xd7)) > 1000, "accepted CITIES pixels reach actual city drawing without source files");
            palette[13] = 0x21d759;
            var replacement = new ClassicAssetArchive([new(family, palette)]);
            content.PublishResources(content.Resources.WithGraphics(replacement)); view.Tick(resume: false);
            Require(Count(painter, map, new(0x21, 0xd7, 0x59)) > 1000, "city publication replaces cached foreground art");
            painter.SelectArt(baseline); view.Activate();
            Require(Count(painter, map, new(0x21, 0xd7, 0x59)) > 1000, "canceled candidate restores current city archive");
            Require(owner.Save() == CoreSaveStatus.Success, "city archive owner saves native resources");
            byte[] saved = File.ReadAllBytes(owner.SavePath);
            content.PublishResources(content.Resources.WithGraphics(ClassicAssetArchive.Empty)); view.Tick(resume: false);
            Require(Count(painter, map, new(0x21, 0xd7, 0x59)) == 0, "removing CITIES restores baseline art without stale pixels");
            using var restored = DesktopSinglePlayerPersistence.Load(saved, saves, new(), null, null, CancellationToken.None, null, null)!;
            using var restoredPainter = new MapPainter(atlas, fonts);
            var restoredView = new SinglePlayerView(restored, new(), restoredPainter, false);
            var restoredMap = restoredView.GetLogicalDescendants().OfType<MapControl>().Single(); restoredView.Activate();
            Require(Count(restoredPainter, restoredMap, new(0x21, 0xd7, 0x59)) > 1000, "cold native save restores accepted city pixels without reopening sources");
            Require(restored.Save() == CoreSaveStatus.Success && DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(restored.SavePath)).Resources.Graphics.Identity == replacement.Identity,
                "cold city archive resave retains accepted resources");
            Require(!Directory.Exists(home), "city restoration does not recreate source directories");

            int Count(MapPainter target, MapControl control, SKColor color)
            {
                var scene = control.Scene ?? throw new InvalidOperationException("Missing city map scene");
                var camera = new MapCamera(160 - city.Position.X * 64, 100 - city.Position.Y * 32, 2);
                using var surface = SKSurface.Create(new SKImageInfo(320, 240));
                var draw = target.Draw(surface.Canvas, target.SetScene(scene), camera, 320, 240, 1, null);
                if (draw.Error is not null) { throw new InvalidOperationException(draw.Error); }
                using var image = surface.Snapshot(); using var bitmap = SKBitmap.FromImage(image);
                return bitmap.Pixels.Count(pixel => pixel == color);
            }
        });
        void Require(bool value, string message) { if (!value) { throw new InvalidOperationException(message); } checks.Add(message); }
    }
}
