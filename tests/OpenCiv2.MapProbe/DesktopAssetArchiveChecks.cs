using Avalonia.LogicalTree;
using OpenCiv2.App;
using OpenCiv2.App.Map;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using SkiaSharp;

internal static partial class DesktopEditorChecks
{
    private static void AssetArchivePersistence(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        string root = Path.GetFullPath(Path.Combine(output, "asset-archives"));
        string home = Path.Combine(root, "home"), saves = Path.Combine(root, "saves");
        Directory.CreateDirectory(home); Directory.CreateDirectory(saves);
        var sheet = new ClassicAssetSheet(Enumerable.Repeat((byte)13, 640 * 480).ToArray(), new uint[256]);
        var family = ClassicAssetFamily.Load(ClassicAssetKind.Unit, sheet);
        family.Replace(ClassicAssetKind.Unit, 62, new(100, 70, 9, Enumerable.Repeat((byte)254, 7000).ToArray()));
        family.ReplaceUnitMarker(63, new(47, 14));
        uint[] palette = new uint[256]; palette[13] = 0xa125d7;
        var archive = new ClassicAssetArchive([new(family, palette, new(1, 1, 7, [9]))]);
        Directory.CreateDirectory(Path.Combine(home, "VIDEO")); File.WriteAllBytes(Path.Combine(home, "VIDEO", "COUNCIL0.AVI"), [1, 2, 3]);
        File.WriteAllBytes(Path.Combine(home, "VIDEO", "WONDER00.AVI"), [7, 8, 9]);
        Directory.CreateDirectory(Path.Combine(home, "KINGS")); File.WriteAllBytes(Path.Combine(home, "KINGS", "HRLDRUS.AVI"), [7, 7, 7]);
        File.WriteAllBytes(Path.Combine(home, "LOSER.AVI"), [5, 5, 5]);
        File.WriteAllBytes(Path.Combine(home, "VIDEO", "LAUNCH.AVI"), [7, 7, 7]);
        var resources = ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", new(), home, home).WithGraphics(archive);
        Directory.Delete(home, true);
        var media = DesktopOrdinaryMediaCodec.Decode(DesktopOrdinaryMediaCodec.Encode(new(resources, [])));
        Require(media.Resources.CouncilVideos.Read(OpenCiv2.Core.CouncilEra.Early)!.File.Bytes.SequenceEqual(new byte[] { 1, 2, 3 }), "ordinary replay media retains exact captured council videos");
        Require(media.Resources.WonderVideos.Read(0)!.Bytes!.SequenceEqual(new byte[] { 7, 8, 9 }), "ordinary replay retains captured wonder bytes without source paths");
        Require(media.Resources.HeraldVideos.Read(7)!.Bytes!.SequenceEqual(new byte[] { 7, 7, 7 }), "ordinary replay retains captured herald bytes");
        Require(media.Resources.EndingVideos.Read(EndingKind.Defeat)!.Bytes!.SequenceEqual(new byte[] { 5, 5, 5 }), "ordinary replay retains captured ending bytes");
        Require(media.Resources.LaunchVideos.Movie!.Bytes!.SequenceEqual(new byte[] { 7, 7, 7 }), "ordinary replay retains captured launch bytes");
        Require(media.Resources.Graphics.Identity == archive.Identity, "ordinary replay media retains exact initial graphics without source paths");

        FoundationSuite.WithOrdinaryOwner((game, _) =>
        {
            var presentation = new SinglePlayerDesktopPresentation();
            var saved = new DesktopSinglePlayerSave(game.CaptureNativeOwner(), presentation.Capture(), resources, false, OwnedList<byte>.Empty);
            byte[] image = DesktopSinglePlayerSaveCodec.Encode(saved);
            using var owner = DesktopSinglePlayerPersistence.Load(image, saves, presentation, null, null, CancellationToken.None, null, null)!;
            Require(owner.Graphics?.Identity == archive.Identity, "ordinary desktop restore exposes captured graphics to presentation");
            Require(owner.Ready && owner.Save() == OpenCiv2.Session.CoreSaveStatus.Success, "ordinary desktop owner cold-loads and resaves archived graphics");
            var again = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(owner.SavePath));
            Require(again.Resources.Graphics.Identity == archive.Identity, "ordinary desktop resave preserves live dimensions, keys and marker63");
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false);
            var map = view.GetLogicalDescendants().OfType<MapControl>().Single();
            Require(CountColor(painter, map, new(0xa1, 0x25, 0xd7)) > 100,
                "restored archived unit pixels reach the actual playable map after source deletion");
        });

        FoundationSuite.WithOrdinaryOwner((game, _) =>
        {
            using var content = new DesktopClassicGameplayContent(resources);
            using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), "", new());
            owner.ConfigureGraphics(() => content.Resources.Graphics);
            var baseline = MapArtSelection.Load();
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, new(), painter, false, baselineArt: baseline);
            var map = view.GetLogicalDescendants().OfType<MapControl>().Single();
            int refreshes = 0; map.MapResourcesChanged += (_, _) => refreshes++;
            view.Activate(); view.Activate();
            Require(refreshes == 0, "unchanged immutable graphics reuse their renderer selection");
            palette[13] = 0x21d759;
            var replacement = new ClassicAssetArchive([new(family, palette)]);
            content.PublishResources(content.Resources.WithGraphics(replacement));
            view.Tick(resume: false);
            Require(refreshes == 1 && CountColor(painter, map, new(0x21, 0xd7, 0x59)) > 100,
                "accepted resource publication replaces cached unit pixels on the next desktop tick");
            // Model a pending candidate using the shared renderer, then cancel back to this view.
            painter.SelectArt(baseline);
            view.Activate();
            Require(CountColor(painter, map, new(0x21, 0xd7, 0x59)) > 100,
                "returning from a canceled candidate restores the previous owner's unit art");
            content.PublishResources(content.Resources.WithGraphics(ClassicAssetArchive.Empty));
            view.Tick(resume: false);
            Require(CountColor(painter, map, new(0x21, 0xd7, 0x59)) == 0,
                "removing accepted unit art restores the baseline without stale cached pixels");
        });

        Directory.CreateDirectory(home);
        Directory.CreateDirectory(Path.Combine(home, "VIDEO")); File.WriteAllBytes(Path.Combine(home, "VIDEO", "COUNCIL0.AVI"), [4, 5, 6]);
        File.WriteAllBytes(Path.Combine(home, "VIDEO", "WONDER00.AVI"), [9, 8, 7]);
        Directory.CreateDirectory(Path.Combine(home, "KINGS")); File.WriteAllBytes(Path.Combine(home, "KINGS", "HRLDRUS.AVI"), [8, 8, 8]);
        File.WriteAllBytes(Path.Combine(home, "VIDEO", "WINWIN.AVI"), [6, 6, 6]);
        File.WriteAllBytes(Path.Combine(home, "VIDEO", "LAUNCH.AVI"), [7, 7, 7]);
        FoundationSuite.WithScenarioCreationOwner((game, _, _) =>
        {
            Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "native graphics fixture exposes its file context");
            var files = game.EventEditor(new(_ => true, new EventUiStorage())).Inspect()!.Files!;
            var nativeResources = ClassicGameplayResources.Capture(new(home),
                new(files.Working, files.Search, files.Home, files.Language), "GAME", new(), files.Directory, files.Home).WithGraphics(archive);
            Directory.Delete(home, true);
            var persistence = new EventMediaScenarioPersistence();
            byte[] image = DesktopScenarioResourcesCodec.Encode(EventMediaScenarioPersistence.Encode(game.CaptureNativeScenarioOwner()), nativeResources, persistence.MaximumBytes);
            using var recording = new DesktopNativeReplay(new string('a', 64), new string('b', 64));
            var owner = DesktopScenarioResources.Load(image, saves, new(), null, null, CancellationToken.None, persistence,
                _ => throw new InvalidOperationException("No script approval in this fixture"), recording)!;
            owner.NotifyExecutionBoundary();
            Require(owner.Graphics?.Identity == archive.Identity, "native scenario restore exposes captured graphics to presentation");
            var again = DesktopScenarioResourcesCodec.Decode(persistence.Save(), persistence.MaximumBytes);
            Require(again.Resources.Graphics.Identity == archive.Identity, "native scenario/task wrapper resaves accepted graphics after source removal");
            owner.Dispose();
            byte[] tape = recording.Capture();
            var decoded = DesktopNativeReplayCodec.Decode(tape);
            Require(decoded.Environment.AsSpan().StartsWith("OC2ENV08"u8), "native replay retains captured council inputs alongside graphics");
            var environment = DesktopNativeReplayCodec.DecodeEnvironment(decoded.Environment);
            Require(environment.CouncilVideos.Read(OpenCiv2.Core.CouncilEra.Early)!.File.Bytes.SequenceEqual(new byte[] { 4, 5, 6 }), "native replay retains exact captured classic video bytes");
            Require(environment.WonderVideos.Read(0)!.Bytes!.SequenceEqual(new byte[] { 9, 8, 7 }), "native replay retains exact wonder bytes after source deletion");
            Require(environment.HeraldVideos.Read(7)!.Bytes!.SequenceEqual(new byte[] { 8, 8, 8 })
                && environment.HeraldVideos.Read(7)!.Segments[1] == new VideoFrameRange(30, 59), "native replay retains exact herald bytes and frame ranges");
            Require(environment.EndingVideos.Read(EndingKind.Arrival)!.Bytes!.SequenceEqual(new byte[] { 6, 6, 6 }), "native replay retains captured ending bytes");
            Require(environment.LaunchVideos.Movie!.Bytes!.SequenceEqual(new byte[] { 7, 7, 7 }), "native replay retains captured launch bytes");
            Require(environment.Graphics.Identity == archive.Identity, "native replay environment freezes initial graphics exactly");
            _ = DesktopNativeReplay.Replay(tape, new string('a', 64), null);
            Require(true, "native replay with captured initial graphics completes without the source directory");
            var legacy = environment with { Graphics = ClassicAssetArchive.Empty, CouncilVideos = ClassicCouncilVideos.Empty, WonderVideos = ClassicWonderVideos.Empty, HeraldVideos = ClassicHeraldVideos.Empty, EndingVideos = ClassicEndingVideos.Empty, LaunchVideos = ClassicLaunchVideos.Empty };
            Require(DesktopNativeReplayCodec.EncodeEnvironment(legacy).AsSpan().StartsWith("OC2ENV01"u8), "empty graphics preserve the original native replay environment format");
            byte[] corrupt = decoded.Environment.ToArray(); corrupt[^1] ^= 1;
            try { _ = DesktopNativeReplayCodec.DecodeEnvironment(corrupt); throw new InvalidOperationException("Corrupt graphics accepted"); }
            catch (InvalidDataException) { checks.Add("native replay environment rejects corrupt graphics components"); }
        }, home: home);
        Require(!Directory.Exists(home), "graphics continuation and replay never recreate or reopen source resources");

        void Require(bool value, string message)
        { if (!value) { throw new InvalidOperationException(message); } checks.Add(message); }

        static int CountColor(MapPainter painter, MapControl map, SKColor color)
        {
            var scene = map.Scene ?? throw new InvalidOperationException("Missing playable map");
            var unit = scene.Map.Units[0];
            var camera = new MapCamera(160 - unit.Position.X * 64, 120 - unit.Position.Y * 32, 2);
            using var surface = SKSurface.Create(new SKImageInfo(320, 240));
            var draw = painter.Draw(surface.Canvas, painter.SetScene(scene), camera, 320, 240, 1, null);
            if (draw.Error is not null) { throw new InvalidOperationException(draw.Error); }
            using var image = surface.Snapshot();
            using var bitmap = SKBitmap.FromImage(image);
            return bitmap.Pixels.Count(pixel => pixel == color);
        }
    }
}
