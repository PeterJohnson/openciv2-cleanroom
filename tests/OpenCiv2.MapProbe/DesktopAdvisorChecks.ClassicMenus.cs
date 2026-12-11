using System.Text;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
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
        string source = Path.Combine(Path.GetFullPath(output), "classic-menu-source");
        string saves = Path.Combine(Path.GetFullPath(output), "classic-menu-saves");
        Directory.CreateDirectory(source); Directory.CreateDirectory(saves);
        File.WriteAllText(Path.Combine(source, "MENU.FRE"), FoundationSuite.ClassicMenuFixture(), Encoding.Latin1);
        File.WriteAllText(Path.Combine(source, "DESCRIBE.FRE"), ClassicInformationDescribe, Encoding.Latin1);
        File.WriteAllText(Path.Combine(source, "PEDIA.FRE"), DesktopEncyclopediaFixture.Pedia, Encoding.Latin1);
        var resources = ClassicGameplayResources.Capture(new(source), new(source, source, source, "FRE"), "GAME", new(), source, source);
        Directory.Delete(source, true);
        FoundationSuite.WithOrdinaryOwner((game, runtime) =>
        {
            string path = Path.Combine(saves, "menu.oc2save");
            var presentation = new SinglePlayerDesktopPresentation();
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
                checks += ClassicInformationMenus(view, owner, runtime, presentation, output);
                var menu = view.GetLogicalDescendants().OfType<Menu>().Single();
                Require(menu.Items.Count == 10 && ((TextBlock)((MenuItem)menu.Items[9]!).Header!).Text == "More"
                    && ((MenuItem)menu.Items[9]!).Bounds.Right <= menu.Bounds.Width,
                    "supplemental actions share one visible submenu after the nine classic groups");
                Require(((TextBlock)((MenuItem)menu.Items[0]!).Header!).Text == "_GAME café", "classic group title survives captured language lookup");
                var before = NativeWorldCodec.Encode(runtime.World, runtime.Process); var random = runtime.GameplayRandom.Capture();
                var unsupported = OpenClassicMenu(view, "GAME", 0x101);
                Require(unsupported.IsVisible && !unsupported.IsEnabled, "unsupported options remain visibly disabled");
                ulong cursor = game.Player.SubmissionCursor;
                ClickMenuItem(unsupported); menu.Close();
                Require(game.Player.SubmissionCursor == cursor && before.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process))
                    && random == runtime.GameplayRandom.Capture(), "unsupported classic command has no handler or effects");
                var rates = OpenClassicMenu(view, "KINGDOM", 0x201);
                Require(((TextBlock)rates.Header!).Text == "KINGDOM row 1\tCtrl+Q", "classic rows bind by ID, not their arbitrary labels or shortcut suffixes");
                ClickMenuItem(rates); ClickMenuItem(rates); view.Tick(false);
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                Require(dialog.IsVisible && game.Player.SubmissionCursor == cursor + 1, "classic tax command is accepted exactly once");
                int adjust = dialog.Model!.Spec.Options!.Single(o => o.Label == "Adjust tax").Value;
                Click(dialog.Choices[adjust]); view.Tick(false);
                var identity = dialog.Model!.Identity; string prompt = dialog.Prompt;
                var save = OpenClassicMenu(view, "GAME", 0x110);
                Require(save.IsEnabled && ((TextBlock)save.Header!).Text == "GAME row 7\tCtrl+Q", "separator rows do not shift Save's identity or label");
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
                    Require(((TextBlock)nextSave.Header!).Text == "GAME row 7\tCtrl+Q", "production loader restores classic labels without source files");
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
                    ClickMenuItem(OpenClassicMenu(nextView, "PEDIA", 0x90b)); nextView.Tick(false);
                    var restoredBook = nextView.GetLogicalDescendants().OfType<EncyclopediaView>().Single();
                    Require(restoredBook.HasBook && restoredBook.SelectedCategory == OpenCiv2.Formats.Content.EncyclopediaKind.Terrain,
                        "restored captured classic menu opens its exact category without original files");
                }
                finally { nextWindow.Close(); }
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
