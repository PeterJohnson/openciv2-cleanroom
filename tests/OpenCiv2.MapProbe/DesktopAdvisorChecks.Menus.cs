using System.Text.Json.Nodes;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private static int NativeMenuActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool condition, string message) { ++checks; if (!condition) throw new InvalidOperationException(message); }
        var labels = new JsonArray(); var groups = new JsonArray();
        foreach (var group in DesktopMenuActions.Groups)
        {
            string groupId = "group." + group.Group.ToLowerInvariant();
            labels.Add(new JsonObject { ["id"] = groupId, ["text"] = "_" + group.Group + " café %STRING0 ^" });
            var items = new JsonArray();
            foreach (string control in group.Controls)
            {
                string id = "entry." + control;
                labels.Add(new JsonObject { ["id"] = id, ["text"] = "Native " + control + " café_ ^" });
                items.Add(new JsonObject { ["id"] = id, ["kind"] = "action", ["action"] = DesktopMenuActions.Identity(control), ["label"] = id });
            }
            groups.Add(new JsonObject { ["id"] = groupId, ["kind"] = "submenu", ["label"] = groupId, ["items"] = items });
        }
        groups.Insert(1, new JsonObject { ["id"] = "divider", ["kind"] = "separator" });
        labels.Add(new JsonObject { ["id"] = "heading", ["text"] = "_Authored menus café %STRING0 ^" });
        var menus = new JsonObject
        {
            ["format"] = "openciv2-menus/1",
            ["locale"] = "en",
            ["menus"] = new JsonArray(
            new JsonObject { ["id"] = "authored", ["label"] = "heading", ["items"] = groups })
        };
        FoundationSuite.WithStockNativeGeneratedOwner((game, runtime) =>
        {
            string path = Path.Combine(output, "native-menus.oc2owner"); int saves = 0;
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = new SinglePlayerDesktopGame(game, () => { File.WriteAllBytes(path, NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner())); ++saves; return CoreSaveStatus.Success; }, path, presentation);
            owner.ConfigureClassicMenus(() => throw new InvalidOperationException("Native selection must not read classic menus"));
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false);
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate();
            var units = view.GetLogicalDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "single-player.units");
            units.SelectedIndex = game.Player.OwnUnits().Records.ToList().FindIndex(u => u.Type.Value == 0);
            for (int i = 0; i < 10; ++i) view.Tick(false);
            Require(!view.GetLogicalDescendants().OfType<Button>().Any(b => AutomationProperties.GetAutomationId(b) == "single-player." + SinglePlayerSession.Found),
                "founding has no legacy order button");
            var bar = view.GetLogicalDescendants().OfType<Menu>().Single();
            Require(((TextBlock)((MenuItem)bar.Items[0]!).Header!).Text == "_Authored menus café %STRING0 ^", "menu labels preserve literal underscores, Unicode and classic-looking tokens");
            var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var beforeRandom = runtime.GameplayRandom.Capture();
            var supplement = bar.Items.OfType<MenuItem>().Single(i => AutomationProperties.GetAutomationId(i) == "single-player.menu/supplement");
            Require(supplement.Items.Count == 9 && supplement.GetLogicalDescendants().OfType<MenuItem>().Any(i => AutomationProperties.GetAutomationId(i) == "single-player.menu/classic.WORLD/603"), "authored tree retains access to the full report commands");
            var stale = OpenMenuAction(view, SinglePlayerSession.Found);
            ulong cursor = game.Player.SubmissionCursor;
            var oldCursor = presentation.Cursor; presentation.Cursor = new(oldCursor.X + 2, oldCursor.Y);
            ClickMenuItem(stale);
            Require(game.Player.SubmissionCursor == cursor && game.Player.OwnCities().Records.Count == 0, "an open menu rejects changed target context");
            presentation.Cursor = oldCursor;
            Require(before.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && beforeRandom == runtime.GameplayRandom.Capture(), "menu opening and stale dispatch are pure");
            var found = OpenMenuAction(view, SinglePlayerSession.Found);
            Require(((TextBlock)found.Header!).Text == "Native city.found café_ ^", "native action labels are independent of command identity");
            var popup = TopLevel.GetTopLevel(found) ?? throw new InvalidOperationException("Menu popup is not attached");
            using (var bitmap = new RenderTargetBitmap(new((int)Math.Ceiling(popup.Bounds.Width), (int)Math.Ceiling(popup.Bounds.Height)), new(96, 96)))
            { bitmap.Render(popup); bitmap.Save(Path.Combine(output, "native-menu-orders.png"), PngBitmapEncoderOptions.Default); }
            Require(found.IsEnabled && found.IsVisible, "authored founding works without a button");
            ClickMenuItem(found); ClickMenuItem(found);
            for (int i = 0; i < 100; ++i) view.Tick(false);
            view.Tick(false); Dispatcher.UIThread.RunJobs();
            var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
            Require(dialog.IsVisible && dialog.TextEditor.Text == "Rome", "private naming prompt uses the stock Roman name");
            using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, "native-menus-name-prompt.png"), PngBitmapEncoderOptions.Default); }
            Require(dialog.Prompt == "Name the new city", "naming prompt uses native text");
            Require(dialog.Model!.Spec.Options!.Single().Label == "Found city", "naming button uses native text with reply zero");
            Require(!game.CanCaptureNativeScenarioOwner, "pending naming remains outside admitted checkpoint support");
            Require(!Find(view, "single-player.save").IsEnabled, "Save rejects unsupported pending founding");
            var blockedSave = OpenMenuAction(view, "save");
            Require(!blockedSave.IsEnabled, "menu Save has the same pending founding exclusion");
            ClickMenuItem(blockedSave); bar.Close(); Require(saves == 0, "a disabled alternate route cannot save");
            Click(dialog.Choices[0]);
            for (int i = 0; i < 100; ++i) view.Tick(false);
            Require(game.Player.SubmissionCursor == cursor + 1, "founding button issues one command");
            Require(game.Player.OwnCities().Records.Single().Name == "Rome", "founding uses the selected stock city-name catalog");
            Require(runtime.Process.Rules.Leaders[0].CityNameIndex == 1, "founding advances the stock name cursor once");
            var cities = view.GetLogicalDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "single-player.cities");
            cities.SelectedIndex = 0;
            for (int i = 0; i < 100; ++i) view.Tick(false);
            Dispatcher.UIThread.RunJobs();
            File.WriteAllText(Path.Combine(output, "native-menus-founding.view.json"), view.Snapshot());
            Require(view.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains("Rome", StringComparison.Ordinal) == true), "desktop shows the native city name");
            var state = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
            for (int i = 0; i < 3; ++i) view.Tick(false);
            Require(state.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && random == runtime.GameplayRandom.Capture(), "painting does not consume another name or random choice");
            using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
            { bitmap.Render(view); bitmap.Save(Path.Combine(output, "native-menus-founding.png"), PngBitmapEncoderOptions.Default); }
            Require(game.Player.ObserveNotices()!.Items.Count(n => n.Text.StartsWith("Founded Rome in year ", StringComparison.Ordinal)) == 1, "founding publishes one native notice");
            Require(dialog.IsVisible && dialog.Prompt == "City: Rome", "founding retains its required city report");
            Click(dialog.Choices[0]);
            for (int i = 0; i < 100; ++i) view.Tick(false);
            Dispatcher.UIThread.RunJobs();
            Require(Find(view, "single-player.save").IsEnabled, "settled founding enables Save");
            ClickMenuItem(OpenMenuAction(view, "save")); Require(saves == 1, "menu Save writes the settled native owner once");
            var saved = NativeScenarioOwnerStateCodec.Decode(File.ReadAllBytes(path));
            FoundationSuite.WithRestoredNativeOwnerState(saved, (restored, target) =>
            {
                var nextPresentation = new SinglePlayerDesktopPresentation(); int detachedSaves = 0;
                using var nextOwner = new SinglePlayerDesktopGame(restored.Game, () => { ++detachedSaves; return CoreSaveStatus.Success; }, "unused", nextPresentation);
                using var nextPainter = new MapPainter(atlas, fonts);
                var nextView = new SinglePlayerView(nextOwner, nextPresentation, nextPainter, false);
                var nextWindow = new Window { Width = 1100, Height = 850, Content = nextView }; nextWindow.Show();
                try
                {
                    Dispatcher.UIThread.RunJobs(); nextView.Activate();
                    var nextCities = nextView.GetLogicalDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "single-player.cities");
                    nextCities.SelectedIndex = 0;
                    for (int i = 0; i < 100; ++i) nextView.Tick(false);
                    Dispatcher.UIThread.RunJobs();
                    var restoredMenu = nextView.GetLogicalDescendants().OfType<Menu>().Single();
                    Require(((TextBlock)((MenuItem)restoredMenu.Items[0]!).Header!).Text == "_Authored menus café %STRING0 ^", "fresh owner restores archived menu labels without source files");
                    Require(restored.Game.Player.OwnCities().Records.Single().Name == "Rome", "fresh desktop owner preserves the stock city name");
                    Require(target.Process.Rules.Leaders[0].CityNameIndex == 1 && target.Process.Rules.Definitions.Units[0].Movement == 3, "restored names and movement are not applied twice");
                    var originalNotices = game.Player.ObserveNotices()!; var restoredNotices = restored.Game.Player.ObserveNotices()!;
                    Require(originalNotices.Items.SequenceEqual(restoredNotices.Items) && originalNotices.Omitted == restoredNotices.Omitted, "fresh owner retains notices without duplicate founding");
                    Require(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                        && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture() && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(), "fresh desktop owner preserves the full world and both random streams");
                    using var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)); bitmap.Render(nextView);
                    bitmap.Save(Path.Combine(output, "native-menus-restored.png"), PngBitmapEncoderOptions.Default);
                    var detachedSave = OpenMenuAction(nextView, "save"); nextWindow.Close(); ClickMenuItem(detachedSave);
                    Require(detachedSaves == 0, "detached menu controls cannot call the retained owner");
                }
                finally { nextWindow.Close(); }
            });
            window.Close();
        }, menus, labels);
        FoundationSuite.WithStockNativeGeneratedOwner((game, _) =>
        {
            using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", new());
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, new(), painter, false);
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show();
            try
            {
                view.Activate(); Dispatcher.UIThread.RunJobs();
                var recovery = view.GetLogicalDescendants().OfType<Menu>().Single().Items.Cast<MenuItem>().Single();
                Require(AutomationProperties.GetAutomationId(recovery) == "single-player.menu/local"
                    && recovery.GetLogicalDescendants().OfType<MenuItem>().Where(i => i.Items.Count == 0)
                        .All(i => AutomationProperties.GetAutomationId(i)?.StartsWith("single-player.menu/local/", StringComparison.Ordinal) == true)
                    && DesktopMenuInput.Require(view, "single-player.city.found").IsEnabled,
                    "invalid content exposes only local controls and never substitutes the stock tree");
                Require(view.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.IsEffectivelyVisible && t.Text?.StartsWith("Menu content unavailable:", StringComparison.Ordinal) == true), "invalid selected content has a visible diagnostic");
            }
            finally { window.Close(); }
        });
        FoundationSuite.WithScenarioRuleHotseatChoice(false, saved =>
        {
            using var fixture = new FoundationSuite.DesktopHotseatOwnerFixture();
            var presentation = new SinglePlayerDesktopPresentation();
            var state = new HotseatDesktopState(saved.State,
                new(saved.State.View.Cursor, null, null, null, null, false, null, false, false), new(0, 0, 0, false, false, false, 0));
            using var owner = HotseatDesktopGame.RestoreNative(state, fixture.Services with { Present = presentation.Create }, presentation,
                "unused", _ => throw new InvalidOperationException("No classic save"), () => { },
                playWave: _ => { }, playMusic: _ => { }, authorizedScenarios: saved.State.ScenarioAuthorizations);
            bool native = false;
            try { native = owner.ReadMenuContent() is not null; }
            catch (OpenCiv2.Formats.Content.ContentException) { native = true; } // Deliberately incomplete menu fixture: reject, never select ordinary content.
            Require(native && owner.Player is null, "trusted menu-source selection remains native while player access is concealed");
        });
        return checks + PendingRateMenuActions(atlas, fonts, output);
    }
    private static int PendingRateMenuActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        FoundationSuite.WithOrdinaryOwner((game, runtime) =>
        {
            ref var player = ref runtime.World.Civilizations[game.Player.Identity.Observer.Value];
            player.Government = Government.Despotism;
            player.TaxRate = 9;
            player.ScienceRate = 1;
            string path = Path.Combine(output, "menu-pending-rates.oc2owner"); int saves = 0;
            var presentation = new SinglePlayerDesktopPresentation();
            using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No classic save"), "unused", presentation);
            owner.ConfigureNativeSave(path, state => { File.WriteAllBytes(path, NativeSinglePlayerOwnerStateCodec.Encode(state)); ++saves; return CoreSaveStatus.Success; }, primary: true);
            using var painter = new MapPainter(atlas, fonts);
            var view = new SinglePlayerView(owner, presentation, painter, false);
            var window = new Window { Width = 1100, Height = 850, Content = view }; window.Show();
            try
            {
                OpenCiv2.ViewModels.SessionPanel? panel = null;
                view.AttachAutomation((_, current) => { panel = current; return null; }); view.Activate(); Dispatcher.UIThread.RunJobs();
                ulong cursor = game.Player.SubmissionCursor;
                ClickMenuItem(OpenMenuAction(view, SinglePlayerSession.EditRates)); view.Tick(false);
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                Require(dialog.IsVisible && game.Player.SubmissionCursor == cursor + 1, "ordinary menu starts exactly one rate command");
                Require(RateDisplay.Read(dialog.Model?.Spec) is { Draft: { LimitWarning: true, Cap: 6, Selected.Tax: 6 } },
                    "initial rate warning shows the normalized government cap");
                int adjust = dialog.Model!.Spec.Options!.Single(o => o.Label == "Adjust tax").Value;
                Click(dialog.Choices[adjust]); view.Tick(false);
                var display = RateDisplay.Read(dialog.Model?.Spec);
                Require(display is { Menu: 2, Draft.LimitWarning: false } && dialog.Choices.Count == 7,
                    "tax adjustment consumes the warning and admits only rates up to the cap");
                var identity = dialog.Model!.Identity; string prompt = dialog.Prompt;
                var save = OpenMenuAction(view, "save"); Require(save.IsEnabled, "menu Save remains available during an admitted nested rate choice");
                ClickMenuItem(save); Require(saves == 1 && dialog.IsVisible, "menu Save writes the pending command without answering it");
                var saved = NativeSinglePlayerOwnerStateCodec.Decode(File.ReadAllBytes(path));
                FoundationSuite.WithRestoredOrdinaryOwner(saved, (restored, target) =>
                {
                    var nextPresentation = new SinglePlayerDesktopPresentation();
                    using var nextOwner = new SinglePlayerDesktopGame(restored.Game, () => CoreSaveStatus.Success, "unused", nextPresentation) { FollowOnAttach = identity.Command.Command };
                    using var nextPainter = new MapPainter(atlas, fonts);
                    var nextView = new SinglePlayerView(nextOwner, nextPresentation, nextPainter, false);
                    var nextWindow = new Window { Width = 1100, Height = 850, Content = nextView }; nextWindow.Show();
                    try
                    {
                        OpenCiv2.ViewModels.SessionPanel? nextPanel = null;
                        nextView.AttachAutomation((_, current) => { nextPanel = current; return null; }); nextView.Activate(); Dispatcher.UIThread.RunJobs();
                        var nextDialog = nextView.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                        Require(nextDialog.IsVisible && nextDialog.Prompt == prompt && nextDialog.Model!.Identity == identity, "menu save restores the exact private nested choice");
                        using (var bitmap = new RenderTargetBitmap(new(1100, 850), new(96, 96)))
                        { bitmap.Render(nextView); bitmap.Save(Path.Combine(output, "menu-pending-restored.png"), PngBitmapEncoderOptions.Default); }
                        Require(RateDisplay.Read(nextDialog.Model?.Spec) == display, "menu restoration preserves the exact treasury forecast");
                        Click(dialog.Choices[3]); view.Tick(false); Click(nextDialog.Choices[3]); nextView.Tick(false);
                        int apply = dialog.Model!.Spec.Options!.Single(o => o.Label == "Apply rates").Value;
                        Click(dialog.Choices[apply]); view.Tick(false); Click(nextDialog.Choices[apply]); nextView.Tick(false);
                        Require(panel!.View.Command == nextPanel!.View.Command && panel.View.Command!.Status == CommandStatus.Completed, "menu-started command completes identically after restoration");
                        Require(panel.View.Command!.Committed.Count(e => e.Name == "civilization.rates") == 1, "menu restoration does not duplicate rate publication");
                        Require(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                            && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture() && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(), "menu save retains full world and both random streams");
                    }
                    finally { nextWindow.Close(); }
                });
            }
            finally { window.Close(); }
        });
        return checks;
    }

    private static MenuItem OpenMenuAction(SinglePlayerView view, string control)
    {
        var menu = view.GetLogicalDescendants().OfType<Menu>().Single();
        List<MenuItem>? FindPath(IEnumerable<object?> items)
        {
            foreach (var item in items.OfType<MenuItem>())
            {
                if (AutomationProperties.GetAutomationId(item) is { } id && (id == "single-player.menu/authored/entry." + control || id.StartsWith("single-player.menu/group.", StringComparison.Ordinal) && id.EndsWith("/" + control, StringComparison.Ordinal))) return [item];
                if (FindPath(item.Items) is { } children) return [item, .. children];
            }
            return null;
        }
        var path = FindPath(menu.Items) ?? menu.Items.OfType<MenuItem>().SelectMany(parent => parent.Items.OfType<MenuItem>().Where(i => i.Tag as string == control).Select(i => new List<MenuItem> { parent, i })).FirstOrDefault() ?? throw new InvalidOperationException("Missing menu action: " + control);
        menu.Close(); menu.Open();
        foreach (var parent in path.Take(path.Count - 1)) parent.IsSubMenuOpen = true;
        Dispatcher.UIThread.RunJobs(); return path[^1];
    }
    private static void ClickMenuItem(MenuItem item)
    { item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Dispatcher.UIThread.RunJobs(); }

}
