using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Core;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private static int NativeEspionageActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        foreach (bool revolt in new[] { false, true })
            FoundationSuite.WithNativeEspionageOwner((game, runtime, unit, city) =>
            {
                var presentation = new SinglePlayerDesktopPresentation();
                using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", presentation);
                using var painter = new MapPainter(atlas, fonts);
                var view = new SinglePlayerView(owner, presentation, painter, false);
                var window = new Window { Width = 1100, Height = 900, Content = view }; window.Show();
                Dispatcher.UIThread.RunJobs(); view.AttachAutomation(null); view.Activate();
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                var units = view.GetLogicalDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "single-player.units");
                units.SelectedIndex = game.Player.OwnUnits().Records.ToList().FindIndex(u => u.Slot == unit.Slot);
                // Selecting this stack can first offer foreign contact. Finish that
                // command through its real dialog before submitting movement.
                for (int i = 0; i < 1000 && game.Busy; ++i)
                {
                    view.Tick(false);
                    if (dialog.IsVisible && dialog.Prompt.StartsWith("Receive an emissary", StringComparison.Ordinal))
                    { Click(dialog.Choices[1]); }
                }
                Require(!game.Busy && !dialog.IsVisible, "stack selection finishes before movement");
                ulong cursor = game.Player.SubmissionCursor;
                var move = Find(view, "single-player.move.1"); Require(move.IsEnabled, "diplomatic move is available"); Click(move);
                for (int i = 0; i < 1000; ++i)
                {
                    view.Tick(false);
                    if (!dialog.IsVisible) continue;
                    if (dialog.Prompt.StartsWith("Receive an emissary", StringComparison.Ordinal))
                    { Click(dialog.Choices[1]); continue; }
                    break;
                }
                Require(dialog.IsVisible && dialog.Model!.Spec.Options!.Any(o => o.Label == "Native embassy %STRING0 (authored Spy)"),
                    "actual diplomatic movement displays native mission labels: " + view.Snapshot());
                Require(game.Player.SubmissionCursor == cursor + 1, "direction control submits one move");
                Require(!Find(view, "single-player.save").IsEnabled, "unsupported pending mission remains unsavable");
                Capture("native-espionage-options.png");
                int actor = game.Player.Identity.Observer.Value, other = runtime.World.Entities.Cities.At(city.Slot).Owner.Value;
                int gold = runtime.World.Civilizations[actor].Gold;
                Click(dialog.Choices[(int)(revolt ? CityMission.Incite : CityMission.Embassy)]);
                for (int i = 0; i < 100; ++i) view.Tick(false);
                if (revolt)
                {
                    Require(dialog.IsVisible && dialog.Model!.Spec.Options!.Any(o => o.Label == "Native double payment"), "affordable treaty revolt shows native payment alternatives");
                    Capture("native-revolt-options.png");
                    Click(dialog.Choices[0]);
                }
                else
                {
                    Require(dialog.IsVisible && runtime.World.Civilizations[actor].Treaties[other].Embassy, "authored embassy choice opens real private intelligence");
                    Click(dialog.Choices[0]);
                }
                for (int i = 0; i < 1000 && (dialog.IsVisible || game.Busy); ++i) view.Tick(false);
                Require(!dialog.IsVisible && game.CanCaptureNativeScenarioOwner, "mission completion returns to a supported settled native owner");
                Require(runtime.World.Civilizations[actor].Gold == gold && runtime.World.Civilizations[actor].Treaties[other].Embassy == !revolt,
                    "native labels preserve embassy and cancelled-revolt effects");
                window.Close();

                void Capture(string name)
                {
                    var world = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                    var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
                    view.Width = 1100; view.Height = 900;
                    view.Measure(new(1100, 900)); view.Arrange(new(0, 0, 1100, 900)); view.UpdateLayout();
                    for (int i = 0; i < 10; ++i)
                    { view.Tick(false); view.InvalidateVisual(); Dispatcher.UIThread.RunJobs(); Thread.Sleep(25); }
                    Require(world.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && random == runtime.GameplayRandom.Capture()
                        && cosmetic == runtime.PresentationRandom.Capture(), "repainting mission options preserves world and random state");
                    using var bitmap = new RenderTargetBitmap(new(1100, 900), new(96, 96));
                    bitmap.Render(view); bitmap.Save(Path.Combine(output, name), PngBitmapEncoderOptions.Default);
                }
            });
        return checks;
    }
}
