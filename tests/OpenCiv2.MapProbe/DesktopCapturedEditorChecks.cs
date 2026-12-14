using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.Platform.Native;

internal static partial class DesktopEditorChecks
{
    // Run each phase in a new process. The scenario art root, installation,
    // gameplay files and write destination deliberately differ.
    internal static void CapturedEditor(string root, string phase)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        string home = Path.Combine(root, "game"), saves = Path.Combine(root, "saves");
        string scenario = Path.Combine(root, "scenario"), installation = Path.Combine(root, "installation");
        string before = Path.Combine(root, "before.oc2save"), after = Path.Combine(root, "after.oc2save");
        static void Require(bool ok, string message)
        {
            if (!ok) { throw new InvalidOperationException(message); }
            Console.WriteLine(message);
        }
        var persistence = new EventMediaScenarioPersistence();
        if (phase == "prepare")
        {
            foreach (string path in new[] { home, saves, scenario, installation }) { Directory.CreateDirectory(path); }
            byte[] gif = FoundationSuite.AssetInputGif();
            foreach (string name in new[] { "UNITS", "ICONS", "EDITORPT" })
            { File.WriteAllBytes(Path.Combine(installation, name + ".GIF"), gif); }
            WriteIllustrations(installation);
            byte[] keyed = [.. gif[..19], 0x21, 0xf9, 4, 1, 0, 0, 1, 0, .. gif[19..]];
            Require(ClassicAssetSheet.FromArtwork(keyed).Extract(ClassicAssetKind.Unit, 0).Pixel(1, 1) == 7,
                "GIF transparency becomes the editable key");
            var units = DistinctAssetSheet(13);
            units.PaintUnitMarker(1, 31, 9);
            units.Paint(ClassicAssetKind.Unit, 1, new(64, 48, 7, Enumerable.Repeat((byte)65, 64 * 48).ToArray()));
            string file = Path.Combine(scenario, "units.BMP");
            File.WriteAllBytes(file, units.EncodeBmp());
            var art = ClassicArtwork.Capture(scenario, installation);
            File.WriteAllBytes(file, DistinctAssetSheet(42).EncodeBmp());
            File.WriteAllBytes(Path.Combine(home, "UNITS.BMP"), DistinctAssetSheet(101).EncodeBmp());
            Require(art.EditorSheet("UNITS").Pixel(1, 1) == 13, "modified source cannot change captured pixels");
            FoundationSuite.WithScenarioCreationOwner((game, _, _) =>
            {
                Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "editing enabled");
                var resources = ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", new(), home, home).WithArtwork(art);
                File.WriteAllBytes(before, DesktopScenarioResourcesCodec.Encode(
                    EventMediaScenarioPersistence.Encode(game.CaptureNativeScenarioOwner()), resources, persistence.MaximumBytes));
            }, home: home);
            Directory.Move(scenario, scenario + "-offline");
            Directory.Move(installation, installation + "-offline");
            return;
        }
        Require(!Directory.Exists(scenario) && !Directory.Exists(installation), "original art roots unavailable");
        using var recording = phase == "edit" ? new DesktopNativeReplay(new string('a', 64), new string('b', 64)) : null;
        using var owner = DesktopScenarioResources.Load(File.ReadAllBytes(phase == "edit" ? before : after),
            saves, new(), null, null, CancellationToken.None, persistence, _ => throw new InvalidOperationException(), recording)!;
        owner.NotifyExecutionBoundary();
        var baseline = ((IDesktopGame)owner).BaselineArt!;
        CheckIllustrations(baseline, Path.Combine(root, phase + "-subjects.png"));
        var panel = new UnitRuleEditorPanel(owner.UnitRuleEditor!, () => { }, assetPort: owner.UnitAssetImporter, assetPicker: new AssetPicker());
        var window = new Window { Width = 720, Height = 700, Content = new ScrollViewer { Content = panel } };
        window.Show();
        panel.Load(); panel.Refresh(true);
        void Click(string id)
        {
            Dispatcher.UIThread.RunJobs();
            var button = (Button)panel.Controls[id];
            Require(button.IsEffectivelyEnabled, "enabled " + id);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
        }
        Click("begin"); Click("images"); Click("images.pixel.open");
        var preview = ((IPixelAssetPreviewSource)owner.UnitAssetImporter!).OpenPixels(owner.UnitAssetImporter!.Inspect(0)!);
        Require(preview.Receipt.Accepted && preview.Palette![13] == 0x226699 && preview.Draft!.Snapshot().Pixel(5, 6) ==
            (phase == "edit" ? 13 : 19), "owner palette and current pixels opened");
        preview.Draft!.Cancel();
        if (phase == "edit")
        {
            void Paint()
            {
                ((NumericUpDown)panel.Controls["images.pixel.color"]).Value = 19;
                Click("images.pixel.left-color");
                ((NumericUpDown)panel.Controls["images.pixel.x"]).Value = 5;
                ((NumericUpDown)panel.Controls["images.pixel.y"]).Value = 6;
                Click("images.pixel.paint");
            }
            Paint(); Click("images.pixel.cancel");
            Require(owner.Graphics!.Families.Count == 0, "cancel left first-read families unpublished");
            Click("images.pixel.open"); Paint(); Click("images.pixel.apply");
            var output = ClassicAssetSheet.Decode(File.ReadAllBytes(Path.Combine(home, "UNITS.BMP")), DistinctAssetPalette());
            Require(output.Pixel(6, 7) == 19 && output.UnitMarker(1) == new ArtPoint(31, 9), "original destination and markers retained");
        }
        else { Click("images.pixel.cancel"); }
        Click("images.close"); Click("cancel");
        window.Close();
        var snapshot = owner.Graphics!.Family("UNITS")!;
        Require(snapshot.UnitBackdrop!.Pixel(0, 0) == 11, "installation editor backdrop retained");
        var artAfter = MapArtSelection.ApplyAccepted(baseline, owner.Graphics)!;
        foreach (var unit in MapArtCatalog.Stock.Units.Skip(1))
        {
            var original = baseline.Image(unit.Body)!;
            var edited = artAfter.Image(unit.Body)!;
            if (original.Marker != edited.Marker || !original.Pixels.Pixels.SequenceEqual(edited.Pixels.Pixels))
            { throw new InvalidOperationException("Unrelated unit changed " + unit.Body); }
        }
        Require(snapshot.OpenFamily().Sprite(ClassicAssetKind.Unit, 0).Pixel(5, 6) == 19, "edited pixel persists, other units identical");
        var (request, cancel) = OpenAssetRules(owner, RuleAssetParent.Advance);
        var port = (IPixelAssetEditor)owner.RuleAssetImporter!;
        var icon = ((IPixelAssetPreviewSource)port).OpenPixels(port.Inspect(request())!);
        Require(icon.Receipt.Accepted && icon.Draft!.Snapshot().Pixel(1, 1) == 11 && icon.Palette![11] == 0x28323c,
            "first ICONS read uses separate installation");
        icon.Draft!.Cancel(); cancel();
        File.WriteAllBytes(phase == "edit" ? after : Path.Combine(root, "resaved.oc2save"), persistence.Save());
        if (recording is not null)
        {
            string identity = owner.Graphics.Identity;
            owner.Dispose();
            string? replayed = null;
            DesktopNativeReplay.Replay(recording.Capture(), new string('a', 64), null, a => replayed = a.Identity);
            Require(replayed == identity, "captured first edit replays offline");
        }
    }
}
