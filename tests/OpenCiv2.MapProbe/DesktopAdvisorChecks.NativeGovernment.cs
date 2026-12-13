using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Base;
using OpenCiv2.Contracts;
using OpenCiv2.Core.Rules;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    // This fixture owns a scenario command directly. Its persistence boundary
    // is the scenario owner, not an unscripted player continuation.
    private sealed class GovernmentContinuation(SinglePlayerGame game, Func<NativeScenarioOwnerState, CoreSaveStatus> save)
        : IDesktopGameContinuation, IDesktopAutomation
    {
        public bool CanSave => game.CanCaptureNativeScenarioOwner;
        public CoreSaveStatus Save() => save(game.CaptureNativeScenarioOwner());
        public IDesktopAutomation Attach(OpenCiv2.ViewModels.SessionPanel panel) => this;
        public DesktopAutomationState State => new("Waiting", "Government decision");
        public bool Retains(CommandId command) => false;
        public void Start() { }
        public void TogglePause() { }
        public void Cancel() { }
        public void Tick() { }
        public void Dispose() { }
    }

    private static int NativeGovernmentActions(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool value, string message) { ++checks; if (!value) throw new InvalidOperationException(message); }
        foreach (int answer in new[] { 0, 1 })
            FoundationSuite.WithNativeGovernmentGrant((game, runtime, task, command) =>
            {
                string path = Path.Combine(output, "native-government-" + answer + ".oc2owner");
                int saves = 0;
                var presentation = new SinglePlayerDesktopPresentation();
                using var owner = new SinglePlayerDesktopGame(game, () => throw new InvalidOperationException("No classic save"), path, presentation) { FollowOnAttach = command };
                owner.SetContinuation(new GovernmentContinuation(game, state =>
                {
                    File.WriteAllBytes(path, NativeScenarioOwnerStateCodec.Encode(state));
                    ++saves;
                    return CoreSaveStatus.Success;
                }));
                using var painter = new MapPainter(atlas, fonts);
                var view = new SinglePlayerView(owner, presentation, painter, false);
                var window = new Window { Width = 1000, Height = 800, Content = view }; window.Show();
                try
                {
                    Dispatcher.UIThread.RunJobs(); view.AttachAutomation(null); view.Activate();
                    var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                    Require(dialog.IsVisible && dialog.Prompt.StartsWith("Polity advance-revolution café %STRING0 ^", StringComparison.Ordinal),
                        "real Library grant displays the selected native government prompt");
                    Require(dialog.Model!.Spec.Options![0].Label == "Retain civic order"
                        && dialog.Model.Spec.Options[1].Label == "Begin civic change", "native labels preserve Keep=0 and Start=1");
                    string prompt = dialog.Prompt;
                    Require(Find(view, "single-player.save").IsEffectivelyEnabled, "native decision admits Save");
                    Click(Find(view, "single-player.save"));
                    Require(saves == 1, "desktop Save writes the pending native government choice");
                    var saved = NativeScenarioOwnerStateCodec.Decode(File.ReadAllBytes(path));
                    FoundationSuite.WithRestoredNativeOwnerState(saved, (restored, target) =>
                    {
                        var resumedPresentation = new SinglePlayerDesktopPresentation();
                        using var resumedOwner = new SinglePlayerDesktopGame(restored.Game, () => CoreSaveStatus.Success, "unused", resumedPresentation)
                        { FollowOnAttach = command };
                        using var resumedPainter = new MapPainter(atlas, fonts);
                        var resumedView = new SinglePlayerView(resumedOwner, resumedPresentation, resumedPainter, false);
                        var resumedWindow = new Window { Width = 1000, Height = 800, Content = resumedView }; resumedWindow.Show();
                        try
                        {
                            Dispatcher.UIThread.RunJobs(); resumedView.AttachAutomation(null); resumedView.Activate();
                            var resumedDialog = resumedView.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                            Require(resumedDialog.IsVisible && resumedDialog.Prompt == prompt && resumedDialog.Model!.Identity == dialog.Model.Identity,
                                "native file restoration retains exact private government text and interaction identity");
                            var before = NativeWorldCodec.Encode(target.World, target.Process);
                            var random = target.GameplayRandom.Capture(); var cosmetic = target.PresentationRandom.Capture();
                            for (int i = 0; i < 3; ++i) resumedView.Tick(false);
                            Require(before.SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                                && random == target.GameplayRandom.Capture() && cosmetic == target.PresentationRandom.Capture(),
                                "restored prompt repaint does not repeat the grant or consume randomness");
                            resumedDialog.BringIntoView(); Dispatcher.UIThread.RunJobs();
                            using (var bitmap = new RenderTargetBitmap(new(1000, 800), new(96, 96)))
                            { bitmap.Render(resumedView); bitmap.Save(Path.Combine(output, "native-government-" + answer + ".png"), PngBitmapEncoderOptions.Default); }
                            Click(dialog.Choices[answer]); Click(resumedDialog.Choices[answer]);
                            for (int i = 0; i < 100 && (dialog.IsVisible || resumedDialog.IsVisible); ++i)
                            { view.Tick(false); resumedView.Tick(false); }
                            Require(task.Result(command)!.Status == CommandStatus.Completed
                                && restored.Scenarios[0].Result(command)!.Status == CommandStatus.Completed, "both government replies finish through desktop controls");
                            Require(game.Player.Result(command) is null && restored.Game.Player.Result(command) is null,
                                "completed private scenario commands remain unavailable to the player");
                            int human = game.Player.Identity.Observer.Value;
                            Require(target.World.Civilizations[human].Government == (answer == 1 ? Government.Anarchy : Government.Despotism)
                                && target.World.Civilizations[human].NumAdvances == 1, "reply semantics retain the acquired advance exactly once");
                            Require(NativeWorldCodec.Encode(runtime.World, runtime.Process).SequenceEqual(NativeWorldCodec.Encode(target.World, target.Process))
                                && runtime.GameplayRandom.Capture() == target.GameplayRandom.Capture()
                                && runtime.PresentationRandom.Capture() == target.PresentationRandom.Capture(), "restored government decision matches uninterrupted world and random state");
                        }
                        finally { resumedWindow.Close(); }
                    });
                }
                finally { window.Close(); }
            });
        return checks;
    }
}
