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
using OpenCiv2.Formats;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO.Native;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

/// <summary>S01 original-file-free desktop entry and a separate-process saved-game load.
/// Independently authored fixtures; not original-game interchange evidence.</summary>
internal static class DesktopPackageStartupChecks
{
    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output, bool resume, bool generated = false, string? artwork = null)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        Directory.CreateDirectory(output);
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        foreach (bool hotseat in new[] { false, true })
        {
            string mode = hotseat ? "hotseat" : "single";
            string storage = Path.GetFullPath(Path.Combine(output, "shared"));
            string prefix = hotseat ? "Hotseat-" : "Single-";
            string leaf = generated ? "Generated.oc2save" : "Scenario.oc2save";
            string saved = Path.Combine(storage, prefix + leaf);
            Directory.CreateDirectory(storage);
            string destination = resume ? Path.Combine(storage, prefix + "Loaded.oc2save") : saved;
            var others = Directory.GetFiles(storage, "*.oc2save").Where(file => file != destination)
                .ToDictionary(file => file, File.ReadAllBytes);
            if (resume)
            {
                string legacy = Path.Combine(storage, leaf);
                File.Copy(saved, legacy, true);
                saved = legacy;
                others[legacy] = File.ReadAllBytes(legacy);
            }
            if (!resume && !generated)
            {
                var hostSelection = FoundationSuite.NativePackageStartup(hotseat, packageRules: false);
                var hostPack = hostSelection.Content.Load();
                var host = new DesktopNativeScenario(hostSelection.Content, hostPack, hostSelection.ScenarioId,
                    new(hostPack, hostSelection.ScenarioId), false);
                bool rejected = false;
                try
                {
                    Task<SetupReply> Unexpected(SetupPrompt _) => throw new InvalidOperationException("Host-rule package reached setup without content");
                    using var invalid = hotseat ? (IDesktopGame?)LoadedHotseatGame.Start(new("", 123, false), storage, new(),
                        CancellationToken.None, null, null, Unexpected, native: host)
                        : LoadedGame.StartNativeScenario("", storage, 123, new(), Unexpected, CancellationToken.None, host);
                }
                catch (ArgumentException) { rejected = true; }
                Require(rejected, "omitted/host rule selection still requires explicit classic content");
            }
            Directory.CreateDirectory(storage);
            // Nearby classic files are not selected by an empty content-directory field.
            File.WriteAllText(Path.Combine(storage, "RULES.TXT"), "Must not be read as rules");
            File.WriteAllText(Path.Combine(storage, "GAME.TXT"), "Must not be read as text");
            IDesktopGame? installed = null;
            SinglePlayerDesktopPresentation? presentation = null;
            var selection = resume ? null : generated ? FoundationSuite.NativeGeneratedStartup() : FoundationSuite.NativePackageStartup(hotseat);
            var content = selection?.Content;
            if (artwork is not null)
            {
                var root = Directory.CreateDirectory(Path.Combine(output, "pictures")).FullName;
                DesktopStockMedia.InstallationArt = root;
                var effects = Directory.CreateDirectory(Path.Combine(root, "sound")).FullName;
                var cue = Path.Combine(effects, "HeliShot.wav");
                var description = Path.Combine(root, "DESCRIBE.TXT");
                if (!resume)
                {
                    File.WriteAllBytes(cue, DesktopEditorChecks.EventWave());
                    File.WriteAllText(description, "@@UNIT_INDEX\n0\n-2\n@@Unit\nInstallation only\n@END\n");
                }
                else { File.Delete(cue); File.Delete(description); }
                DesktopBases.Sound = DesktopBases.Articles = DesktopBase.Parse(root);
                foreach (var sheetName in new[] { "UNITS.GIF", "ICONS.GIF" })
                {
                    var path = Path.Combine(root, sheetName);
                    if (resume) File.Delete(path);
                    else File.WriteAllBytes(path, FoundationSuite.AssetInputGif());
                }
                if (content is not null && artwork == "declared")
                {
                    uint[] palette = new uint[256];
                    palette[13] = 0x226699;
                    var sheet = new ClassicAssetSheet(Enumerable.Repeat((byte)13, 640 * 480).ToArray(), palette);
                    var family = ClassicAssetFamily.Load(ClassicAssetKind.Unit, sheet);
                    var media = ClassicGameplayResources.WithoutClassicFiles(storage, new(storage, storage, storage), "GAME", storage, storage);
                    var custom = DesktopEditorChecks.EventWave();
                    custom[^1] = 141;
                    media = media.PrepareWaveReplacement(new(storage), storage + "\\SOUND\\HELISHOT.WAV", new(custom)).Resources;
                    content = DesktopPackageMedia.Capture(content, media.WithGraphics(new([new(family, palette)])));
                }
            }
            var pack = content?.Load();
            var native = pack is null ? null : new DesktopNativeScenario(content!, pack, selection!.ScenarioId,
                generated ? null : new(pack, selection.ScenarioId), false);
            List<string> questions = [];
            var setup = new NewGameView((request, display, ask, cancel) => Task.Run<IDesktopGame?>(() =>
            {
                Require(request.Directory.Length == 0, "actual setup submits no classic-content directory");
                if (hotseat)
                    return LoadedHotseatGame.Start(request, storage, display, cancel, null, null, ask, native: native);
                return resume ? LoadedGame.StartSelected("", saved, storage, 123, display, ask, cancel, null, null, null)
                    : LoadedGame.StartNativeScenario("", storage, 123, display, ask, cancel, native!);
            }), (owner, display) => { installed = owner; presentation = display; });
            var window = new Window { Width = 1100, Height = 900, Content = setup }; window.Show();
            Dispatcher.UIThread.RunJobs();
            Click(Find(setup, "setup.tools")); Click(Find(setup, "setup.advanced"));
            ((TextBox)Find(setup, "setup.directory")).Text = "";
            ((TextBox)Find(setup, "setup.load-path")).Text = resume ? saved : "authored-content.json";
            ((CheckBox)Find(setup, "setup.hotseat")).IsChecked = hotseat;
            Click(Find(setup, resume ? "setup.load" : "setup.native-scenario"));
            var deadline = DateTime.UtcNow.AddSeconds(40);
            while (installed is null && DateTime.UtcNow < deadline)
            {
                Dispatcher.UIThread.RunJobs();
                if (installed is not null) break;
                using var snapshot = JsonDocument.Parse(setup.Snapshot());
                var state = snapshot.RootElement;
                if (!state.GetProperty("busy").GetBoolean())
                    throw new InvalidOperationException("Package setup failed: " + setup.Snapshot());
                if (state.GetProperty("prompt").ValueKind == JsonValueKind.Object)
                {
                    var prompt = state.GetProperty("prompt").Deserialize<SetupPrompt>()!; questions.Add(prompt.Id);
                    if (prompt.Options.Length > 0 && prompt.Id != "scenario-load-decision")
                    {
                        int index = prompt.Id == "scenario-civilization" ? Array.FindIndex(prompt.Options, o => o.Id == 4)
                            : prompt.Id == "hotseat-count" ? Array.FindIndex(prompt.Options, o => o.Label == "2") : 0;
                        ((ListBox)Find(setup, "setup.options")).SelectedIndex = Math.Max(index, 0);
                    }
                    Click(Find(setup, "setup.accept"));
                }
                Thread.Sleep(5);
            }
            Require(installed is not null, "desktop setup installs the native package candidate");
            using var owner = installed!;
            setup.Close();
            if (!resume) Require(generated ? questions.Contains("size") && !questions.Contains("scenario-briefing") : questions.Contains("scenario-briefing"),
                generated ? "native package uses generated world setup, not a stored-world briefing" : "entry displayed the native briefing");
            using var painter = new MapPainter(atlas, fonts);
            if (artwork is not null)
            {
                var baseline = owner.BaselineArt!;
                Require(baseline?.Sources.Any(s => s.Source == "installation/UNITS.GIF") == true, "installation captured");
                var icons = new RuleIconSource(atlas);
                icons.Select(MapArtSelection.ApplyAccepted(baseline, owner.Graphics ?? ClassicAssetArchive.Empty));
                Require(icons.Technology(0, 0)?.Pixels[2] == 60, "base icon remains visible");
                var unit = icons.Unit(0);
                byte expected = artwork == "declared" ? (byte)153 : (byte)60;
                Require(unit?.Pixels[2] == expected, "effective unit artwork");
                var picture = RuleIconControl.Picture(unit, "Settlers", 64, 48);
                picture.Measure(new(64, 48)); picture.Arrange(new(0, 0, 64, 48));
                using var render = new RenderTargetBitmap(new(64, 48), new(96, 96));
                render.Render(picture);
                var receipt = Path.Combine(output, $"{mode}-{artwork}-{resume}.png");
                render.Save(receipt, PngBitmapEncoderOptions.Default);
                using var decoded = SkiaSharp.SKBitmap.Decode(receipt);
                Require(decoded.GetPixel(32, 24).Blue == expected, "rendered unit artwork");
                Console.WriteLine($"{mode} generated={generated} resume={resume} artwork={artwork} blue={expected} " +
                    string.Join(",", baseline!.Sources.Select(s => s.Source + "=" + s.Sha256)));
            }
            var view = new SinglePlayerView(owner, presentation!, painter, false);
            window.Content = view; Dispatcher.UIThread.RunJobs(); view.Activate();
            if (resume && hotseat) Require(owner.Player is null, "cold hotseat load conceals the restored seat until consent");
            bool attached = owner.Ready;
            if (attached) view.AttachAutomation(null);
            bool marked = owner.Ready;
            if (marked) owner.MarkInstalled();
            for (int i = 0; i < 2000; ++i)
            {
                view.Tick(); Dispatcher.UIThread.RunJobs();
                var gate = TryFind(view, "hotseat.continue");
                if (gate is { IsEffectivelyVisible: true, IsEnabled: true }) Click(gate);
                if (!attached && owner.Ready) { view.AttachAutomation(null); attached = true; }
                if (!marked && owner.Ready) { owner.MarkInstalled(); marked = true; }
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                if (dialog.IsVisible)
                {
                    Require(!resume || !dialog.Prompt.Contains("Private 世界") && !dialog.Prompt.StartsWith("世界 %STRING0", StringComparison.Ordinal),
                        "consumed scenario-loaded text does not run again");
                    Click(dialog.Choices[dialog.Model!.Spec.DefaultChoice ?? dialog.Model.Spec.Choices[0]]);
                }
                if (owner.Player?.ObserveSinglePlayer()?.CanAct == true && owner.CanSave) break;
            }
            if (artwork is not null)
            {
                var cue = presentation!.Wave!.Invoke("HELISHOT.WAV");
                Require(cue != null && cue.Last() == (artwork == "declared" ? 141 : 129), "declared sound above selected base, including cold recovery");
                try
                {
                    var context = owner.PrepareEncyclopedia();
                    Require(context?.NativeCatalog != null, "native catalog remains authoritative");
                    var pages = owner.PrepareEncyclopediaPages()!;
                    Require(pages.Topics.Select(t => t.Id).SequenceEqual(context!.NativeCatalog!.Entries.Select(e => e.Topic.Id)), "package topics are never replaced by installed text");
                }
                catch (ContentException error) when (error.Message.Contains("scenarioPolicies", StringComparison.Ordinal))
                {
                    // The minimal native startup fixture has no P08 policy table.
                    // The partial installed catalog must not mask that validation failure.
                    Require(error.Message.Contains("encyclopedia", StringComparison.Ordinal), "native catalog explicitly unavailable");
                }
            }
            Require(owner.Player?.ObserveSinglePlayer()?.CanAct == true && owner.CanSave,
                mode + " package reaches playable input and permits Save: " + view.Snapshot());
            Click(Find(view, "single-player.advisors"));
            var report = view.GetLogicalDescendants().OfType<AdvisorView>().Single();
            Complete();
            ((ComboBox)report.Controls["category"]).SelectedIndex = (int)AdvisorKind.Military; Complete();
            Require(report.Report is MilitaryReport military && military.Units.Any(u => u.Name == (generated ? "Native settlers" : "Package settlers")),
                "actual report uses package definitions after desktop entry/load");
            view.Width = 1100; view.Height = 900; view.Measure(new(1100, 900)); view.Arrange(new(0, 0, 1100, 900));
            view.UpdateLayout(); Dispatcher.UIThread.RunJobs();
            for (int i = 0; i < 10; ++i)
            { view.Tick(false); view.InvalidateVisual(); Dispatcher.UIThread.RunJobs(); Thread.Sleep(25); }
            using (var bitmap = new RenderTargetBitmap(new(1100, 900), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, mode + (resume ? "-restored.png" : "-entry.png")), PngBitmapEncoderOptions.Default); }
            Click(report.Controls["close"]);
            Click(Find(view, "single-player.save"));
            Require(owner.SavePath == destination && File.Exists(destination), "actual desktop Save writes " + destination + " got " + owner.SavePath);
            foreach (var file in others)
                Require(file.Value.SequenceEqual(File.ReadAllBytes(file.Key)), "preserved " + file.Key);
            byte[] previous = File.ReadAllBytes(destination);
            string backup = destination + ".backup.oc2save";
            Require(DesktopGameStorage.Native(storage).Rename(destination, backup)
                && File.ReadAllBytes(backup).SequenceEqual(previous) && File.ReadAllBytes(destination).SequenceEqual(previous),
                "native rotation retains current image before replacement");
            File.Delete(backup);
            foreach (var stage in Enum.GetValues<ClassicStorage.SaveStage>())
            {
                var files = new ClassicStorage(storage)
                {
                    SaveProbe = current =>
                {
                    if (current == stage) throw new IOException("Injected " + stage);
                }
                };
                using var failed = files.Replace(destination)!;
                bool written = failed.Item([1, 2, 3]);
                Require(written == (stage != ClassicStorage.SaveStage.Write) && !failed.Close()
                    && File.ReadAllBytes(destination).SequenceEqual(previous), "prior image survives " + stage);
            }
            using (var abandoned = new ClassicStorage(storage).Replace(destination)!)
            {
                Require(abandoned.Item([4, 5]) && File.ReadAllBytes(destination).SequenceEqual(previous), "incomplete stages remain invisible");
            }
            Require(File.ReadAllBytes(destination).SequenceEqual(previous) && !Directory.EnumerateFiles(storage, ".oc2-*.tmp").Any(),
                "abandoned replacement leaves old image and cleans its stage");
            if (hotseat)
            {
                var decoded = DesktopHotseatSaveCodec.Decode(File.ReadAllBytes(owner.SavePath));
                Require(decoded.Resources.Text.Resources.All(r => r.Bytes is null), "hotseat save retains explicit absent classic text");
            }
            else
            {
                var decoded = DesktopNativeContentSaveCodec.Decode(File.ReadAllBytes(owner.SavePath));
                Require(decoded.Engine.ReadContent().Load().Scenarios.Single().RuleSource == ScenarioRuleSource.Package, "single-player capsule retains package rule selection");
            }
            if (hotseat && !generated)
            {
                // F04 may present a repeating turn notice after a cold load. The S01
                // one-shot load message must remain consumed on both subsequent turns.
                var first = owner.Player!.Identity.Participant;
                int turn = owner.Player.ObserveSinglePlayer()!.Turn;
                int notices = 0;
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                for (int handoff = 0; handoff < 2; ++handoff)
                {
                    var outgoing = owner.Player!.Identity.Participant;
                    Click(Find(view, "single-player.end"));
                    for (int i = 0; i < 2000; ++i)
                    {
                        view.Tick(); Dispatcher.UIThread.RunJobs();
                        if (TryFind(view, "hotseat.continue") is { IsEffectivelyVisible: true, IsEnabled: true } gate)
                        {
                            Require(owner.Player is null && !dialog.IsVisible, "gate hides private event text");
                            Click(gate);
                        }
                        else if (dialog.IsVisible)
                        {
                            Require(!dialog.Prompt.Contains("Private 世界", StringComparison.Ordinal), "scenario load did not repeat");
                            if (dialog.Prompt.Contains("Turn 世界", StringComparison.Ordinal)) ++notices;
                            Click(dialog.Choices[dialog.Model!.Spec.DefaultChoice ?? dialog.Model.Spec.Choices[0]]);
                        }
                        if (owner.CanSave && owner.Player?.ObserveSinglePlayer()?.CanAct == true && owner.Player.Identity.Participant != outgoing) break;
                    }
                    Require(owner.CanSave && owner.Player!.Identity.Participant != outgoing, "authored hotseat reaches next input: " + view.Snapshot());
                }
                Require(owner.Player!.Identity.Participant == first && owner.Player.ObserveSinglePlayer()!.Turn > turn && notices == 1,
                    "one recurring event across two handoffs, got " + notices);
            }
            window.Close();
            void Complete()
            {
                for (int i = 0; i < 1000 && report.Report is null; ++i) { view.Tick(false); Dispatcher.UIThread.RunJobs(); }
                Require(report.Report is not null, "report preparation completes");
            }
        }
        File.WriteAllText(Path.Combine(output, resume ? "resume.identity.json" : "entry.identity.json"),
            ApplicationIdentity.Read(typeof(DesktopPackageStartupChecks).Assembly, typeof(FoundationSuite).Assembly));
        File.WriteAllText(Path.Combine(output, resume ? "resume.json" : "entry.json"), JsonSerializer.Serialize(new { checks, passed = true }));
        Console.WriteLine($"Desktop package {(resume ? "resume" : "entry")} checks passed: {checks}");
    }
    private static Control? TryFind(Control root, string id) => DesktopMenuInput.Find(root, id) ?? root.GetLogicalDescendants().OfType<Control>().SingleOrDefault(c => AutomationProperties.GetAutomationId(c) == id);
    private static Control Find(Control root, string id) => TryFind(root, id) ?? throw new InvalidOperationException("Missing control " + id);
    private static void Click(Control control) { DesktopMenuInput.Invoke(control); }
}
