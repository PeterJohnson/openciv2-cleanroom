using System.Text.Json;
using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Contracts;
using OpenCiv2.Core;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private static int HotseatScenarioRuleActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        foreach (bool accepted in new[] { false, true })
            FoundationSuite.WithScenarioRuleHotseatChoice(accepted, saved =>
            {
                using var fixture = new FoundationSuite.DesktopHotseatOwnerFixture();
                using var painter = new MapPainter(atlas, fonts); var presentation = new SinglePlayerDesktopPresentation();
                var state = new HotseatDesktopState(saved.State,
                    new(saved.State.View.Cursor, null, null, null, null, false, null, false, false), new(0, 0, 0, false, false, false, 0));
                using var owner = HotseatDesktopGame.RestoreNative(state, fixture.Services with { Present = presentation.Create },
                    presentation, "unused", _ => throw new InvalidOperationException("No classic save"), () => { },
                    playWave: _ => { }, playMusic: _ => { }, authorizedScenarios: saved.State.ScenarioAuthorizations);
                var view = new SinglePlayerView(owner, presentation, painter, false);
                var window = new Window { Width = 1100, Height = 900, Content = view }; window.Show(); Dispatcher.UIThread.RunJobs();
                var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                Require(owner.Player is null && !dialog.IsVisible, "restored scenario decision is concealed before recipient consent");
                Click(Find(view, "hotseat.continue"));
                var task = owner.Game.RestoreDeclaredScenarioScript("task.main");
                Require(owner.Player!.Identity.Observer.Value != saved.Actor, "the restored private recipient is not the interrupted actor");
                Require(owner.Player.ObserveProductionChoices(saved.City) is null && owner.Player.ObserveTerrainWorkChoices(saved.Worker) is null
                    && !owner.Player.OwnUnits().Records.Any(u => u.Slot == saved.Ship.Slot), "private recipient cannot inspect the actor's rule-dependent city or units");
                view.Activate(); owner.MarkInstalled();
                if (!accepted)
                {
                    for (int i = 0; i < 1000 && !dialog.IsVisible; ++i) view.Tick(false);
                    Require(dialog.Prompt == "Private 世界 branch", "desktop resumes the same authored private choice");
                    var before = NativeWorldCodec.Encode(fixture.TargetRuntime.World, fixture.TargetRuntime.Process);
                    var random = fixture.TargetRuntime.GameplayRandom.Capture(); var cosmetic = fixture.TargetRuntime.PresentationRandom.Capture();
                    var captured = owner.CaptureNativeScenario(new([]));
                    var decoded = NativeHotseatOwnerStateCodec.Decode(NativeHotseatOwnerStateCodec.Encode(captured.Engine));
                    Require(decoded.ScenarioAuthorizations.Equals(saved.State.ScenarioAuthorizations), "desktop capture retains declared scenario authority");
                    view.Width = 1100; view.Height = 900;
                    view.Measure(new(1100, 900)); view.Arrange(new(0, 0, 1100, 900)); view.UpdateLayout();
                    for (int i = 0; i < 10; ++i)
                    { view.Tick(false); view.InvalidateVisual(); Dispatcher.UIThread.RunJobs(); Thread.Sleep(25); }
                    Require(before.SequenceEqual(NativeWorldCodec.Encode(fixture.TargetRuntime.World, fixture.TargetRuntime.Process))
                        && random == fixture.TargetRuntime.GameplayRandom.Capture() && cosmetic == fixture.TargetRuntime.PresentationRandom.Capture(),
                        "desktop capture and private-choice repaint preserve earlier rule effects and RNGs");
                    using (var bitmap = new RenderTargetBitmap(new(1100, 900), new(96, 96)))
                    { bitmap.Render(view); bitmap.Save(Path.Combine(output, "hotseat-scenario-rule-choice.png"), PngBitmapEncoderOptions.Default); }
                    Click(dialog.Choices[0]);
                }
                for (int i = 0; i < 1000 && owner.Access is null; ++i) view.Tick(false);
                Require(owner.Player is null && !dialog.IsVisible, "return to the interrupted actor conceals the private reply");
                using (var snapshot = JsonDocument.Parse(view.Snapshot()))
                    Require(snapshot.RootElement.GetProperty("play").ValueKind == JsonValueKind.Null
                        && snapshot.RootElement.GetProperty("cities").ValueKind == JsonValueKind.Null, "handoff clears cached private observations");
                Click(Find(view, "hotseat.continue"));
                for (int i = 0; i < 1000 && !owner.Game.CanSave; ++i) view.Tick(false);
                Require(owner.Player!.Identity.Observer.Value == saved.Actor && !dialog.IsVisible, "accepted private input returns once to the original actor");
                Require(CommandDescriptor.Value(task.Result(saved.Command)!.Result, "choice") == new CommandValue.Text("accept"), "accepted reply is retained in scenario history");
                Require(fixture.TargetRuntime.World.Civilizations[saved.Actor].Gold == saved.Gold + 13,
                    "restoration and reply do not repeat the earlier treasury effect");
                Require(owner.Player.ObserveProductionChoices(saved.City)!.Options.Any(o => o.Id == -BuildingIds.Bank)
                    && owner.Player.ObserveTerrainWorkChoices(saved.Worker)!.Options.Single(o => o.Id == (int)UnitOrder.Fortress).Rejection is null
                    && owner.Player.ObserveSinglePlayer()!.Units.Single(u => u.Unit.Slot == saved.Ship.Slot).MovementAllowance == 12,
                    "restored desktop actor retains all three scenario rule effects");
                window.Close();
            });
        return checks;
    }
}
