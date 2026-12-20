using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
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
    internal static string? Selection { get; set; }
    private sealed record Evidence(string Prompt, string Interaction, string Before, string After, string Notices, ulong Cursor);
    internal static void Run(AssetAtlas atlas, PinnedFonts fonts, string output, bool resume, bool autosave)
    {
        AppBuilder.Configure<Application>().UsePlatformDetect().SetupWithoutStarting();
        Application.Current!.Styles.Add(new FluentTheme());
        Application.Current.RequestedThemeVariant = Avalonia.Styling.ThemeVariant.Light;
        Directory.CreateDirectory(output);
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        var catalog = new NativeMenuContent(ClassicContent.Builtin.Load());
        catalog.RequireActions(DesktopMenuActions.Registered, DesktopMenuActions.Registered);
        string storage = Path.GetFullPath(Path.Combine(output, "storage"));
        Directory.CreateDirectory(storage);
        foreach (int run in Enumerable.Range(0, resume && !autosave ? 3 : 2))
        {
            bool hotseat = run > 0, joined = run == 2;
            string mode = hotseat ? "hotseat" : "single";
            string prefix = hotseat ? "Hotseat-" : "Single-";
            string other = hotseat ? "Single-" : "Hotseat-";
            string generated = Path.Combine(storage, prefix + "Generated.oc2save");
            string automatic = Path.Combine(storage, prefix + "Ca_Auto.oc2save");
            // The third-seat save replaces the initial hotseat choice. Retain that earlier
            // choice separately, while the joined case reopens the production destination.
            string pending = Path.Combine(storage, "Hotseat-Pending.oc2save");
            string savedPath = autosave ? automatic : hotseat && !joined ? pending : generated;
            string evidencePath = Path.Combine(output, mode + "-expected.json");
            var protectedFiles = Directory.GetFiles(storage, other + "*.oc2save").ToDictionary(f => f, File.ReadAllBytes);
            if (hotseat || resume)
            {
                Require(protectedFiles.ContainsKey(Path.Combine(storage, other + "Generated.oc2save"))
                    && protectedFiles.ContainsKey(Path.Combine(storage, other + "Ca_Auto.oc2save")),
                    "other mode has manual and automatic saves in the shared directory");
            }
            void CheckOtherMode()
            {
                foreach (var (file, bytes) in protectedFiles)
                    Require(File.ReadAllBytes(file).SequenceEqual(bytes), "preserve " + Path.GetFileName(file));
            }
            var expected = resume && !autosave ? JsonSerializer.Deserialize<Evidence>(File.ReadAllText(evidencePath))! : null;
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
            Click(Find(setup, "setup.tools")); Click(Find(setup, "setup.advanced"));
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
                    if (prompt.Id == "hotseat-options") ((CheckBox)Find(setup, "setup.open")).IsChecked = true;
                    if (prompt.Options.Length > 0)
                    {
                        int index = prompt.Id == "hotseat-count" ? Array.FindIndex(prompt.Options, o => o.Label == "2") : 0;
                        ((ListBox)Find(setup, "setup.options")).SelectedIndex = Math.Max(index, 0);
                    }
                    Click(Find(setup, "setup.accept"));
                }
                Thread.Sleep(5);
            }
            Require(installed is not null, "bundled desktop candidate installed");
            using var owner = installed!; setup.Close();
            if (DesktopStockMedia.InstallationArt is not null)
            { Require(owner.BaselineArt?.Sources.Count > 0, "explicit artwork reaches the generated owner"); }
            Require(resume || questions.Contains("size") && !questions.Contains("native-scenario"), "default bundled startup runs the actual world wizard");
            using var painter = new MapPainter(atlas, fonts);
            int exitRequests = 0;
            var view = new SinglePlayerView(owner, display!, painter, false, saveExists: File.Exists)
            { ConfirmApplicationExit = () => ++exitRequests };
            window.Content = view;
            Dispatcher.UIThread.RunJobs();
            bool attached = owner.Ready;
            if (attached) view.AttachAutomation(null);
            view.Activate();
            var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            if (resume && hotseat && !autosave)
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
                if (gate is { IsEffectivelyVisible: true, IsEnabled: true })
                {
                    if (autosave && TryFind(view, "hotseat.password") is TextBox password)
                        password.Text = "BundledFixture";
                    Click(gate); continue;
                }
                if (resume && !autosave && dialog.IsVisible) break;
                if (dialog.IsVisible) { Click(dialog.Choices[dialog.Model!.Spec.DefaultChoice ?? dialog.Model.Spec.Choices[0]]); continue; }
                if (owner.Player?.ObserveSinglePlayer()?.CanAct == true && owner.CanSave) break;
            }
            Require(owner.Player is not null, "bundled owner has an authenticated player");
            if (Selection is { } requested)
            {
                // OC2SCN autosaves are engine-only and retain the declared package.
                string selected = autosave ? "ddd" : requested;
                Require((owner.BaselineArt?.Sources.Count > 0) == (selected[0] == 'c'), "captured artwork selection");
                var wave = display!.Wave!.Invoke("LARGEXPL.WAV");
                Require(selected[1] == 'c' ? wave is not null && OpenCiv2.Formats.WaveAudio.Decode(wave.ToArray()).Samples[0] == 4001f / 32768 : wave is null, "captured effects selection: " + owner.ContentSummary);
                var pages = owner.PrepareEncyclopediaPages() ?? throw new InvalidOperationException("No Civilopedia: " + owner.ContentSummary);
                var topic = pages.Link(EncyclopediaKind.Unit, 0).TopicId!;
                var page = pages.Prepare(topic);
                Require(page.Description?.Contains("copper compass", StringComparison.Ordinal) == (selected[2] == 'c'), "captured unit article: " + page.Description + " " + owner.ContentSummary);
                File.WriteAllText(Path.Combine(output, mode + "-" + (autosave ? "auto" : resume ? "cold" : "fresh") + "-sources.txt"), owner.ContentSummary + "\n" + page.Description);
            }
            CheckOtherMode();
            Require(owner.SavePath == (resume ? Path.Combine(storage, prefix + "Loaded.oc2save") : generated), "mode-specific production save destination");
            void EnterCity(Control target, KeyModifiers modifiers = KeyModifiers.None, Key key = Key.Enter)
            {
                target.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers });
                Tick();
            }
            if (autosave)
            {
                Require(owner.CanSave && owner.Player!.OwnCities().Records.Any(city => city.Name == "Rome"),
                    "actual autosave reopens the founded city at playable input");
                Click(Find(view, "single-player.options.game")); Tick();
                Require(((CheckBox)Find(view, "options.field.10")).IsChecked == false, "autosave restores disabled Enter closes city");
                Click(Find(view, "options.cancel")); Tick();
                var previousLoaded = File.ReadAllBytes(owner.SavePath);
                MenuAction("options.graphics"); Tick();
                Require(((CheckBox)Find(view, "options.field.3")).IsChecked == false, "autosave restores Advance Civilopedia");
                Click(Find(view, "options.cancel")); Tick();
                MenuAction("save"); Tick();
                Require(!previousLoaded.SequenceEqual(File.ReadAllBytes(owner.SavePath)), "resaving replaces the manual continuation with the autosave state");
                var bytes = File.ReadAllBytes(owner.SavePath);
                if (hotseat) _ = DesktopHotseatSaveCodec.Decode(bytes);
                else _ = DesktopNativeContentSaveCodec.Decode(bytes);
                CheckOtherMode();
                window.Close();
                continue;
            }
            if (joined)
            {
                Click(Find(view, "single-player.options.multiplayer")); Tick();
                Require(((CheckBox)Find(view, "options.field.2")).IsChecked == true && ((CheckBox)Find(view, "options.field.3")).IsChecked == true,
                    "cold load retains both multiplayer options");
                Click(Find(view, "options.cancel")); Tick();
                Click(Find(view, "single-player.profile")); Tick();
                var summary = ((TextBlock)Find(view, "hotseat.profile")).Text!;
                Require(summary.Contains("3 humans", StringComparison.Ordinal) && summary.Contains("Movement ×2", StringComparison.Ordinal),
                    "profile shows the retained roster and options before the next handoff");
                Require(Find(view, "hotseat.roster").GetLogicalDescendants().OfType<TextBlock>().Any(r => r.Text?.Contains("New Leader") == true), "profile includes the accepted leader after cold restore");
                Click(Find(view, "hotseat.profile.close")); Tick();
                Click(Find(view, "single-player.join")); Tick();
                var options = ((HotseatDesktopGame)owner).Game.PendingJoin!.Options!;
                Require(options.Count(c => !c.Enabled) == 3 && options.Any(c => !c.Enabled && c.Leader == "New Leader"),
                    "cold restore retains the third human and accepted leader name");
                Click(Find(view, "hotseat.cancel")); Tick();
                Require(owner.Player is null && !owner.CanSave, "cancelling the picker still requires private return");
                ((TextBox)Find(view, "hotseat.password")).Text = "BundledFixture";
                Click(Find(view, "hotseat.continue")); Tick();
                Require(owner.Player!.OwnCities().Records.Single().Name == "Rome", "joining preserves the active player");
                var local = (HotseatDesktopGame)owner;
                local.MenuModeOverride = () => true;
                Tick();
                Click(Find(view, "single-player.toggle-mode")); Tick();
                Require(local.Game.ModeStatus(owner.Player!) is { Passwords: 2, Enabled: false } && TryFind(view, "hotseat.confirm") is null,
                    "host allowance never overrides protected roster denial");
                Click(Find(view, "single-player.exit-hotseat")); Tick();
                var staleQuit = Find(view, "hotseat.confirm");
                Click(Find(view, "hotseat.decline")); Tick(); Click(staleQuit);
                Require(window.IsVisible && owner.CanSave, "cancelled full-game quit rejects a queued confirmation");
                Click(Find(view, "single-player.exit-hotseat")); Tick();
                Click(Find(view, "hotseat.confirm"));
                Require(!window.IsVisible, "full-game quit closes the window");
                continue;
            }
            if (!resume)
            {
                Require(owner.CanSave, "bundled new world admits native Save");
                Click(Find(view, "single-player.options.game")); Tick();
                ((CheckBox)Find(view, "options.field.10")).IsChecked = true;
                Click(Find(view, "options.apply")); Tick();
                var units = (ComboBox)Find(view, "single-player.units");
                units.SelectedIndex = owner.Player!.OwnUnits().Records.ToList().FindIndex(u => u.Type.Value == 0); Tick();
                Require(Find(view, "single-player.move.0").IsEffectivelyEnabled
                    && !Find(view, "single-player.city.prepare").IsEffectivelyEnabled, "before founding only the unit has a target");
                MenuAction(SinglePlayerSession.Found); Tick();
                Require(dialog.IsVisible && dialog.TextEditor.Text == "Rome", "bundled founding offers the stock Roman city name");
                if (!hotseat)
                {
                    var founding = dialog.Model!.Identity;
                    MenuAction(SinglePlayerSession.Quit); Tick();
                    Require(exitRequests == 1 && dialog.Model?.Identity == founding && dialog.TextEditor.Text == "Rome",
                        "Quit during a decision requests desktop confirmation without answering it");
                }
                Require(!Find(view, "single-player.advisors").IsEnabled, "advisor switches cannot interrupt founding");
                Require(!owner.CanSave && !Find(view, "single-player.save").IsEnabled, "unsupported pending founding still rejects Save");
                Click(dialog.Choices[0]); Tick();
                while (dialog.IsVisible) { Click(dialog.Choices[dialog.Model!.Spec.DefaultChoice ?? dialog.Model.Spec.Choices[0]]); Tick(); }
                Require(owner.Player.OwnCities().Records.Single().Name == "Rome", "actual founding creates Rome once");
                var beforeFind = owner.Player.SubmissionCursor;
                Click(Find(view, "single-player.find")); Tick();
                var locations = (ListBox)Find(view, "single-player.find.locations");
                Require(locations.IsEffectivelyVisible && locations.Items.Cast<string>().Any(label => label.StartsWith("Rome (", StringComparison.Ordinal)),
                    "Find city lists the observer's newly founded city");
                Click(Find(view, "single-player.find.cancel"));
                Require(locations.ItemCount == 0 && owner.Player.SubmissionCursor == beforeFind, "cancelling Find clears its private list without a command");
                Click(Find(view, "single-player.find"));
                locations.SelectedIndex = locations.Items.Cast<string>().ToList().FindIndex(label => label.StartsWith("Rome (", StringComparison.Ordinal));
                Click(Find(view, "single-player.find.center")); Tick();
                Require(locations.ItemCount == 0 && owner.Player.SubmissionCursor == beforeFind
                    && display!.Cursor == owner.Player.OwnCities().Records.Single().Position, "centering a known city does not open a city command");
                ((ComboBox)Find(view, "single-player.cities")).SelectedIndex = 0; Tick();
                Click(Find(view, "single-player.city.manage")); Tick();
                Require(Find(view, "city-management.close").IsEffectivelyVisible, "newly founded city opens through the selected city control");
                Snapshot("city");
                var cityPanel = view.GetLogicalDescendants().OfType<CityManagementView>().Single();
                MenuAction(SinglePlayerSession.Quit); Tick();
                Require(dialog.IsVisible && dialog.Prompt == "Quit this game?" && !Find(view, "single-player.game.quit").IsEnabled,
                    "the city menu offers local Quit once while map commands stay disabled");
                Click(dialog.Choices[0]); Tick(true);
                Require(cityPanel.IsVisible && !dialog.IsVisible && owner.Player.OwnCities().Records.Single().Name == "Rome",
                    "Keep playing returns to the same city");
                var worked = cityPanel.Controls.Single(pair => pair.Key.StartsWith("tile.", StringComparison.Ordinal)
                    && pair.Value is Button button && button.Content is string label && label.StartsWith('✓'));
                worked.Value.Focus();
                var selectedTile = cityPanel.WorkTile;
                var cityFeedback = cityPanel.Feedback;
                Click(worked.Value);
                Require(cityPanel.IsEffectivelyVisible && worked.Value.IsEffectivelyEnabled &&
                    ReferenceEquals(cityPanel.Controls[worked.Key], worked.Value) &&
                    cityPanel.WorkTile == selectedTile && cityPanel.Feedback == cityFeedback,
                    "a pending worker command retains the selected tile and report without dimming or busy text");
                ulong pendingWorker = owner.Player.SubmissionCursor;
                Click(worked.Value);
                Require(owner.Player.SubmissionCursor == pendingWorker, "a pending worker change cannot be submitted twice");
                Tick(true);
                Require(cityPanel.WorkTile == selectedTile && cityPanel.AssigningWorkersIn is null,
                    "the prepared report opens on the assigned tile");
                Require(cityPanel.Controls.Values.OfType<Button>().Any(b => AutomationProperties.GetName(b)?.EndsWith(" · Entertainer", StringComparison.Ordinal) == true),
                    "removing the worker refreshes the city with an entertainer");
                ulong afterWorker = owner.Player.SubmissionCursor;
                Click(worked.Value); Tick(true);
                Require(owner.Player.SubmissionCursor == afterWorker, "detached worker callback cannot repeat a mutation");
                Click(cityPanel.Controls[worked.Key]); Tick(true);
                Require(!cityPanel.Controls.Values.OfType<Button>().Any(b => AutomationProperties.GetName(b)?.EndsWith(" · Entertainer", StringComparison.Ordinal) == true)
                    && ((Button)cityPanel.Controls[worked.Key]).Content is string restored && restored.StartsWith('✓'),
                    "reassigning the tile restores the worker and its yields");
                var staleRefresh = cityPanel.Controls["refresh"];
                ulong beforeDetails = owner.Player.SubmissionCursor;
                foreach (var (key, tab) in new[] { (Key.H, "happiness"), (Key.M, "support-map"), (Key.I, "units") })
                {
                    EnterCity(cityPanel, key: key);
                    Require(((TabItem)cityPanel.Controls[tab]).IsSelected && cityPanel.Controls["tile.20"].IsEffectivelyVisible,
                        $"city shortcut {key} switches detail without replacing the work map");
                }
                EnterCity(cityPanel, key: Key.V);
                Require(cityPanel.Viewing, "city shortcut V opens the panorama");
                EnterCity(cityPanel, key: Key.Right);
                EnterCity(cityPanel, key: Key.Space);
                Require(!cityPanel.Viewing && cityPanel.IsVisible && owner.Player.SubmissionCursor == beforeDetails,
                    "detail and panorama keys return without submitting a command");
                ((TabItem)Find(view, "city-management.production-tab")).IsSelected = true; Tick();
                Snapshot("production");
                EnterCity(cityPanel, KeyModifiers.Shift);
                Require(cityPanel.IsVisible, "modified Enter leaves city open");
                cityPanel.Controls["name"].Focus();
                EnterCity(cityPanel.Controls["name"]);
                Require(cityPanel.IsVisible, "rename editor owns Enter");
                cityPanel.Focus();
                EnterCity(cityPanel);
                Require(!cityPanel.IsVisible, "enabled unmodified Enter closes city");
                Click(Find(view, "single-player.options.game")); Tick();
                ((CheckBox)Find(view, "options.field.10")).IsChecked = false;
                Click(Find(view, "options.apply")); Tick();
                Click(Find(view, "single-player.city.manage")); Tick();
                EnterCity(cityPanel);
                Require(cityPanel.IsVisible, "disabled Enter leaves city open");
                EnterCity(cityPanel, key: Key.V);
                Require(!cityPanel.Viewing, "disabled city key preference leaves the work map in front");
                var managed = owner.Player.OwnCities().Records.Single();
                var production = owner.Player.ObserveCity(new(managed.Slot, managed.Token))!.City.Production;
                Click(Find(view, "city-management.close")); Tick();
                Require(!Find(view, "city-management.close").IsEffectivelyVisible, "closing city returns to map");
                ulong afterClose = owner.Player.SubmissionCursor;
                Click(staleRefresh); Tick();
                Require(owner.Player.SubmissionCursor == afterClose, "closed city rejects delayed refresh");
                bool hasUnit = units.SelectedIndex >= 0;
                Require((hotseat || !hasUnit) && Find(view, "single-player.move.0").IsEffectivelyEnabled == hasUnit
                    && Find(view, "single-player." + SinglePlayerSession.Found).IsEffectivelyEnabled == hasUnit
                    && Find(view, "single-player.locate").IsEffectivelyEnabled == hasUnit
                    && Find(view, "single-player.city.prepare").IsEffectivelyEnabled, "actions track the remaining unit and city selections after founding");
                if (!hotseat)
                {
                    Tick(true);
                    Require(view.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.StartsWith("End of turn", StringComparison.Ordinal) == true), "last settler returns to the end-of-turn wait after city management");
                }
                // P05 resource order, independently of the runtime adapter and registry.
                string[] menuOrder = [
                    "GAME 101 102 103 104 105 - 106 - 110 120 130 - 131 132 - 1f0 1f1" + (hotseat ? " 1f2" : ""),
                    "KINGDOM 201 - 205 210 - 220",
                    "VIEW 301 302 - 310 311 - 320 321 322 324 - 327 328 330 340",
                    "ORDERS 401 410 411 412 413 - 417 418 41b 420 421 - 430 440 441 442 445 - 450 451 - 460 468 470 480 - 490",
                    "ADVISORS 507 500 - 501 502 503 - 504 505 506 - 508",
                    "WORLD 601 602 603 - 605 606",
                    "CHEAT 701 - 711 712 713 - 721 722 - 731 732 740 748 750 752 - 755 760 765 - 768 770",
                    "EDITOR 801 - 802 803 804 805 806 807 808 809",
                    "PEDIA 901 903 905 907 - 909 90b - 90d - 9f0"
                ];
                var groups = view.GetLogicalDescendants().OfType<Menu>().Single().Items.OfType<MenuItem>()
                    .Where(i => AutomationProperties.GetAutomationId(i)?.StartsWith("single-player.menu/classic.", StringComparison.Ordinal) == true).ToArray();
                Require(groups.Select(group => AutomationProperties.GetAutomationId(group)!.Split('.')[^1] + " " +
                    string.Join(" ", group.Items.Select(i => i is Separator ? "-" : AutomationProperties.GetAutomationId((MenuItem)i!)!.Split('/')[^1])))
                    .SequenceEqual(menuOrder), "bundled P05 menu groups, separators, fixed and session commands");
                // Read every underlined key from the actual headings and children.
                // Keep this ordered expectation independent of the caption adapter.
                static string AccessKeys(IEnumerable<MenuItem> items) => string.Concat(items.Select(i =>
                    i.Header is AccessText { ShowAccessKey: true, AccessKey: { Length: 1 } key } ? key : "?")).ToLowerInvariant();
                Require(AccessKeys(groups) == "gkvoawcep", "bundled group access keys");
                string[] mnemonics = [
                    "ogcmfusljwtrq" + (hotseat ? "h" : ""), "thcr", "mvioxsengatc", "brimoetkplugjfhysdawvn",
                    "chsdfatvu", "wtcds", "curhyeangtdmibkps", "saceitruv", "aiwugtcb"
                ];
                for (int i = 0; i < groups.Length; ++i)
                {
                    var actual = AccessKeys(groups[i].Items.OfType<MenuItem>());
                    Require(actual == mnemonics[i] && actual.Distinct().Count() == actual.Length,
                        $"bundled access keys for {menuOrder[i]} are missing, ambiguous or changed: {actual}");
                }
                var chat = groups.SelectMany(g => g.Items.OfType<MenuItem>()).Single(m =>
                    AutomationProperties.GetAutomationId(m) == "single-player.menu/classic.ADVISORS/507");
                Require(!chat.IsEnabled, "Chat is unavailable in local play");
                var observer = owner.Player!;
                var beforeChat = observer.ObserveSinglePlayer()!.Observation;
                EnterCity(view, KeyModifiers.Control, Key.C);
                Require(!dialog.IsVisible && ReferenceEquals(owner.Player, observer) &&
                    observer.ObserveSinglePlayer()!.Observation == beforeChat, "Ctrl+C does not submit a command or change local control");
                Snapshot("map");
                Click(Find(view, "single-player.advisors")); Tick();
                var advisors = view.GetLogicalDescendants().OfType<AdvisorView>().Single();
                Require(advisors.Report is not null, "prepared advisor opens after city management");
                string expectedProduction = $"{production.Name} · {production.Stock}/{production.Cost} shields · {ProductionDisplay.Turns(production.Turns)}";
                Require(advisors.VisibleRows.Single().Detail.Contains(expectedProduction, StringComparison.Ordinal) &&
                    advisors.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && t.Text == expectedProduction),
                    "City Status displays the city window's production and completion time");
                Snapshot("advisor");
                foreach (var (code, kind) in new[] { ("502", AdvisorKind.Military), ("504", AdvisorKind.Attitudes),
                    ("505", AdvisorKind.Trade), ("506", AdvisorKind.Science), ("508", AdvisorKind.Casualties), ("501", AdvisorKind.CityStatus) })
                {
                    ulong beforeSwitch = owner.Player.SubmissionCursor;
                    AdvisorMenu(code);
                    Require(advisors.Report?.Kind == kind && owner.Player.SubmissionCursor == beforeSwitch + 1 &&
                        !Find(view, "single-player.end").IsEnabled, "direct advisor switch prepares only " + kind);
                }
                AdvisorMenu("500");
                Require(!advisors.IsVisible && dialog.Council is not null, "the High Council replaces City Status");
                AdvisorMenu("503");
                Require(ForeignDisplay.Read(dialog.Model?.Spec) is not null, "the Foreign Minister replaces the High Council");
                AdvisorMenu("505");
                Require(advisors.Report?.Kind == AdvisorKind.Trade && !dialog.IsVisible, "Trade replaces the Foreign Minister");
                Click(advisors.Controls["close"]); Tick();
                MenuAction("encyclopedia"); Tick();
                var book = view.GetLogicalDescendants().OfType<EncyclopediaView>().Single();
                Require(book.IsVisible && book.HasBook && book.VisibleTopics.Count > (Selection?[2] == 'c' ? 200 : 250), "bundled Civilopedia covers all eligible rules and concepts");
                ((TextBox)book.Controls["search"]).Text = "Settlers"; Tick();
                ((ListBox)book.Controls["topics"]).SelectedIndex = 0; Tick();
                if (Selection?[2] == 'c') { Require(book.Page?.Description?.Contains("copper compass", StringComparison.Ordinal) == true, "Help opens the installed article"); }
                Require(book.Page is not null, "actual Civilopedia page renders owned prose and live facts"); Snapshot("encyclopedia");
                MenuAction(SinglePlayerSession.Quit); Tick();
                Require(dialog.IsVisible && dialog.Prompt == "Quit this game?" && !book.IsVisible,
                    "the quit prompt takes precedence over the Civilopedia");
                Click(dialog.Choices[0]); Tick();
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
                    Require(!((HotseatDesktopGame)owner).Game.CanChangeTimer && !Find(view, "single-player.timer").IsEnabled,
                        "non-host generated game does not offer the timer chooser");
                    MenuAction("password"); Tick();
                    var entry = (TextBox)Find(view, "hotseat.password");
                    var confirmation = (TextBox)Find(view, "hotseat.confirmation");
                    Require(!confirmation.IsUndoEnabled && confirmation.PasswordChar == entry.PasswordChar, "confirmation is masked and has no undo history");
                    entry.Text = "BundledFixture";
                    confirmation.Text = "bundledfixture";
                    Click(Find(view, "hotseat.continue")); Tick();
                    Require(string.IsNullOrEmpty(entry.Text) && string.IsNullOrEmpty(confirmation.Text) && !owner.CanSave,
                        "password mismatch clears both fields and stays private");
                    ((TextBox)Find(view, "hotseat.password")).Text = "BundledFixture";
                    ((TextBox)Find(view, "hotseat.confirmation")).Text = "BundledFixture";
                    Click(Find(view, "hotseat.continue")); Tick(); Click(Find(view, "hotseat.continue")); Tick();
                    Require(owner.Player is not null && owner.CanSave, "password change returns to the private game");
                }
                var command = (TextBox)Find(view, "single-player.command");
                command.Text = SinglePlayerSession.PrepareCity + " city=";
                Click(Find(view, "single-player.console.complete"));
                var rome = owner.Player!.OwnCities().Records.Single();
                Require(command.Text == SinglePlayerSession.PrepareCity + $" city={rome.Slot.Value}:{rome.Token.Value}",
                    "completion uses the current owner's city token");
                ulong beforeSubmit = owner.Player.SubmissionCursor;
                Click(Find(view, "single-player.submit"));
                ulong submitted = owner.Player.SubmissionCursor;
                Tick(true);
                Require(submitted > beforeSubmit && owner.Player.SubmissionCursor == submitted && owner.Player.ObserveCity(new(rome.Slot, rome.Token)) is not null,
                    "console prepares the live city exactly once");
                MenuAction("options.graphics"); Tick();
                ((CheckBox)Find(view, "options.field.3")).IsChecked = false;
                Click(Find(view, "options.apply")); Tick();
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
            string picked = Path.Combine(storage, prefix + (resume ? "ChosenResume" : "ChosenEntry") + ".oc2save");
            MenuAction("save-as");
            var pathBox = (TextBox)Find(view, "save-game.path");
            Require(Path.GetFileName(pathBox.Text!).StartsWith(prefix, StringComparison.Ordinal), "suggested native filename distinguishes the current mode");
            pathBox.Text = picked;
            Click(Find(view, "save-game.save")); Tick();
            Require(File.Exists(picked) && owner.Player!.SubmissionCursor == cursor && JsonSerializer.Serialize(dialog.Model?.Identity) == identity,
                "manual destination saves the unanswered private decision without submitting a choice");
            if (hotseat) _ = DesktopHotseatSaveCodec.Decode(File.ReadAllBytes(picked));
            else _ = DesktopNativeContentSaveCodec.Decode(File.ReadAllBytes(picked));
            Require(owner.SavePath == (resume ? Path.Combine(storage, prefix + "Loaded.oc2save") : generated),
                "manual save never changes the default destination");
            MenuAction("save"); Tick();
            Require(File.Exists(owner.SavePath) && dialog.IsVisible, "actual native Save retains the pending choice");
            CheckOtherMode();
            if (!resume && hotseat) File.Copy(owner.SavePath, pending, true);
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
            MenuAction("options.graphics"); Tick();
            Require(((CheckBox)Find(view, "options.field.3")).IsChecked == false,
                "Advance Civilopedia stays disabled through the pending command and cold restore");
            Click(Find(view, "options.cancel")); Tick();
            var result = new Evidence(promptText, identity, before, Audit(), JsonSerializer.Serialize(owner.Player.ObserveNotices()), cursor);
            if (resume) Require(result == expected, "cold completion matches uninterrupted world, RNG and private notices without repeated effects");
            else File.WriteAllText(evidencePath, JsonSerializer.Serialize(result));
            Snapshot(resume ? "restored-complete" : "complete");
            int turn = owner.Player.ObserveSinglePlayer()!.Turn;
            var original = owner.Player;
            var first = original.Identity;
            var seats = owner as HotseatDesktopGame;
            var outgoingTask = seats?.Game.Bind(ControllerKind.Automation);
            void CheckDetached(IPlayerClient task)
            {
                bool detached = false, concealed = false;
                try { task.TakeCityProductionEvents(); }
                catch (AccessException) { detached = true; }
                try { task.OwnCities(); }
                catch (AccessException) { concealed = true; }
                Require(detached && concealed, "outgoing automation loses production events and city observations");
            }
            var staleEnd = view.GetLogicalDescendants().OfType<Menu>().Single().Items.OfType<MenuItem>()
                .SelectMany(m => m.Items.OfType<MenuItem>()).Single(i => i.Tag as string == "end");
            var draft = (TextBox)Find(view, "single-player.command");
            draft.Clear();
            Click(Find(view, "single-player.console.previous"));
            Require(resume ? string.IsNullOrEmpty(draft.Text) : draft.Text!.StartsWith(SinglePlayerSession.PrepareCity, StringComparison.Ordinal),
                "console history stays local to the running binding");
            draft.Text = "private draft";
            void CheckProfile(IPlayerClient active, string name)
            {
                var cursor = active.SubmissionCursor;
                var play = active.ObserveSinglePlayer()!;
                MenuAction("profile"); Tick();
                var rows = (StackPanel)Find(view, "hotseat.roster");
                var text = ((TextBlock)Find(view, "hotseat.profile")).Text!;
                var names = rows.GetLogicalDescendants().OfType<TextBlock>().Select(t => t.Text!).ToArray();
                Require(rows.Children.Count >= 2 && names.Count(n => n == "Your turn") == 1 && names.Any(n => n.Contains(play.Ruler)) &&
                    text.Contains(play.Civilization) && text.Contains("Timer") && text.Contains("Production") && text.Contains("Barbarian activity"),
                    name + " profile includes public roster, current civilization, rules and settings");
                Require(!names.Append(text).Any(n => n.Contains("Fixture") || n.Contains("private draft")), "profile excludes passwords and private drafts");
                Snapshot((resume ? "resumed-" : "") + name);
                Click(Find(view, "hotseat.profile.close")); Tick();
                Require(TryFind(view, "hotseat.roster") is null && ReferenceEquals(owner.Player, active) && cursor == active.SubmissionCursor, "closing profile preserves player and command cursor");
            }
            if (hotseat)
            {
                CheckProfile(original, "profile-first");
                Click(Find(view, "single-player.find"));
            }
            MenuAction("end");
            for (int i = 0; i < 2000; ++i)
            {
                Tick(true);
                if (hotseat && owner.Player is null && TryFind(view, "hotseat.continue") is { IsEffectivelyVisible: true }) break;
                if (dialog.IsVisible) { Click(dialog.Choices[dialog.Model!.Spec.DefaultChoice ?? dialog.Model.Spec.Choices[0]]); continue; }
                if (!hotseat && owner.Player?.ObserveSinglePlayer() is { CanAct: true } next && next.Turn > turn && owner.CanSave) break;
            }
            if (hotseat)
            {
                Require(owner.Player is null && !dialog.IsVisible && owner.PrepareEncyclopediaPages() is null, "End turn conceals the outgoing hotseat player and reference view");
                Require(string.IsNullOrEmpty(draft.Text) && ((ListBox)Find(view, "single-player.find.locations")).ItemCount == 0 && ((ComboBox)Find(view, "single-player.cities")).ItemCount == 0
                    && view.GetLogicalDescendants().OfType<AdvisorView>().Single().Report is null, "handoff clears private drafts, cities and reports");
                try { _ = original.Identity; throw new InvalidOperationException("Outgoing binding is still valid"); }
                catch (AccessException) { }
                CheckDetached(outgoingTask!);
                bool blocked = false;
                try { seats!.Game.Bind(ControllerKind.Automation); }
                catch (InvalidOperationException) { blocked = true; }
                Require(blocked, "no automation binding before authentication");
                Snapshot(resume ? "restored-handoff" : "handoff");
                AdvanceSeat(false);
                Require(owner.Player is not null && owner.Player.Identity.Participant != first.Participant
                    && owner.Player.OwnCities().Records.All(c => c.Name != "Rome"), "second player receives a separate authenticated view");
                var incoming = owner.Player!;
                Click(Find(view, "single-player.console.previous"));
                Require(string.IsNullOrEmpty(draft.Text), "next player cannot recall prior console command");
                ulong beforeStale = incoming.SubmissionCursor;
                staleEnd.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Tick();
                Require(incoming.SubmissionCursor == beforeStale && ReferenceEquals(incoming, owner.Player), "queued previous-seat menu action cannot end the incoming turn");
                // N01 refreshes pending flags for other seats on a password change.
                MenuAction("password"); Tick();
                ((TextBox)Find(view, "hotseat.password")).Text = "SecondFixture";
                ((TextBox)Find(view, "hotseat.confirmation")).Text = "SecondFixture";
                Click(Find(view, "hotseat.continue")); Tick(); Click(Find(view, "hotseat.continue")); Tick();
                Require(owner.CanSave && ReferenceEquals(owner.Player, incoming), "second player sets a password at human input");
                CheckProfile(incoming, "profile-second");
                var secondTask = seats!.Game.Bind(ControllerKind.Automation);
                Require(secondTask.Identity.Participant == incoming.Identity.Participant
                    && secondTask.TakeCityProductionEvents() == CityProductionEvents.Empty
                    && secondTask.OwnCities().Records.All(city => city.Name != "Rome"), "new task has a separate event queue and seat observation");
                MenuAction("end");
                AdvanceSeat(true);
                CheckDetached(secondTask);
                CheckDetached(outgoingTask!);
                if (resume)
                    Require(owner.Player is null && !owner.CanSave && !dialog.IsVisible, "cancelling the return password keeps private input concealed");
                else
                {
                    Require(owner.Player?.Identity.Participant == first.Participant && owner.Player.OwnCities().Records.Single().Name == "Rome"
                        && owner.Player.ObserveSinglePlayer()!.Turn > turn, "password-protected return restores the first player's city next turn");
                    var returnedTask = seats.Game.Bind(ControllerKind.Automation);
                    Require(returnedTask.Identity.Participant == first.Participant && returnedTask.OwnCities().Records.Single().Name == "Rome"
                        && returnedTask.TakeCityProductionEvents() == CityProductionEvents.Empty, "return requires a fresh authorized subscription");
                    Click(Find(view, "single-player.options.graphics")); Tick();
                    Require(Find(view, "options.apply") is Button { Content: "Save graphics", IsDefault: true }
                        && Find(view, "options.field.3") is CheckBox
                        && !view.GetLogicalDescendants().OfType<CheckBox>().Any(c => c.Content as string == "Play herald animations"),
                        "selected native graphics form binds actions and fields without submitting");
                    Click(Find(view, "options.cancel")); Tick();
                    Click(Find(view, "single-player.options.multiplayer")); Tick();
                    var originalMovement = ((CheckBox)Find(view, "options.field.3")).IsChecked;
                    ((CheckBox)Find(view, "options.field.3")).IsChecked = !originalMovement;
                    Click(Find(view, "options.cancel")); Tick();
                    Click(Find(view, "single-player.options.multiplayer")); Tick();
                    Require(((CheckBox)Find(view, "options.field.3")).IsChecked == originalMovement, "cancellation discards the pending movement change");
                    ((CheckBox)Find(view, "options.field.2")).IsChecked = true;
                    ((CheckBox)Find(view, "options.field.3")).IsChecked = true;
                    Click(Find(view, "options.apply")); Tick();
                    Require(seats.Game.Preferences.Multiplayer.DoubleMovement && seats.Game.Preferences.Multiplayer.DoubleProduction,
                        "local options install double movement and production");
                    Click(Find(view, "single-player.join")); Tick();
                    Require(owner.Player is null && !owner.CanSave && !dialog.IsVisible, "join conceals the current seat");
                    CheckDetached(returnedTask);
                    var picker = (ComboBox)Find(view, "hotseat.join");
                    Require(picker.SelectedIndex >= 0 && picker.Items.Cast<ComboBoxItem>().Count(i => !i.IsEnabled) == 2,
                        "join offers only computer civilizations");
                    var stalePick = Find(view, "hotseat.continue");
                    Click(stalePick); Tick();
                    Require(Find(view, "hotseat.continue") is Button { Content: "Use this name", IsDefault: true }
                        && ((TextBox)Find(view, "hotseat.join")).Text == seats.Game.PendingJoin!.Name,
                        "authored name form inherits the name without submitting");
                    ((TextBox)Find(view, "hotseat.join")).Text = "New Leader";
                    Click(Find(view, "hotseat.continue")); Tick();
                    Click(Find(view, "hotseat.cancel")); Tick();
                    Click(stalePick); Tick();
                    Require(seats.Game.PendingJoin!.Options!.Any(c => c.Enabled && c.Leader == "New Leader"),
                        "gender cancellation releases the claim but keeps the name and ignores the stale picker");
                    Click(Find(view, "hotseat.continue")); Tick();
                    Click(Find(view, "hotseat.continue")); Tick();
                    ((ComboBox)Find(view, "hotseat.join")).SelectedIndex = 1;
                    Click(Find(view, "hotseat.continue")); Tick();
                    Click(Find(view, "hotseat.continue")); Tick();
                    ((TextBox)Find(view, "hotseat.password")).Text = "BundledFixture";
                    Click(Find(view, "hotseat.continue")); Tick();
                    Require(owner.Player!.Identity.Participant == first.Participant && owner.CanSave,
                        "successful join returns to the original actor");
                    MenuAction("save"); Tick();
                    CheckOtherMode();
                    MenuAction("end");
                    for (int i = 0; i < 300 && TryFind(view, "hotseat.continue") is not { IsEffectivelyVisible: true }; ++i)
                    {
                        Tick(true);
                        if (dialog.IsVisible) Click(dialog.Choices[dialog.Model!.Spec.DefaultChoice ?? dialog.Model.Spec.Choices[0]]);
                    }
                    var late = Find(view, "hotseat.continue");
                    Require(owner.Player is null && !owner.CanSave && late.IsEffectivelyVisible, "quit while waiting for the next player");
                    window.Closed += (_, _) => owner.Dispose();
                    window.Close();
                    Click(late);
                    Require(owner.Stopped && owner.Player is null && !owner.CanSave && owner.PrepareEncyclopediaPages() is null,
                        "a delayed confirmation after shutdown cannot install another seat");
                }

                void AdvanceSeat(bool returning)
                {
                    bool cancelled = false, prompted = false;
                    for (int i = 0; i < 300; ++i)
                    {
                        Tick(true);
                        if (owner.Stopped) break;
                        if (TryFind(view, "hotseat.continue") is { IsEffectivelyVisible: true } gate)
                        {
                            if (TryFind(view, "hotseat.password") is TextBox password)
                            {
                                prompted = true;
                                if (returning && resume && TryFind(view, "hotseat.cancel") is { } cancel)
                                {
                                    password.Text = "discarded";
                                    Click(cancel); cancelled = true;
                                    Require(string.IsNullOrEmpty(password.Text), "password cancellation clears the detached input");
                                    Click(gate);
                                    continue;
                                }
                                password.Text = "BundledFixture";
                            }
                            Click(gate);
                            continue;
                        }
                        if (dialog.IsVisible) { Click(dialog.Choices[dialog.Model!.Spec.DefaultChoice ?? dialog.Model.Spec.Choices[0]]); continue; }
                        if (owner.Player?.ObserveSinglePlayer()?.CanAct == true) break;
                    }
                    if (returning) Require(prompted, "returning player must authenticate after password flags refresh");
                    if (returning && resume) Require(cancelled && owner.Stopped, "cancelled handoff stops the owner");
                }
            }
            else
            {
                Require(owner.Player!.ObserveSinglePlayer()!.Turn > turn && owner.CanSave, "bundled game processes AI and city turns to the next human input");
                string turnPath = Path.Combine(storage, "next-turn.txt");
                if (resume) Require(File.ReadAllText(turnPath) == Audit(), "cold completion also matches the next full turn and both RNG streams");
                else File.WriteAllText(turnPath, Audit());
            }
            CheckOtherMode();
            Require(DesktopRuleSelection.IsScenarioContinuation(File.ReadAllBytes(automatic)), "real scenario autosave in shared storage");
            if (!resume) Require(DesktopRuleSelection.IsScenarioContinuation(File.ReadAllBytes(Path.Combine(storage, prefix + "Ca_Auto2.oc2save"))),
                "automatic rotation retains the previous slot");
            if (window.IsVisible) window.Close();

            void Tick(bool automatic = false) { for (int i = 0; i < 25; ++i) { view.Tick(automatic); Dispatcher.UIThread.RunJobs(); } }
            string Audit() => owner is SinglePlayerDesktopGame single ? FoundationSuite.BundledOwnerAudit(single.Game.CaptureNativeScenarioOwner())
                : FoundationSuite.BundledOwnerAudit(((HotseatDesktopGame)owner).CaptureNative().Engine);
            void Snapshot(string name)
            {
                view.Width = 1100; view.Height = 900; view.Measure(new(1100, 900)); view.Arrange(new(0, 0, 1100, 900)); view.UpdateLayout(); Dispatcher.UIThread.RunJobs();
                using var bitmap = new RenderTargetBitmap(new(1100, 900), new(96, 96)); bitmap.Render(window);
                bitmap.Save(Path.Combine(output, mode + "-" + name + ".png"), PngBitmapEncoderOptions.Default);
            }
            void AdvisorMenu(string code)
            {
                var item = view.GetLogicalDescendants().OfType<MenuItem>().Single(m =>
                    AutomationProperties.GetAutomationId(m) == "single-player.menu/classic.ADVISORS/" + code);
                Require(item.IsEnabled, "advisor menu item " + code + " is enabled");
                Click(item);
                Tick();
            }
            void MenuAction(string control)
            {
                var menu = view.GetLogicalDescendants().OfType<Menu>().Single();
                var candidates = menu.GetLogicalDescendants().OfType<MenuItem>().Where(i => i.Tag as string == control).ToArray();
                var item = candidates.FirstOrDefault(i => AutomationProperties.GetAutomationId(i)?.EndsWith("/" + control, StringComparison.Ordinal) == true) ?? candidates.Single();
                menu.Close(); menu.Open();
                foreach (var parent in item.GetLogicalAncestors().OfType<MenuItem>().Reverse()) parent.IsSubMenuOpen = true;
                Dispatcher.UIThread.RunJobs();
                Require(item.IsEnabled && item.IsEffectivelyVisible, "bundled menu action available: " + control);
                item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Dispatcher.UIThread.RunJobs(); menu.Close();
            }
        }
        File.WriteAllText(Path.Combine(output, autosave ? "autosave.json" : resume ? "resume.json" : "entry.json"), JsonSerializer.Serialize(new { checks, passed = true }));
        File.WriteAllText(Path.Combine(output, autosave ? "autosave.identity.json" : resume ? "resume.identity.json" : "entry.identity.json"), ApplicationIdentity.Read(typeof(DesktopBundledContentChecks).Assembly, typeof(FoundationSuite).Assembly, typeof(DesktopHost).Assembly));
        Console.WriteLine($"Bundled desktop {(autosave ? "autosave" : resume ? "cold resume" : "entry")} passed: {checks}");
    }
    private static Control? TryFind(Control root, string id) => DesktopMenuInput.Find(root, id) ?? root.GetLogicalDescendants().OfType<Control>().SingleOrDefault(c => AutomationProperties.GetAutomationId(c) == id);
    private static Control Find(Control root, string id) => TryFind(root, id) ?? throw new InvalidOperationException("Missing control " + id);
    private static void Click(Control control) { DesktopMenuInput.Invoke(control); }
}
