using System.Text;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.App.Map;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Core.State;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.IO.Native;
using OpenCiv2.MapRendering;
using OpenCiv2.Platform.Native;
using OpenCiv2.Session;
using OpenCiv2.ViewModels;

internal static partial class DesktopAdvisorChecks
{
    private static int ClassicMenuActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        FoundationSuite.WithOrdinaryOwner((game, runtime) =>
        {
            var labels = runtime.Process.Rules.Labels.Entries;
            while (labels.Count < 432) labels.Add(null);
            labels[420] = "January"; labels[431] = "December"; labels[430] = "November";
            runtime.World.Globals.Status.Scenario = true;
            runtime.World.Scenario.YearIncrement = -1;
            foreach (var (year, stem) in new[] { (-13, "1november"), (0, "0january"), (12, "1january") })
            {
                runtime.World.Globals.Year = (short)year;
                Require(((ILocalOptions)game).ReadSaveDetails(game.Player)?.FileStem == stem, "F06 monthly save suggestion " + stem);
            }
        });
        string source = Path.Combine(Path.GetFullPath(output), "classic-menu-source");
        string saves = Path.Combine(Path.GetFullPath(output), "classic-menu-saves");
        Directory.CreateDirectory(source); Directory.CreateDirectory(saves);
        File.WriteAllText(Path.Combine(source, "MENU.FRE"), FoundationSuite.ClassicMenuFixture()
            .Replace("_GAME café", "&GAME café")
            .Replace("ADVISORS row 3\tCtrl+Q", "&City status|F1")
            .Replace("ORDERS row 2\tCtrl+Q", "Build road|r")
            .Replace("GAME row 1\t", "Game && &Options\t"), Encoding.Latin1);
        File.WriteAllText(Path.Combine(source, "DESCRIBE.FRE"), ClassicInformationDescribe, Encoding.Latin1);
        File.WriteAllText(Path.Combine(source, "PEDIA.FRE"), DesktopEncyclopediaFixture.Pedia, Encoding.Latin1);
        File.WriteAllText(Path.Combine(source, "HERALD.FRE"), "@HERALDWARNING\r\nAvis personnalisé\r\n\r\nSans animation\r\nAvec animation\r\n\r\n", Encoding.Latin1);
        var resources = ClassicGameplayResources.Capture(new(source), new(source, source, source, "FRE"), "GAME", new(), source, source);
        Directory.Delete(source, true);
        foreach (var (monthly, year, expected) in new[] {
            (false, -13, "13 Before"), (false, 0, "0 After"), (false, 12, "12 After"),
            (true, -13, "Frost 1"), (true, 0, "Winter 0"), (true, 12, "Dawn 1") })
        {
            FoundationSuite.WithOrdinaryOwner((game, runtime) =>
            {
                var labels = runtime.Process.Rules.Labels.Entries;
                while (labels.Count < 432) labels.Add(null);
                labels[0] = "Before"; labels[1] = "After";
                labels[420] = "Dawn"; labels[430] = "Frost"; labels[431] = "Winter";
                runtime.World.Globals.Status.Scenario = true;
                runtime.World.Scenario.YearIncrement = (short)(monthly ? -1 : 1);
                runtime.World.Globals.Year = (short)year;
                runtime.Publish();
                var presentation = new SinglePlayerDesktopPresentation();
                using var content = new DesktopClassicGameplayContent(resources);
                string path = Path.Combine(saves, "date.oc2save");
                using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException(), path, presentation);
                DesktopSinglePlayerPersistence.Attach(owner, presentation, content, false, path, new ClassicStorage(saves), primary: true);
                using var painter = new MapPainter(atlas, fonts);
                var view = new SinglePlayerView(owner, presentation, painter, false, saveExists: File.Exists);
                var window = new Window { Width = monthly ? 800 : 1200, Height = monthly ? 600 : 850, Content = view };
                window.Show();
                try
                {
                    view.Activate(); Dispatcher.UIThread.RunJobs();
                    bool Visible(Control parent, string text) => parent.GetLogicalDescendants().OfType<TextBlock>()
                        .Any(block => block.IsEffectivelyVisible && block.Text?.Contains(text, StringComparison.Ordinal) == true);
                    var status = view.GetLogicalDescendants().OfType<OpenCiv2.App.TurnStatus>().Single();
                    Require(Visible(status, " · " + expected), "Turn date " + expected);
                    var history = new PowerHistoryView();
                    history.Show(new(1, 1, new([new PowerHistoryDate(1, year)]), new([])) { Monthly = monthly },
                        view.GetLogicalDescendants().OfType<InteractionDialogView>().Single().CalendarDate);
                    Require(history.Children.OfType<Expander>().Single().Content is TextBlock values &&
                        values.Text!.Contains("1 · " + expected + " · "), "History date " + expected);
                    ClickMenuItem(OpenClassicMenu(view, "GAME", 0x110)); Dispatcher.UIThread.RunJobs();
                    Require(Visible(view, expected + "  ·  "), "Save date " + expected);
                    Click(view.GetLogicalDescendants().OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "save-game.cancel"));
                    Dispatcher.UIThread.RunJobs();
                    var report = view.GetLogicalDescendants().OfType<AdvisorView>().Single();
                    ClickMenuItem(OpenClassicMenu(view, "ADVISORS", 0x502));
                    for (int i = 0; i < 1000 && report.Report is null; ++i) { view.Tick(false); Dispatcher.UIThread.RunJobs(); }
                    Require(report.Report?.Heading.DateText == expected && Visible(report, " · " + expected), "Report date " + expected);
                }
                finally { window.Close(); }
            });
        }
        FoundationSuite.WithOrdinaryOwner((game, runtime) =>
        {
            string path = Path.Combine(saves, "menu.oc2save");
            ulong now = 1000;
            var presentation = new SinglePlayerDesktopPresentation { MovementClock = () => now };
            // Drive the actual U02 completion binding independently of the optional
            // relocation slide. It must never need an operation or a live unit lookup.
            var completion = presentation.Create(runtime, () => throw new InvalidOperationException(),
                _ => throw new InvalidOperationException(), () => throw new InvalidOperationException()).Gameplay.Effects.Movement.Completion;
            int viewer = game.Player.Identity.Observer.Value;
            completion.PauseEnemyMovement(15);
            Require(presentation.HoldEnemyMovement(viewer), "normal enemy pause starts");
            now += 149;
            Require(presentation.HoldEnemyMovement(viewer), "15-tick pause remains active before its deadline");
            ++now;
            Require(!presentation.HoldEnemyMovement(viewer), "15-tick pause expires without another command");
            completion.PauseEnemyMovement(10);
            Require(!presentation.HoldEnemyMovement(viewer + 1) && !presentation.HoldEnemyMovement(viewer),
                "a different observer discards the pending pause");
            completion.PauseEnemyMovement(10);
            Require(presentation.HoldEnemyMovement(viewer), "unanimated pause starts");
            presentation.ClearPrivateView();
            Require(!presentation.HoldEnemyMovement(viewer), "concealment clears an active pause");
            using var content = new DesktopClassicGameplayContent(resources);
            using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No classic save"), path, presentation);
            DesktopSinglePlayerPersistence.Attach(owner, presentation, content, false, path, new ClassicStorage(saves), primary: true);
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false);
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show();
            try
            {
                SessionPanel? panel = null;
                view.AttachAutomation((_, current) => { panel = current; return null; }); view.Activate(); Dispatcher.UIThread.RunJobs();
                Require(BundledDesktopMenu.DisplayLabel(new(0x105, "Profile|F1")) == "Profile\tMenu only  (file shows F1)",
                    "an arbitrary suffix cannot register a missing shortcut");
                Require(BundledDesktopMenu.DisplayLabel(new(0x421, "Pillage|p")) == "Pillage\tP  (file shows p)",
                    "preserve the distinction between paradrop and pillage");
                Require(BundledDesktopMenu.DisplayLabel(new(0x502, "Defense")) == "Defense\tF2",
                    "show an omitted shortcut without changing the captured file");
                checks += ClassicInformationMenus(view, owner, runtime, presentation, output);
                var menu = view.GetLogicalDescendants().OfType<Menu>().Single();
                Require(menu.Items.Count == 10 && ((MenuItem)menu.Items[9]!).Header is AccessText { AccessKey: "M", ShowAccessKey: true, Text: "_More" }
                    && ((MenuItem)menu.Items[9]!).Bounds.Right <= menu.Bounds.Width,
                    "supplemental actions share one visible submenu after the nine classic groups");
                Require(((MenuItem)menu.Items[0]!).Header is AccessText { AccessKey: "G", ShowAccessKey: true, Text: "_GAME café" }, "classic group title survives captured language lookup");
                var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
                ulong cursor = game.Player.SubmissionCursor;
                Control Option(string id) => view.GetLogicalDescendants().OfType<Control>().Single(c => AutomationProperties.GetAutomationId(c) == "options." + id);
                foreach (int command in new[] { 0x101, 0x102, 0x103 })
                {
                    if (command == 0x101)
                    {
                        view.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.LeftAlt, KeyModifiers = KeyModifiers.Alt });
                        view.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.G, KeySymbol = "g", KeyModifiers = KeyModifiers.Alt });
                        view.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.LeftAlt });
                        Dispatcher.UIThread.RunJobs();
                        Require(((MenuItem)menu.Items[0]!).IsSubMenuOpen, "Alt+G opens the classic Game menu");
                    }
                    var item = command == 0x101 ? (MenuItem)((MenuItem)menu.Items[0]!).Items[0]! : OpenClassicMenu(view, "GAME", command);
                    Require(item.IsEnabled, "local options are available");
                    if (command == 0x101)
                    {
                        Require(item.Header is AccessText { AccessKey: "O", ShowAccessKey: true, Text: "Game & _Options\tCtrl+O  (file shows Ctrl+Q)" },
                            "classic menu shows mnemonic and literal ampersand while retaining the shortcut hint");
                        ((Control)window.FocusManager!.GetFocusedElement()!).RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.O, KeySymbol = "o" });
                        Dispatcher.UIThread.RunJobs();
                    }
                    else ClickMenuItem(item);
                    if (command == 0x102)
                    {
                        Require(!view.GetLogicalDescendants().OfType<CheckBox>().Any(c => AutomationProperties.GetAutomationId(c) == "options.field.2")
                            && !view.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains("Avis personnalisé", StringComparison.Ordinal) == true),
                            "legacy herald toggle and advisory stay hidden");
                    }
                    var box = (CheckBox)Option("field.0");
                    box.IsChecked = !box.IsChecked;
                    var stale = (Button)Option("apply");
                    Click((Button)Option("cancel"));
                    Click(stale);
                    Require(before.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)),
                        "cancel and queued apply leave configuration untouched");
                }
                var map = view.GetLogicalDescendants().OfType<MapControl>().Single();
                foreach (var (command, zoom) in new[] { (0x321, 1d), (0x310, 1.25), (0x311, 1d), (0x320, 3d), (0x322, 0.625), (0x324, 0.25), (0x321, 1d) })
                {
                    ClickMenuItem(OpenClassicMenu(view, "VIEW", command));
                    Require(Math.Abs(map.Camera.Zoom - zoom) < 0.0001, "classic VIEW uses the live camera");
                }
                foreach (bool shown in new[] { true, false })
                {
                    ClickMenuItem(OpenClassicMenu(view, "VIEW", 0x327));
                    ClickMenuItem(OpenClassicMenu(view, "VIEW", 0x330));
                    Require(map.Display.Grid == shown && map.Display.Bare && !map.IsEffectivelyEnabled, "classic VIEW holds terrain until dismissed");
                    Click(Find(view, "single-player.terrain.close"));
                    Require(!map.Display.Bare && map.IsEffectivelyEnabled && map.Display.Grid == shown, "terrain dismissal restores the ordinary map and retains grid");
                }
                ClickMenuItem(OpenClassicMenu(view, "VIEW", 0x340));
                Require(game.Player.SubmissionCursor == cursor && before.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                    && random == runtime.GameplayRandom.Capture(), "map controls preserve gameplay and submit no orders");
                foreach (int command in new[] { 0x101, 0x102, 0x103 })
                {
                    ClickMenuItem(OpenClassicMenu(view, "GAME", command));
                    if (command == 0x102)
                    {
                        Require(!view.GetLogicalDescendants().OfType<CheckBox>().Any(c => AutomationProperties.GetAutomationId(c) == "options.field.2")
                            && !view.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains("Avis personnalisé", StringComparison.Ordinal) == true),
                            "legacy herald toggle and advisory stay hidden");
                    }
                    var box = (CheckBox)Option("field.0");
                    box.IsChecked = !box.IsChecked;
                    if (command == 0x101)
                    {
                        ((CheckBox)Option("field.6")).IsChecked = true;
                        ((CheckBox)Option("field.9")).IsChecked = true;
                        ((CheckBox)Option("field.10")).IsChecked = false;
                    }
                    Click((Button)Option("apply"));
                    var live = runtime.World.Globals;
                    bool enabled = command == 0x101 ? live.GameOptions.Sound : command == 0x102 ? live.GameOptions.Throne : !live.MessageOptions.GrowthHalted;
                    Require(enabled == box.IsChecked && live.GameOptions == runtime.Process.OrdinaryPreferences.GameOptions
                        && (command != 0x103 || live.MessageOptions == runtime.Process.OrdinaryPreferences.DisabledMessages),
                        "F03 applies and remembers accepted controls");
                }
                ClickMenuItem(OpenClassicMenu(view, "VIEW", 0x328));
                Require(cursor == game.Player.SubmissionCursor, "arranging the primary map issues no gameplay command");
                ClickMenuItem(OpenClassicMenu(view, "VIEW", 0x302)); view.Tick(false);
                Require(!map.Display.FollowActive && runtime.World.MovementMode == MovementMode.View,
                    "view pieces enters inspection through the player session");
                ClickMenuItem(OpenClassicMenu(view, "VIEW", 0x301)); view.Tick(false);
                Require(map.Display.FollowActive && runtime.World.MovementMode == MovementMode.MoveUnits &&
                    game.Player.SubmissionCursor == cursor + 2, "move pieces uses U04 focus once");
                cursor = game.Player.SubmissionCursor;
                var rates = OpenClassicMenu(view, "KINGDOM", 0x201);
                Require(((TextBlock)rates.Header!).Text == "KINGDOM row 1\tT  (file shows Ctrl+Q)", "classic rows bind by ID, not their arbitrary labels or shortcut suffixes");
                ClickMenuItem(rates); ClickMenuItem(rates);
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                completion.PauseEnemyMovement(10);
                view.Tick(false);
                now += 99;
                view.Tick(false);
                Require(presentation.Slide is null && !dialog.IsVisible && owner.Busy,
                    "visible unanimated enemy movement holds the next queued command for 10 ticks");
                ++now;
                view.Tick(false);
                Require(dialog.IsVisible && game.Player.SubmissionCursor == cursor + 1, "classic tax command is accepted exactly once");
                int adjust = dialog.Model!.Spec.Options!.Single(o => o.Label == "Adjust tax").Value;
                Click(dialog.Choices[adjust]); view.Tick(false);
                var identity = dialog.Model!.Identity; string prompt = dialog.Prompt;
                Require(!OpenClassicMenu(view, "VIEW", 0x301).IsEnabled, "pending tax blocks unit focus");
                var busyZoom = OpenClassicMenu(view, "VIEW", 0x310);
                Require(!busyZoom.IsEnabled, "map commands respect the pending tax interaction");
                ClickMenuItem(busyZoom); menu.Close();
                Require(Math.Abs(map.Camera.Zoom - 1) < 0.0001, "busy map command is ignored");
                var save = OpenClassicMenu(view, "GAME", 0x110);
                Require(save.IsEnabled && ((TextBlock)save.Header!).Text == "GAME row 7\tCtrl+S  (file shows Ctrl+Q)", "separator rows do not shift Save's identity or label");
                var popup = TopLevel.GetTopLevel(save)!;
                using (var bitmap = new RenderTargetBitmap(new((int)Math.Ceiling(popup.Bounds.Width), (int)Math.Ceiling(popup.Bounds.Height)), new(96, 96)))
                { bitmap.Render(popup); bitmap.Save(Path.Combine(output, "classic-menu-game.png"), PngBitmapEncoderOptions.Default); }
                ClickMenuItem(save);
                Require(File.Exists(path) && dialog.Model!.Identity == identity, "classic menu Save uses production desktop persistence without answering the nested choice");
                byte[] image = File.ReadAllBytes(path);
                var archive = DesktopSinglePlayerSaveCodec.Decode(image);
                Require(archive.Resources.Menus.Read() == resources.Menus.Read(), "desktop save retains all classic menu inputs");
                var nextPresentation = new SinglePlayerDesktopPresentation();
                using var restored = DesktopSinglePlayerPersistence.Load(image, saves, nextPresentation, null, null, default, null, null)!;
                using var nextPainter = new MapPainter(atlas, fonts);
                var nextView = new SinglePlayerView(restored, nextPresentation, nextPainter, false);
                var nextWindow = new Window { Width = 1100, Height = 850, Content = nextView }; nextWindow.Show();
                try
                {
                    SessionPanel? nextPanel = null;
                    nextView.AttachAutomation((_, current) => { nextPanel = current; return null; }); nextView.Activate(); Dispatcher.UIThread.RunJobs();
                    var nextDialog = nextView.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                    Require(nextDialog.IsVisible && nextDialog.Prompt == prompt && nextDialog.Model!.Identity == identity, "production loader restores the exact private nested choice");
                    var nextSave = OpenClassicMenu(nextView, "GAME", 0x110);
                    Require(((TextBlock)nextSave.Header!).Text == "GAME row 7\tCtrl+S  (file shows Ctrl+Q)", "production loader restores classic labels without source files");
                    ClickMenuItem(nextSave);
                    Require(DesktopSinglePlayerSaveCodec.Decode(File.ReadAllBytes(restored.SavePath)).Resources.Menus.Read() == resources.Menus.Read(), "restored classic menu can resave its captured inputs");
                    using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
                    { bitmap.Render(nextView); bitmap.Save(Path.Combine(output, "classic-menu-restored.png"), PngBitmapEncoderOptions.Default); }
                    Click(dialog.Choices[3]); view.Tick(false); Click(nextDialog.Choices[3]); nextView.Tick(false);
                    int apply = dialog.Model!.Spec.Options!.Single(o => o.Label == "Apply rates").Value;
                    Click(dialog.Choices[apply]); view.Tick(false); Click(nextDialog.Choices[apply]); nextView.Tick(false);
                    Require(panel!.View.Command == nextPanel!.View.Command && panel.View.Command!.Status == CommandStatus.Completed, "classic menu command completes identically after production restoration");
                    Require(panel.View.Command!.Committed.Count(e => e.Name == "civilization.rates") == 1, "restoration publishes one rate effect");
                    FoundationSuite.WithRestoredOrdinaryOwner(restored.Game.CaptureNativeOwner(), (_, target) =>
                        Require(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                            && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture() && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(),
                            "classic menu completion preserves full world and both random streams"));
                    foreach (int command in new[] { 0x468, 0x480 })
                    {
                        ulong beforeOrder = game.Player.SubmissionCursor;
                        var order = OpenClassicMenu(view, "ORDERS", command);
                        Require(order.IsEnabled, "classic unit order available " + command);
                        ClickMenuItem(order); ClickMenuItem(order);
                        for (int i = 0; i < 200; ++i)
                        {
                            view.Tick(false);
                            if (panel.View.Command?.Status == CommandStatus.Completed) break;
                        }
                        Require(game.Player.SubmissionCursor == beforeOrder + 1 && panel.View.Command?.Status == CommandStatus.Completed,
                            "classic order accepted exactly once " + command + ": " + panel.View.Command?.Code);
                    }
                    // Inspect a revealed adjacent tile, cancel that selection, then issue a
                    // movement order through the restored view. Only the order can move the unit.
                    var nextMap = nextView.GetLogicalDescendants().OfType<MapControl>().Single();
                    var scene = nextMap.Scene!;
                    var mover = restored.Game.Player.OwnUnits().Records.First();
                    MapPoint[] steps = [new(1, -1), new(2, 0), new(1, 1), new(0, 2), new(-1, 1), new(-2, 0), new(-1, -1), new(0, -2)];
                    var destination = steps.Select((offset, index) => (index, point: new MapPoint(
                        mover.Position.X + offset.X, mover.Position.Y + offset.Y)))
                        .First(d => d.point.X >= 0 && d.point.X < scene.Map.Width && d.point.Y >= 0 && d.point.Y < scene.Map.Height
                            && scene.Tile(d.point).Terrain is < 10 && scene.Objects(d.point) is { Unit: null, City: null });
                    ulong priorMove = restored.Game.Player.SubmissionCursor;
                    nextMap.Select(new(destination.point, MapPickKind.Tile), notify: true);
                    Require(nextPresentation.Cursor == destination.point, "tile inspection updates the restored cursor");
                    nextMap.Select(null, notify: true);
                    Require(restored.Game.Player.SubmissionCursor == priorMove && restored.Game.Player.OwnUnits().Records.First() == mover,
                        "inspection and cancellation neither activate nor move");
                    var move = DesktopMenuInput.Require(nextView, "single-player.move." + destination.index);
                    Require(move.IsEffectivelyEnabled, "direction enabled for restored unit");
                    Require(((ILocalOptions)restored.Game).ReadOptions(restored.Game.Player) is
                    { Game.MouseGoTo: true, Game.EnterClosesCity: false, MovementMode: MovementMode.MoveUnits },
                        "native restore retains both input flags and Move pieces mode");
                    void MouseOption(bool enabled)
                    {
                        ClickMenuItem(OpenClassicMenu(nextView, "GAME", 0x101));
                        Control Field(string id) => nextView.GetLogicalDescendants().OfType<Control>()
                            .Single(c => AutomationProperties.GetAutomationId(c) == "options." + id);
                        ((CheckBox)Field("field.9")).IsChecked = enabled;
                        Click((Button)Field("apply"));
                        nextView.Tick(false);
                    }
                    using var pointer = new Pointer(313, PointerType.Mouse, true);
                    void Gesture(bool enabled, bool drag = false, bool cancel = false)
                    {
                        nextMap.Recenter(mover.Position);
                        var camera = nextMap.Camera;
                        var offset = steps[destination.index];
                        var at = nextMap.TranslatePoint(new(camera.ScreenX(mover.Position.X) + Math.Sign(offset.X) * 25 * camera.Zoom,
                            camera.ScreenY(mover.Position.Y) + Math.Sign(offset.Y) * 12 * camera.Zoom), nextWindow)!.Value;
                        nextMap.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, nextMap, pointer, nextWindow, at, 1,
                            new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.Other), KeyModifiers.None));
                        Require((nextMap.Cursor is not null) == enabled, "movement pointer follows accepted option " + enabled);
                        nextMap.RaiseEvent(new PointerPressedEventArgs(nextMap, pointer, nextWindow, at, 2,
                            new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.LeftButtonPressed), KeyModifiers.None, 1));
                        if (drag)
                        {
                            nextMap.RaiseEvent(new PointerEventArgs(InputElement.PointerMovedEvent, nextMap, pointer, nextWindow, at + new Vector(20, 0), 3,
                                new PointerPointProperties(RawInputModifiers.LeftMouseButton, PointerUpdateKind.Other), KeyModifiers.None));
                            Require(camera != nextMap.Camera, "drag pans the map");
                        }
                        if (cancel) nextMap.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Escape });
                        for (int i = 0; i < 2; ++i)
                            nextMap.RaiseEvent(new PointerReleasedEventArgs(nextMap, pointer, nextWindow, at, 4,
                                new PointerPointProperties(RawInputModifiers.None, PointerUpdateKind.LeftButtonReleased), KeyModifiers.None, MouseButton.Left));
                    }
                    Gesture(true, cancel: true);
                    MouseOption(false);
                    Gesture(false);
                    nextView.Tick(false);
                    Require(restored.Game.Player.OwnUnits().Records.First().Position == mover.Position && nextMap.Selection?.Position == nextPresentation.Cursor,
                        "disabled pointer retains ordinary picking");
                    MouseOption(true);
                    priorMove = restored.Game.Player.SubmissionCursor;
                    Gesture(true, drag: true);
                    Gesture(true, cancel: true);
                    Require(restored.Game.Player.SubmissionCursor == priorMove, "drag and Escape cancel directional movement");
                    Gesture(true);
                    for (int i = 0; i < 200; ++i)
                    {
                        nextView.Tick(false);
                        if (nextPanel.View.Command?.Status == CommandStatus.Completed) break;
                    }
                    Require(restored.Game.Player.SubmissionCursor == priorMove + 1 && restored.Game.Player.OwnUnits().Records.Any(u =>
                        u.Token == mover.Token && u.Slot == mover.Slot && u.Position == destination.point),
                        "one accepted movement reaches the inspected tile: " + nextPanel.View.Command?.Code);
                    Require(nextMap.CurrentFrame.Effects.Any(f => f.Effect.Kind == MapEffectKind.Move
                        && f.Effect.Milliseconds == 80 && f.Effect.To == destination.point), "fast slide uses the accepted move and restored speed");
                    ClickMenuItem(OpenClassicMenu(nextView, "PEDIA", 0x90b)); nextView.Tick(false);
                    var restoredBook = nextView.GetLogicalDescendants().OfType<EncyclopediaView>().Single();
                    Require(restoredBook.HasBook && restoredBook.SelectedCategory == OpenCiv2.Formats.Content.EncyclopediaKind.Terrain,
                        "restored captured classic menu opens its exact category without original files");
                }
                finally { nextWindow.Close(); }
            }
            finally { window.Close(); }
        });
        FoundationSuite.WithOrdinaryOwner((game, runtime) =>
        {
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", presentation);
            owner.ConfigureClassicMenus(() => resources.Menus.Read());
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false);
            var window = new Window { Width = 1100, Height = 850, Content = view };
            window.Show();
            try
            {
                SessionPanel? panel = null;
                view.AttachAutomation((_, current) => { panel = current; return null; });
                view.Activate();
                Dispatcher.UIThread.RunJobs();
                var map = view.GetLogicalDescendants().OfType<MapControl>().Single();
                var menu = view.GetLogicalDescendants().OfType<Menu>().Single();
                var report = view.GetLogicalDescendants().OfType<AdvisorView>().Single();
                var console = view.GetLogicalDescendants().OfType<TextBox>().Single(t => AutomationProperties.GetAutomationId(t) == "single-player.command");
                bool Press(Control target, Key key, string? symbol = null, KeyModifiers modifiers = KeyModifiers.None)
                {
                    var down = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeySymbol = symbol, KeyModifiers = modifiers };
                    target.RaiseEvent(down);
                    target.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = key });
                    Dispatcher.UIThread.RunJobs();
                    return down.Handled;
                }
                Require(OpenClassicMenu(view, "ADVISORS", 0x501).Header is AccessText { Text: "_City status\tF1" },
                    "classic pipe separates mnemonic caption and function key");
                menu.Close();
                ulong cursor = game.Player.SubmissionCursor;
                console.Focus();
                Press(console, Key.R, "r");
                Press(console, Key.F1);
                Require(game.Player.SubmissionCursor == cursor, "console owns its input");
                map.Focus();
                bool grid = map.Display.Grid;
                for (int repeat = 0; repeat < 2; ++repeat)
                    map.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.G, KeyModifiers = KeyModifiers.Control });
                map.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyUpEvent, Key = Key.G });
                Require(map.Display.Grid != grid, "holding Ctrl+G toggles grid only once");
                Press(map, Key.G, modifiers: KeyModifiers.Control);
                Require(map.Display.Grid == grid, "key release admits the next Ctrl+G");
                Press(map, Key.F1, modifiers: KeyModifiers.Shift);
                Require(game.Player.SubmissionCursor == cursor && !report.IsVisible, "Shift+F1 never falls through to City Status");
                Require(Press(map, Key.F1), "F1 handled on map");
                for (int i = 0; i < 1000 && report.Report is null; ++i) view.Tick(false);
                Require(report.Report?.Kind == AdvisorKind.CityStatus && game.Player.SubmissionCursor == cursor + 1,
                    "F1 prepares City Status once");
                cursor = game.Player.SubmissionCursor;
                Press(view, Key.R, "r");
                Require(game.Player.SubmissionCursor == cursor, "report owns keyboard input");
                Require(Press(report, Key.F2), "F2 handled in City Status");
                for (int i = 0; i < 1000 && report.Report?.Kind != AdvisorKind.Military; ++i) view.Tick(false);
                Require(report.Report?.Kind == AdvisorKind.Military && game.Player.SubmissionCursor == cursor + 1,
                    "F2 switches directly to Military once");
                Click((Button)report.Controls["close"]);
                view.Tick(false);
                ClickMenuItem(OpenClassicMenu(view, "VIEW", 0x302));
                view.Tick(false);
                cursor = game.Player.SubmissionCursor;
                Press(map, Key.R, "r");
                Require(game.Player.SubmissionCursor == cursor, "r is inactive while viewing terrain");
                ClickMenuItem(OpenClassicMenu(view, "VIEW", 0x301));
                view.Tick(false);
                var actor = panel!.View.SinglePlayer!.ActiveUnit!.Value;
                var worker = runtime.World.Entities.Units.At(actor.Slot);
                var civ = runtime.World.Civilizations[worker.Owner.Value];
                var advances = civ.Advances;
                var originalFeatures = runtime.World.Map.TileAt(worker.Position).Features;
                try
                {
                    runtime.World.Civilizations[worker.Owner.Value].Advances = default;
                    view.Tick(false);
                    Require(!OpenClassicMenu(view, "ORDERS", 0x417).IsVisible && !OpenClassicMenu(view, "ORDERS", 0x418).IsVisible,
                        "airbase and fortress are hidden before the required advances");
                    menu.Close();
                    runtime.World.Civilizations[worker.Owner.Value].Advances = advances.With(AdvanceIds.Radio).With(AdvanceIds.Construction).With(AdvanceIds.Railroad);
                    runtime.World.Map.TileAt(worker.Position).Features |= MapFeatures.Road;
                    view.Tick(false);
                    Require(OpenClassicMenu(view, "ORDERS", 0x417).IsVisible && OpenClassicMenu(view, "ORDERS", 0x418).IsVisible,
                        "radio and construction show the two settler orders");
                    Require(OpenClassicMenu(view, "ORDERS", 0x410).Header is AccessText { AccessKey: "r", Text: "Build _railroad\tr" },
                        "railroad replaces road while preserving the shortcut");
                }
                finally
                {
                    menu.Close();
                    runtime.World.Civilizations[worker.Owner.Value].Advances = advances;
                    runtime.World.Map.TileAt(worker.Position).Features = originalFeatures;
                    view.Tick(false);
                }
                var road = OpenClassicMenu(view, "ORDERS", 0x410);
                Require(road.Header is TextBlock { Text: "Build road\tr" }, "road hint uses a tab");
                menu.Close();
                cursor = game.Player.SubmissionCursor;
                Require(road.IsEnabled, "active settler can build a road");
                var active = panel!.View.SinglePlayer!.ActiveUnit!.Value;
                Require(Press(map, Key.R, "r"), "lowercase r handled");
                for (int i = 0; i < 200 && panel.View.Command?.Status != CommandStatus.Completed; ++i) view.Tick(false);
                Require(game.Player.SubmissionCursor == cursor + 1 && runtime.World.Entities.Units.At(active.Slot).Orders == UnitOrder.Road,
                    "r orders road work exactly once");
            }
            finally { window.Close(); }
        });
        foreach (bool legacy in new[] { false, true })
            FoundationSuite.WithOrdinaryOwner((game, _) =>
            {
                var presentation = new SinglePlayerDesktopPresentation();
                using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", presentation);
                owner.ConfigureClassicMenus(() => legacy ? throw new InvalidOperationException("MENU inputs were not captured")
                    : new(new(resources.Menus.Read().Groups.Take(1)), "KINGDOM"));
                using var painter = new MapPainter(atlas, fonts);
                var view = new SinglePlayerView(owner, presentation, painter, false);
                var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show();
                try
                {
                    view.Activate(); Dispatcher.UIThread.RunJobs();
                    var menu = view.GetLogicalDescendants().OfType<Menu>().Single();
                    var diagnostic = view.GetLogicalDescendants().OfType<TextBlock>().Single(t => AutomationProperties.GetAutomationId(t) == "single-player.menu-error");
                    if (legacy)
                    {
                        Require(menu.Items.Count == 0 && diagnostic.Text!.Contains("not captured", StringComparison.Ordinal), "legacy uncaptured MENU is explicit and never rereads files or silently selects defaults");
                    }
                    else
                    {
                        Require(menu.Items.OfType<MenuItem>().Count(i => AutomationProperties.GetAutomationId(i)!.StartsWith("single-player.menu/classic.", StringComparison.Ordinal)) == 1
                            && diagnostic.Text!.Contains("KINGDOM", StringComparison.Ordinal), "partial classic menu retains earlier groups and identifies the failed section");
                        Require(OpenMenuAction(view, SinglePlayerSession.EditRates).IsEnabled, "supplemental application actions remain reachable after a partial classic menu");
                    }
                }
                finally { window.Close(); }
            });
        return checks + ClassicInformationHotseat(atlas, fonts, resources);
    }
    private static MenuItem OpenClassicMenu(SinglePlayerView view, string section, int command)
    {
        var menu = view.GetLogicalDescendants().OfType<Menu>().Single();
        var group = menu.Items.OfType<MenuItem>().Single(i => AutomationProperties.GetAutomationId(i) == "single-player.menu/classic." + section);
        var action = group.Items.OfType<MenuItem>().Single(i => AutomationProperties.GetAutomationId(i) == "single-player.menu/classic." + section + "/" + command.ToString("x"));
        menu.Close(); menu.Open(); group.IsSubMenuOpen = true; Dispatcher.UIThread.RunJobs(); return action;
    }
}
