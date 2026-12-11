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
using OpenCiv2.Contracts;
using OpenCiv2.Formats.Content;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

/// <summary>Production bundled content and desktop startup/save/load, with two executable
/// invocations. Owned regression evidence, not original-game compatibility observations.</summary>
internal static class DesktopBundledContentChecks
{
    private sealed record Evidence(string Prompt, string Interaction, string Before, string After, string Notices, ulong Cursor);
    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output, bool resume)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        Directory.CreateDirectory(output);
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        var catalog = new NativeMenuContent(ClassicContent.Builtin.Load());
        catalog.RequireActions(DesktopMenuActions.Registered, DesktopMenuActions.Registered);
        foreach (bool hotseat in new[] { false, true })
        {
            string mode = hotseat ? "hotseat" : "single";
            string storage = Path.GetFullPath(Path.Combine(output, mode)); Directory.CreateDirectory(storage);
            string savedPath = Path.Combine(storage, "pending.oc2save"), evidencePath = Path.Combine(storage, "expected.json");
            var expected = resume ? JsonSerializer.Deserialize<Evidence>(File.ReadAllText(evidencePath))! : null;
            // Empty directory selection must not accidentally consume nearby classic files.
            File.WriteAllText(Path.Combine(storage, "RULES.TXT"), "Unselected invalid classic rules");
            File.WriteAllText(Path.Combine(storage, "GAME.TXT"), "Unselected invalid classic prose");
            IDesktopGame? installed = null; SinglePlayerDesktopPresentation? display = null;
            var questions = new List<string>();
            var setup = new NewGameView((request, presentation, ask, cancel) => Task.Run<IDesktopGame?>(() =>
            {
                Require(request.Directory.Length == 0, "setup selected no original content folder");
                var native = DesktopNativeScenario.UsesBundledContent(request) ? DesktopNativeScenario.Bundled() : null;
                Require(resume == (native is null), "production request routing selects bundled new games only");
                if (hotseat) return LoadedHotseatGame.Start(request, storage, presentation, cancel, null, null, ask, native: native);
                return resume ? LoadedGame.StartSelected("", savedPath, storage, request.Seed, presentation, ask, cancel, null, null, null)
                    : LoadedGame.StartNativeScenario("", storage, request.Seed, presentation, ask, cancel, native!);
            }), (game, presentation) => { installed = game; display = presentation; });
            var window = new Window { Width = 1100, Height = 900, Content = setup }; window.Show(); Dispatcher.UIThread.RunJobs();
            ((TextBox)Find(setup, "setup.directory")).Text = "";
            ((TextBox)Find(setup, "setup.seed")).Text = "123";
            ((CheckBox)Find(setup, "setup.hotseat")).IsChecked = hotseat;
            if (resume) ((TextBox)Find(setup, "setup.load-path")).Text = savedPath;
            Click(Find(setup, resume ? "setup.load" : "setup.start"));
            var deadline = DateTime.UtcNow.AddSeconds(60);
            while (installed is null && DateTime.UtcNow < deadline)
            {
                Dispatcher.UIThread.RunJobs(); if (installed is not null) break;
                using var snapshot = JsonDocument.Parse(setup.Snapshot()); var state = snapshot.RootElement;
                if (!state.GetProperty("busy").GetBoolean()) throw new InvalidOperationException("Bundled setup: " + setup.Snapshot());
                if (state.GetProperty("prompt").ValueKind == JsonValueKind.Object)
                {
                    var prompt = state.GetProperty("prompt").Deserialize<SetupPrompt>()!; questions.Add(prompt.Id);
                    if (prompt.Options.Length > 0)
                    {
                        int index = prompt.Id == "hotseat-count" ? Array.FindIndex(prompt.Options, o => o.Label == "2") : 0;
                        ((ComboBox)Find(setup, "setup.options")).SelectedIndex = Math.Max(index, 0);
                    }
                    Click(Find(setup, "setup.accept"));
                }
                Thread.Sleep(5);
            }
            Require(installed is not null, "bundled desktop candidate installed");
            using var owner = installed!; setup.Close();
            Require(resume || questions.Contains("size") && !questions.Contains("native-scenario"), "default bundled startup runs the actual world wizard");
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, display!, painter, false); window.Content = view;
            Dispatcher.UIThread.RunJobs();
            bool attached = owner.Ready;
            if (attached) view.AttachAutomation(null);
            view.Activate();
            var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            if (resume && hotseat)
            {
                Require(owner.Player is null && !dialog.IsVisible && owner.PrepareEncyclopediaPages() is null, "cold hotseat hides its private choice and pages");
                Tick();
                ((TextBox)Find(view, "hotseat.password")).Text = "wrong"; Click(Find(view, "hotseat.continue")); Tick();
                Require(owner.Player is null && !dialog.IsVisible && !owner.CanSave, "incorrect password reveals no choice or save capability");
                ((TextBox)Find(view, "hotseat.password")).Text = "BundledFixture"; Click(Find(view, "hotseat.continue")); Tick();
            }
            if (!attached && owner.Ready) { view.AttachAutomation(null); attached = true; }
            bool marked = owner.Ready; if (marked) owner.MarkInstalled();
            for (int i = 0; i < 2000; ++i)
            {
                Tick(true);
                if (!attached && owner.Ready) { view.AttachAutomation(null); attached = true; }
                if (!marked && owner.Ready) { owner.MarkInstalled(); marked = true; }
                var gate = TryFind(view, "hotseat.continue");
                if (gate is { IsEffectivelyVisible: true, IsEnabled: true }) { Click(gate); continue; }
                if (resume && dialog.IsVisible) break;
                if (dialog.IsVisible) { Click(dialog.Choices[dialog.Model!.Spec.DefaultChoice ?? dialog.Model.Spec.Choices[0]]); continue; }
                if (owner.Player?.ObserveSinglePlayer()?.CanAct == true && owner.CanSave) break;
            }
            Require(owner.Player is not null, "bundled owner has an authenticated player");
            if (!resume)
            {
                Require(owner.CanSave, "bundled new world admits native Save");
                var units = (ComboBox)Find(view, "single-player.units");
                units.SelectedIndex = owner.Player!.OwnUnits().Records.ToList().FindIndex(u => u.Type.Value == 0); Tick();
                MenuAction(SinglePlayerSession.Found); Tick();
                Require(dialog.IsVisible && dialog.TextEditor.Text == "Rome", "bundled founding offers the stock Roman city name");
                Require(!owner.CanSave && !Find(view, "single-player.save").IsEnabled, "unsupported pending founding still rejects Save");
                Click(dialog.Choices[0]); Tick();
                while (dialog.IsVisible) { Click(dialog.Choices[dialog.Model!.Spec.DefaultChoice ?? dialog.Model.Spec.Choices[0]]); Tick(); }
                Require(owner.Player.OwnCities().Records.Single().Name == "Rome", "actual founding creates Rome once");
                MenuAction("encyclopedia"); Tick();
                var book = view.GetLogicalDescendants().OfType<EncyclopediaView>().Single();
                Require(book.IsVisible && book.HasBook && book.VisibleTopics.Count > 250, "bundled Civilopedia covers all eligible rules and concepts");
                ((TextBox)book.Controls["search"]).Text = "Settlers"; Tick();
                ((ListBox)book.Controls["topics"]).SelectedIndex = 0; Tick();
                Require(book.Page is not null, "actual Civilopedia page renders owned prose and live facts"); Snapshot("encyclopedia");
                Click(book.Controls["close"]); Tick();
                MenuAction("credits"); Tick();
                var credits = view.GetLogicalDescendants().OfType<CreditsView>().Single();
                foreach (string id in NativeCreditsContent.StandardIds)
                {
                    Click(Find(view, "credits.select." + id));
                    Require(credits.Document is not null && credits.Diagnostic is null, "all credits modes render provenance");
                }
                Click(Find(view, "credits.close")); Tick();
                MenuAction(SinglePlayerSession.Council); Tick();
                Require(dialog.IsVisible && dialog.Prompt.Contains("High Council", StringComparison.Ordinal), "bundled council opens");
                foreach (int category in Enumerable.Range(0, 5)) { Click(dialog.Choices[category]); Tick(); Require(dialog.IsVisible, "all council advisors render"); }
                Snapshot("council"); Click(dialog.Choices[5]); Tick();
                if (hotseat)
                {
                    MenuAction("password"); Tick();
                    ((TextBox)Find(view, "hotseat.password")).Text = "BundledFixture";
                    Click(Find(view, "hotseat.continue")); Tick(); Click(Find(view, "hotseat.continue")); Tick();
                    Require(owner.Player is not null && owner.CanSave, "password change returns to the private game");
                }
                MenuAction(SinglePlayerSession.EditRates); Tick();
                int adjust = dialog.Model!.Spec.Options!.Single(o => o.Label == "Adjust tax").Value;
                Click(dialog.Choices[adjust]); Tick();
            }
            Require(dialog.IsVisible && dialog.Model!.Spec.Options!.Any(o => o.Label == "30%"), "pending nested tax choice is displayed");
            string promptText = dialog.Prompt, identity = JsonSerializer.Serialize(dialog.Model!.Identity), before = Audit();
            ulong cursor = owner.Player!.SubmissionCursor;
            if (resume)
            {
                Require(promptText == expected!.Prompt && identity == expected.Interaction, "cold restart restores exact displayed choice and response ownership");
                Require(before == expected.Before && cursor == expected.Cursor, "cold restart preserves world, both random states and submission cursor");
            }
            MenuAction("save"); Tick();
            Require(File.Exists(owner.SavePath) && dialog.IsVisible, "actual native Save retains the pending choice");
            if (!resume) File.Copy(owner.SavePath, savedPath, true);
            if (hotseat) Require(DesktopHotseatSaveCodec.Decode(File.ReadAllBytes(owner.SavePath)).Resources.Text.Resources.All(r => r.Bytes is null), "hotseat archive contains no original text");
            else
            {
                var saved = DesktopNativeContentSaveCodec.Decode(File.ReadAllBytes(owner.SavePath));
                Require(!saved.Engine.RequiresTaskState && saved.Resources.Text.Resources.All(r => r.Bytes is null), "plain native content save owns exact state without original text or script authority");
                Require(DesktopNativeContentSaveCodec.Encode(saved).SequenceEqual(File.ReadAllBytes(owner.SavePath)), "native content envelope round trips exactly");
            }
            Snapshot(resume ? "restored-choice" : "pending-choice");
            Click(dialog.Choices[dialog.Model!.Spec.Options!.Single(o => o.Label == "30%").Value]); Tick();
            Click(dialog.Choices[dialog.Model!.Spec.Options!.Single(o => o.Label == "Apply rates").Value]); Tick();
            Require(!dialog.IsVisible && owner.CanSave && owner.Player.SubmissionCursor == cursor, "restored responses finish the original command without resubmission");
            var result = new Evidence(promptText, identity, before, Audit(), JsonSerializer.Serialize(owner.Player.ObserveNotices()), cursor);
            if (resume) Require(result == expected, "cold completion matches uninterrupted world, RNG and private notices without repeated effects");
            else File.WriteAllText(evidencePath, JsonSerializer.Serialize(result));
            Snapshot(resume ? "restored-complete" : "complete");
            int turn = owner.Player.ObserveSinglePlayer()!.Turn;
            MenuAction("end");
            for (int i = 0; i < 2000; ++i)
            {
                Tick(true);
                if (hotseat && owner.Player is null && TryFind(view, "hotseat.continue") is { IsEffectivelyVisible: true }) break;
                if (dialog.IsVisible) { Click(dialog.Choices[dialog.Model!.Spec.DefaultChoice ?? dialog.Model.Spec.Choices[0]]); continue; }
                if (!hotseat && owner.Player?.ObserveSinglePlayer() is { CanAct: true } next && next.Turn > turn && owner.CanSave) break;
            }
            if (hotseat)
                Require(owner.Player is null && !dialog.IsVisible && owner.PrepareEncyclopediaPages() is null, "End turn conceals the outgoing hotseat player and reference view");
            else
            {
                Require(owner.Player!.ObserveSinglePlayer()!.Turn > turn && owner.CanSave, "bundled game processes AI and city turns to the next human input");
                string turnPath = Path.Combine(storage, "next-turn.txt");
                if (resume) Require(File.ReadAllText(turnPath) == Audit(), "cold completion also matches the next full turn and both RNG streams");
                else File.WriteAllText(turnPath, Audit());
            }
            window.Close();

            void Tick(bool automatic = false) { for (int i = 0; i < 25; ++i) { view.Tick(automatic); Dispatcher.UIThread.RunJobs(); } }
            string Audit() => owner is SinglePlayerDesktopGame single ? FoundationSuite.BundledOwnerAudit(single.Game.CaptureNativeScenarioOwner())
                : FoundationSuite.BundledOwnerAudit(((HotseatDesktopGame)owner).CaptureNative().Engine);
            void Snapshot(string name)
            {
                view.Width = 1100; view.Height = 900; view.Measure(new(1100, 900)); view.Arrange(new(0, 0, 1100, 900)); view.UpdateLayout(); Dispatcher.UIThread.RunJobs();
                using var bitmap = new RenderTargetBitmap(new(1100, 900), new(96, 96)); bitmap.Render(view);
                bitmap.Save(Path.Combine(output, mode + "-" + name + ".png"), PngBitmapEncoderOptions.Default);
            }
            void MenuAction(string control)
            {
                var menu = view.GetLogicalDescendants().OfType<Menu>().Single();
                var parent = menu.Items.OfType<MenuItem>().Single(g => g.Items.OfType<MenuItem>().Any(i => AutomationProperties.GetAutomationId(i)?.EndsWith("/" + control, StringComparison.Ordinal) == true));
                menu.Close(); menu.Open(); parent.IsSubMenuOpen = true; Dispatcher.UIThread.RunJobs();
                var item = parent.Items.OfType<MenuItem>().Single(i => AutomationProperties.GetAutomationId(i)?.EndsWith("/" + control, StringComparison.Ordinal) == true);
                Require(item.IsEnabled && item.IsEffectivelyVisible, "bundled menu action available: " + control);
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Dispatcher.UIThread.RunJobs(); menu.Close();
            }
        }
        File.WriteAllText(Path.Combine(output, resume ? "resume.json" : "entry.json"), JsonSerializer.Serialize(new { checks, passed = true }));
        File.WriteAllText(Path.Combine(output, resume ? "resume.identity.json" : "entry.identity.json"), ApplicationIdentity.Read(typeof(DesktopBundledContentChecks).Assembly, typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly));
        Console.WriteLine($"Bundled desktop {(resume ? "cold resume" : "entry")} passed: {checks}");
    }
    private static Control? TryFind(Control root, string id) => root.GetLogicalDescendants().OfType<Control>().SingleOrDefault(c => AutomationProperties.GetAutomationId(c) == id);
    private static Control Find(Control root, string id) => TryFind(root, id) ?? throw new InvalidOperationException("Missing control " + id);
    private static void Click(Control control) { ((Button)control).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs(); }
}
