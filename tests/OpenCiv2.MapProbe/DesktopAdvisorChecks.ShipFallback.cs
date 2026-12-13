using Avalonia.Controls;
using Avalonia.LogicalTree;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using OpenCiv2.App;
using OpenCiv2.Formats;
using OpenCiv2.Formats.Graphics;
using OpenCiv2.FoundationCases;
using OpenCiv2.MapRendering;
using OpenCiv2.Session;

internal static partial class DesktopAdvisorChecks
{
    private static int ShipFallback(AssetAtlas atlas, PinnedFonts fonts, string output)
    {
        int checks = 0;
        void Require(bool ok, string reason) { if (!ok) throw new InvalidOperationException(reason); checks++; }
        foreach (int width in new[] { 800, 1200 })
            foreach (bool accept in new[] { false, true })
                FoundationSuite.WithLaunchMovieOwner(false, null, (source, _) =>
                {
                    var presentation = new SinglePlayerDesktopPresentation { ShipArt = new() { NozzlePath = "M0,0 L0,10" } };
                    FoundationSuite.WithRestoredOrdinaryOwner(source.CaptureNativeOwner(), (restored, runtime) =>
                    {
                        runtime.World.Globals.GameOptions.Wait = true;
                        int actor = restored.Game.Player.Identity.Observer.Value;
                        runtime.World.Civilizations[actor].SpaceshipParts[1] = 9;
                        runtime.World.Civilizations[actor].SpaceshipFlags.FusionAtLaunch = true;
                        using var owner = new SinglePlayerDesktopGame(restored.Game, () => CoreSaveStatus.Success, "unused", presentation);
                        using var painter = new MapPainter(atlas, fonts);
                        var view = new SinglePlayerView(owner, presentation, painter, false);
                        int height = width == 800 ? 600 : 850;
                        var window = new Window { Width = width, Height = height, Content = view };
                        window.Show(); Dispatcher.UIThread.RunJobs(); view.Activate();
                        var dialog = view.GetLogicalDescendants().OfType<InteractionDialogView>().Single();
                        void Step(Control button)
                        {
                            var prior = dialog.Model?.Identity;
                            Click(button);
                            for (int i = 0; i < 1000; i++)
                            {
                                view.Tick(false);
                                if (dialog.IsVisible && dialog.Model?.Identity != prior || !restored.Game.Busy && !dialog.IsVisible) break;
                            }
                            Dispatcher.UIThread.RunJobs();
                        }
                        void Inspect()
                        {
                            Step(Find(view, "single-player." + SinglePlayerSession.Spaceship));
                            Step(dialog.Choices[actor]);
                        }
                        Inspect();
                        Require(dialog.Ship is null && presentation.ShipArt.Nozzle is { Bounds.Width: 0 } &&
                            dialog.Prompt.Contains("Structural: 39*") && dialog.Prompt.Contains("Propulsion: 9") &&
                            dialog.Prompt.Contains("Fusion") && dialog.Prompt.Contains("Success"), "failed vector initialization retains raw counts and text report");
                        using (var bitmap = new RenderTargetBitmap(new(width, height), new(96, 96)))
                        { bitmap.Render(view); bitmap.Save(Path.Combine(output, width == 800 ? "ship-fallback.png" : "ship-fallback-large.png"), PngBitmapEncoderOptions.Default); }
                        Step(dialog.Choices[1]);
                        Require(dialog.Prompt.Contains("Launch spaceship?"), "fallback explicitly confirms launch");
                        Step(dialog.Choices[accept ? 1 : 0]);
                        if (accept) Step(dialog.Choices[0]);
                        Require(!dialog.IsVisible && runtime.World.Civilizations[actor].SpaceshipFlags.Launched == accept, "only accepted fallback launches");
                        if (accept)
                        {
                            runtime.World.Civilizations[actor].SpaceshipArrivalYear = runtime.World.Globals.Year;
                            Inspect();
                            Require(dialog.Prompt.Contains("In flight") && !dialog.Choices.ContainsKey(1), "equal arrival year is in flight");
                            Step(dialog.Choices[0]);
                        }
                        window.Close();
                    }, s => s with { Present = presentation.Create });
                });
        return checks;
    }
}
