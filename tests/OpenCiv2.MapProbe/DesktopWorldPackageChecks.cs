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

/// <summary>Separate desktop processes author, start, restore and revise a
/// standalone package. Only the restore path should retain event consumption.</summary>
internal static class DesktopWorldPackageChecks
{
    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output, bool open, bool restore, bool revision, bool autosave)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        Directory.CreateDirectory(output);
        List<string> checks = [];
        void Require(bool value, string message) { if (!value) throw new InvalidOperationException(message); checks.Add(message); }
        string path = Path.GetFullPath(Path.Combine(output, "CurrentWorld.oc2pack"));
        string result = revision ? "revised" : restore ? "restore" : open ? "open" : "export";
        if (autosave) result = "autosave-" + result;
        string saved = Path.GetFullPath(Path.Combine(output, "reader", autosave ? "Single-Ca_Auto.oc2save" : "Single-Scenario.oc2save"));
        if (restore && autosave)
            Require(DesktopRuleSelection.IsScenarioContinuation(File.ReadAllBytes(saved)), "load the actual F04 scenario autosave");
        string revised = Path.GetFullPath(Path.Combine(output, autosave ? "AutosaveRevised.oc2pack" : "Revised.oc2pack"));
        if (revision) path = revised;
        string storage = Path.GetFullPath(Path.Combine(output, revision || restore ? result : open ? "reader" : "author"));
        Directory.CreateDirectory(storage);
        string? priorHash = open && !restore ? ContentIdentity.Sha256(File.ReadAllBytes(path)) : null;
        File.WriteAllText(Path.Combine(storage, "RULES.TXT"), "Unselected invalid original-format rules");
        IDesktopGame? installed = null;
        SinglePlayerDesktopPresentation? display = null;
        List<string> prompts = [];
        var workspace = new DesktopPackageWorkspace();
        var setup = new NewGameView((request, presentation, ask, cancel) => Task.Run<IDesktopGame?>(() =>
        {
            Require(request.Directory.Length == 0, "no original content directory selected");
            if (restore)
            { return LoadedGame.StartSelected("", request.LoadPath!, storage, request.Seed, presentation, ask, cancel, null, null, null); }
            var native = request.NativeScenarioPath is { } selected
                ? DesktopNativeScenario.Select(selected, ask, cancel) : DesktopNativeScenario.Bundled();
            return native is null ? null : LoadedGame.StartNativeScenario("", storage, request.Seed, presentation, ask, cancel, native);
        }), (owner, presentation) => { installed = owner; display = presentation; }, packageWorkspace: workspace);
        var window = new Window { Width = 1100, Height = 1000, Content = setup }; window.Show();
        Click(Find(setup, "setup.tools")); Click(Find(setup, "setup.advanced"));
        ((TextBox)Find(setup, "setup.directory")).Text = "";
        ((TextBox)Find(setup, "setup.seed")).Text = "123";
        if (open) ((TextBox)Find(setup, "setup.load-path")).Text = restore ? saved : path;
        Click(Find(setup, restore ? "setup.load" : open ? "setup.native-scenario" : "setup.start"));
        Until(() => installed is not null, () =>
        {
            using var snapshot = JsonDocument.Parse(setup.Snapshot()); var state = snapshot.RootElement;
            if (!state.GetProperty("busy").GetBoolean()) throw new InvalidOperationException(setup.Snapshot());
            if (state.GetProperty("prompt").ValueKind != JsonValueKind.Object) return;
            var prompt = state.GetProperty("prompt").Deserialize<SetupPrompt>()!; prompts.Add(prompt.Id);
            if (prompt.Options.Length > 0) ((ListBox)Find(setup, "setup.options")).SelectedIndex = 0;
            Click(Find(setup, "setup.accept"));
        });
        using var game = (SinglePlayerDesktopGame)installed!; setup.Close();
        using var painter = new MapPainter(atlas, fonts);
        TaskCompletionSource<string?>? choosing = null;
        int chooserCalls = 0;
        var view = new SinglePlayerView(game, display!, painter, false,
            eventEditor: game.EventEditor, ruleEditor: game.RuleEditor, choosePackagePath: () => { ++chooserCalls; return choosing?.Task ?? Task.FromResult<string?>(restore ? revised : path); }, packageWorkspace: workspace);
        window.Content = view; view.Activate();
        var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
        string[] expectedOrder = ["Workshop opens", "Workshop interval", "Workshop drawing", "Workshop radio"];
        var messages = new List<string>();
        void Answer()
        {
            if (!dialog.IsVisible) return;
            foreach (string notice in expectedOrder)
                if (dialog.Prompt.Contains(notice, StringComparison.Ordinal)) messages.Add(notice);
            var spec = dialog.Model!.Spec;
            int choice = spec.Options?.FirstOrDefault(o => o.Label == "Close council")?.Value ?? spec.DefaultChoice ?? spec.Choices[0];
            Click(dialog.Choices[choice]);
        }
        Until(() => game.Ready && game.Player?.ObserveSinglePlayer()?.CanAct == true && game.CanSave, () =>
        {
            view.Tick();
            Answer();
        });
        game.MarkInstalled();
        var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
        editor.Open(display!.Cursor);
        if (!game.Editor.Status.Enabled)
        {
            Click(editor.Controls["mode"]);
            if (!game.Editor.Status.Enabled) Click(editor.Controls["confirm"]);
        }
        Require(game.Editor.Status.Enabled && game.Editor.Status.Available, "actual desktop editor is enabled at playable input");
        const int radio = OpenCiv2.Core.Rules.AdvanceIds.Radio;
        bool HasRadio() => game.Editor.InspectTechnologies(game.Player!.Identity.Observer)!.Advances.Single(a => a.Advance == radio).Known;
        Require(HasRadio() == open, "Radio is granted by the opening Turn event, notices: " + string.Join(", ", messages));
        DesktopEditorChecks.PackageMedia(game, storage, open, Require);
        editor.Open(display.Cursor);
        Require(game.CanExportScenarioPackage && editor.Controls.ContainsKey("export-package"), "standalone owner exposes package export");
        var scope = (ComboBox)editor.Controls["scope"];
        scope.SelectedIndex = scope.Items.Cast<string>().ToList().IndexOf("Technology rules");
        Dispatcher.UIThread.RunJobs();
        var technology = view.GetLogicalDescendants().OfType<AdvanceRuleEditorPanel>().Single();
        Click(technology.Controls["begin"]);
        if (open)
        {
            Require(((TextBox)technology.Controls["name"]).Text == "Workshop tech"
                && ((TextBox)technology.Controls["ai"]).Text == "19", "fresh desktop uses both accepted technology edits");
            Click(technology.Controls["cancel"]);
        }
        else
        {
            ((TextBox)technology.Controls["name"]).Text = "Workshop tech";
            Dispatcher.UIThread.RunJobs();
            Click(technology.Controls["rename"]);
            ((TextBox)technology.Controls["ai"]).Text = "19";
            Dispatcher.UIThread.RunJobs();
            Click(technology.Controls["stage"]);
            Click(technology.Controls["finish"]);
            Require(game.Editor.Status.Available, "accepted technology edits release the editor");
            scope.SelectedIndex = 8;
            Dispatcher.UIThread.RunJobs();
            var events = view.GetLogicalDescendants().OfType<EventEditorPanel>().Single();
            void Press(string control) => Click(events.Controls[control]);
            void Select(string control, int index)
            {
                ((ComboBox)events.Controls[control]).SelectedIndex = index;
                Dispatcher.UIThread.RunJobs();
            }
            Press("begin");
            int receiver = game.Player!.Identity.Observer.Value;
            Select("trigger-kind", 8); Press("add-trigger");
            Select("receiver", receiver); Select("technology", radio); Press("apply");
            Select("action-kind", 0); Press("add-action");
            ((TextBox)events.Controls["text"]).Text = expectedOrder[3]; Press("apply");
            Select("action-kind", 6); Press("add-action"); Press("apply");
            // Reverse declaration order so that the observed sequence distinguishes F04
            // trigger stages from a flat traversal of the exported event list.
            foreach (var (kind, field, value, notice) in new[]
            {
                (6, "denominator", "1", expectedOrder[2]),
                (3, "interval", "1", expectedOrder[1]),
                (2, "turn", "-1", expectedOrder[0])
            })
            {
                Select("trigger-kind", kind); Press("add-trigger");
                ((TextBox)events.Controls[field]).Text = value; Press("apply");
                if (kind == 2)
                {
                    Select("action-kind", 11); Press("add-action");
                    // The action offers trigger attacker and defender before the seven slots.
                    Select("receiver", receiver + 1); Select("technology", radio); Press("apply");
                }
                Select("action-kind", 0); Press("add-action");
                ((TextBox)events.Controls["text"]).Text = notice; Press("apply");
                Select("action-kind", 6); Press("add-action"); Press("apply");
            }
            Press("finish");
            Require(game.Editor.Status.Available, "accepted event edits release the editor");
        }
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
            string invalid = Path.Combine(storage, "RULES.TXT");
            choosing = new();
            Click(editor.Controls["export-package"]); choosing.SetResult(invalid); Until(() => view.IsEnabled);
            Require(File.ReadAllText(invalid) == "Unselected invalid original-format rules"
                && editor.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains(".oc2pack", StringComparison.Ordinal) == true),
                "invalid world destination reports required extension and preserves the existing file");
            choosing = new();
            Click(editor.Controls["export-package"]);
            choosing.SetException(new InvalidDataException("Invalid package destination"));
            Until(() => view.IsEnabled);
            Require(editor.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains("Invalid package destination", StringComparison.Ordinal) == true),
                "world export recovers from invalid package data");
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
            Require((restore || prompts.Contains("native-scenario")) && !prompts.Contains("size"), "fresh process selects the stored scenario instead of generating a replacement world");
            Require(game.Editor.InspectScenario()!.Name == "Native Workshop", "fresh scenario preserves its authored name");
            Require(game.Game.NativeScenarioId == expected.RootElement.GetProperty("scenario").GetString(), "fresh process admits the exported scenario identity");
            if (!restore) Require(game.Editor.InspectCivilizations()!.Civilizations.Single(c => c.Slot == game.Player!.Identity.Observer).Treasury == (revision ? 888 : 777),
                "fresh scenario startup preserves the authored treasury");
            Require(game.Player!.OwnUnits().Records.Count == expected.RootElement.GetProperty("units").GetInt32(), "fresh scenario retains the current-world player units");
            if (!restore) Require(ContentIdentity.Sha256(File.ReadAllBytes(path)) == priorHash && (revision || priorHash == expected.RootElement.GetProperty("sha256").GetString()), "starting the package leaves archive bytes unchanged");
            Click(editor.Controls["close"]);
            int turn = game.Player!.ObserveSinglePlayer()!.Turn;
            Click(Find(view, "single-player.end"));
            Until(() => game.Player?.ObserveSinglePlayer() is { CanAct: true } status && status.Turn > turn && !dialog.IsVisible && game.CanSave,
                () => { view.Tick(); Answer(); });
            editor.Open(display.Cursor);
            Require(HasRadio(), "the Turn action grants Radio before technology polling");
            Click(editor.Controls["close"]);
            Require(messages.SequenceEqual(restore ? [] : expectedOrder), "edited once-only notices through End turn: " + string.Join(", ", messages));
            if (restore)
            {
                editor.Open(display.Cursor, action: DesktopWorldEditorAction.Money);
                ((TextBox)editor.Controls["civilization.value"]).Text = "888";
                Click(editor.Controls["civilization.apply"]);
                editor.Open(display.Cursor); scope.SelectedIndex = 3;
                Click(editor.Controls["export-package"]); Until(() => view.IsEnabled);
                Require(DesktopPackageWorkspace.ReadArchive(revised).Load().Scenarios.Single().World is not null,
                    "restored game accepts edits and publishes a second package");
            }
            else
            {
                if (!revision)
                    Require(DesktopRuleSelection.IsScenarioContinuation(File.ReadAllBytes(Path.Combine(storage, "Single-Ca_Auto.oc2save"))),
                        "End turn published a standalone scenario autosave before manual Save");
                Click(Find(view, "single-player.save"));
                Require(File.Exists(game.SavePath), "freshly started package saves for further authoring");
            }
        }
        view.Measure(new(1100, 1000)); view.Arrange(new(0, 0, 1100, 1000)); view.UpdateLayout();
        using (var image = new RenderTargetBitmap(new(1100, 1000), new(96, 96)))
        { image.Render(view); image.Save(Path.Combine(output, autosave ? result + "-world.png" : revision ? "revised-world.png" : restore ? "restored-world.png" : open ? "started-world.png" : "exported-world.png"), PngBitmapEncoderOptions.Default); }
        File.WriteAllText(Path.Combine(output, result + ".json"), JsonSerializer.Serialize(new { passed = true, checks, prompts }));
        File.WriteAllText(Path.Combine(output, result + ".identity.json"), ApplicationIdentity.Read(typeof(DesktopWorldPackageChecks).Assembly, typeof(OpenCiv2.FoundationCases.FoundationSuite).Assembly, typeof(DesktopHost).Assembly));
        window.Close(); Console.WriteLine($"Current-world package {result}: {checks.Count} checks passed.");
    }
    private static Control Find(Control root, string id) => DesktopMenuInput.Find(root, id) ?? root.GetLogicalDescendants().OfType<Control>()
        .First(c => AutomationProperties.GetAutomationId(c) == id);
    private static void Click(Control control)
    {
        if (control is MenuItem item && item.IsEnabled) { DesktopMenuInput.Invoke(item); return; }
        if (!control.IsEffectivelyVisible || !control.IsEffectivelyEnabled) throw new InvalidOperationException("Unavailable control " + AutomationProperties.GetAutomationId(control));
        control.BringIntoView(); Dispatcher.UIThread.RunJobs();
        DesktopMenuInput.Invoke(control);
    }
    private static void Until(Func<bool> done, Action? advance = null)
    {
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (!done() && DateTime.UtcNow < deadline) { Dispatcher.UIThread.RunJobs(); if (done()) break; advance?.Invoke(); Thread.Sleep(5); }
        if (!done()) throw new TimeoutException("Desktop package operation did not settle");
    }
}
