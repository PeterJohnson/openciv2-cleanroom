using System.Text;
using Avalonia.Automation;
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
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    // P05 Appendix B / required menu admission; S03 scenario preparation; S04 editor ownership.
    private static void ClassicEditorMenus(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        string home = Path.GetFullPath(Path.Combine(output, "classic-editor-menus"));
        if (Directory.Exists(home)) Directory.Delete(home, true);
        Directory.CreateDirectory(Path.Combine(home, "SCENARIO"));
        File.WriteAllText(Path.Combine(home, "MENU.TXT"), FoundationSuite.ClassicMenuFixture(), Encoding.Latin1);
        File.WriteAllText(Path.Combine(home, "HELP.TXT"), "@HELPEVENTS\r\nGeneral help\r\n\r\n\r\n@HELPTURN\r\nChoose a turn\r\n\r\n\r\n@HELPTEXT\r\nWrite a notice\r\n\r\n\r\n", Encoding.Latin1);
        var resources = ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", new(), home, home);
        File.Delete(Path.Combine(home, "MENU.TXT"));
        File.Delete(Path.Combine(home, "HELP.TXT"));
        FoundationSuite.WithScenarioModeOwner(home, (game, runtime) =>
        {
            using var content = new DesktopClassicGameplayContent(resources);
            var presentation = new SinglePlayerDesktopPresentation();
            using var painter = new MapPainter(atlas, fonts);
            using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No ordinary save"), "", presentation)
            { RuleAssetImporter = DesktopRuleAssetImporter.Bind(game, content) };
            owner.ConfigureClassicMenus(() => resources.Menus.Read());
            var mode = DesktopScenarioFolders.Bind(game);
            var events = DesktopEventEditor.Bind(game, content);
            var view = new SinglePlayerView(owner, presentation, painter, false, scenarioMode: mode,
                eventEditor: events, ruleEditor: DesktopAdvanceRuleEditor.Bind(game),
                improvementEditor: DesktopImprovementRuleEditor.Bind(game), unitRuleEditor: DesktopUnitRuleEditor.Bind(game),
                terrainRuleEditor: DesktopTerrainRuleEditor.Bind(game), tribeRuleEditor: DesktopTribeRuleEditor.Bind(game),
                cosmicRuleEditor: DesktopCosmicRuleEditor.Bind(game), choosePackagePath: () => Task.FromResult<string?>(null), packageWorkspace: new DesktopPackageWorkspace())
            { Background = Brushes.White };
            var window = new Window { Width = 1100, Height = 950, Content = view };
            window.Show(); view.Activate(); Dispatcher.UIThread.RunJobs();
            try
            {
                var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                Require(!editor.Controls.ContainsKey("export-package"), "classic owner without a standalone exporter hides package export");
                var menu = view.GetLogicalDescendants().OfType<Menu>().Single();
                var scope = (ComboBox)editor.Controls["scope"];
                Require(!Open(0x809).IsEnabled, "classic editor requires scenario preparation");
                menu.Close();
                // The general editor must remain reachable even when classic entries map to it.
                var more = menu.Items.OfType<MenuItem>().Single(i => AutomationProperties.GetAutomationId(i) == "single-player.menu/group.additional");
                var general = more.Items.OfType<MenuItem>().SelectMany(i => i.Items.OfType<MenuItem>())
                    .Single(i => AutomationProperties.GetAutomationId(i)!.EndsWith("/editor", StringComparison.Ordinal));
                menu.Open(); more.IsSubMenuOpen = true; ClickMenu(general);
                Require(editor.IsVisible && !game.Editor.Status.Enabled, "supplemental editor opens without enabling editing");
                Press("close"); ClickMenu(Open(0x801)); Press("scenario-mode.confirm");
                Require(!runtime.World.Globals.Status.Scenario, "accepted preparation still needs a scenario folder");
                ((TextBox)editor.Controls["scenario-mode.name"]).Text = "MENUS"; Press("scenario-mode.create"); Press("close");
                Require(mode.Inspect() is { Scenario: true, Editing: true } prepared && prepared.Directory != prepared.Home,
                    "actual scenario controls establish menu prerequisites");
                var absent = new WorldEditorView(game.Editor, () => { }, () => { }, _ => { }, scenarioModeEditor: mode);
                Require(Enum.GetValues<DesktopEditorSection>().All(section => !absent.CanOpenClassicSection(section)),
                    "missing editor capabilities remain unavailable even in an admitted scenario");
                Require(Open(0x801).IsEnabled, "prepared scenario retains its mode toggle"); menu.Close();
                byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                var random = runtime.GameplayRandom.Capture(); var presentationRandom = runtime.PresentationRandom.Capture();
                string[] names = ["Technology rules", "City graphics", "Cosmic rules", "Improvement and wonder rules", "Terrain rules", "Tribe rules", "Unit rules", "Events"];
                for (int i = 0; i < names.Length; ++i)
                {
                    var item = Open(0x802 + i);
                    Require(item.IsEnabled && ((TextBlock)item.Header!).Text == $"EDITOR row {i + 2}\tCtrl+Shift+{i + 1}  (file shows Ctrl+Q)", "captured label and admitted command " + names[i]);
                    ClickMenu(item); ClickMenu(item);
                    Require(editor.IsVisible && Equals(scope.SelectedItem, names[i]) && !editor.ContentSessionOpen,
                        "exact editor destination without implicit Begin " + names[i]);
                    Require(!Open(0x802).IsEnabled, "another editor cannot replace the visible editor"); menu.Close();
                    Press("close");
                }
                Require(before.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                    && random == runtime.GameplayRandom.Capture() && presentationRandom == runtime.PresentationRandom.Capture(),
                    "menu navigation and duplicate clicks preserve world and random streams");
                var stale = Open(0x809);
                Require(game.Editor.Apply(new(WorldEditKind.ToggleMode)).Accepted, "disable editing after menu opened");
                ClickMenu(stale);
                Require(!editor.IsVisible && !Open(0x809).IsEnabled, "stale menu click rechecks editing admission"); menu.Close();
                Require(game.Editor.Apply(new(WorldEditKind.ToggleMode)).Accepted, "restore admitted editing mode");
                ClickMenu(Open(0x809)); Press("events.begin");
                Require(events.Inspect() is { Open: true } && editor.ContentSessionOpen && !game.Editor.Status.Available,
                    "routed event editor acquires the real content hold");
                Require(!Open(0x804).IsEnabled, "active content session blocks a second editor"); menu.Close();
                var eventPanel = view.GetLogicalDescendants().OfType<EventEditorPanel>().Single();
                var help = (TextBlock)eventPanel.Controls["help"];
                Press("events.context-help");
                Require(help.Text == "General help", "captured general help before selection");
                Press("events.action-help");
                Require(help.Text == "Write a notice", "captured action help");
                ((ComboBox)eventPanel.Controls["trigger-kind"]).SelectedIndex = 2; Press("events.add-trigger");
                ((TextBox)eventPanel.Controls["turn"]).Text = "77";
                Press("events.draft-help");
                Require(help.Text == "Choose a turn" && ((TextBox)eventPanel.Controls["turn"]).Text == "77",
                    "trigger help preserves the open draft");
                Press("events.apply"); Press("events.finish");
                string destination = Path.Combine(home, "SCENARIO", "MENUS", "EVENTS.TXT");
                Require(File.Exists(destination) && File.ReadAllText(destination).Contains("turn=77", StringComparison.Ordinal)
                    && runtime.World.Events.Collection.Count == 1 && !editor.ContentSessionOpen,
                    "classic menu authoring exports to the prepared scenario and releases its hold");
                view.Measure(new(1100, 950)); view.Arrange(new(0, 0, 1100, 950)); Dispatcher.UIThread.RunJobs();
                using (var bitmap = new RenderTargetBitmap(new(1100, 950), new(96, 96)))
                { bitmap.Render(view); bitmap.Save(Path.Combine(home, "events-from-menu.png"), PngBitmapEncoderOptions.Default); }
                Press("close");
                var pending = game.Player.Submit(new(SinglePlayerSession.EditRates, new([])));
                for (int i = 0; i < 10000 && pending.Interaction is null && !pending.Status.Terminal(); ++i)
                { game.AdvanceOne(); pending = game.Player.Result(pending.Correlation.Command)!; }
                view.Tick(false);
                Require(pending.Interaction is not null && !Open(0x809).IsEnabled, "pending player response blocks classic editor admission");
                ClickMenu(Open(0x809));
                Require(!editor.IsVisible && game.Player.Result(pending.Correlation.Command)!.Interaction?.Id == pending.Interaction!.Id,
                    "disabled editor preserves the unanswered player choice");

                MenuItem Open(int command)
                {
                    menu.Close(); menu.Open();
                    var group = menu.Items.OfType<MenuItem>().Single(i => AutomationProperties.GetAutomationId(i) == "single-player.menu/classic.EDITOR");
                    group.IsSubMenuOpen = true; Dispatcher.UIThread.RunJobs();
                    return group.Items.OfType<MenuItem>().Single(i => AutomationProperties.GetAutomationId(i) == "single-player.menu/classic.EDITOR/" + command.ToString("x"));
                }
                void Press(string key)
                {
                    var button = (Button)editor.Controls[key];
                    Require(button.IsEffectivelyEnabled, "enabled editor control " + key);
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
                }
            }
            finally { window.Close(); }
        });
        void Require(bool condition, string message)
        { if (!condition) throw new InvalidOperationException(message); checks.Add("classic-editor-menu: " + message); }
        static void ClickMenu(MenuItem item)
        { item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Dispatcher.UIThread.RunJobs(); }
    }
}
