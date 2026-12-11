using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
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
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopPackageEditorChecks
{
    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output, bool open, bool steps = false)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        output = Path.GetFullPath(output); Directory.CreateDirectory(output);
        int checks = 0;
        void Require(bool value, string text) { ++checks; if (!value) throw new InvalidOperationException(text); }
        string archivePath = Path.Combine(output, "Authored.oc2pack"), sources = Path.Combine(output, "sources");
        if (!open)
        {
            var fixture = FoundationSuite.NativePackageStartup(false).Content;
            Require(fixture.Packs.Count == 1, "authoring fixture has a single explicit source mount");
            Directory.CreateDirectory(sources);
            var pack = fixture.Packs.Single();
            foreach (var file in pack.Files)
            {
                string target = Path.Combine(sources, file.Directory, file.Path);
                Directory.CreateDirectory(Path.GetDirectoryName(target)!); File.WriteAllBytes(target, file.Source.Bytes.ToArray());
            }
            string source = Path.Combine(sources, "content.json");
            var manifest = JsonNode.Parse(pack.Manifest.Bytes.ToArray())!;
            var scriptBytes = Encoding.UTF8.GetBytes(steps ? StepSource : "error('package inspection must never execute this source')");
            Directory.CreateDirectory(Path.Combine(sources, "tasks"));
            File.WriteAllBytes(Path.Combine(sources, "tasks", "main.lua"), scriptBytes);
            var tasks = JsonNode.Parse("""{"format":"openciv2-scenario-scripts/1","tasks":[{"id":"task.authored","api":1,"source":{},"read":["cities","variables"],"operations":["scenario.change-money","scenario.dialog"],"recipients":[4]}]}""")!;
            if (steps) { tasks["tasks"]![0]!["execution"] = "steps"; tasks["tasks"]![0]!["stateVersion"] = 1; }
            tasks["tasks"]![0]!["source"] = Descriptor("tasks/main.lua", scriptBytes);
            byte[] taskBytes = Encoding.UTF8.GetBytes(tasks.ToJsonString());
            File.WriteAllBytes(Path.Combine(sources, "tasks.json"), taskBytes);
            manifest["scenarios"]![0]!["scripts"] = Descriptor("tasks.json", taskBytes);
            var original = manifest.DeepClone(); original["scenarios"]![0]!.AsObject().Remove("scripts");
            string originalText = original.ToJsonString();
            File.WriteAllText(source, originalText);
            var gameplay = JsonNode.Parse(File.ReadAllBytes(Path.Combine(sources, "rules", "gameplay.json")))!;
            var behavior = JsonNode.Parse(File.ReadAllBytes(Path.Combine(sources, "rules", "behaviors.json")))!;
            behavior["requirements"]!["terrain.fortress.technology"] = true;
            byte[] behaviorBytes = Encoding.UTF8.GetBytes(behavior.ToJsonString());
            File.WriteAllBytes(Path.Combine(sources, "rules", "selected-behaviors.json"), behaviorBytes);
            gameplay["behaviors"] = Descriptor("selected-behaviors.json", behaviorBytes);
            byte[] gameplayBytes = Encoding.UTF8.GetBytes(gameplay.ToJsonString());
            File.WriteAllBytes(Path.Combine(sources, "rules", "selected-gameplay.json"), gameplayBytes);
            manifest["gameplay"] = Descriptor("rules/selected-gameplay.json", gameplayBytes);
            var workspace = new DesktopPackageWorkspace();
            var setup = new NewGameView((_, _, _, _) => throw new InvalidOperationException("Editing started a game"),
                (_, _) => throw new InvalidOperationException("Editing installed a game"), packageWorkspace: workspace);
            var window = new Window { Width = 1100, Height = 900, Content = setup }; window.Show(); Dispatcher.UIThread.RunJobs();
            Click(Find(setup, "setup.package-editor"));
            Require(setup.Content is ScenarioPackageEditorView, "actual setup opens the package authoring view");
            setup.StartRequest(new("", 1, false)).GetAwaiter().GetResult();
            Require(setup.Content is ScenarioPackageEditorView, "a stale start request cannot replace the open editor");
            var launched = (ScenarioPackageEditorView)setup.Content!;
            Click((Button)launched.Controls["close"]);
            Require(setup.Content is ScrollViewer, "closing returns to the existing setup without a candidate game");
            Click(Find(setup, "setup.package-editor"));
            var reopenedEditor = (ScenarioPackageEditorView)setup.Content!;
            Click(launched.Controls["close"]);
            Require(ReferenceEquals(setup.Content, reopenedEditor), "a stale close control cannot replace a newer editor");
            Click(reopenedEditor.Controls["close"]);
            var view = new ScenarioPackageEditorView(workspace, () => { }, () => Task.FromResult<string?>(archivePath));
            window.Content = view;
            ((TextBox)view.Controls["path"]).Text = source; Click((Button)view.Controls["read"]);
            Until(() => ((Button)view.Controls["read"]).IsEnabled);
            Require(((TextBox)view.Controls["manifest"]).Text == originalText, "editor reads the explicit manifest: " + ((TextBlock)view.Controls["status"]).Text);
            Validate(view);
            Require(view.Candidate!.Pack.Scenarios.Single().Scripts.Count == 0, "unselected adjacent Lua is not discovered");
            string priorBehavior = view.Candidate.Pack.Gameplay.Bundle.BehaviorSha256;
            manifest["revision"] = 91;
            ((TextBox)view.Controls["manifest"]).Text = manifest.ToJsonString();
            Validate(view);
            Require(view.Candidate is not null, "edited manifest validates its selected custom behavior and declared task");
            var good = view.Candidate!;
            Require(good.Pack.Gameplay.Bundle.BehaviorSha256 != priorBehavior
                && good.Pack.Gameplay.Bundle.BehaviorSha256 == RuleBehaviorContent.Fingerprint(behaviorBytes)
                && good.Pack.Scenarios.Single().Scripts.Single().File.Receipt.Sha256 == ContentIdentity.Sha256(scriptBytes),
                "candidate retains the custom behavior fingerprint and exact script source hash");
            Require(((TextBlock)view.Controls["summary"]).Text!.Contains("scenario.change-money", StringComparison.Ordinal),
                "editor displays the requested script operations for review");
            Click(view.Controls["format"]);
            Require(view.Candidate is null && ((TextBox)view.Controls["manifest"]).Text!.Contains('\n'),
                "explicit formatting improves the draft display and invalidates its captured identity");
            Validate(view);
            Require(view.Candidate is not null, "formatted manifest remains a valid package draft");
            File.WriteAllText(Path.Combine(sources, "rules", "selected-behaviors.json"), "{}"); Validate(view);
            Require(view.Candidate is null, "changed selected behavior rejects validation");
            File.WriteAllBytes(Path.Combine(sources, "rules", "selected-behaviors.json"), behaviorBytes);
            File.WriteAllText(Path.Combine(sources, "tasks", "main.lua"), "changed source");
            Validate(view);
            Require(view.Candidate is null && !view.Controls["export"].IsEnabled
                && ((TextBlock)view.Controls["status"]).Text!.Contains("hash", StringComparison.OrdinalIgnoreCase),
                "changed script rejects without silently accepting a new hash or exporting stale validation");
            File.Delete(Path.Combine(sources, "tasks", "main.lua")); Validate(view);
            Require(view.Candidate is null, "missing required script rejects the draft");
            File.WriteAllBytes(Path.Combine(sources, "tasks", "main.lua"), scriptBytes); Validate(view);
            Require(view.Candidate is not null, "repaired draft can be validated explicitly");
            ((TextBox)view.Controls["manifest"]).Text = "{}"; Validate(view);
            Require(view.Candidate is null && !view.Controls["export"].IsEnabled, "invalid edited manifest disables export");
            ((TextBox)view.Controls["manifest"]).Text = manifest.ToJsonString(); Click(view.Controls["format"]); Validate(view);
            Require(view.Candidate is not null, "valid draft is restored without installing a game");
            var captured = view.Candidate!;
            File.WriteAllText(Path.Combine(sources, "tasks", "main.lua"), "late source change");
            Click((Button)view.Controls["export"]); Click((Button)view.Controls["export"]);
            Until(() => view.Controls["export"].IsEnabled && File.Exists(archivePath));
            var decoded = DesktopPackageWorkspace.ReadArchive(archivePath);
            Require(ContentArchiveCodec.Encode(captured.Content).SequenceEqual(ContentArchiveCodec.Encode(decoded)),
                "actual Export writes the captured validated inputs, independent of later source edits");
            Require(decoded.Load().Manifests[^1].Pack.Revision == "91", "manifest edits survive exact archive encoding");
            File.WriteAllText(Path.Combine(output, "expected.json"), JsonSerializer.Serialize(new
            { behavior = captured.Pack.Gameplay.Bundle.BehaviorSha256, script = ContentIdentity.Sha256(scriptBytes), scenario = captured.Pack.Scenarios.Single().Id }));
            view.Measure(new(1100, 900)); view.Arrange(new(0, 0, 1100, 900)); view.UpdateLayout();
            using (var image = new RenderTargetBitmap(new(1100, 900), new(96, 96)))
            { image.Render(view); image.Save(Path.Combine(output, "package-editor.png"), PngBitmapEncoderOptions.Default); }
            ((ScrollViewer)view.Content!).Offset = new(0, ((ScrollViewer)view.Content).Extent.Height); view.UpdateLayout();
            using (var image = new RenderTargetBitmap(new(1100, 900), new(96, 96)))
            { image.Render(view); image.Save(Path.Combine(output, "package-editor-validation.png"), PngBitmapEncoderOptions.Default); }
            // Cancel during an outstanding validation and deliver a result anyway.
            var delayed = new DelayedWorkspace(captured);
            var stale = new ScenarioPackageEditorView(delayed, () => { }); window.Content = stale;
            ((TextBox)stale.Controls["path"]).Text = source; ((TextBox)stale.Controls["manifest"]).Text = manifest.ToJsonString();
            Click((Button)stale.Controls["validate"]);
            ((TextBox)stale.Controls["manifest"]).Text = "{}";
            delayed.Complete(); Until(() => stale.Controls["validate"].IsEnabled);
            Require(stale.Candidate is null && !stale.Controls["export"].IsEnabled, "late validation cannot replace a newer draft");
            stale.Clear(); Require(stale.Candidate is null && ((TextBox)stale.Controls["manifest"]).Text == "", "closing discards manifest and candidate");
            window.Close(); setup.Close();
            string blocked = Path.Combine(output, "blocked.oc2pack"); Directory.CreateDirectory(blocked);
            bool failed = false;
            try { workspace.ExportAsync(captured, blocked, CancellationToken.None).GetAwaiter().GetResult(); }
            catch (IOException) { failed = true; }
            Require(failed && Directory.Exists(blocked) && !Directory.EnumerateFiles(output, "blocked.oc2pack.*.tmp").Any(),
                "failed publication retains destination and removes staging");
            CheckWorkspace(workspace, sources, output, original, archivePath, Require);
            Directory.Delete(sources, true);
            using var expectation = JsonDocument.Parse(File.ReadAllText(Path.Combine(output, "expected.json")));
            bool asked = false;
            var approved = DesktopNativeScenario.Select(archivePath, prompt =>
            {
                if (prompt.Id == "native-scripts") { asked = true; return Task.FromResult(new SetupReply(0, [], [])); }
                return Task.FromResult(new SetupReply(prompt.Options[0].Id, [], []));
            }, CancellationToken.None, scriptsAvailable: true);
            Require(asked && approved?.EnableScripts == true, "exported sources still require explicit fresh script enabling");
            Require(approved!.Pack.Scenarios.Single().Scripts.Single().Read != 0, "declared read scope survives the authoring round trip");
        }
        else
        {
            Require(!Directory.Exists(sources), "fresh process has no source package directory");
            using var expected = JsonDocument.Parse(File.ReadAllText(Path.Combine(output, "expected.json")));
            IDesktopGame? installed = null; SinglePlayerDesktopPresentation? display = null; bool consent = false;
            var setup = new NewGameView((request, presentation, ask, cancel) => Task.Run<IDesktopGame?>(() =>
            {
                var native = DesktopNativeScenario.Select(request.NativeScenarioPath!, prompt =>
                { if (prompt.Id == "native-scripts") consent = true; return ask(prompt); }, cancel, scriptsAvailable: false)!;
                Require(!native.EnableScripts, "recovery selection does not grant archived script authority");
                Require(native.Pack.Gameplay.Bundle.BehaviorSha256 == expected.RootElement.GetProperty("behavior").GetString()
                    && native.Pack.Scenarios.Single().Scripts.Single().File.Receipt.Sha256 == expected.RootElement.GetProperty("script").GetString(),
                    "fresh desktop selection uses the edited package's captured behavior and script identities");
                return LoadedGame.StartNativeScenario("", Path.Combine(output, "game"), request.Seed, presentation, ask, cancel, native);
            }), (game, presentation) => { installed = game; display = presentation; });
            var window = new Window { Width = 1100, Height = 900, Content = setup }; window.Show(); Dispatcher.UIThread.RunJobs();
            ((TextBox)Find(setup, "setup.load-path")).Text = archivePath;
            ((TextBox)Find(setup, "setup.seed")).Text = "123";
            Click(Find(setup, "setup.native-scenario"));
            var deadline = DateTime.UtcNow.AddSeconds(50);
            while (installed is null && DateTime.UtcNow < deadline)
            {
                Dispatcher.UIThread.RunJobs(); if (installed is not null) break;
                using var snapshot = JsonDocument.Parse(setup.Snapshot());
                var state = snapshot.RootElement;
                if (!state.GetProperty("busy").GetBoolean()) throw new InvalidOperationException(setup.Snapshot());
                if (state.GetProperty("prompt").ValueKind == JsonValueKind.Object)
                {
                    var prompt = state.GetProperty("prompt").Deserialize<SetupPrompt>()!;
                    if (prompt.Options.Length != 0)
                    {
                        int selected = prompt.Id == "scenario-civilization" ? Array.FindIndex(prompt.Options, o => o.Id == 4) : 0;
                        ((ComboBox)Find(setup, "setup.options")).SelectedIndex = Math.Max(selected, 0);
                    }
                    Click(Find(setup, "setup.accept"));
                }
                Thread.Sleep(5);
            }
            Require(installed is not null && consent, "actual desktop starts the exported scenario after explicit recovery choice");
            using var owner = installed!; setup.Close();
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, display!, painter, false); window.Content = view; view.Activate();
            bool attached = false;
            Until(() =>
            {
                view.Tick();
                if (owner.Ready && !attached) { view.AttachAutomation(null); owner.MarkInstalled(); attached = true; }
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                if (dialog.IsVisible) Click(dialog.Choices[dialog.Model!.Spec.DefaultChoice ?? dialog.Model.Spec.Choices[0]]);
                return owner.Player?.ObserveSinglePlayer()?.CanAct == true && owner.CanSave;
            });
            Require(((SinglePlayerDesktopGame)owner).Game.RuleIdentity.BehaviorSha256 == expected.RootElement.GetProperty("behavior").GetString(),
                "fresh owner installs the selected behavior identity in its actual game rules");
            Require(owner.Player?.ObserveSinglePlayer()?.CanAct == true && owner.CanSave && owner.Player.OwnUnits().Records.Count != 0,
                "fresh exported-package game reaches a real player input and save boundary");
            view.Measure(new(1100, 900)); view.Arrange(new(0, 0, 1100, 900)); view.UpdateLayout();
            using (var image = new RenderTargetBitmap(new(1100, 900), new(96, 96)))
            { image.Render(view); image.Save(Path.Combine(output, "package-open.png"), PngBitmapEncoderOptions.Default); }
            window.Close();
        }
        File.WriteAllText(Path.Combine(output, open ? "open.json" : "editor.json"), JsonSerializer.Serialize(new { passed = true, checks }));
        File.WriteAllText(Path.Combine(output, open ? "open.identity.json" : "editor.identity.json"), ApplicationIdentity.Read(typeof(DesktopPackageEditorChecks).Assembly, typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly));
        Console.WriteLine($"Desktop package {(open ? "open" : "editor")} checks passed: {checks}");
    }
    private static JsonObject Descriptor(string path, byte[] bytes) => new() { ["path"] = path, ["sha256"] = ContentIdentity.Sha256(bytes) };
    private static Control Find(Control root, string id) => root.GetLogicalDescendants().OfType<Control>().Single(c => AutomationProperties.GetAutomationId(c) == id);
    private static void Click(Control control) { Dispatcher.UIThread.RunJobs(); ((Button)control).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); }
    private static void Until(Func<bool> ready)
    {
        var end = DateTime.UtcNow.AddSeconds(40);
        do { Dispatcher.UIThread.RunJobs(); if (ready()) return; Thread.Sleep(5); } while (DateTime.UtcNow < end);
        throw new TimeoutException("Package editor did not complete its operation");
    }
    private static void Validate(ScenarioPackageEditorView view)
    { Click((Button)view.Controls["validate"]); Until(() => view.Controls["validate"].IsEnabled); }
    private sealed class DelayedWorkspace(ScenarioPackageCandidate candidate) : IScenarioPackageWorkspace
    {
        private readonly TaskCompletionSource<ScenarioPackageCandidate> ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public void Complete() => ready.SetResult(candidate);
        public Task<string> ReadManifestAsync(string path, CancellationToken cancellation) => Task.FromResult("");
        public Task<ScenarioPackageCandidate> ValidateAsync(ScenarioPackageDraft draft, CancellationToken cancellation) => ready.Task;
        public Task ExportAsync(ScenarioPackageCandidate value, string path, CancellationToken cancellation) => throw new InvalidOperationException("Stale candidate exported");
    }
}
