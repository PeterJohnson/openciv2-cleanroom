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
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopPackageEditorChecks
{
    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output, bool open, bool steps = false, bool hotseat = false, bool live = false)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        output = Path.GetFullPath(output); Directory.CreateDirectory(output);
        if (hotseat) { output = Path.Combine(output, "hotseat"); Directory.CreateDirectory(output); }
        int checks = 0;
        void Require(bool value, string text) { ++checks; if (!value) throw new InvalidOperationException(text); }
        string archivePath = Path.Combine(output, "Authored.oc2pack"), sources = Path.Combine(output, "sources");
        string livePath = Path.Combine(output, "Live.oc2pack");
        if (live) archivePath = livePath;
        if (!open)
        {
            var fixture = FoundationSuite.NativePackageStartup(hotseat).Content;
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
            if (!steps)
            {
                var textPath = Path.Combine(sources, "text.en.json");
                var text = JsonNode.Parse(File.ReadAllBytes(textPath))!;
                text["helpTopics"] = JsonNode.Parse("""
                    [{"id":"help.rules.range","subject":{"globalRule":"paradropRange"},"parameters":{},"body":[{"text":"Workshop drop limit"}]}]
                    """);
                var bytes = Encoding.UTF8.GetBytes(text.ToJsonString());
                File.WriteAllBytes(textPath, bytes);
                manifest["files"]!["text"]!["en"] = Descriptor("text.en.json", bytes);
            }
            var scriptBytes = Encoding.UTF8.GetBytes(steps ? StepSource : "error('package inspection must never execute this source')");
            Directory.CreateDirectory(Path.Combine(sources, "tasks"));
            File.WriteAllBytes(Path.Combine(sources, "tasks", "main.lua"), scriptBytes);
            var tasks = JsonNode.Parse("""{"format":"openciv2-scenario-scripts/1","tasks":[{"id":"task.authored","api":1,"source":{},"read":["cities","variables"],"operations":["scenario.change-money","scenario.dialog"],"recipients":[4]}]}""")!;
            if (steps) tasks["tasks"]![0]!["read"]!.AsArray().Add((JsonNode)"civilizations");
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
            if (!steps)
            {
                behavior["format"] = "openciv2-rule-behaviors/2";
                behavior["scenario"] = JsonNode.Parse("""{"version":1,"variables":[{"id":"phase","initial":0},{"id":"gate","initial":false},{"id":"title","initial":"First"}]}""");
            }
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
            Click(Find(setup, "setup.tools"));
            Click(Find(setup, "setup.package-editor"));
            Require(setup.Content is ScenarioPackageEditorView, "actual setup opens the package authoring view");
            setup.StartRequest(new("", 1, false)).GetAwaiter().GetResult();
            Require(setup.Content is ScenarioPackageEditorView, "a stale start request cannot replace the open editor");
            var launched = (ScenarioPackageEditorView)setup.Content!;
            Click((Button)launched.Controls["close"]);
            Require(setup.Content is Grid, "closing returns to the existing setup without a candidate game");
            Click(Find(setup, "setup.package-editor"));
            var reopenedEditor = (ScenarioPackageEditorView)setup.Content!;
            Click(launched.Controls["close"]);
            Require(ReferenceEquals(setup.Content, reopenedEditor), "a stale close control cannot replace a newer editor");
            Click(reopenedEditor.Controls["close"]);
            string destination = archivePath;
            var view = new ScenarioPackageEditorView(workspace, () => { }, () => Task.FromResult<string?>(destination));
            window.Content = view;
            ((TextBox)view.Controls["path"]).Text = source; Click((Button)view.Controls["read"]);
            Until(() => ((Button)view.Controls["read"]).IsEnabled);
            Require(((TextBox)view.Controls["manifest"]).Text == originalText, "editor reads the explicit manifest: " + ((TextBlock)view.Controls["status"]).Text);
            string malformed = Path.Combine(output, "Malformed.oc2pack");
            File.WriteAllBytes(malformed, [1, 2, 3]);
            ((TextBox)view.Controls["path"]).Text = malformed;
            Click(view.Controls["read"]); Until(() => view.Controls["read"].IsEnabled);
            Require(((TextBlock)view.Controls["status"]).Text!.Contains("Cannot read package", StringComparison.Ordinal)
                && ((TextBox)view.Controls["manifest"]).Text == originalText, "invalid archive read preserves draft");
            Validate(view);
            Require(view.Candidate is null && ((TextBlock)view.Controls["status"]).Text!.Contains("Validation failed", StringComparison.Ordinal),
                "invalid archive validation remains recoverable");
            ((TextBox)view.Controls["parents"]).Text = source;
            Validate(view);
            Require(((TextBlock)view.Controls["status"]).Text!.Contains("already contains", StringComparison.Ordinal)
                && ((TextBox)view.Controls["manifest"]).Text == originalText, "archive with extra parents preserves draft");
            ((TextBox)view.Controls["parents"]).Text = "";
            ((TextBox)view.Controls["path"]).Text = source;
            Validate(view);
            destination = source;
            Click(view.Controls["export"]); Until(() => view.Controls["export"].IsEnabled);
            Require(File.ReadAllText(source) == originalText && ((TextBlock)view.Controls["status"]).Text!.Contains(".oc2pack", StringComparison.Ordinal),
                "invalid export keeps source and validated draft");
            destination = archivePath;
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
            if (!steps)
            {
                var globals = (TextBox)view.Controls["global-rules"];
                Require(view.Candidate!.GlobalRules.Count == 22 && ((TextBlock)view.Controls["summary"]).Text!.Contains("Workshop drop limit", StringComparison.Ordinal),
                    "selected global rule help is rendered by semantic subject");
                globals.Text = """{"paradropRange":"bad"}"""; Validate(view);
                Require(view.Candidate is null && globals.Text.Contains("bad", StringComparison.Ordinal) && !view.Controls["export"].IsEnabled,
                    "invalid global rule keeps the draft without admitting a candidate");
                globals.Text = """{"paradropRange":101}""";
                var variables = (TextBox)view.Controls["variables"];
                variables.Text = """{"phase":true}"""; Validate(view);
                Require(view.Candidate is null && variables.Text.Contains("true", StringComparison.Ordinal)
                    && !view.Controls["export"].IsEnabled, "wrong variable type keeps the draft and rejects export");
                variables.Text = """{"gate":true,"phase":7,"title":"Second"}"""; Validate(view);
                Require(view.Candidate is not null && view.Candidate.Pack.Gameplay.Bundle.BehaviorSha256 != good.Pack.Gameplay.Bundle.BehaviorSha256,
                    "typed edits change the validated behavior fingerprint: " + ((TextBlock)view.Controls["status"]).Text);
            }
            var captured = view.Candidate!;
            File.WriteAllText(Path.Combine(sources, "tasks", "main.lua"), "late source change");
            Click((Button)view.Controls["export"]); Click((Button)view.Controls["export"]);
            Until(() => view.Controls["export"].IsEnabled && File.Exists(archivePath));
            var decoded = DesktopPackageWorkspace.ReadArchive(archivePath);
            Require(ContentArchiveCodec.Encode(captured.Content).SequenceEqual(ContentArchiveCodec.Encode(decoded)),
                "actual Export writes the captured validated inputs, independent of later source edits");
            Require(decoded.Load().Manifests[^1].Pack.Revision == "91", "manifest edits survive exact archive encoding");
            File.WriteAllText(Path.Combine(output, "expected.json"), JsonSerializer.Serialize(new
            { variables = !steps, behavior = captured.Pack.Gameplay.Bundle.BehaviorSha256, script = ContentIdentity.Sha256(scriptBytes), scenario = captured.Pack.Scenarios.Single().Id }));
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
            string behaviorHash = live ? File.ReadAllText(Path.Combine(output, "live.sha256")) : expected.RootElement.GetProperty("behavior").GetString()!;
            IDesktopGame? installed = null; SinglePlayerDesktopPresentation? display = null; bool consent = false;
            var setup = new NewGameView((request, presentation, ask, cancel) => Task.Run<IDesktopGame?>(() =>
            {
                var native = DesktopNativeScenario.Select(request.NativeScenarioPath!, prompt =>
                { if (prompt.Id == "native-scripts") consent = true; return ask(prompt); }, cancel, scriptsAvailable: false)!;
                Require(!native.EnableScripts, "recovery selection does not grant archived script authority");
                Require(native.Pack.Gameplay.Bundle.BehaviorSha256 == behaviorHash
                    && native.Pack.Scenarios.Single().Scripts.Single().File.Receipt.Sha256 == expected.RootElement.GetProperty("script").GetString(),
                    "fresh desktop selection uses the edited package's captured behavior and script identities");
                if (expected.RootElement.GetProperty("variables").GetBoolean())
                {
                    Require(NativeRules.Load(native.Pack).Input.Definitions.Cosmic.ParadropRange == 100,
                        "clamped global parameter survives source-free startup");
                    var defaults = ScenarioPackageDefaults.Values(native.Pack.Gameplay.Bundle.Behaviors.Scenario!);
                    Require((int)defaults["phase"]! == (live ? 12 : 7) && (bool)defaults["gate"]! && (string?)defaults["title"] == "Second",
                        "integer, Boolean and text defaults survive source-free startup");
                }
                Require(request.Hotseat == hotseat, "setup submits selected mode");
                if (request.Hotseat)
                    return LoadedHotseatGame.Start(request, Path.Combine(output, "game"), presentation, cancel, null, null, ask, native: native);
                return LoadedGame.StartNativeScenario("", Path.Combine(output, "game"), request.Seed, presentation, ask, cancel, native);
            }), (game, presentation) => { installed = game; display = presentation; });
            var window = new Window { Width = 1100, Height = 900, Content = setup }; window.Show(); Dispatcher.UIThread.RunJobs();
            Click(Find(setup, "setup.tools")); Click(Find(setup, "setup.advanced"));
            ((CheckBox)Find(setup, "setup.hotseat")).IsChecked = hotseat;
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
                        int selected = prompt.Id == "scenario-civilization" ? Array.FindIndex(prompt.Options, o => o.Id == 4) : prompt.Id == "hotseat-count" ? Array.FindIndex(prompt.Options, o => o.Label == "2") : 0;
                        ((ListBox)Find(setup, "setup.options")).SelectedIndex = Math.Max(selected, 0);
                    }
                    Click(Find(setup, "setup.accept"));
                }
                Thread.Sleep(5);
            }
            Require(installed is not null && consent, "actual desktop starts the exported scenario after explicit recovery choice");
            using var owner = installed!; setup.Close();
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, display!, painter, false, choosePackagePath: () => Task.FromResult<string?>(livePath),
                packageWorkspace: new DesktopPackageWorkspace()); window.Content = view; view.Activate();
            bool attached = false;
            Until(() =>
            {
                view.Tick();
                if (hotseat && view.GetLogicalDescendants().OfType<Button>().SingleOrDefault(b => AutomationProperties.GetAutomationId(b) == "hotseat.continue") is { IsEffectivelyVisible: true, IsEnabled: true } gate)
                    Click(gate);
                if (owner.Ready && !attached) { view.AttachAutomation(null); owner.MarkInstalled(); attached = true; }
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                if (dialog.IsVisible) Click(dialog.Choices[dialog.Model!.Spec.DefaultChoice ?? dialog.Model.Spec.Choices[0]]);
                return owner.Player?.ObserveSinglePlayer()?.CanAct == true && owner.CanSave;
            });
            Require(owner.RuleIdentity.BehaviorSha256 == behaviorHash,
                "fresh owner installs the selected behavior identity in its actual game rules");
            Require(owner.Player?.ObserveSinglePlayer()?.CanAct == true && owner.CanSave && owner.Player.OwnUnits().Records.Count != 0,
                "fresh exported-package game reaches a real player input and save boundary");
            Click(Find(view, "single-player.save"));
            Require(File.Exists(owner.SavePath), "authored package has a durable native save");
            if (owner is SinglePlayerDesktopGame single && expected.RootElement.GetProperty("variables").GetBoolean())
            {
                // A test host issues a separate restricted client. No archived script runs in recovery.
                var client = single.Game.BindScenario(ContentIdentity.Sha256("variable probe"u8.ToArray()), 1,
                    new(ScenarioReadScope.Variables, new([SessionRuntime.ScenarioSetInteger]), new([])));
                int Phase() => ((CommandValue.Integer)client.Variables().Items.Single(v => v.Id == "phase").Value).Value;
                Require(Phase() == (live ? 12 : 7), "installed world uses the authored initial value");
                if (!live)
                {
                    var pending = client.Submit(new(SessionRuntime.ScenarioSetInteger, new([
                        new("name", new CommandValue.Text("phase")), new("value", new CommandValue.Integer(12))])));
                    Until(() => { view.Tick(); return client.Result(pending.Correlation.Command)?.Status == CommandStatus.Completed; });
                    Require(Phase() == 12, "scenario operation changes the installed value");
                    var panel = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                    panel.Open(display!.Cursor);
                    if (!single.Editor.Status.Enabled) { Click(panel.Controls["mode"]); Click(panel.Controls["confirm"]); }
                    ((ComboBox)panel.Controls["scope"]).SelectedIndex = 3;
                    Click(panel.Controls["export-package"]); Until(() => view.IsEnabled);
                    Require(File.Exists(livePath), "current-world control exports changed scenario defaults");
                    var revised = DesktopPackageWorkspace.ReadArchive(livePath).Load();
                    Require(revised.Gameplay.Bundle.BehaviorSha256 != behaviorHash, "changed defaults replace the behavior fingerprint");
                    File.WriteAllText(Path.Combine(output, "live.sha256"), revised.Gameplay.Bundle.BehaviorSha256);
                }
            }
            view.Measure(new(1100, 900)); view.Arrange(new(0, 0, 1100, 900)); view.UpdateLayout();
            using (var image = new RenderTargetBitmap(new(1100, 900), new(96, 96)))
            { image.Render(view); image.Save(Path.Combine(output, live ? "live.png" : "package-open.png"), PngBitmapEncoderOptions.Default); }
            window.Close();
        }
        File.WriteAllText(Path.Combine(output, live ? "live.json" : open ? "open.json" : "editor.json"), JsonSerializer.Serialize(new { passed = true, checks }));
        File.WriteAllText(Path.Combine(output, live ? "live.identity.json" : open ? "open.identity.json" : "editor.identity.json"), ApplicationIdentity.Read(typeof(DesktopPackageEditorChecks).Assembly, typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly));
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
