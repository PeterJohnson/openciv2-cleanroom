using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private static int NativeCityNoticeActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        FoundationSuite.WithNativeCityNoticeOwner((game, runtime) =>
        {
            // Restore before production to exercise the archived catalog binding.
            var saved = NativeScenarioOwnerStateCodec.Decode(NativeScenarioOwnerStateCodec.Encode(game.CaptureNativeScenarioOwner()));
            foreach (var (show, zoom) in new[] { (true, true), (true, false), (false, true) })
                FoundationSuite.WithRestoredNativeOwnerState(saved, (restored, target) =>
                {
                    // The archived opening turn can already contain a completion. Issue a distinct new one.
                    BuildingQueries.SetBuilding(target.World, new(0), BuildingIds.Temple, false);
                    ref var producing = ref target.World.Entities.Cities.Storage[0];
                    producing.Name = "Juniper";
                    producing.Production = -BuildingIds.Temple;
                    producing.ShieldBox = 100;
                    var presentation = new SinglePlayerDesktopPresentation();
                    using var owner = new SinglePlayerDesktopGame(restored.Game, () => CoreSaveStatus.Success, "unused", presentation);
                    using var painter = new MapPainter(atlas, fonts);
                    var view = new SinglePlayerView(owner, presentation, painter, false);
                    var window = new Window { Width = 1000, Height = 800, Content = view }; window.Show();
                    try
                    {
                        Dispatcher.UIThread.RunJobs(); view.AttachAutomation(null); view.Activate();
                        var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                        Click(Find(view, "single-player.options.messages"));
                        Control Field(string name) => view.GetLogicalDescendants().OfType<Control>().Single(c => AutomationProperties.GetAutomationId(c) == "options." + name);
                        ((CheckBox)Field("field.1")).IsChecked = show;
                        ((CheckBox)Field("field.10")).IsChecked = zoom;
                        Click(Field("apply")); view.Tick(false);
                        Require(target.World.Globals.MessageOptions.ImprovementBuilt != show && target.World.Globals.MessageOptions.ZoomToCity != zoom, "opposing report settings saved");
                        Click(Find(view, "single-player.end"));
                        for (int i = 0; i < 2000; ++i)
                        {
                            if (dialog.IsVisible)
                            {
                                var spec = dialog.Model!.Spec;
                                int choice = spec.Options?.FirstOrDefault(o => o.Label == "Close council")?.Value ?? spec.DefaultChoice ?? spec.Choices[0];
                                Click(dialog.Choices[choice]);
                            }
                            view.Tick();
                            if (target.World.Globals.Turn > runtime.World.Globals.Turn && restored.Game.NeedsInput && !dialog.IsVisible) break;
                        }
                        Require(restored.Game.NeedsInput && target.World.Globals.Turn == runtime.World.Globals.Turn + 1,
                            "desktop End turn completes a restored native city pass: " + view.Snapshot());
                        Require(BuildingQueries.HasBuilding(target.World, new(0), BuildingIds.Temple), "native city pass builds the Temple");
                        string expected = "City authored improvement-built café %STRING0 ^ | city="
                            + target.World.Entities.Cities.Storage[0].Name + " | item=Garden Hall";
                        Require(restored.Game.Player.ObserveNotices()!.Items.Count(n => n.Text == expected) == (show ? 1 : 0),
                            "native production publishes its authored notice exactly once");
                        Require(view.GetLogicalDescendants().OfType<TextBlock>().Any(t => t.Text?.Contains(expected, StringComparison.Ordinal) == true) == show,
                            "desktop Messages panel displays the native production text");
                        if (!show) return;
                        var published = restored.Game.Player.ObserveNotices()!.Items.Single(n => n.Text == expected);
                        var link = CityNoticeLink.Read(published);
                        Require(link.HasValue == zoom, $"only enabled notices retain a city link expected {zoom}, found {link}");
                        var world = NativeWorldCodec.Encode(target.World, target.Process);
                        var random = target.GameplayRandom.Capture(); var cosmetic = target.PresentationRandom.Capture();
                        int count = restored.Game.Player.ObserveNotices()!.Items.Count;
                        for (int i = 0; i < 3; ++i) { view.Tick(false); view.InvalidateVisual(); Dispatcher.UIThread.RunJobs(); }
                        Require(world.SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                            && random == target.GameplayRandom.Capture() && cosmetic == target.PresentationRandom.Capture(),
                            "notice repaint preserves world and random streams");
                        Require(count == restored.Game.Player.ObserveNotices()!.Items.Count, "notice repaint publishes nothing twice");
                        if (!zoom) return;
                        Click(Find(view, "single-player.tools")); view.Tick(false); Dispatcher.UIThread.RunJobs();
                        var open = Find(view, "notice.city." + published.Sequence);
                        Require(open.IsEffectivelyVisible, "city link in Messages");
                        using (var image = new RenderTargetBitmap(new(1000, 800), new(96, 96)))
                        { image.Render(view); image.Save(Path.Combine(output, "notice-visit.png"), PngBitmapEncoderOptions.Default); }
                        Click(open); view.Tick(false);
                        Require(presentation.CityOpen && presentation.SelectedCity == link, "notice opens exact city");
                        var management = view.GetLogicalDescendants().OfType<CityManagementView>().Single();
                        Click(management.Controls["close"]); view.Tick(false);
                        Require(!presentation.CityOpen && Find(view, "notice.city." + published.Sequence).IsEffectivelyVisible, "close returns to the log");
                        ulong cursor = restored.Game.Player.SubmissionCursor;
                        Click(open); view.Tick(false);
                        Require(restored.Game.Player.SubmissionCursor == cursor, "superseded link cannot reopen a city");
                    }
                    finally { window.Close(); }
                });
        });
        return checks;
    }
}
