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
using OpenCiv2.Core;
using OpenCiv2.Core.Units;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO.Native;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;

internal static partial class DesktopEditorChecks
{
    // P05 Appendix B and S03. Authored actual-control regressions, not original-game observations.
    private static void ClassicWorldMenus(AssetAtlas atlas, PinnedFonts fonts, string output, List<string> checks)
    {
        string home = Path.GetFullPath(Path.Combine(output, "classic-world-menus"));
        if (Directory.Exists(home)) { Directory.Delete(home, true); }
        Directory.CreateDirectory(Path.Combine(home, "SCENARIO"));
        File.WriteAllText(Path.Combine(home, "MENU.TXT"), FoundationSuite.ClassicMenuFixture(), Encoding.Latin1);
        var resources = ClassicGameplayResources.Capture(new(home), new(home, home, home), "GAME", new(), home, home);
        File.Delete(Path.Combine(home, "MENU.TXT"));
        FoundationSuite.WithScenarioModeOwner(home, (game, runtime) =>
        {
            var settler = game.Player.OwnUnits().Records.First(u => u.Type.Value == 0);
            var founding = game.Player.Submit(new(SinglePlayerSession.Found, new([new("unit", new CommandValue.Unit(new(settler.Slot, settler.Token)))])));
            for (int i = 0; i < 100000 && !founding.Status.Terminal(); ++i)
            {
                if (founding.Interaction is { } ask)
                {
                    int reply = ask.Spec.TextInput?.SubmitChoice ?? ask.Spec.DefaultChoice ?? ask.Spec.Choices[0];
                    if (ask.Spec.TextInput is { } text) { game.Player.Reply(ask.Id, reply, text.InitialText); }
                    else { game.Player.Reply(ask.Id, reply); }
                }
                game.AdvanceOne(); founding = game.Player.Result(founding.Correlation.Command)!;
            }
            Require(founding.Status == CommandStatus.Completed, "fixture city founded through the player command");
            var city = game.Player.OwnCities().Records.Single();
            var creation = new UnitCreation(runtime.World, runtime.Process, new(runtime.World, new(100000, 128)), new CreationEffects());
            _ = creation.Create(new(0), game.Player.Identity.Observer, city.Position);
            var presentation = new SinglePlayerDesktopPresentation { Cursor = city.Position };
            using var painter = new MapPainter(atlas, fonts);
            using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No ordinary save"), "", presentation);
            owner.ConfigureClassicMenus(() => resources.Menus.Read());
            TaskCompletionSource<string?>? picker = null; int pickers = 0, writes = 0;
            var view = new SinglePlayerView(owner, presentation, painter, false, scenarioMode: DesktopScenarioFolders.Bind(game),
                chooseScenarioPath: () => { ++pickers; picker = new(); return picker.Task; },
                exportScenario: path => { ++writes; return game.ExportScenario(path, new ClassicStorage(home)); })
            { Background = Brushes.White };
            var window = new Window { Width = 1100, Height = 950, Content = view };
            window.Show(); view.Activate(); Dispatcher.UIThread.RunJobs();
            try
            {
                var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                var menu = view.GetLogicalDescendants().OfType<Menu>().Single();
                Require(!Open(0x752).IsEnabled && Open(0x701).IsEnabled, "toggle available before editing, money unavailable");
                Click(Open(0x701));
                Require(editor.Confirming && !editor.Controls["scope"].IsEffectivelyVisible, "classic toggle asks only for first-use confirmation");
                Press("decline");
                Require(!editor.IsVisible, "declining returns to play");
                Require(!game.Editor.Status.Enabled && !game.Editor.Status.EverCheated, "declined classic toggle preserves cheat flags");
                runtime.World.Multiplayer.Passwords.Present[0] = true;
                Click(Open(0x701));
                Require(editor.IsVisible && !editor.Controls["mode"].IsEnabled && !editor.Controls["confirm"].IsEffectivelyVisible
                    && !game.Editor.Status.EverCheated && editor.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains("1 civilization password is set", StringComparison.Ordinal) == true),
                    "password-blocked toggle opens the notice without confirmation or effects");
                Press("close"); runtime.World.Multiplayer.Passwords.Present[0] = false;
                Click(Open(0x701)); Press("confirm");
                if (game.Editor.Status.Scenario)
                {
                    Require(editor.IsVisible && ((TextBlock)editor.Controls["state"]).Text!.Contains("intended challenge", StringComparison.Ordinal), "scenario publishes warning after confirmation");
                    Press("close");
                }
                Require(!editor.IsVisible, "accepted cheat mode returns to play");
                Require(game.Editor.Status is { Enabled: true, EverCheated: true }, "classic toggle accepts existing confirmation");
                var absent = new WorldEditorView(game.Editor, () => { }, () => { }, _ => { });
                Require(!absent.CanOpenClassicAction(DesktopWorldEditorAction.SaveScenario, city.Position)
                    && !absent.CanOpenClassicAction(DesktopWorldEditorAction.ScenarioMode, city.Position), "missing folder and export capabilities remain unavailable");
                byte[] before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                var random = runtime.GameplayRandom.Capture(); var visualRandom = runtime.PresentationRandom.Capture();
                (int Command, string Scope, string Control)[] routes =
                [
                    (0x711, "Create units", "creation.type"),
                    (0x712, "Human control and map view", "control.roster"),
                    (0x713, "Human control and map view", "control.roster"),
                    (0x721, "Civilizations and turn", "civilization.value"),
                    (0x722, "Destroy units or civilization", "destruction.roster"),
                    (0x731, "Technologies and research", "technology.complete-research"),
                    (0x732, "Technologies and research", "technology.apply"),
                    (0x740, "Civilizations and turn", "civilization.government"),
                    (0x748, "Terrain and features", "terrain.apply"),
                    (0x752, "Civilizations and turn", "civilization.value"),
                    (0x755, "Tile objects", "operation"),
                    (0x760, "Tile objects", "operation"),
                    (0x765, "Civilizations and turn", "civilization.operation"),
                    (0x768, "Scenario parameters", "scenario.apply")
                ];
                foreach (var (command, scope, control) in routes)
                {
                    var item = Open(command);
                    Require(item.IsEnabled, "admitted classic command " + command.ToString("x"));
                    Click(item); Click(item);
                    Require(editor.IsVisible && Equals(((ComboBox)editor.Controls["scope"]).SelectedItem, scope)
                        && editor.Controls[control].IsEffectivelyVisible, "exact destination and visible action " + command.ToString("x"));
                    if (command is 0x712 or 0x713)
                    { Require(((ComboBox)editor.Controls["control.action"]).SelectedIndex == (command == 0x712 ? 1 : 0), "distinct reveal and human drafts"); }
                    if (command is 0x721 or 0x752)
                    { Require(Equals(((ComboBox)editor.Controls["civilization.operation"]).SelectedItem, command == 0x721 ? "Set world turn" : "Set treasury"), "distinct turn and treasury drafts"); }
                    if (command is 0x755 or 0x760)
                    { Require(Equals(((ComboBox)editor.Controls["operation"]).SelectedItem, command == 0x755 ? "Toggle veteran" : "Set city size"), "distinct unit and city targets on the same tile"); }
                    Require(!Open(0x701).IsEnabled, "visible editor prevents another classic action"); menu.Close();
                    Press("close");
                }
                Require(before.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && random == runtime.GameplayRandom.Capture()
                    && visualRandom == runtime.PresentationRandom.Capture(), "navigation and duplicate clicks preserve complete world and both RNG states");
                Click(Open(0x752)); ((TextBox)editor.Controls["civilization.value"]).Text = "1234"; Press("civilization.apply"); Press("close");
                Require(game.Editor.InspectCivilizations()!.Civilizations.Single(c => c.Slot == game.Player.Identity.Observer).Treasury == 1234,
                    "menu treasury draft applies to the human civilization");
                Click(Open(0x721)); ((TextBox)editor.Controls["civilization.value"]).Text = "37"; Press("civilization.apply"); Press("close");
                Require(game.Editor.InspectCivilizations()!.Turn == 37, "menu Year edits the turn through the existing calendar conversion");
                Click(Open(0x712)); var reveal = (ListBox)editor.Controls["control.roster"];
                reveal.SelectedIndex = reveal.Items.Cast<ListBoxItem>().ToList().FindIndex(item => Equals(item.Content, "Reveal all"));
                Press("control.apply");
                Require(!editor.IsVisible, "applying a map choice returns to play");
                Require(game.Editor.InspectControl()!.Revealed, "menu Reveal applies through the existing control port");
                var stale = Open(0x752);
                Require(game.Editor.Apply(new(WorldEditKind.ToggleMode)).Accepted, "disable editing after menu capture");
                Click(stale); Require(!editor.IsVisible, "stale classic Cheat entry rechecks mode before opening");
                Click(Open(0x701));
                Require(!editor.IsVisible, "remembered cheat state returns directly to play");
                Require(game.Editor.Status.Enabled, "previously cheated toggle needs no repeat confirmation");
                before = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                var export = Open(0x770); Click(export); Click(export);
                Require(pickers == 1 && !view.IsEnabled, "Save Scenario owns exactly one real asynchronous picker");
                picker!.SetResult(null); Dispatcher.UIThread.RunJobs();
                Require(view.IsEnabled && writes == 0 && before.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)), "cancelled menu export has no file or world effects");
                Press("close"); Click(Open(0x770));
                string scenario = Path.Combine(home, "MENU.SCN"); picker!.SetResult(scenario); Dispatcher.UIThread.RunJobs();
                Require(writes == 1 && File.Exists(scenario) && ClassicFiles.DecodeStoredSave(File.ReadAllBytes(scenario)).Events is null,
                    "menu Save Scenario writes a decodable classic SCN without saved events");
                view.Measure(new(1100, 950)); view.Arrange(new(0, 0, 1100, 950)); Dispatcher.UIThread.RunJobs();
                using (var bitmap = new RenderTargetBitmap(new(1100, 950), new(96, 96)))
                { bitmap.Render(view); bitmap.Save(Path.Combine(home, "scenario-from-cheat-menu.png"), PngBitmapEncoderOptions.Default); }
                Press("close");
                Click(Open(0x801)); Press("scenario-mode.cancel"); Press("close");
                Require(game.Editor.Status is { Enabled: true, EverCheated: true, Scenario: false }, "cancelled scenario folder keeps accepted editing flags");
                Click(Open(0x801)); ((TextBox)editor.Controls["scenario-mode.name"]).Text = "WORLD"; Press("scenario-mode.create"); Press("close");
                Require(game.Editor.Status.Scenario && File.Exists(Path.Combine(home, "SCENARIO", "WORLD", "WORLD.SCN")), "classic Scenario creates its folder and initial file");
                var scenarioToggle = Open(0x801); Click(scenarioToggle); Click(scenarioToggle); Press("close");
                Require(game.Editor.Status is { Enabled: true, EverCheated: true, Scenario: false }
                    && Directory.Exists(Path.Combine(home, "SCENARIO", "WORLD")), "duplicate Scenario toggle disables once and retains prior folder effects");
                for (int attempt = 0; attempt < 2; ++attempt)
                {
                    presentation.Cursor = city.Position;
                    Require(runtime.World.Entities.Units.Scanned.ToArray().Any(u => u.Token.Occupied && u.Position == city.Position)
                        == (attempt == 0), "menu stack fixture occupied, then empty");
                    var destroy = Open(0x750);
                    Require(destroy.IsEnabled, "menu permits stack deletion on the cursor");
                    Click(destroy);
                    Require(!editor.IsVisible, "menu stack deletion bypasses the supplementary editor confirmation");
                    for (int i = 0; i < 10; ++i) { view.Tick(false); }
                    Require(!runtime.World.Entities.Units.Scanned.ToArray().Any(u => u.Token.Occupied && u.Position == city.Position)
                        && view.Snapshot().Contains("unit.focus.completed", StringComparison.Ordinal),
                        "menu deletion clears the entire stack and refocuses even for an empty tile");
                }
                var pending = game.Player.Submit(new(SinglePlayerSession.EditRates, new([])));
                for (int i = 0; i < 10000 && pending.Interaction is null && !pending.Status.Terminal(); ++i)
                { game.AdvanceOne(); pending = game.Player.Result(pending.Correlation.Command)!; }
                view.Tick(false);
                Require(pending.Interaction is not null && !Open(0x701).IsEnabled && !Open(0x801).IsEnabled && !Open(0x752).IsEnabled,
                    "pending response blocks both toggles and ordinary Cheat commands");
                Click(Open(0x701)); Require(!editor.IsVisible && game.Player.Result(pending.Correlation.Command)!.Interaction?.Id == pending.Interaction!.Id,
                    "disabled toggle cannot consume the pending player response");

                MenuItem Open(int command)
                {
                    menu.Close(); menu.Open(); string section = command == 0x801 ? "EDITOR" : "CHEAT";
                    var group = menu.Items.OfType<MenuItem>().Single(i => AutomationProperties.GetAutomationId(i) == "single-player.menu/classic." + section);
                    group.IsSubMenuOpen = true; Dispatcher.UIThread.RunJobs();
                    return group.Items.OfType<MenuItem>().Single(i => AutomationProperties.GetAutomationId(i) == "single-player.menu/classic." + section + "/" + command.ToString("x"));
                }
                void Press(string key)
                {
                    var button = (Button)editor.Controls[key];
                    Require(button.IsEffectivelyEnabled && button.IsEffectivelyVisible, "available control " + key);
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Dispatcher.UIThread.RunJobs();
                }
            }
            finally { window.Close(); }
        });
        FoundationSuite.WithGovernmentOwner(false, false, (game, runtime, _) =>
        {
            Require(game.Editor.Apply(new(WorldEditKind.ToggleMode, 1)).Accepted, "enable menu deletion fixture");
            using var recording = game.BeginNativeReplayRecording(new string('a', 64), new string('b', 64), new string('b', 64), compactAdvances: true);
            var point = Enumerable.Range(0, runtime.World.Map.Geometry.Area).Select(runtime.World.Map.Geometry.Coordinates)
                .First(p => !runtime.World.Entities.Units.Scanned.ToArray().Any(u => u.Token.Occupied && u.Position == p));
            var revision = game.Editor.InspectControl()!.Revision;
            var submitted = game.Editor.SubmitDestruction(new(revision, point, Refocus: true));
            Require(submitted.Status == CommandStatus.Pending && !game.Player.Commands().Any(c => c.Name.Contains("editor", StringComparison.Ordinal)),
                "menu deletion stays on the trusted editor port");
            var saved = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
            void Finish(SinglePlayerGame current)
            {
                var id = submitted.Correlation.Command;
                for (int i = 0; i < 1000 && !current.Player.Result(id)!.Status.Terminal(); ++i)
                { current.AdvanceOne(); }
                var receipt = current.Player.Result(id)!;
                Require(receipt.Status == CommandStatus.Completed && receipt.Committed.Count(e => e.Name == "unit.focus.completed") == 1,
                    "menu destruction refocuses once");
            }
            Finish(game);
            var world = NativeWorldCodec.Encode(runtime.World, runtime.Process);
            var document = NativeScenarioReplayCodec.Decode(NativeScenarioReplayCodec.Encode(recording.Capture()));
            FoundationSuite.WithRestoredNativeOwnerState(saved, (restored, target) =>
            {
                Finish(restored.Game);
                Require(world.AsSpan().SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process)), "restored menu destruction preserves focus");
            });
            FoundationSuite.WithReplayedNativeScenario(document, (_, target) =>
                Require(world.AsSpan().SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process)), "replayed menu destruction preserves focus"));
        });
        void Require(bool condition, string message)
        { if (!condition) { throw new InvalidOperationException(message); } checks.Add("classic-world-menu: " + message); }
        static void Click(MenuItem item) { item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Dispatcher.UIThread.RunJobs(); }
    }
}
