using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO;
using OpenCiv2.IO.Native;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    private static void MapExport(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        foreach (bool ordinary in new[] { false, true })
            FoundationSuite.WithGovernmentOwner(ordinary, false, (game, runtime, _) =>
            {
                Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "enable editor");
                var presentation = new SinglePlayerDesktopPresentation();
                using var painter = new MapPainter(atlas, fonts);
                using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No ordinary save"), "", presentation);
                using var recording = ordinary ? null : game.BeginNativeReplayRecording(new string('a', 64), new string('b', 64), new string('b', 64), compactAdvances: true);
                TaskCompletionSource<string?>? picker = null; int selected = 0, writes = 0;
                var view = new SinglePlayerView(owner, presentation, painter, false,
                    chooseMapPath: () => { ++selected; picker = new(); return picker.Task; },
                    exportMap: path => { ++writes; return game.ExportMap(path, new ClassicStorage(output)); })
                { Background = Brushes.White };
                var window = new Window { Width = 1100, Height = 950, Content = view };
                window.Show(); Dispatcher.UIThread.RunJobs();
                var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                editor.Open(presentation.Cursor); ((ComboBox)editor.Controls["scope"]).SelectedIndex = 3;
                var export = (Button)editor.Controls["export-map"];
                string path = Path.Combine(Path.GetFullPath(output), $"map-export-{ordinary}.MP");
                byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                Click(); Require(!view.IsEnabled, "picker blocks game controls");
                Click(); Require(selected == 1, "duplicate export does not open another picker");
                for (int i = 0; i < 3; ++i) view.Tick();
                Require(before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)), "picker suspends owner pumping");
                Finish(null); Require(writes == 0 && before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)), "cancel has no world/file effect");
                Click(); picker!.SetCanceled(); Dispatcher.UIThread.RunJobs();
                Require(view.IsEnabled && writes == 0 && before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)), "provider cancellation restores controls without effects");
                Click();
                var draft = game.Editor.InspectCivilizations()!;
                Require(game.Editor.ApplyCivilization(new(CivilizationWorldEditKind.Treasury, draft.Revision, game.Player.Identity.Observer, 123)).Accepted, "intervening publication");
                Finish(path); Require(writes == 0, "changed world rejects selected export");
                var exportBefore = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
                Click(); Finish(path); Require(writes == 1 && File.Exists(path), "actual desktop map file written");
                var saved = ClassicFiles.DecodeRawMap(File.ReadAllBytes(path));
                Require(saved.Tiles.Count == runtime.World.Map.Geometry.Area && saved.Header.Seed == runtime.World.Map.PatternSeed, "export retains complete map and pattern seed");
                Require(exportBefore.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                    && random == runtime.GameplayRandom.Capture() && cosmetic == runtime.PresentationRandom.Capture(), "map export leaves world and both RNG streams unchanged");
                view.Measure(new(1100, 950)); view.Arrange(new(0, 0, 1100, 950)); Dispatcher.UIThread.RunJobs();
                using (var bitmap = new RenderTargetBitmap(new(1100, 950), new(96, 96)))
                { bitmap.Render(view); bitmap.Save(Path.Combine(output, $"map-export-{ordinary}.png"), PngBitmapEncoderOptions.Default); }
                if (recording is not null)
                {
                    for (int failure = 1; failure <= 3; ++failure)
                        Require(game.ExportMap($"/opaque-export/failure-{failure}.MP", new ExportProbeStorage(failure)) == CoreSaveStatus.Output, "record export failure");
                    var document = recording.Capture();
                    var destinations = new DesktopReplaySaves(document.Replay.Tape, new ExportProbeStorage(0));
                    byte[] world = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                    File.Delete(path);
                    FoundationSuite.WithReplayedNativeScenario(document, (_, restored) =>
                        Require(world.AsSpan().SequenceEqual(NativeWorldCodec.Encode(restored.World, restored.Process)), "desktop map export replay preserves world and failures"), destinations.Next);
                    Require(!File.Exists(path), "replay never recreates the recorded external path");
                }
                // Closing the owner while a picker is pending must not touch its disposed world.
                Click(); owner.Dispose(); picker!.SetResult(path); Dispatcher.UIThread.RunJobs(); Require(writes == 1, "disposed owner never exports");
                window.Close(); checks.Add("map-export-" + ordinary);
                void Click() { export.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); }
                void Finish(string? result)
                { picker!.SetResult(result); Dispatcher.UIThread.RunJobs(); Require(view.IsEnabled, "picker completion restores controls"); }
            });
        static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }

}
