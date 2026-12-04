using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO.Native;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    private static void NativeScenarioModePersistence(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        string root = Path.GetFullPath(Path.Combine(output, "scenario-mode-native"));
        string home = Path.Combine(root, "home"), saves = Path.Combine(root, "saves");
        if (Directory.Exists(home)) Directory.Delete(home, true);
        Directory.CreateDirectory(Path.Combine(home, "SCENARIO")); Directory.CreateDirectory(saves);
        FoundationSuite.WithScenarioCreationOwner((game, _, _) =>
        {
            Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "enable native fixture editing");
            var files = game.EventEditor(new(_ => true, new EventUiStorage())).Inspect()!.Files!;
            var resources = ClassicGameplayResources.Capture(new(home), new(files.Working, files.Search, files.Home, files.Language), "GAME", new(), files.Directory, files.Home);
            var provider = new EventMediaScenarioPersistence();
            byte[] initial = DesktopScenarioResourcesCodec.Encode(EventMediaScenarioPersistence.Encode(game.CaptureNativeScenarioOwner()), resources, provider.MaximumBytes);
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = DesktopScenarioResources.Load(initial, saves, presentation, null, null, CancellationToken.None, provider,
                _ => throw new InvalidOperationException("No scripts in this test"), null)!;
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false, scenarioMode: owner.ScenarioModeEditor);
            var window = new Window { Width = 1100, Height = 950, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
            var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single(); editor.Open(presentation.Cursor);
            Click("toggle"); ((TextBox)editor.Controls["scenario-mode.name"]).Text = "OFF"; Click("create");
            Require(owner.ScenarioModeEditor!.Inspect()!.Scenario, "native folder entry enables scenario mode");
            Click("toggle"); Require(!owner.ScenarioModeEditor.Inspect()!.Scenario, "desktop control disables scenario mode");
            Require(owner.Game.SaveContinuation("off.oc2save", new ClassicStorage(saves)) == CoreSaveStatus.Success,
                "native capsule saving succeeds after disabling scenario mode");
            var capsule = File.ReadAllBytes(Path.Combine(saves, "off.oc2save"));
            Require(capsule.AsSpan().StartsWith("OC2SCN05"u8), "disabled-mode capsule uses its distinct version");
            Require(!StateConversion.ToLive(ClassicFiles.DecodeStoredSave(ScenarioContinuationCodec.Decode(capsule).ClassicWorld.ToArray()).Globals).Status.HasScenario,
                "F06 clears export status without re-enabling scenario mode");
            Require(owner.Game.CanCaptureNativeScenarioOwner, "exact owner capture remains available after F06 flag clearing");
            string checkpoint = Path.Combine(saves, "disabled.oc2save"); File.WriteAllBytes(checkpoint, provider.Save());
            string directory = owner.ScenarioModeEditor.Inspect()!.Directory;
            window.Close(); owner.Dispose(); Directory.Delete(home, true);
            var resumedProvider = new EventMediaScenarioPersistence();
            using var restored = DesktopScenarioResources.Load(File.ReadAllBytes(checkpoint), saves, new(), null, null, CancellationToken.None,
                resumedProvider, _ => throw new InvalidOperationException("No scripts in this test"), null)!;
            Require(!restored.ScenarioModeEditor!.Inspect()!.Scenario && restored.ScenarioModeEditor.Inspect()!.Directory == directory,
                "source-free desktop restore preserves disabled mode and retained directory");
            Require(restored.Game.NativeScenarioId == game.NativeScenarioId && restored.Game.CanCaptureNativeScenarioOwner,
                "restored owner keeps package identity and remains saveable");
            File.WriteAllBytes(checkpoint, resumedProvider.Save());
            Require(File.ReadAllBytes(checkpoint).Length > 0, "disabled-mode restored owner resaves through the resource wrapper");
            void Click(string id)
            {
                var button = (Button)editor.Controls["scenario-mode." + id]; Require(button.IsEffectivelyEnabled, "enabled mode control: " + id);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
            }
        }, home: home);
        checks.Add("scenario-mode-native-save-source-free-restore");
        static void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); }
    }
}
