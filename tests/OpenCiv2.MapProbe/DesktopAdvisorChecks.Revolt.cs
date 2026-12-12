using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Core;
using OpenCiv2.Core.City;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private static int NativePaidRevoltActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        foreach (bool open in new[] { false, true })
            FoundationSuite.WithNativeScenarioRevoltOwner((game, runtime, unit, city) =>
            {
                // Seed the surviving rival city with a Bank before the first scenario action.
                var reserve = new OpenCiv2.Contracts.CitySlot(2);
                if (!open) BuildingQueries.SetBuilding(runtime.World, reserve, BuildingIds.Bank, true);
                FoundationSuite.PrepareNativeScenarioRevolt(game, open, known: true);
                var presentation = new SinglePlayerDesktopPresentation();
                using var owner = new SinglePlayerDesktopGame(game, () => CoreSaveStatus.Success, "unused", presentation);
                using var painter = new MapPainter(atlas, fonts);
                var view = new SinglePlayerView(owner, presentation, painter, false);
                var window = new Window { Width = 1100, Height = 900, Content = view }; window.Show();
                Dispatcher.UIThread.RunJobs(); view.AttachAutomation(null); view.Activate();
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                var units = view.GetLogicalDescendants().OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "single-player.units");
                units.SelectedIndex = game.Player.OwnUnits().Records.ToList().FindIndex(u => u.Slot == unit.Slot);
                for (int i = 0; i < 1000 && game.Busy; ++i)
                {
                    view.Tick(false);
                    if (dialog.IsVisible && dialog.Prompt.StartsWith("Receive an emissary", StringComparison.Ordinal)) Click(dialog.Choices[1]);
                }
                Require(!game.Busy && !dialog.IsVisible, "selection finishes before incitement movement");
                Click(Find(view, "single-player.move.1"));
                for (int i = 0; i < 1000 && !dialog.IsVisible; ++i) view.Tick(false);
                Require(dialog.IsVisible && dialog.Choices.ContainsKey((int)CityMission.Incite), "movement opens real city mission choices");
                Click(dialog.Choices[(int)CityMission.Incite]);
                for (int i = 0; i < 1000 && !dialog.Prompt.StartsWith("Incite a revolt", StringComparison.Ordinal); ++i) view.Tick(false);
                Require(dialog.Prompt == "Incite a revolt in Last Citadel for 71?", "revolt retains its computed price");
                int actor = game.Player.Identity.Observer.Value, victim = runtime.World.Entities.Cities.At(city.Slot).Owner.Value;
                int gold = runtime.World.Civilizations[actor].Gold, victimGold = runtime.World.Civilizations[victim].Gold;
                Click(dialog.Choices[2]);
                bool sawEvent = false, sawReport = false;
                for (int i = 0; i < 1000 && (game.Busy || dialog.IsVisible); ++i)
                {
                    view.Tick(false);
                    if (!dialog.IsVisible) continue;
                    if (dialog.Prompt.Contains("Revolt event applied", StringComparison.Ordinal))
                    {
                        Require(!sawEvent, "city-taken event runs once"); sawEvent = true;
                        Require(runtime.World.Civilizations[actor].Gold == gold - 142 + 42 + 17,
                            "payment, capture share and event award commit once before the event choice");
                    }
                    if (dialog.Model!.Spec.CityReport is not null)
                    {
                        Require(!sawReport, "incitement presents one required city report"); sawReport = true;
                        Require(runtime.World.Entities.Cities.At(city.Slot).Owner.Value == actor
                            && runtime.World.Entities.Cities.At(city.Slot).Production == (open ? -BuildingIds.Bank : UnitTypeIds.Warriors),
                            "new-owner production follows the current scenario restriction");
                        Require(!Find(view, "single-player.save").IsEnabled, "pending incitement report remains outside native save admission");
                        Capture();
                    }
                    Click(dialog.Choices[dialog.Model.Spec.DefaultChoice ?? dialog.Model.Spec.Choices[0]]);
                }
                Require(sawEvent && sawReport && !game.Busy && game.CanCaptureNativeScenarioOwner, "paid revolt finishes at a settled native save boundary");
                Require(runtime.World.Civilizations[actor].Gold == gold - 142 + 42 + 17
                    && runtime.World.Civilizations[victim].Gold == victimGold - 42, "closing the event and city windows does not repeat charges or awards");
                if (!open)
                {
                    var player = game.Player;
                    Require(player.ObserveProductionChoices(city)!.Unavailable.Single(b => b.Id == -BuildingIds.Bank)
                        .Rejection.RuleIdentity == "campaign.open", "revoked Bank eligibility is explained to the new owner");
                    var world = runtime.World;
                    bool palace = BuildingQueries.HasBuilding(world, city.Slot, BuildingIds.Palace);
                    Require(!BuildingQueries.HasBuilding(world, city.Slot, BuildingIds.Bank), "target initially lacks the restricted building");
                    var editor = view.GetLogicalDescendants().OfType<WorldEditorView>().Single();
                    void SelectCopy()
                    {
                        editor.Open(world.Entities.Cities.At(city.Slot).Position, action: DesktopWorldEditorAction.City);
                        var operation = (ComboBox)editor.Controls["operation"];
                        operation.SelectedIndex = operation.Items.Cast<string>().ToList().IndexOf("Copy improvements");
                        var source = (ComboBox)editor.Controls["source"];
                        source.SelectedIndex = source.Items.Cast<string>().ToList().FindIndex(name => name.StartsWith("Reserve ·", StringComparison.Ordinal));
                        Require(operation.SelectedIndex >= 0 && source.SelectedIndex >= 0, "captured city and foreign source selectable in trusted editor");
                    }
                    SelectCopy();
                    Click((Button)editor.Controls["close"]);
                    Require(!BuildingQueries.HasBuilding(world, city.Slot, BuildingIds.Bank), "closing an unsubmitted copy keeps the production restriction");
                    SelectCopy();
                    Click((Button)editor.Controls["apply"]); Click((Button)editor.Controls["close"]);
                    Require(BuildingQueries.HasBuilding(world, city.Slot, BuildingIds.Bank)
                        && BuildingQueries.HasBuilding(world, city.Slot, BuildingIds.Palace) == palace
                        && world.Entities.Cities.At(city.Slot).Production == UnitTypeIds.Warriors,
                        "S03 copies the facility directly without moving the Palace or undoing C06 repair");
                    FoundationSuite.WithRestoredNativeOwnerState(game.CaptureNativeScenarioOwner(), (restored, state) =>
                        Require(BuildingQueries.HasBuilding(state.World, city.Slot, BuildingIds.Bank)
                            && restored.Game.Player.ObserveProductionChoices(city)!.Options.All(b => b.Id != -BuildingIds.Bank),
                            "restored city retains the editor copy without offering another Bank"));
                }
                window.Close();

                void Capture()
                {
                    var world = NativeWorldCodec.Encode(runtime.World, runtime.Process);
                    var random = runtime.GameplayRandom.Capture(); var cosmetic = runtime.PresentationRandom.Capture();
                    view.Width = 1100; view.Height = 900;
                    view.Measure(new(1100, 900)); view.Arrange(new(0, 0, 1100, 900)); view.UpdateLayout();
                    for (int i = 0; i < 10; ++i)
                    { view.Tick(false); view.InvalidateVisual(); Dispatcher.UIThread.RunJobs(); Thread.Sleep(25); }
                    Require(world.SequenceEqual(NativeWorldCodec.Encode(runtime.World, runtime.Process)) && random == runtime.GameplayRandom.Capture()
                        && cosmetic == runtime.PresentationRandom.Capture(), "incited report repaint preserves world and random state");
                    using var bitmap = new RenderTargetBitmap(new(1100, 900), new(96, 96)); bitmap.Render(view);
                    bitmap.Save(Path.Combine(output, "native-revolt-" + (open ? "allowed" : "revoked") + ".png"), PngBitmapEncoderOptions.Default);
                }
            });
        return checks;
    }
}
