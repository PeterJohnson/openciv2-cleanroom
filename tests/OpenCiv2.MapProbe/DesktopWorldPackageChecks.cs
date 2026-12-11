using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.MapRendering;

/// <summary>Two desktop processes: author an actual bundled world, then start its exported
/// package with no original content directory. This exercises startup, not exact continuation.</summary>
internal static class DesktopWorldPackageChecks
{
    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output, bool open)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        Directory.CreateDirectory(output);
        List<string> checks = [];
        void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks.Add(message); }
        string path = Path.GetFullPath(Path.Combine(output, "CurrentWorld.oc2pack"));
        string storage = Path.GetFullPath(Path.Combine(output, open ? "reader" : "author"));
        Directory.CreateDirectory(storage);
        File.WriteAllText(Path.Combine(storage, "RULES.TXT"), "Unselected invalid original-format rules");
        IDesktopGame? installed = null;
        SinglePlayerDesktopPresentation? display = null;
        List<string> prompts = [];
        var workspace = new DesktopPackageWorkspace();
        var setup = new NewGameView((request, presentation, ask, cancel) => Task.Run<IDesktopGame?>(() =>
        {
            Require(request.Directory.Length == 0, "no original content directory selected");
            var native = request.NativeScenarioPath is { } selected
                ? DesktopNativeScenario.Select(selected, ask, cancel) : DesktopNativeScenario.Bundled();
            return native is null ? null : LoadedGame.StartNativeScenario("", storage, request.Seed, presentation, ask, cancel, native);
        }), (owner, presentation) => { installed = owner; display = presentation; }, packageWorkspace: workspace);
        var window = new Window { Width = 1100, Height = 1000, Content = setup }; window.Show();
        ((TextBox)Find(setup, "setup.directory")).Text = "";
        ((TextBox)Find(setup, "setup.seed")).Text = "123";
        if (open) ((TextBox)Find(setup, "setup.load-path")).Text = path;
        Click(Find(setup, open ? "setup.native-scenario" : "setup.start"));
        Until(() => installed is not null, () =>
        {
            using var snapshot = JsonDocument.Parse(setup.Snapshot()); var state = snapshot.RootElement;
            if (!state.GetProperty("busy").GetBoolean()) throw new InvalidOperationException(setup.Snapshot());
            if (state.GetProperty("prompt").ValueKind != JsonValueKind.Object) return;
            var prompt = state.GetProperty("prompt").Deserialize<SetupPrompt>()!; prompts.Add(prompt.Id);
            if (prompt.Options.Length > 0) ((ComboBox)Find(setup, "setup.options")).SelectedIndex = 0;
            Click(Find(setup, "setup.accept"));
        });
        using var game = (SinglePlayerDesktopGame)installed!; setup.Close();
        using var painter = new MapPainter(atlas, fonts);
        TaskCompletionSource<string?>? choosing = null;
        int chooserCalls = 0;
        var view = new SinglePlayerView(game, display!, painter, false,
            choosePackagePath: () => { ++chooserCalls; return choosing?.Task ?? Task.FromResult<string?>(path); }, packageWorkspace: workspace);
        window.Content = view; view.Activate();
        var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
        Until(() => game.Ready && game.Player?.ObserveSinglePlayer()?.CanAct == true && game.CanSave, () =>
        {
            view.Tick();
            if (dialog.IsVisible) Click(dialog.Choices[dialog.Model!.Spec.DefaultChoice ?? dialog.Model.Spec.Choices[0]]);
        });
        game.MarkInstalled();
        var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
        editor.Open(display!.Cursor);
        if (!game.Editor.Status.Enabled) { Click(editor.Controls["mode"]); Click(editor.Controls["confirm"]); }
        Require(game.Editor.Status.Enabled && game.Editor.Status.Available, "actual desktop editor is enabled at playable input");
        if (!open)
        {
            editor.Open(display.Cursor, action: DesktopWorldEditorAction.Money);
            ((TextBox)editor.Controls["civilization.value"]).Text = "777";
            Click(editor.Controls["civilization.apply"]);
            Require(game.Editor.InspectCivilizations()!.Civilizations.Single(c => c.Slot == game.Player!.Identity.Observer).Treasury == 777,
                "actual civilization editor changes the current human treasury");
            editor.Open(display.Cursor);
            ((ComboBox)editor.Controls["scope"]).SelectedIndex = 3;
            ((TextBox)editor.Controls["scenario.value"]).Text = "Native Workshop";
            Click(editor.Controls["scenario.apply"]);
            Require(game.Editor.InspectScenario()!.Name == "Native Workshop", "actual scenario editor names the authored world");
            // A cancelled chooser must not perform F06 scenario preparation or write a file.
            choosing = new();
            var before = game.Game.CaptureNativeScenarioOwner();
            string audit = OpenCiv2.FoundationCases.FoundationSuite.BundledOwnerAudit(before);
            Click(editor.Controls["export-package"]);
            Require(!view.IsEnabled && chooserCalls == 1, "export waits for file selection with game controls disabled");
            choosing.SetResult(null); Until(() => view.IsEnabled);
            Require(!File.Exists(path) && audit == OpenCiv2.FoundationCases.FoundationSuite.BundledOwnerAudit(game.Game.CaptureNativeScenarioOwner()),
                "cancelled file selection preserves world and both random streams");
            choosing = new();
            Click(editor.Controls["export-package"]);
            ((Button)editor.Controls["export-package"]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Require(chooserCalls == 2, "duplicate export invocation does not open a second chooser");
            var edit = new CivilizationWorldEdit(CivilizationWorldEditKind.Treasury,
                game.Editor.InspectCivilizations()!.Revision, game.Player!.Identity.Observer, 778);
            Require(game.Editor.ApplyCivilization(edit).Accepted, "trusted intervening edit changes the pending export revision");
            string changed = OpenCiv2.FoundationCases.FoundationSuite.BundledOwnerAudit(game.Game.CaptureNativeScenarioOwner());
            choosing.SetResult(path); Until(() => view.IsEnabled);
            Require(!File.Exists(path) && changed == OpenCiv2.FoundationCases.FoundationSuite.BundledOwnerAudit(game.Game.CaptureNativeScenarioOwner()),
                "stale chooser completion rejects before scenario preparation and preserves the intervening edit");
            editor.Open(display.Cursor, action: DesktopWorldEditorAction.Money);
            ((TextBox)editor.Controls["civilization.value"]).Text = "777"; Click(editor.Controls["civilization.apply"]);
            editor.Open(display.Cursor); ((ComboBox)editor.Controls["scope"]).SelectedIndex = 3;
            choosing = null;
            Click(editor.Controls["export-package"]); Until(() => view.IsEnabled);
            if (!File.Exists(path)) throw new InvalidOperationException("Package export: " + string.Join(" / ", editor.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text)));
            Require(File.Exists(path), "actual current-world package control publishes the archive");
            var archive = DesktopPackageWorkspace.ReadArchive(path);
            Require(archive.Packs.Count == 2 && archive.Load().Scenarios.Single().World is not null,
                "published package captures the original sources and new starting world");
            File.WriteAllText(Path.Combine(output, "expected.json"), JsonSerializer.Serialize(new
            {
                treasury = 777,
                units = game.Player!.OwnUnits().Records.Count,
                scenario = archive.Load().Scenarios.Single().Id,
                sha256 = ContentIdentity.Sha256(File.ReadAllBytes(path))
            }));
        }
        else
        {
            using var expected = JsonDocument.Parse(File.ReadAllText(Path.Combine(output, "expected.json")));
            Require(prompts.Contains("native-scenario") && !prompts.Contains("size"), "fresh process selects the stored scenario instead of generating a replacement world");
            Require(game.Editor.InspectScenario()!.Name == "Native Workshop", "fresh scenario preserves its authored name");
            Require(game.Game.NativeScenarioId == expected.RootElement.GetProperty("scenario").GetString(), "fresh process admits the exported scenario identity");
            Require(game.Editor.InspectCivilizations()!.Civilizations.Single(c => c.Slot == game.Player!.Identity.Observer).Treasury == 777,
                "fresh scenario startup preserves the authored treasury");
            Require(game.Player!.OwnUnits().Records.Count == expected.RootElement.GetProperty("units").GetInt32(), "fresh scenario retains the current-world player units");
            Require(ContentIdentity.Sha256(File.ReadAllBytes(path)) == expected.RootElement.GetProperty("sha256").GetString(), "starting the package leaves archive bytes unchanged");
            editor.Open(display.Cursor, action: DesktopWorldEditorAction.Money);
        }
        view.Measure(new(1100, 1000)); view.Arrange(new(0, 0, 1100, 1000)); view.UpdateLayout();
        using (var image = new RenderTargetBitmap(new(1100, 1000), new(96, 96)))
        { image.Render(view); image.Save(Path.Combine(output, open ? "started-world.png" : "exported-world.png"), PngBitmapEncoderOptions.Default); }
        File.WriteAllText(Path.Combine(output, open ? "open.json" : "export.json"), JsonSerializer.Serialize(new { passed = true, checks, prompts }));
        File.WriteAllText(Path.Combine(output, open ? "open.identity.json" : "export.identity.json"), ApplicationIdentity.Read(typeof(DesktopWorldPackageChecks).Assembly, typeof(OpenCiv2.FoundationCases.FoundationSuite).Assembly, typeof(DesktopHost).Assembly));
        window.Close(); Console.WriteLine($"Current-world package {(open ? "startup" : "export")}: {checks.Count} checks passed.");
    }
    private static Control Find(Control root, string id) => root.GetLogicalDescendants().OfType<Control>()
        .First(c => AutomationProperties.GetAutomationId(c) == id);
    private static void Click(Control control)
    {
        if (!control.IsEffectivelyVisible || !control.IsEffectivelyEnabled) throw new InvalidOperationException("Unavailable control " + AutomationProperties.GetAutomationId(control));
        control.BringIntoView(); Dispatcher.UIThread.RunJobs();
        ((Button)control).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
    }
    private static void Until(Func<bool> done, Action? advance = null)
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (!done() && DateTime.UtcNow < deadline) { Dispatcher.UIThread.RunJobs(); if (done()) break; advance?.Invoke(); Thread.Sleep(5); }
        if (!done()) throw new TimeoutException("Desktop package operation did not settle");
    }
}
