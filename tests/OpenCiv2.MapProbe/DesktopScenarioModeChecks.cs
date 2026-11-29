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
using OpenCiv2.IO.Native;
using OpenCiv2.MapRendering;

internal static partial class DesktopEditorChecks
{
    private static void ScenarioMode(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        foreach (bool parentExists in new[] { false, true })
        {
            string home = Path.GetFullPath(Path.Combine(output, "mode-home-" + parentExists));
            if (Directory.Exists(home)) Directory.Delete(home, true);
            Directory.CreateDirectory(home);
            string parent = Path.Combine(home, "scenario");
            if (parentExists)
            {
                Directory.CreateDirectory(parent);
                File.WriteAllText(Path.Combine(parent, "taken"), "preserve");
                var storage = new ClassicStorage(home);
                Require(storage.EntryExists("SCENARIO") && storage.EntryExists("SCENARIO/TAKEN"), "file and directory aliases count as existing entries");
                Require(!storage.CreateDirectory("missing/child") && !Directory.Exists(Path.Combine(home, "missing")), "single-directory creation does not create its parent");
                Require(storage.CreateNew("SCENARIO/TAKEN") is null && File.ReadAllText(Path.Combine(parent, "taken")) == "preserve", "initial scenario output never replaces existing files");
            }
            FoundationSuite.WithScenarioModeOwner(home, (game, runtime) =>
            {
                var presentation = new SinglePlayerDesktopPresentation();
                using var painter = new MapPainter(atlas, fonts);
                using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No ordinary save"), "", presentation);
                var mode = DesktopScenarioFolders.Bind(game);
                var view = new SinglePlayerView(owner, presentation, painter, false, scenarioMode: mode) { Background = Brushes.White };
                var window = new Window { Width = 1100, Height = 950, Content = view };
                window.Show(); Dispatcher.UIThread.RunJobs();
                var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single(); editor.Open(presentation.Cursor);
                var name = (TextBox)editor.Controls["scenario-mode.name"];
                byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                Click("toggle"); Click("decline");
                Require(before.AsSpan().SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)), "declining first-time preparation leaves world unchanged");
                Click("toggle"); Click("confirm");
                Require(runtime.World.Globals.Status.Cheated && runtime.World.Globals.GameOptions.CheatMode && !runtime.World.Globals.Status.Scenario, "confirmation commits cheat prefix before folder choice");
                Click("cancel"); Require(runtime.World.Globals.GameOptions.CheatMode, "folder cancellation retains accepted editing mode");
                // The already-cheated path leaves editing off until the folder writer finishes.
                ((Button)editor.Controls["mode"]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
                Require(!runtime.World.Globals.GameOptions.CheatMode, "disable editing after retained prefix");
                Click("toggle"); name.Text = "."; Click("create");
                Require(!runtime.World.Globals.Status.Scenario, "invalid folder keeps scenario mode off");
                if (parentExists)
                {
                    name.Text = "TAKEN"; Click("create");
                    Require(File.ReadAllText(Path.Combine(parent, "taken")) == "preserve", "existing file blocks folder creation");
                }
                name.Text = "alpha";
                game.Editor.Apply(new(WorldEditKind.ToggleMode)); game.Editor.Apply(new(WorldEditKind.ToggleMode));
                Click("create"); Require(!runtime.World.Globals.Status.Scenario && !Directory.Exists(Path.Combine(parent, "ALPHA")), "stale folder draft cannot write");
                Click("cancel"); Click("toggle"); name.Text = "alpha"; Click("create");
                Require(runtime.World.Globals.Status.Scenario && runtime.World.Globals.GameOptions.CheatMode, "scenario mode activates even when native output fails");
                Require(mode.Inspect()!.Directory == home + "\\SCENARIO\\ALPHA", "published scenario directory retained");
                if (parentExists)
                {
                    string path = Path.Combine(parent, "ALPHA", "ALPHA.SCN");
                    Require(File.Exists(path) && Directory.Exists(Path.Combine(parent, "ALPHA", "SOUND")), "native folder, sound subdirectory and initial scenario created");
                    var stored = ClassicFiles.DecodeStoredSave(File.ReadAllBytes(path)); var globals = StateConversion.ToLive(stored.Globals);
                    Require(globals.Status.ScenarioExport && !globals.Status.Scenario && !globals.GameOptions.CheatMode && stored.Events is null,
                        "initial SCN is written before final scenario/editing publication");
                }
                else Require(!Directory.Exists(parent), "missing SCENARIO parent remains absent");
                var accepted = mode.Inspect()!;
                Click("toggle"); Require(!runtime.World.Globals.Status.Scenario && runtime.World.Globals.GameOptions.CheatMode && mode.Inspect()!.Directory == accepted.Directory, "disable mode retains editing and directory");
                Click("toggle"); Require(runtime.World.Globals.Status.Scenario, "reenable outside home without another folder");
                ((Button)editor.Controls["mode"]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
                Require(!runtime.World.Globals.GameOptions.CheatMode && runtime.World.Globals.Status.Scenario
                    && (string)((Button)editor.Controls["scenario-mode.toggle"]).Content! == "Enable scenario mode…", "mode action describes reactivation when editing was disabled");
                Click("toggle"); Require(runtime.World.Globals.GameOptions.CheatMode && runtime.World.Globals.Status.Scenario, "reactivation retains scenario status");
                view.Measure(new(1100, 950)); view.Arrange(new(0, 0, 1100, 950)); Dispatcher.UIThread.RunJobs();
                using (var bitmap = new RenderTargetBitmap(new(1100, 950), new(96, 96)))
                { bitmap.Render(view); bitmap.Save(Path.Combine(output, $"scenario-mode-{parentExists}.png"), PngBitmapEncoderOptions.Default); }
                window.Close(); checks.Add("scenario-mode-" + parentExists);
                void Click(string id)
                {
                    var button = (Button)editor.Controls["scenario-mode." + id]; Require(button.IsEffectivelyEnabled, "mode control enabled: " + id);
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
                }
            });
        }
        static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
