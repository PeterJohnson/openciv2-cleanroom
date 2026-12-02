using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.Platform.Native;

internal static partial class DesktopEditorChecks
{
    private static void AssetArchivePersistence(string output, List<string> checks)
    {
        string root = Path.GetFullPath(Path.Combine(output, "asset-archives"));
        string home = Path.Combine(root, "home"), saves = Path.Combine(root, "saves");
        Directory.CreateDirectory(home); Directory.CreateDirectory(saves);
        var sheet = new ClassicAssetSheet(Enumerable.Repeat((byte)13, 640 * 480).ToArray(), new uint[256]);
        var family = ClassicAssetFamily.Load(ClassicAssetKind.Unit, sheet);
        family.Replace(ClassicAssetKind.Unit, 62, new(100, 70, 9, Enumerable.Repeat((byte)254, 7000).ToArray()));
        family.ReplaceUnitMarker(63, new(47, 14));
        var archive = new ClassicAssetArchive([new(family, new uint[256], new(1, 1, 7, [9]))]);
        var resources = ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", new(), home, home).WithGraphics(archive);
        Directory.Delete(home, true);
        var media = DesktopOrdinaryMediaCodec.Decode(DesktopOrdinaryMediaCodec.Encode(new(resources, [])));
        Require(media.Resources.Graphics.Identity == archive.Identity, "ordinary replay media retains exact initial graphics without source paths");

        FoundationSuite.WithOrdinaryOwner((game, _) =>
        {
            var presentation = new SinglePlayerDesktopPresentation();
            var saved = new DesktopSinglePlayerSave(game.CaptureNativeOwner(), presentation.Capture(), resources, false, OwnedList<byte>.Empty);
            byte[] image = DesktopSinglePlayerSaveCodec.Encode(saved);
            using var owner = DesktopSinglePlayerPersistence.Load(image, saves, presentation, null, null, CancellationToken.None, null, null)!;
            Require(owner.Ready && owner.Save() == OpenCiv2.Session.CoreSaveStatus.Success, "ordinary desktop owner cold-loads and resaves archived graphics");
            var again = DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(owner.SavePath));
            Require(again.Resources.Graphics.Identity == archive.Identity, "ordinary desktop resave preserves live dimensions, keys and marker63");
        });

        Directory.CreateDirectory(home);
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
            var again = DesktopScenarioResourcesCodec.Decode(persistence.Save(), persistence.MaximumBytes);
            Require(again.Resources.Graphics.Identity == archive.Identity, "native scenario/task wrapper resaves accepted graphics after source removal");
            owner.Dispose();
            byte[] tape = recording.Capture();
            var decoded = DesktopNativeReplayCodec.Decode(tape);
            Require(decoded.Environment.AsSpan().StartsWith("OC2ENV03"u8), "native replay chooses graphics-aware environment only when needed");
            var environment = DesktopNativeReplayCodec.DecodeEnvironment(decoded.Environment);
            Require(environment.Graphics.Identity == archive.Identity, "native replay environment freezes initial graphics exactly");
            _ = DesktopNativeReplay.Replay(tape, new string('a', 64), null);
            Require(true, "native replay with captured initial graphics completes without the source directory");
            var legacy = environment with { Graphics = ClassicAssetArchive.Empty };
            Require(DesktopNativeReplayCodec.EncodeEnvironment(legacy).AsSpan().StartsWith("OC2ENV01"u8), "empty graphics preserve the original native replay environment format");
            byte[] corrupt = decoded.Environment.ToArray(); corrupt[^1] ^= 1;
            try { _ = DesktopNativeReplayCodec.DecodeEnvironment(corrupt); throw new InvalidOperationException("Corrupt graphics accepted"); }
            catch (InvalidDataException) { checks.Add("native replay environment rejects corrupt graphics components"); }
        }, home: home);
        Require(!Directory.Exists(home), "graphics continuation and replay never recreate or reopen source resources");

        void Require(bool value, string message)
        { if (!value) { throw new InvalidOperationException(message); } checks.Add(message); }
    }
}
