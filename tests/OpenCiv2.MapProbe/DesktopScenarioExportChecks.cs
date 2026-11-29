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
    private static void ScenarioExport(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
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
                    chooseScenarioPath: () => { ++selected; picker = new(); return picker.Task; },
                    exportScenario: path => { ++writes; return game.ExportScenario(path, new ClassicStorage(output)); })
                { Background = Brushes.White };
                var window = new Window { Width = 1100, Height = 950, Content = view };
                window.Show(); Dispatcher.UIThread.RunJobs();
                var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                editor.Open(presentation.Cursor); ((ComboBox)editor.Controls["scope"]).SelectedIndex = 3;
                var export = (Button)editor.Controls["export-scenario"];
                string path = Path.Combine(Path.GetFullPath(output), $"export-{ordinary}.SCN");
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
                Click(); Finish(path); Require(writes == 1 && File.Exists(path), "actual desktop scenario file written");
                var saved = ClassicFiles.DecodeStoredSave(File.ReadAllBytes(path));
                Require(saved.Events is null && runtime.World.Globals.Status.ScenarioExport, "export omits saved events and retains preparation");
                Require(saved.Scenario == StateConversion.ToStored(runtime.World.Scenario), "export retains edited parameters");
                view.Measure(new(1100, 950)); view.Arrange(new(0, 0, 1100, 950)); Dispatcher.UIThread.RunJobs();
                using (var bitmap = new RenderTargetBitmap(new(1100, 950), new(96, 96)))
                { bitmap.Render(view); bitmap.Save(Path.Combine(output, $"scenario-export-{ordinary}.png"), PngBitmapEncoderOptions.Default); }
                if (recording is not null)
                {
                    for (int failure = 1; failure <= 3; ++failure)
                        Require(game.ExportScenario($"/opaque-export/failure-{failure}.SCN", new ExportProbeStorage(failure)) == CoreSaveStatus.Output, "record export failure");
                    var document = recording.Capture();
                    var destinations = new DesktopReplaySaves(document.Replay.Tape, new ExportProbeStorage(0));
                    byte[] world = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                    File.Delete(path);
                    FoundationSuite.WithReplayedNativeScenario(document, (_, restored) =>
                        Require(world.AsSpan().SequenceEqual(NativeWorldCodec.Encode(restored.World, restored.Process)), "desktop export replay preserves world and failures"), destinations.Next);
                    Require(!File.Exists(path), "replay never recreates the recorded external path");
                }
                // Closing the owner while a picker is pending must not touch its disposed world.
                Click(); owner.Dispose(); picker!.SetResult(path); Dispatcher.UIThread.RunJobs(); Require(writes == 1, "disposed owner never exports");
                window.Close(); checks.Add("scenario-export-" + ordinary);
                void Click() { export.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); }
                void Finish(string? result)
                { picker!.SetResult(result); Dispatcher.UIThread.RunJobs(); Require(view.IsEnabled, "picker completion restores controls"); }
            });
        static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
    private sealed class ExportProbeStorage(int failure) : IFileStorage
    {
        public CoreInput? Read(string path) => throw new InvalidOperationException("No replay filesystem read");
        public bool Remove(string path) => throw new InvalidOperationException("No replay filesystem removal");
        public CoreOutput? Replace(string path) => failure switch
        {
            0 => throw new InvalidOperationException("No ordinary output in this replay"),
            1 => null,
            _ => new Output(failure)
        };
        private sealed class Output(int failure) : CoreOutput
        {
            protected override bool WriteItem(ReadOnlySpan<byte> bytes) => failure != 2;
            protected override bool Finish() => failure != 3;
        }
    }

}
